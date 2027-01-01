using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Tooling;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O pacote montado uma vez para a classe, pelo caminho da pessoa: <c>preparar.sh</c> e <c>atualizar.sh</c> sem argumento. Aqui
/// nada falha: quem confere como a subida terminou é o teste.
/// </summary>
public sealed class SharedPackage : IAsyncLifetime
{
    // Procurar o bar é uma consulta dos módulos ao banco.
    private const string UnknownVenue = "/b/nao-existe";

    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(30);

    private byte[] _caddyfile = [];
    private string? _image;

    internal BarPackage Package { get; } = new("juker.internal");

    internal ScriptResult? Preparation { get; private set; }

    internal ScriptResult? Installation { get; private set; }

    internal DateTimeOffset InstallationStart { get; private set; }

    internal DateTimeOffset InstallationEnd { get; private set; }

    public async ValueTask InitializeAsync()
    {
        _caddyfile = await File.ReadAllBytesAsync(CaddyfilePath);
        Preparation = await Package.PrepareAsync(CancellationToken.None);
        if (Preparation.ExitCode == 0)
        {
            InstallationStart = TimeProvider.System.GetUtcNow();
            Installation = await Package.BuildAndUpdateAsync(CancellationToken.None);
            _image = Package.Image;
            InstallationEnd = TimeProvider.System.GetUtcNow();
        }
    }

    public ValueTask DisposeAsync() => Package.DisposeAsync();

    internal string CaddyfilePath => Path.Combine(Package.Folder.Deploy, "Caddyfile");

    /// <summary>O pacote no ar e sem nenhuma cópia, como todo teste começa, mesmo que o anterior tenha falhado no meio.</summary>
    internal async Task<BarPackage> OnAirAsync(CancellationToken cancellationToken)
    {
        Preparation!.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", Preparation.Screen);
        Installation!.ExitCode.Should().Be(0, "o atualizar.sh precisa pôr o pacote no ar. Tela:\n{0}", Installation.Screen);

        ClearBackups();
        await RestoreCaddyfileAsync(cancellationToken);
        if (!string.Equals(Package.Image, _image, StringComparison.Ordinal))
        {
            Package.Folder.SetVariable("JUKER_IMAGE", _image!);
        }

        // Volta para a imagem da primeira subida e liga o que um teste deixou parado. Com tudo no lugar, não muda nada.
        await Package.ComposeAsync(cancellationToken, "up", "--detach");
        (await Package.HomeStatusAsync(cancellationToken)).Should().Be(HttpStatusCode.OK, "o teste começa com o pacote no ar");

        // A página inicial não usa o banco. Se o teste anterior o parou, as conexões guardadas pelo Juker estão mortas, e ele as
        // guarda em dois lugares: um é só do /health/ready, e o outro é dos módulos, que atendem as páginas. Um não diz nada do outro.
        (await BarPackage.WaitUntilAsync(IsReadyAsync, ReadyTimeout, cancellationToken)).Should().BeTrue("o Juker volta a falar com o banco");

        // Basta uma resposta certa: a primeira conexão morta que o Npgsql entrega dá um 500 e faz ele jogar fora todas as outras.
        using var client = Package.CreateClient();
        (await HealthPolling.WaitForStatusAsync(client, UnknownVenue, HttpStatusCode.NotFound, ReadyTimeout, cancellationToken))
            .Should().Be(HttpStatusCode.NotFound, "as páginas voltam a falar com o banco");
        return Package;

        async Task<bool> IsReadyAsync() => (await Package.Folder.ComposeAsync(
            ["exec", "-T", "caddy", "wget", "-q", "-T", "5", "-O", "/dev/null", "http://juker:8080/health/ready"], cancellationToken)).ExitCode == 0;
    }

    /// <summary>Troca o arquivo como o <c>git pull</c> troca: por outro, e não escrevendo dentro do mesmo.</summary>
    internal async Task ReplaceCaddyfileAsync(byte[] content, CancellationToken cancellationToken)
    {
        var replacement = $"{CaddyfilePath}.novo";
        await File.WriteAllBytesAsync(replacement, content, cancellationToken);
        File.Move(replacement, CaddyfilePath, overwrite: true);
    }

    private async Task RestoreCaddyfileAsync(CancellationToken cancellationToken)
    {
        if ((await File.ReadAllBytesAsync(CaddyfilePath, cancellationToken)).AsSpan().SequenceEqual(_caddyfile))
        {
            return;
        }

        await ReplaceCaddyfileAsync(_caddyfile, cancellationToken);
        await Package.ComposeAsync(cancellationToken, "up", "--detach", "--force-recreate", "--no-deps", "caddy");
    }

    private void ClearBackups()
    {
        // Um teste põe um arquivo comum no lugar da pasta.
        if (File.Exists(Package.Folder.Backups))
        {
            File.Delete(Package.Folder.Backups);
        }

        if (Directory.Exists(Package.Folder.Backups))
        {
            Directory.Delete(Package.Folder.Backups, recursive: true);
        }

        Directory.CreateDirectory(Package.Folder.Backups);
    }
}
