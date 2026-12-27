using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Buscar para quem nunca tocou em karaokê: continua como era antes do modo (SPEC-0017).</summary>
[Trait("Category", "Integration")]
public sealed class KaraokeOffTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0017:CH-01")]
    public async Task Sem_ligar_o_modo_vem_clipe_e_karaoke_e_o_YouTube_recebe_o_texto_digitado()
    {
        // Dado "Evidências" em clipe e em karaokê, e uma playlist da casa com os dois tipos
        using var youtube = new ScriptedYouTube();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.UseYouTube(youtube));
        await site.ImportAsync(
        [
            new SheetSong("Tempo Perdido", House: true),
            new SheetSong("Fio de Cabelo", House: true, Kind: "karaoke"),
            new SheetSong("Evidências"),
            new SheetSong("Evidências", Kind: "karaoke"),
        ]);
        using var phone = await site.EnterAsync(12);

        // Quando a comanda 12 abre Buscar sem texto, busca "evidencias" e procura "Boate Azul" no YouTube
        var suggestions = (await phone.GetAsync("/b/rock/buscar")).ShouldBeOk().Rows(GuestTexts.Suggestions);
        var found = (await phone.GetAsync("/b/rock/buscar?q=evidencias")).ShouldBeOk().Songs;
        var sent = await phone.SendAsync("/b/rock/youtube", ("q", "Boate Azul"));

        // Então vê as sugestões dos dois tipos e as duas versões, com selo e "Pedir"
        suggestions.Should().HaveCount(2).And.OnlyContain(song => song.Contains("Pedir", StringComparison.Ordinal));
        suggestions[0].Should().ContainAll("Tempo Perdido", "Clipe");
        suggestions[1].Should().ContainAll("Fio de Cabelo", "Karaokê");
        found.Should().HaveCount(2)
            .And.OnlyContain(song => song.Contains("Evidências", StringComparison.Ordinal) && song.Contains("Pedir", StringComparison.Ordinal));
        found.Should().ContainSingle(song => song.Contains("Clipe", StringComparison.Ordinal));
        found.Should().ContainSingle(song => song.Contains("Karaokê", StringComparison.Ordinal));

        // E o YouTube recebe o texto como foi digitado
        sent.Status.Should().Be(HttpStatusCode.SeeOther, "a busca dá certo. A página diz: {0}", sent.Text);
        youtube.Searches.Should().ContainSingle().Which["q"].Should().Be("Boate Azul");
    }
}
