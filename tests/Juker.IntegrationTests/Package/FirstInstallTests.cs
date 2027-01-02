using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Xunit;

namespace Juker.IntegrationTests.Package;

/// <summary>Um pacote que nunca teve uma versão boa no ar: não há para onde voltar.</summary>
[Trait("Category", "Integration")]
[Collection(NestedTestRun.Name)]
public sealed class FirstInstallTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string> ShortWait = new(StringComparer.Ordinal) { ["JUKER_WAIT_SECONDS"] = "5" };

    private readonly BarPackage _package = new("juker.internal");

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => _package.DisposeAsync();

    [Fact(Timeout = 600_000)]
    [Trait("Spec", "SPEC-0035:IT-13")]
    public async Task Sem_versao_boa_cada_script_diz_o_que_ficou_e_o_que_olhar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var folder = _package.Folder;

        // Dado um pacote sem imagem no .env e duas imagens que nunca ficam prontas
        var preparation = await _package.PrepareAsync(cancellationToken);
        preparation.ExitCode.Should().Be(0, "o preparar.sh precisa criar o .env. Tela:\n{0}", preparation.Screen);
        var caddy = await _package.CaddyImageAsync(cancellationToken);
        var first = await _package.TagAsync(caddy, cancellationToken);
        var second = await _package.TagAsync(caddy, cancellationToken);

        // Quando a primeira é posta no ar, então não há versão anterior, e ela fica no .env
        var install = await folder.RunAsync("atualizar.sh", [first], cancellationToken, environment: ShortWait);
        install.Error.Should().Contain(
            $"A imagem {first} não ficou pronta em 5 s e não há versão anterior. Veja: docker compose logs juker");
        install.ExitCode.Should().Be(4, "nenhuma ficou pronta");
        _package.Image.Should().Be(first);

        // Quando a segunda entra com tudo parado, então a cópia sai e a anterior também não fica pronta
        await _package.ComposeAsync(cancellationToken, "stop");
        var update = await folder.RunAsync("atualizar.sh", [second], cancellationToken, environment: ShortWait);
        update.Error.Should().Contain(
            $"A imagem {second} não ficou pronta em 5 s, e {first} também não. Veja: docker compose logs juker");
        update.ExitCode.Should().Be(4, "nenhuma ficou pronta");
        _package.Image.Should().Be(first);
        var backup = Directory.GetFiles(folder.Backups, "juker-*.dump").Should().ContainSingle("há uma cópia antes de atualizar").Subject;

        // Quando essa cópia é restaurada, então os dados são trocados, e o script diz como desfazer
        await _package.SqlAsync("create table prova_13 (texto text)", cancellationToken);
        var restore = await folder.RunAsync("restaurar.sh", [backup], cancellationToken, answers: "RESTAURAR\n", environment: ShortWait);
        var undo = Directory.GetFiles(folder.Backups, "juker-*.dump").Except([backup], StringComparer.Ordinal)
            .Should().ContainSingle("a tela mostrou:\n{0}", restore.Screen).Subject;
        restore.Error.Should().Contain(
            "Os dados foram trocados, mas o Juker não ficou pronto em 5 s. "
            + $"Para desfazer: ./restaurar.sh copias/{Path.GetFileName(undo)}");
        restore.ExitCode.Should().Be(1);
        (await _package.SqlAsync("select to_regclass('prova_13') is null", cancellationToken)).Should().Equal("t");
    }
}
