using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A conta do que procuraram e não acharam (SPEC-0039, seção 6). O relógio começa na noite de 2030-01-01.</summary>
[Trait("Category", "Integration")]
public sealed class SearchMissTests(PostgresFixture db)
{
    private const int MostTexts = 1_000;
    private const int Everything = 5_000;

    private static readonly DateOnly Night = new(2030, 1, 1);

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task Cada_texto_soma_as_buscas_dele_e_o_bar_guarda_ate_1000_por_noite()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));

        // Quando o bar procura o que tem, o que não tem e o que não é palavra
        (await factory.SearchAsync(rock, "Legião Urbana")).Should().BeEmpty();
        (await factory.SearchAsync(rock, " legiao  URBANA! ")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "z")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "!!")).Should().BeEmpty();
        (await factory.SearchTitlesAsync(rock, "evidencias")).Should().Equal("Evidências");
        (await factory.SearchAsync(rock, "evidencias", karaokeOnly: true)).Should().BeEmpty();
        (await factory.SearchAsync(rock, "legiao karaoke", karaokeOnly: true)).Should().BeEmpty();

        // Então ficam só os que tinham palavra e não acharam nada, sem acento, maiúscula nem pontuação
        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(
            new SearchMiss("legiao urbana", 2), new SearchMiss("evidencias karaoke", 1), new SearchMiss("legiao karaoke", 1));

        // E 40 buscas do mesmo texto no mesmo instante contam 40
        await SearchTogetherAsync(factory, () => factory.SearchAsync(rock, "zzzz"), times: 40);
        (await factory.ListSearchMissesAsync(rock, Night, limit: 2)).Should()
            .Equal(new SearchMiss("zzzz", 40), new SearchMiss("legiao urbana", 2));

        // Quando a noite chega a 1.001 textos diferentes, com os quatro de antes
        for (var number = 1; number <= MostTexts + 1 - 4; number++)
        {
            (await factory.SearchAsync(rock, string.Create(CultureInfo.InvariantCulture, $"texto inventado {number:D4}"))).Should().BeEmpty();
        }

        (await factory.SearchAsync(rock, "zzzz")).Should().BeEmpty();

        // Então ficam 1.000, sem o último, e o que já existia continua contando
        var kept = await factory.ListSearchMissesAsync(rock, Night, Everything);
        kept.Should().HaveCount(MostTexts);
        kept[0].Should().Be(new SearchMiss("zzzz", 41));
        kept.Select(miss => miss.Text).Should().Contain("texto inventado 0996").And.NotContain("texto inventado 0997");

        // E nada disso é de outra noite ou de outro bar
        (await factory.ListSearchMissesAsync(rock, Night.AddDays(-1))).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(rock, Night.AddDays(1))).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(samba, Night)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task O_texto_comprido_fica_com_80_letras_e_ainda_ganha_karaoke()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var kept = new string('x', 80);

        (await factory.SearchAsync(rock, $"{kept}yyyy")).Should().BeEmpty();
        (await factory.SearchAsync(rock, $"{kept}yyyy", karaokeOnly: true)).Should().BeEmpty();

        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(new SearchMiss(kept, 1), new SearchMiss($"{kept} karaoke", 1));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-05")]
    public async Task A_limpeza_diaria_apaga_os_textos_de_31_noites_atras_e_deixa_os_de_29()
    {
        // Dado um texto há 31 noites e outro há 29, nos dois bares
        const string Old = "forro sumido";
        const string Recent = "xote recente";
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await SearchInBothAsync(Old);
        factory.Time.Advance(TimeSpan.FromDays(2));
        await SearchInBothAsync(Recent);
        factory.Time.Advance(TimeSpan.FromDays(29));
        (await CountRowsAsync(factory, Old)).Should().Be(2, "sem a limpeza, o texto antigo ainda está no banco");

        // Quando a limpeza roda duas vezes, então só os antigos somem do banco
        for (var run = 1; run <= 2; run++)
        {
            await factory.RunDailyJobsAsync();
            (await CountRowsAsync(factory, Old)).Should().Be(0);
            (await CountRowsAsync(factory, Recent)).Should().Be(2);
        }

        (await factory.ListSearchMissesAsync(rock, Night.AddDays(2))).Should().Equal(new SearchMiss(Recent, 1));
        (await factory.ListSearchMissesAsync(samba, Night.AddDays(2))).Should().Equal(new SearchMiss(Recent, 1));

        async Task SearchInBothAsync(string text)
        {
            (await factory.SearchAsync(rock, text)).Should().BeEmpty();
            (await factory.SearchAsync(samba, text)).Should().BeEmpty();
        }
    }

    private static async Task<int> CountRowsAsync(JukerApiFactory factory, string text) =>
        (await DatabaseRows.ReadAsync(factory)).Count(row => row.Mentions(text));

    private static async Task SearchTogetherAsync(JukerApiFactory factory, Func<Task<IReadOnlyList<MediaItem>>> search, int times)
    {
        var ct = TestContext.Current.CancellationToken;
        var together = new Rendezvous(times);
        await Task.WhenAll(Enumerable.Range(0, times).Select(_ => Task.Run(
            async () =>
            {
                await together.ArriveAsync(ct);
                (await search()).Should().BeEmpty();
            },
            ct)));

        // As dezenas de conexões que elas abriram ficariam paradas no Postgres, que é um só para toda a execução
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker"));
        NpgsqlConnection.ClearPool(connection);
    }
}
