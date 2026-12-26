using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A tela "Agora" com os dados do bar, na página inteira e no trecho ao vivo.</summary>
[Trait("Category", "Integration")]
public sealed partial class NowTests(PostgresFixture db)
{
    private const string Hostile = "<script>alert(1)</script>";

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-03")]
    public async Task Pagina_e_trecho_mostram_a_TV_o_codigo_a_musica_e_a_fila_na_ordem_justa()
    {
        // Dado a comanda 12 tocando com a TV ligada, a 7 com dois pedidos e a 30 com um, feito entre os dois
        await using var site = await AdminSite.OpenAsync(db, factory => factory.UseSetting("Juker:PublicUrl", "https://juker.exemplo"));
        await site.AddSongsAsync(["Evidências", Hostile, "Boate Azul", "Tempo Perdido"], house: ["Anna Júlia"]);
        using var ana = await site.EnterAsync();
        (await ana.OpenAsync()).ShouldBeOk().Text.Should()
            .Contain("Nenhuma TV conectada. Abra juker.exemplo/tv no computador da TV e entre com o seu usuário e senha.");
        await site.RequestAsync(12, "Evidências");
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        foreach (var (comanda, title) in new[] { (7, Hostile), (7, "Boate Azul"), (30, "Tempo Perdido") })
        {
            site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
            await site.RequestAsync(comanda, title);
        }

        await tv.IdleAsync();

        // Quando a Ana abre a tela e o trecho
        var page = (await ana.OpenAsync()).ShouldBeOk();
        var fragment = (await ana.GetAsync("/admin/trecho")).ShouldBeOk();

        // Então os dois mostram o mesmo
        var code = (await site.PinAsync()).Code;
        foreach (var shown in new[] { page, fragment })
        {
            shown.Text.Should().ContainAll("TV ligada", $"Código da TV: {code}").And.NotContain("Sem playlist da casa");
            shown.Section("Tocando agora").Should().ContainAll("Evidências", AdminSite.Artist, "Comanda 12", "Pausar", "Pular");
            shown.Rows.Should().HaveCount(3);
            shown.Rows[0].Should().ContainAll("1ª", Hostile, AdminSite.Artist, "Comanda 7", "19h01");
            shown.Rows[1].Should().ContainAll("2ª", "Tempo Perdido", "Comanda 30", "19h03");
            shown.Rows[2].Should().ContainAll("3ª", "Boate Azul", "Comanda 7", "19h02");
            shown.Html.Should().NotContain(Hostile, "o título é texto, também nas perguntas e nos atributos");
        }

        // E o trecho é só o pedaço que muda, desenhado igual ao que está dentro da página
        page.Html.Should().StartWithEquivalentOf("<!DOCTYPE html>").And.Contain("</html>");
        page.Html.Should().Contain("data-live=\"/admin/trecho\"").And.Contain("data-every=\"3\"");
        WithoutQuestionAddress(page.Html).Should().Contain(WithoutQuestionAddress(fragment.Html).Trim());
        page.Text.Should().ContainAll("Bar do Rock", "Sair", "Bloquear comanda nº", "Vídeos do YouTube");
        fragment.Html.Should().NotMatchRegex("(?i)<!doctype|<html|<head|<body|<title|<script|<link|<h1|data-live");
        fragment.Text.Should().NotContainAny("Bar do Rock", "Sair", "Bloquear comanda nº", "Vídeos do YouTube");
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-03")]
    public async Task Sem_playlist_da_casa_sem_TV_e_sem_a_chave_do_endereco_a_tela_diz_o_que_falta()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        var page = (await ana.OpenAsync()).ShouldBeOk();

        page.Text.Should().Contain("Nenhuma TV conectada. Abra localhost/tv no computador da TV");
        page.Text.Should().Contain("Sem playlist da casa: a TV fica em silêncio quando não há pedidos.");
        page.Section("Tocando agora").Should().Contain("Nada tocando agora.");
        page.Section("Fila").Should().Contain("A fila está vazia");
        page.Section("Comandas bloqueadas").Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-03")]
    public async Task TV_que_para_de_falar_aparece_sem_sinal()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        using var ana = await site.EnterAsync();

        site.Factory.Time.Advance(TimeSpan.FromSeconds(2 * 60 + 59));

        (await ana.GetAsync("/admin/trecho")).ShouldBeOk().Text.Should().Contain("TV sem sinal há 2 min.").And.NotContain("TV ligada");
    }

    // O Razor dá ao formulário das perguntas, que não envia nada, o endereço de quem o desenhou.
    private static string WithoutQuestionAddress(string html) => QuestionForm().Replace(html, "<form>");

    [GeneratedRegex("<form\\b[^>]*\\bmethod=\"dialog\"[^>]*>", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex QuestionForm();
}
