using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

[Trait("Category", "Integration")]
public sealed class SearchTests(PostgresFixture db)
{
    private const string Script = "<script>alert(1)</script>";

    [Fact]
    [Trait("Spec", "SPEC-0015:IT-04")]
    public async Task Busca_traz_so_o_que_toca_no_bar_e_o_texto_digitado_nunca_vira_comando()
    {
        // Dado dois bares, um de 10 e um de 12 minutos, e as músicas de prova
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet(
            [
                "Prova Onze;Banda;clipe;provaOnze01;10:01;",
                "Prova Dez;Banda;clipe;provaDez001;10:00;",
                "Prova Fora;Banda;clipe;provaFora01;4:00;",
                "Prova Vetada;Banda;clipe;provaVetad1;4:00;",
                "Prova Cantada;Banda;karaoke;provaCanta1;4:00;",
                $"{Script};Banda;clipe;provaAlert1;4:00;",
                .. Enumerable.Range(1, 25).Reverse().Select(number => $"Lote {number:D2};Banda;clipe;provaLote{number:D2};4:00;"),
            ]));
        await factory.MarkUnplayableAsync((await factory.SearchByTitleAsync(rock, "Prova Fora")).MediaId);
        await factory.SetBannedAsync(rock, (await factory.SearchByTitleAsync(rock, "Prova Vetada")).MediaId, banned: true);

        // Quando os bares buscam, então cada um acha só o que toca nele
        (await factory.SearchTitlesAsync(rock, "prova")).Should().Equal("Prova Cantada", "Prova Dez");
        (await factory.SearchTitlesAsync(samba, "prova")).Should().Equal("Prova Cantada", "Prova Dez", "Prova Onze", "Prova Vetada");
        (await factory.SearchTitlesAsync(rock, "prova", karaokeOnly: true)).Should().Equal("Prova Cantada");
        (await factory.SearchTitlesAsync(samba, "prova", karaokeOnly: true)).Should().Equal("Prova Cantada");

        // E saem só vinte, as primeiras na ordem alfabética
        (await factory.SearchTitlesAsync(rock, "lote")).Should().Equal(Enumerable.Range(1, 20).Select(number => $"Lote {number:D2}"));

        // E o título com HTML volta igual, e o texto que tentaria listar tudo não acha nada
        (await factory.SearchTitlesAsync(rock, "alert")).Should().Equal(Script);
        foreach (var attack in new[] { "%", "_", "%%", "__", "' or 1=1 --" })
        {
            (await factory.SearchAsync(rock, attack)).Should().BeEmpty("{0} é só texto", attack);
        }
    }
}
