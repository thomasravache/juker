using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>Vídeos estranhos no meio de uma resposta boa do YouTube (SPEC-0038, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class CheckUnreadableTests(PostgresFixture db)
{
    [Theory]
    [InlineData("snippet.title", "PT4M")]
    [InlineData(null, "P1W")]
    [InlineData("snippet", "PT4M")]
    [InlineData("status", "PT4M")]
    [InlineData("contentDetails", "PT4M")]
    [Trait("Spec", "SPEC-0038:IT-03")]
    public async Task Video_ilegivel_fica_sem_conferir_e_nao_para_os_outros(string? missing, string duration)
    {
        // Dado 51 músicas de 3 min, que o YouTube diz terem 4: a primeira vem ilegível, e a segunda não vem
        string[] codes = [.. Enumerable.Range(1, 51).Select(number => $"confereL{number:D3}")];
        using var youtube = new ScriptedYouTube().Knows(
            [.. codes.Except([codes[1]], StringComparer.Ordinal).Select(code => new FakeVideo(code, $"Música {code}") { Channel = "Canal", Duration = "PT4M" })]);
        youtube.Knows(new FakeVideo(codes[0], $"Música {codes[0]}") { Channel = "Canal", Duration = duration, Missing = missing });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet([.. codes.Select(code => $"Música {code};Canal;clipe;{code};3:00;sim")]), "rock");
        var imported = await factory.HouseByCodeAsync(rock);
        var importedAt = factory.Time.GetUtcNow();
        factory.Time.Advance(TimeSpan.FromHours(1));

        // Quando o catálogo é conferido, então a ilegível não entra em conta nenhuma, e os dois grupos são conferidos
        (await factory.CheckCatalogAsync()).Should().Be("Conferidas 50: 1 saiu, 0 voltaram, 49 mudaram.");
        youtube.VideoLists.Should().HaveCount(2);

        // E ela continua como estava, sem conferência nova, enquanto a que não veio sai do ar
        var house = await factory.HouseByCodeAsync(rock);
        house.Should().HaveCount(50).And.NotContainKey(codes[1]);
        house[codes[0]].Should().Be(imported[codes[0]]);
        house.Values.Except([house[codes[0]]]).Should().OnlyContain(song => song.Duration == TimeSpan.FromMinutes(4));
        (await factory.GetHealthAsync(rock)).OldestCheck.Should().Be(importedAt);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("contentDetails")]
    [Trait("Spec", "SPEC-0038:IT-04")]
    public async Task Todos_ilegiveis_e_falha_e_ninguem_sai_do_ar(string missing)
    {
        using var youtube = new ScriptedYouTube().Knows(
            new FakeVideo("confereL001", "Evidências") { Channel = "Canal", Duration = "PT4M", Missing = missing },
            new FakeVideo("confereL002", "Boate Azul") { Channel = "Canal", Duration = "PT4M", Missing = missing });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereL001;3:00;sim", "Boate Azul;Canal;clipe;confereL002;3:00;sim"), "rock");
        var imported = await factory.GetPlaylistAsync(rock);
        var health = await factory.GetHealthAsync(rock);
        factory.Time.Advance(TimeSpan.FromHours(1));

        (await factory.RunRefusedAsync("check-catalog")).Should().Be(YouTubeShortcuts.NoAnswer);

        (await factory.GetPlaylistAsync(rock)).Should().Equal(imported);
        (await factory.GetHealthAsync(rock)).Should().Be(health);
    }

    [Fact]
    [Trait("Spec", "SPEC-0038:IT-01")]
    public async Task Titulo_e_canal_compridos_sao_cortados_em_200_letras_sem_partir_emoji()
    {
        // Dado uma música conferida, que acompanha o título e o canal do YouTube
        var letters = new string('a', 199);
        using var youtube = new ScriptedYouTube().Knows(new FakeVideo("confereL001", "Evidências") { Channel = "Canal", Duration = "PT4M" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Canal;clipe;confereL001;4:00;sim"), "rock");
        await factory.CheckCatalogAsync();

        // Quando os dois passam de 200, e no canal o corte cai no meio de um emoji, que ocupa duas posições
        youtube.Knows(new FakeVideo("confereL001", $"{letters}bc") { Channel = $"{letters}🎤 e mais", Duration = "PT4M" });
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 1 mudou.");

        // Então o emoji fica inteiro ou não fica
        var song = (await factory.GetPlaylistAsync(rock)).Should().ContainSingle().Subject;
        song.Title.Should().Be($"{letters}b");
        song.Artist.Should().BeOneOf(letters, $"{letters}🎤");

        // E o texto cortado não parece correção: a mesma resposta não muda nada, e o título seguinte vale
        (await factory.CheckCatalogAsync()).Should().Be("Conferida 1: 0 saíram, 0 voltaram, 0 mudaram.");
        youtube.Knows(new FakeVideo("confereL001", "Título Novo") { Channel = "Canal Novo", Duration = "PT4M" });
        await factory.CheckCatalogAsync();
        (await factory.GetPlaylistAsync(rock)).Should().Equal(song with { Title = "Título Novo", Artist = "Canal Novo" });
    }
}
