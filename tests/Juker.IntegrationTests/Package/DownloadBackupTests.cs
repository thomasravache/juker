using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>O <c>baixar-copia.sh</c>, com um servidor falso e cópias que são só bytes sorteados.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
[UnsupportedOSPlatform("windows")]
public sealed class DownloadBackupTests : IDisposable
{
    private const string Script = "baixar-copia.sh";
    private const string Usage = "Uso: ./servidor/baixar-copia.sh juker@juker.meubar.com.br [pasta]";
    private const string Intruder = "invadida";

    private const UnixFileMode OnlyOwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OnlyOwnerFolder = OnlyOwnerFile | UnixFileMode.UserExecute;

    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    private readonly PackageFolder _machine = new();
    private readonly FakeServer _server = new();
    private readonly string _folder;

    // Dado uma pasta desta máquina com cópias de 20 e de 22 dias atrás no nome, gravadas agora, e um arquivo da pessoa
    public DownloadBackupTests()
    {
        _folder = Directory.CreateDirectory(Path.Combine(_server.MachineHome, "minhas cópias")).FullName;
        File.SetUnixFileMode(_folder, OnlyOwnerFolder | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        File.WriteAllText(Path.Combine(_folder, BackupName(daysAgo: 20)), "de 20 dias");
        File.WriteAllText(Path.Combine(_folder, BackupName(daysAgo: 22)), "de 22 dias");
        File.WriteAllText(Path.Combine(_folder, "notas.txt"), "notas");
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _server.Dispose();
        _machine.Dispose();
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Traz_a_copia_mais_nova_so_para_o_dono_e_apaga_so_a_de_22_dias()
    {
        // Dado um servidor em que a cópia mais nova pela data do arquivo não é a mais nova pelo nome
        var now = TimeProvider.System.GetUtcNow();
        await AddToServerAsync(BackupName(daysAgo: 1), now.AddDays(-3));
        var newest = BackupName(daysAgo: 2);
        var content = await AddToServerAsync(newest, now.AddDays(-2));
        await AddToServerAsync(".incompleta-abcdef", now);

        // Quando ela é trazida
        var result = await _server.RunAsync(_machine, Script, [FakeServer.Destination, _folder], Cancellation);

        // Então chega inteira, e só o dono a lê
        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        var copy = Path.Combine(_folder, newest);
        result.Output.Should().Contain($"Cópia guardada em {copy}");
        _server.Destinations.Should().NotBeEmpty().And.OnlyContain(destination => destination == FakeServer.Destination);
        (await File.ReadAllBytesAsync(copy, Cancellation)).Should().Equal(content);
        File.GetUnixFileMode(copy).Should().Be(OnlyOwnerFile);
        File.GetUnixFileMode(_folder).Should().Be(OnlyOwnerFolder);

        // E só a de 22 dias sai
        FakeServer.FilesOf(_folder).Should().BeEquivalentTo(newest, BackupName(daysAgo: 20), "notas.txt");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Copia_que_acabou_de_chegar_fica_mesmo_com_mais_de_21_dias()
    {
        // Dado um servidor parado há 30 dias
        var old = BackupName(daysAgo: 30);
        await AddToServerAsync(old, TimeProvider.System.GetUtcNow().AddDays(-30));

        var result = await _server.RunAsync(_machine, Script, [FakeServer.Destination, _folder], Cancellation);

        result.ExitCode.Should().Be(0, "a tela mostrou:\n{0}", result.Screen);
        FakeServer.FilesOf(_folder).Should().BeEquivalentTo(old, BackupName(daysAgo: 20), "notas.txt");
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Sem_destino_mostra_o_uso()
    {
        await ShouldFailAsync([], Usage);

        _server.Destinations.Should().BeEmpty();
    }

    [Theory]
    [InlineData("-oProxyCommand=x@h")]
    [InlineData("juker@h;id")]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Destino_que_viraria_opcao_do_ssh_ou_comando_e_recusado(string destination)
    {
        await AddToServerAsync(BackupName(daysAgo: 1), TimeProvider.System.GetUtcNow());

        await ShouldFailAsync([destination, _folder], Usage);

        _server.Destinations.Should().BeEmpty("o ssh nem é chamado");
    }

    [Theory]
    [InlineData($"juker-$(touch {Intruder}).dump")]
    [InlineData($"juker-';touch {Intruder};'.dump")]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Nome_estranho_vindo_do_servidor_nao_vira_comando_nem_arquivo_aqui(string name)
    {
        // Dado um servidor invadido, em que o nome da cópia mais nova é um comando
        await AddToServerAsync(name, TimeProvider.System.GetUtcNow());

        var before = await SnapshotAsync();

        var result = await _server.RunAsync(_machine, Script, [FakeServer.Destination, _folder], Cancellation);

        // Então o comando, que deixaria um arquivo na pasta em que rodasse, daqui ou do servidor, não roda
        _server.Destinations.Should().NotBeEmpty();
        string[] places = [_machine.Deploy, _machine.Elsewhere, _server.MachineHome, _server.Home, _server.Deploy];
        places.SelectMany(FakeServer.FilesOf).Select(Path.GetFileName).Should().NotContain(Intruder);

        // E nada é guardado aqui
        (await SnapshotAsync()).Should().Equal(before);
        result.ExitCode.Should().Be(1, "a tela mostrou:\n{0}", result.Screen);
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Conexao_recusada_deixa_a_pasta_igual()
    {
        await AddToServerAsync(BackupName(daysAgo: 1), TimeProvider.System.GetUtcNow());
        _server.Connection = ConnectionMode.Refused;

        await ShouldFailAsync([FakeServer.Destination, _folder], $"Não consegui falar com {FakeServer.Destination}.");

        _server.Destinations.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Servidor_sem_copia_deixa_a_pasta_igual(bool hasFolder)
    {
        // Dado um servidor novo, que ainda nem tem a pasta copias/, ou só com uma cópia que não terminou
        if (hasFolder)
        {
            await AddToServerAsync(".incompleta-abcdef", TimeProvider.System.GetUtcNow());
        }

        await ShouldFailAsync([FakeServer.Destination, _folder], "O servidor ainda não tem cópia.");

        _server.Destinations.Should().NotBeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0006:IT-04")]
    public async Task Copia_cortada_no_caminho_nao_ganha_o_nome_final_nem_apaga_as_antigas()
    {
        await AddToServerAsync(BackupName(daysAgo: 1), TimeProvider.System.GetUtcNow());
        _server.Connection = ConnectionMode.Cut;

        await ShouldFailAsync(
            [FakeServer.Destination, _folder], $"A cópia não chegou inteira. As antigas continuam em {_folder}.");

        _server.Destinations.Should().NotBeEmpty();
    }

    private async Task ShouldFailAsync(string[] arguments, string message)
    {
        var before = await SnapshotAsync();

        var result = await _server.RunAsync(_machine, Script, arguments, Cancellation);

        result.Error.Should().Contain(message);
        result.ExitCode.Should().Be(1);
        (await SnapshotAsync()).Should().Equal(before, "a pasta fica igual, sem arquivo pela metade");
    }

    // Grande o bastante para o servidor falso reconhecer a cópia na hora de cortar.
    private async Task<byte[]> AddToServerAsync(string name, DateTimeOffset writtenAt)
    {
        var content = RandomNumberGenerator.GetBytes(300_000);
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_server.Deploy, "copias")).FullName, name);
        await File.WriteAllBytesAsync(path, content, Cancellation);
        File.SetLastWriteTimeUtc(path, writtenAt.UtcDateTime);
        return content;
    }

    private async Task<string[]> SnapshotAsync()
    {
        var entries = new List<string>();
        foreach (var file in FakeServer.FilesOf(_folder))
        {
            entries.Add($"{file}: {Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(_folder, file), Cancellation)))}");
        }

        return [.. entries];
    }

    private static string BackupName(int daysAgo)
    {
        var day = TimeZoneInfo.ConvertTime(TimeProvider.System.GetUtcNow(), SaoPaulo).AddDays(-daysAgo);
        return string.Create(CultureInfo.InvariantCulture, $"juker-{day:yyyy-MM-dd}-0430.dump");
    }
}
