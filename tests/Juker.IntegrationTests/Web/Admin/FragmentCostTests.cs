using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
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

        int Queries() => QueriesIn(logs);
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-01")]
    public async Task A_trava_dos_termos_custa_no_maximo_uma_consulta_por_requisicao()
    {
        using var logs = new RecordingLoggerProvider();
        await using var site = await AdminSite.OpenAsync(
            db, factory => factory.ConfigureServices(services => services.RecordEverything(logs)), acceptTerms: false);
        var session = await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password);
        using var ana = site.Browser();
        ana.Http.UseSession(AccessPolicies.Staff, session.Token);

        // Dado quantas consultas custa saber de quem é a sessão
        var signedIn = await CountAsync(() => site.Factory.FindSessionAsync(session.Token));
        signedIn.Should().BePositive("a contagem enxerga as consultas");

        // Então, sem aceite, o trecho para na trava, que faz uma a mais no máximo
        (await CountAsync(async () => (await ana.GetAsync("/admin/trecho")).ShouldGoTo("/admin/termos")))
            .Should().BeLessThanOrEqualTo(signedIn + 1);

        // E com ele também: esta ação, sem a música, não consulta nada
        (await site.Factory.AcceptTermsAsync(session.Staff)).Error.Should().BeNull();
        for (var time = 0; time < 2; time++)
        {
            (await CountAsync(async () => (await ana.SendAsync(SettingsSteps.BringBack)).ShouldGoTo(SettingsSteps.Address)))
                .Should().BeLessThanOrEqualTo(signedIn + 1);
        }

        async Task<int> CountAsync(Func<Task> action)
        {
            var before = QueriesIn(logs);
            await action();
            return QueriesIn(logs) - before;
        }
    }

    private static int QueriesIn(RecordingLoggerProvider logs) =>
        logs.EntityFramework.Count(record => record.Message.StartsWith("Executed DbCommand", StringComparison.Ordinal));
}
