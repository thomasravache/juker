using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Web.Admin;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O que o trecho custa ao banco: todo celular com a Fila aberta o pede a cada 4 s.</summary>
[Trait("Category", "Integration")]
public sealed class FragmentCostTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0024:IT-07")]
    public async Task Fila_cheia_nao_faz_o_trecho_consultar_mais_o_banco()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)));
        string[] titles = [.. Enumerable.Range(1, 30).Select(number => $"Música {number}")];
        await site.AddSongsAsync(titles);
        using var phone = await site.EnterAsync(1);
        await ReadAsync(waiting: 0, own: 0); // A primeira leitura pode fazer o que as outras não fazem.

        // Dado quantas consultas ele faz com a fila vazia
        var empty = await ReadAsync(waiting: 0, own: 0);
        empty.Should().BePositive("a contagem enxerga as consultas");

        // Quando dez comandas, a deste celular também, pedem três músicas cada uma, então ele não faz nenhuma a mais
        foreach (var (index, title) in titles.Index())
        {
            await site.RequestAsync((index % 10) + 1, title, phone.Device);
        }

        (await ReadAsync(waiting: 30, own: 3)).Should().BeLessThanOrEqualTo(empty);

        async Task<int> ReadAsync(int waiting, int own)
        {
            var before = Queries();
            var fragment = (await phone.GetAsync("/b/rock/fila/trecho")).ShouldBeOk();
            var queries = Queries() - before;
            fragment.Rows(GuestTexts.Next).Should().HaveCount(waiting);
            fragment.Rows(GuestTexts.Mine).Should().HaveCount(own);
            return queries;
        }

        int Queries() => logs.EntityFramework.Count(record => record.Message.StartsWith("Executed DbCommand", StringComparison.Ordinal));
    }
}
