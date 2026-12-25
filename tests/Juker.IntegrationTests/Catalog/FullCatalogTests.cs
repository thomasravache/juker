using System.Diagnostics;
using AwesomeAssertions;
using Juker.IntegrationTests.Harness;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
[Collection(TimingTests.Name)]
public sealed class FullCatalogTests(PostgresFixture db)
{
    private const int MaxSongs = 5_000;
    private const string LastTitle = "Canção 05000";

    private static readonly TimeSpan SearchBudget = TimeSpan.FromSeconds(1);

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-07")]
    public async Task Cinco_mil_musicas_entram_a_busca_e_rapida_e_uma_a_mais_e_recusada()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        string[] songs = [.. Enumerable.Range(1, MaxSongs).Select(number => $"Canção {number:D5};Banda;clipe;video{number:D6};4:00;")];

        // Quando o arquivo tem o máximo de músicas, então entram todas
        (await factory.ImportAsync(CatalogShortcuts.Sheet(songs))).Should().Be("Importadas 5000 músicas (5000 novas, 0 atualizadas).");

        // E a segunda busca da última, que metade do texto acha em todas, responde a tempo; a primeira é só para aquecer
        (await factory.SearchAsync(rock, LastTitle))[0].Title.Should().Be(LastTitle);
        var start = Stopwatch.GetTimestamp();
        var found = await factory.SearchAsync(rock, LastTitle);
        var elapsed = Stopwatch.GetElapsedTime(start);
        found[0].Title.Should().Be(LastTitle);
        elapsed.Should().BeLessThan(SearchBudget);

        // Com uma linha a mais, nada entra
        (await factory.ImportRefusedAsync(CatalogShortcuts.Sheet(["Intrusa;Banda;clipe;intrusa0001;4:00;", .. songs])))
            .Should().Be("O arquivo passa do limite de 5.000 músicas ou 5 MB.");
        (await factory.SearchAsync(rock, "intrusa")).Should().BeEmpty();
    }
}
