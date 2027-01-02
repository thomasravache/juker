using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
using Juker.IntegrationTests.Package.Backblaze;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O envio ligado no servidor: um B2 e um serviço de sinal falsos, a chave que só grava, a chave que abre as cópias, sorteada agora e que
/// o servidor não tem, e as cinco linhas no <c>.env</c>. O <c>copia-diaria.sh</c> é o do repositório, com outras constantes.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed partial class BackupLink : IAsyncDisposable
{
    public const string BucketName = "copias-de-teste-4471";

    // Fora das pastas do Juker: é a do computador, e o programa não sabe dela.
    private const string Identity = "/computador-da-pessoa";

    private readonly List<HostDoor> _doors = [];

    private BackupLink(NightlyBackup backup, FakeBackblaze b2, FakeSignals signals, AlertInbox alerts)
    {
        Backup = backup;
        B2 = b2;
        Signals = signals;
        Alerts = alerts;
        Check = signals.NewCheck();
        var bucket = b2.AddBucket(BucketName, new B2Retention("compliance", 14, "days"), new B2LifecycleRule("", 21, 1));
        Key = b2.AddKey(bucket, "writeFiles");
    }

    public NightlyBackup Backup { get; }

    public FakeBackblaze B2 { get; }

    public FakeSignals Signals { get; }

    /// <summary>O endereço da SPEC-0006, que não pode ser usado quando há um de sinal.</summary>
    public AlertInbox Alerts { get; }

    /// <summary>A verificação do Healthchecks.io, que é segredo.</summary>
    public string Check { get; }

    /// <summary>A chave do B2 que fica no servidor.</summary>
    public B2Key Key { get; }

    /// <summary>A que abre as cópias, e que só o computador tem.</summary>
    public string SecretIdentity { get; private set; } = "";

    /// <summary>Por onde o servidor alcança o B2.</summary>
    public HostDoor DoorToB2 { get; private set; } = null!;

    public IReadOnlyList<SignalPing> Pings => Signals.PingsOf(Check);

    /// <summary>O que chegou ao B2, na ordem.</summary>
    public IReadOnlyList<B2Version> Arrived => [.. B2.Versions.OrderBy(version => version.UploadedAt)];

    public static async Task<BackupLink> ReadyAsync(SharedPublishServer shared, CancellationToken cancellationToken)
    {
        var backup = await NightlyBackup.ReadyAsync(shared, cancellationToken);
        var link = new BackupLink(
            backup, await FakeBackblaze.StartAsync(cancellationToken), await FakeSignals.StartAsync(cancellationToken), await AlertInbox.StartAsync());
        try
        {
            await link.SetUpAsync(cancellationToken);
            return link;
        }
        catch
        {
            await link.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Põe no servidor o <c>copia-diaria.sh</c> do repositório com o B2 falso e estes tempos, em segundos: a espera inteira pelo envio, o
    /// intervalo entre uma tentativa e outra, e quanto uma chamada pode ficar parada.
    /// </summary>
    public Task InstallAsync(CancellationToken cancellationToken, int total = 60, int interval = 0, int stalled = 5) => Backup.ShellAsync(
        string.Create(
            CultureInfo.InvariantCulture,
            $"instalar_copia 'B2={B2.Address}' ESPERA={total} INTERVALO={interval} SEM_RESPOSTA={stalled}"),
        cancellationToken);

    /// <summary>Depois de uma queda de luz, a ponta de dentro das portas.</summary>
    public async Task ReopenDoorsAsync(CancellationToken cancellationToken)
    {
        foreach (var door in _doors)
        {
            await Backup.ShellAsync(string.Create(CultureInfo.InvariantCulture, $"abrir_porta {door.Port}"), cancellationToken);
        }
    }

    /// <summary>A cópia inteira, com o nome e os argumentos de todo programa que ela chama anotados, e nenhum segredo neles nem na tela.</summary>
    public async Task<ScriptResult> RunAsync(CancellationToken cancellationToken)
    {
        await Backup.ShellAsync("rm -rf /saida && mkdir /saida", cancellationToken);
        var result = await Backup.RunAsync(cancellationToken, "strace -f -qq -e trace=execve -e signal=none -s 1000000 -o /saida/programas");
        var programs = await Backup.ShellAsync("cat /saida/programas", cancellationToken);
        programs.Should().Contain("[\"docker\", ", "é a prova de que os argumentos são anotados");
        ShouldHideSecrets(result.Screen, "a tela e o registro do systemd");
        ShouldHideSecrets(programs, "a lista de processos");
        return result;
    }

    /// <summary>Nenhuma chave e nenhum endereço secreto neste texto, nem do jeito que o HTTP os leva.</summary>
    public void ShouldHideSecrets(string text, string where)
    {
        string[] secrets =
        [
            Key.Secret, Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Key.Id}:{Key.Secret}")), Check, SecretIdentity, SecretIdentity["AGE-SECRET-KEY-".Length..],
            AlertInbox.SecretPart,
        ];
        foreach (var secret in secrets)
        {
            text.Contains(secret, StringComparison.OrdinalIgnoreCase).Should().BeFalse("{0} não mostra segredo, e mostrou um que começa com {1}", where, secret[..6]);
        }

        TemporaryToken().IsMatch(text).Should().BeFalse("{0} não mostra os códigos que o B2 dá", where);
    }

    /// <summary>O arquivo tem o nome do contrato, e a chave do computador devolve dele os mesmos bytes desta cópia do servidor.</summary>
    public async Task ShouldOpenAsync(B2Version file, string copy, CancellationToken cancellationToken)
    {
        file.Name.Should().Be($"{copy[.."juker-AAAA-MM-DD-HHMM".Length]}-{Convert.ToHexStringLower(SHA256.HashData(file.Content))}.dump.age");
        await Backup.ShellAsync("rm -f /arquivo.age", cancellationToken);
        var local = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(local, file.Content, cancellationToken);
            await Backup.Server.CopyInAsync(local, "/arquivo.age", cancellationToken);
        }
        finally
        {
            File.Delete(local);
        }

        await Backup.ShellAsync($"age --decrypt --identity {Identity} /arquivo.age | cmp - \"$pasta/copias/{copy}\"", cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var door in _doors)
        {
            await door.DisposeAsync();
        }

        await B2.DisposeAsync();
        await Signals.DisposeAsync();
        await Alerts.DisposeAsync();
    }

    private async Task SetUpAsync(CancellationToken cancellationToken)
    {
        await Backup.ShellAsync($"rm -f {Identity}; age-keygen -o {Identity} 2> /dev/null", cancellationToken);
        SecretIdentity = await Backup.ShellAsync($"grep ^AGE-SECRET-KEY- {Identity}", cancellationToken);
        var signal = new Uri(Signals.AddressOf(Check));
        DoorToB2 = await OpenAsync(new Uri(B2.Address));
        await OpenAsync(signal);
        await OpenAsync(Alerts.Address);
        await Backup.SetAsync(
            cancellationToken,
            ("COPIA_CHAVE_PUBLICA", await Backup.ShellAsync($"age-keygen -y {Identity}", cancellationToken)),
            ("COPIA_B2_BALDE", BucketName),
            ("COPIA_B2_CHAVE_ID", Key.Id),
            ("COPIA_B2_CHAVE", Key.Secret),
            ("COPIA_SINAL_URL", signal.AbsoluteUri),
            ("JUKER_ALERTS_URL", Alerts.Address.AbsoluteUri));
        await InstallAsync(cancellationToken);

        async Task<HostDoor> OpenAsync(Uri address)
        {
            var door = await Backup.Server.OpenDoorAsync(address, cancellationToken);
            _doors.Add(door);
            return door;
        }
    }

    // O código de acesso e o do endereço de envio, como o B2 falso os escreve.
    [GeneratedRegex("_(acct|upld)_", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TemporaryToken();
}
