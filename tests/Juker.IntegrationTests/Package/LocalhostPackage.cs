using System.Net;
using AwesomeAssertions;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O pacote do ensaio, montado uma vez para a classe com o nome <c>localhost</c>, que o navegador abre sem DNS. Aqui nada falha: quem
/// confere como a subida terminou é o teste.
/// </summary>
public sealed class LocalhostPackage : IAsyncLifetime
{
    private readonly BarPackage _package = new("localhost");
    private ScriptResult? _preparation;
    private ScriptResult? _installation;

    public async ValueTask InitializeAsync()
    {
        _preparation = await _package.PrepareAsync(CancellationToken.None);
        if (_preparation.ExitCode == 0)
        {
            _installation = await _package.BuildAndUpdateAsync(CancellationToken.None);
        }
    }

    public ValueTask DisposeAsync() => _package.DisposeAsync();

    internal async Task<BarPackage> OnAirAsync(CancellationToken cancellationToken)
    {
        _preparation!.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", _preparation.Screen);
        _installation!.ExitCode.Should().Be(0, "o atualizar.sh precisa pôr o pacote no ar. Tela:\n{0}", _installation.Screen);
        (await _package.HomeStatusAsync(cancellationToken)).Should().Be(HttpStatusCode.OK, "o teste começa com o pacote no ar");
        return _package;
    }
}
