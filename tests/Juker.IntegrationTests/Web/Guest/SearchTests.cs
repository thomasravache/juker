using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A tela Buscar com o catálogo de verdade (SPEC-0024, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class SearchTests(PostgresFixture db)
{
    private const string Credit = "Vídeos do YouTube";

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-04")]
    public async Task Sem_busca_vem_20_da_casa_que_podem_ser_pedidas_e_com_ela_os_resultados()
    {
        // Dado 25 músicas da casa, a primeira de 11 min, "Casa 03" tocando e "Casa 04" esperando
        await using var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(
        [
            .. Enumerable.Range(1, 25).Select(number => new SheetSong(House(number), number == 1 ? "11:00" : "3:00", House: true)),
            new SheetSong("Evidências", "4:38"),
            new SheetSong("Evidências", "4:41", Kind: "karaoke"),
        ]);
        await site.RequestAsync(7, House(3));
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        await site.RequestAsync(30, House(4));
        using var phone = await site.EnterAsync(12);

        // Quando a tela abre sem texto e com uma letra só
        foreach (var address in new[] { "/b/rock/buscar", "/b/rock/buscar?q=", "/b/rock/buscar?q=e" })
        {
            var page = (await phone.GetAsync(address)).ShouldBeOk();

            // Então são as 20 primeiras que cabem no limite, e cada uma diz o que dá para fazer com ela
            var rows = page.Rows(GuestTexts.Suggestions);
            rows.Should().HaveCount(20).And.HaveSameCount(page.Songs);
            for (var index = 0; index < rows.Count; index++)
            {
                rows[index].Should().Contain(House(index + 2));
            }

            rows[1].Should().Contain("Tocando agora").And.NotContain("Pedir");
            rows[2].Should().Contain("Na fila").And.NotContain("Pedir");
            page.Buttons.Count(button => button is "Pedir").Should().Be(18);
            page.Text.Should().Contain(Credit).And.NotContain(House(1));
        }

        // Com a busca, os dois, cada um com o próprio selo
        var found = (await phone.GetAsync("/b/rock/buscar?q=evidencias")).ShouldBeOk();
        found.Songs.Should().HaveCount(2).And.OnlyContain(song => song.Contains("Evidências", StringComparison.Ordinal) && song.EndsWith("Pedir", StringComparison.Ordinal));
        found.Songs.Should().ContainSingle(song => song.Contains("Clipe", StringComparison.Ordinal)).Which.Should().Contain("4:38").And.NotContain("Karaokê");
        found.Songs.Should().ContainSingle(song => song.Contains("Karaokê", StringComparison.Ordinal)).Which.Should().Contain("4:41").And.NotContain("Clipe");
        found.Section(GuestTexts.Suggestions).Should().BeNull();
        found.ValuesOf("q").Should().Contain("evidencias");
        found.Html.Should().Contain("https://i.ytimg.com/");
        found.Text.Should().Contain(Credit);
    }

    [Theory]
    [InlineData("zzzz")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("\" autofocus onfocus=\"alert(1)")]
    [Trait("Spec", "SPEC-0024:IT-04")]
    public async Task Nada_achado_repete_o_que_foi_procurado_como_texto(string query)
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"], house: ["Tempo Perdido"]);
        using var phone = await site.EnterAsync(12);

        var page = (await phone.GetAsync($"/b/rock/buscar?q={Uri.EscapeDataString(query)}")).ShouldBeOk();

        page.Text.Should().Contain($"Não achamos “{query}” no catálogo do bar. Tente só o nome da música ou do artista.");
        page.ValuesOf("q").Should().Contain(query);
        page.Html.Should().NotContain("<script>").And.NotContain(" onfocus=\"");
        page.Songs.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-04")]
    public async Task Titulo_artista_e_nome_do_bar_com_HTML_aparecem_como_texto()
    {
        const string Title = "<script>alert(1)</script>";
        const string Artist = "<img src=x onerror=alert(2)>";
        const string Venue = "Bar <b>do</b> Zé & cia";
        await using var site = await GuestSite.OpenAsync(db);
        var hostile = await site.Factory.CreateVenueAsync("hostil", Venue);
        await site.ImportAsync([new SheetSong(Title, House: true, Artist: Artist)], hostile);
        using var phone = await site.EnterAsync(12, hostile);

        foreach (var address in new[] { "/b/hostil/buscar", "/b/hostil/buscar?q=alert" })
        {
            var page = (await phone.GetAsync(address)).ShouldBeOk();
            page.Songs.Should().ContainSingle().Which.Should().ContainAll(Title, Artist);
            page.Text.Should().Contain(Venue);
            page.Html.Should().NotContainAny("<script>", "<img src=x", "<b>do</b>");
        }

        using var other = site.Phone();
        (await other.GetAsync("/b/hostil")).ShouldBeOk().Text.Should().Contain(Venue);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-04")]
    public async Task Sem_playlist_da_casa_a_parte_das_sugestoes_nao_aparece()
    {
        await using var site = await GuestSite.OpenAsync(db);
        await site.AddSongsAsync(["Evidências"]);
        using var phone = await site.EnterAsync(12);

        var page = (await phone.GetAsync("/b/rock/buscar")).ShouldBeOk();

        page.Section(GuestTexts.Suggestions).Should().BeNull();
        page.Buttons.Should().Contain("Buscar").And.NotContain("Pedir");
        page.Text.Should().ContainAll("Bar do Rock", "Comanda 12", Credit).And.NotContain("Não achamos");
    }

    private static string House(int number) => string.Create(CultureInfo.InvariantCulture, $"Casa {number:D2}");
}
