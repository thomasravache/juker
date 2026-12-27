using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O que a conferência não muda, e a situação do catálogo como cada bar a vê (SPEC-0038).</summary>
[Trait("Category", "Integration")]
public sealed class CatalogHealthTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0038:IT-05")]
    public async Task Veto_tipo_e_lugar_nao_mudam_e_cada_bar_tem_os_seus_numeros()
    {
        // Dado os dois bares com as seis músicas na playlist da casa, e a segunda, um karaokê, vetada no Rock
        using var youtube = new FakeHttpServer();
        await using var factory = new JukerApiFactory(db).UseRecordings(youtube, "check-bares");
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CheckShortcuts.SixSongs, "rock");
        await factory.ImportAsync(CheckShortcuts.SixSongs, "samba");
        var imported = await factory.HouseByCodeAsync(rock);
        var karaoke = imported["confereB001"];
        await factory.SetBannedAsync(rock, karaoke.MediaId, banned: true);
        var importedAt = factory.Time.GetUtcNow();
        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 6, Unplayable: 1, importedAt));
        (await factory.GetHealthAsync(samba)).Should().Be(new CatalogHealth(Songs: 6, Unplayable: 0, importedAt));

        // Quando o catálogo é conferido 3 horas depois, com uma mudada, uma sumida e três que não passam
        factory.Time.Advance(TimeSpan.FromHours(3));
        await factory.CheckCatalogAsync();

        // Então ela continua vetada no Rock e toca no Samba, com o mesmo tipo. É a primeira conferência depois da importação: o
        // título e o artista da planilha, diferentes dos do YouTube, são correção e ficam
        var updated = karaoke with { Duration = new TimeSpan(0, 4, 2) };
        (await factory.FindSongAsync(rock, karaoke.MediaId)).Should().Be(updated with { Playable = false });
        (await factory.FindSongAsync(samba, karaoke.MediaId)).Should().Be(updated);
        updated.Kind.Should().Be(MediaKind.Karaoke);

        // E no mesmo lugar da playlist, também no Rock, quando o veto sai
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências");
        (await factory.PlaylistTitlesAsync(samba)).Should().Equal("Evidências", "Boate Azul");
        var checkedAt = factory.Time.GetUtcNow();
        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 6, Unplayable: 5, checkedAt));
        (await factory.GetHealthAsync(samba)).Should().Be(new CatalogHealth(Songs: 6, Unplayable: 4, checkedAt));
        await factory.SetBannedAsync(rock, karaoke.MediaId, banned: false);
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências", "Boate Azul");
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-05")]
    public async Task Catalogo_vazio_da_zero_zero_e_nulo()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 0, Unplayable: 0, OldestCheck: null));
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-05")]
    public async Task Musica_de_fora_nao_e_conferida_nem_entra_nos_numeros()
    {
        // Dado uma música importada e duas que uma busca trouxe antes dela, uma já fora do ar
        using var youtube = new ScriptedYouTube()
            .Finds("Zabumba", new FakeVideo("zabumba0001", "Zabumba Um"), new FakeVideo("zabumba0002", "Zabumba Dois"))
            .Knows(new FakeVideo("catalogo001", "Evidências") { Channel = "Banda", Duration = "PT4M38S" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var found = await factory.FindOutsideAsync(rock, comanda: 12, "Zabumba");
        await factory.MarkUnplayableAsync(found.Items[1].MediaId);
        factory.Time.Advance(TimeSpan.FromHours(1));
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;"));
        var importedAt = factory.Time.GetUtcNow();

        // Então os números são só os da importada
        (await factory.GetHealthAsync(rock)).Should().Be(new CatalogHealth(Songs: 1, Unplayable: 0, importedAt));

        // E a conferência na hora e a do dia seguinte perguntam só por ela
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 0 mudaram.");
        await factory.RunJobsAfterAsync(TimeSpan.FromDays(1));
        youtube.VideoLists.Select(call => call["id"]).Should().Equal("zabumba0001,zabumba0002", "catalogo001", "catalogo001");
        (await factory.FindSongAsync(rock, found.Items[0].MediaId)).Should().Be(found.Items[0]);
    }
}
