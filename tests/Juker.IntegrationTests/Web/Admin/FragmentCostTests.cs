using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O que o trecho custa ao banco: todo painel aberto o pede a cada 3 s.</summary>
[Trait("Category", "Integration")]
public sealed class FragmentCostTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0023:IT-03")]
    public async Task Fila_cheia_nao_faz_o_trecho_consultar_mais_o_banco()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));
        string[] titles = [.. Enumerable.Range(1, 30).Select(number => $"Música {number}")];
        await site.AddSongsAsync(titles, house: ["Anna Júlia"]);
        using var ana = await site.EnterAsync();
        await ReadAsync(rows: 0); // A primeira leitura da noite pode gravar o código da TV.

        // Dado quantas consultas ele faz com a fila vazia
        var empty = await ReadAsync(rows: 0);
        empty.Should().BePositive("a contagem enxerga as consultas");

        // Quando dez comandas pedem três músicas cada uma, então ele não faz nenhuma a mais
        foreach (var (index, title) in titles.Index())
        {
            await site.RequestAsync((index % 10) + 1, title);
        }

        (await ReadAsync(rows: 30)).Should().BeLessThanOrEqualTo(empty);

        async Task<int> ReadAsync(int rows)
        {
            var before = Queries();
            (await ana.GetAsync("/admin/trecho")).ShouldBeOk().Rows.Should().HaveCount(rows);
            return Queries() - before;
        }

        int Queries() => logs.EntityFramework.Count(record => record.Message.StartsWith("Executed DbCommand", StringComparison.Ordinal));
    }
}
