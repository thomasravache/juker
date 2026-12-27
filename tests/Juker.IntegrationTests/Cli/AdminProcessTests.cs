using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Cli;

[Trait("Category", "Integration")]
public sealed partial class AdminProcessTests(PostgresFixture db)
{
    private const string DatabaseDown = "Não foi possível conectar ao banco: ";

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-04")]
    public async Task Ajuda_roda_com_a_porta_do_servidor_ocupada_e_separa_o_resultado_do_log()
    {
        // Dado um banco de teste e a porta do servidor já em uso
        var connectionString = await db.CreateDatabaseAsync();
        using var port = LocalPort.Busy();

        var result = await HostProcess.RunAsync(connectionString, port, TestContext.Current.CancellationToken, "admin", "--help");

        // Então a ajuda sai no stdout, e a linha do banco conferido, com quantas migrations aplicou, só no stderr
        result.ExitCode.Should().Be(0, "o comando não abre a porta. Erros:\n{0}", result.Error);
        result.Output.Should().Contain("--help").And.NotMatchRegex(DatabaseCheckedLine())
            .And.NotContain("info: ").And.NotContain("\"level\":");
        result.Error.Should().MatchRegex(DatabaseCheckedLine());
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-04")]
    public async Task Comando_desconhecido_sai_com_1_e_stdout_vazio()
    {
        var connectionString = await db.CreateDatabaseAsync();
        using var port = LocalPort.Busy();

        var result = await HostProcess.RunAsync(connectionString, port, TestContext.Current.CancellationToken, "admin", "nada");

        result.ExitCode.Should().Be(1, "o comando não existe. Erros:\n{0}", result.Error);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("nada");
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-04")]
    public async Task Com_o_banco_fora_do_ar_o_comando_nao_roda_e_a_senha_nao_aparece()
    {
        var password = Guid.NewGuid().ToString("N");
        using var port = LocalPort.Busy();
        using var database = LocalPort.Closed();

        var result = await HostProcess.RunAsync(database.Database(password), port, TestContext.Current.CancellationToken, "admin", "--help");

        result.ExitCode.Should().Be(1, "sem banco o comando não roda. Erros:\n{0}", result.Error);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain($"Algo deu errado: {DatabaseDown}").And.NotContain(password);
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-03")]
    public async Task Com_o_banco_fora_do_ar_o_servidor_termina_com_erro_e_a_mensagem_no_stderr()
    {
        var password = Guid.NewGuid().ToString("N");
        using var port = LocalPort.Busy();
        using var database = LocalPort.Closed();

        var result = await HostProcess.RunAsync(database.Database(password), port, TestContext.Current.CancellationToken);

        result.ExitCode.Should().NotBe(0);
        result.Error.Should().Contain(DatabaseDown).And.NotContain(password);
        result.Output.Should().NotContain(password);
    }

    // A frase é livre: a mensagem fala de migrations e diz que foram 0. No log em texto ela é a linha recuada, depois da linha
    // da categoria; no log em JSON é só o valor de "message", para o 0 não vir da hora, de "data" nem de outro campo.
    [GeneratedRegex(
        """
        ^[ \t]+(?=.*migra)(?=.*\b0\b).+$
        |^\{[^{}\r\n]*"message":[ ]*"(?=(?:[^"\\\r\n]|\\.)*migra)(?=(?:[^"\\\r\n]|\\.)*\b0\b)
        """,
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex DatabaseCheckedLine();
}
