using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Alerts;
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

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Com_o_banco_fora_do_ar_o_servidor_so_escreve_JSON_sem_o_IP_e_sem_a_senha()
    {
        // Dado um banco que não atende em 127.0.0.2: é desta máquina, mas o redator só deixa passar o 127.0.0.1
        const string Address = "127.0.0.2";
        var password = Guid.NewGuid().ToString("N");
        using var port = LocalPort.Busy();
        using var closed = LocalPort.Closed();
        var database = closed.Database(password).Replace("127.0.0.1", Address, StringComparison.Ordinal);

        var result = await HostProcess.RunAsync(database, port, TestContext.Current.CancellationToken);

        // Então o servidor termina com erro, e cada linha do console é um objeto JSON
        result.ExitCode.Should().NotBe(0);
        var lines = $"{result.Output}\n{result.Error}".Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ConsoleLine.Read)
            .ToList();

        // E uma delas diz o que houve, sem dizer onde está o banco nem a senha
        var texts = lines.SelectMany(line => line.Texts).ToList();
        texts.Should().Contain(text => text.Contains("Não foi possível conectar ao banco", StringComparison.Ordinal));
        texts.Should().NotContain(text => text.Contains(Address, StringComparison.Ordinal));
        texts.Should().NotContain(text => text.Contains(password, StringComparison.Ordinal));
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
