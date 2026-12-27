using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Ligar e desligar o Modo karaokê, o cookie que o guarda e o que Buscar mostra com ele (SPEC-0017, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class KaraokeModeTests(PostgresFixture db)
{
    private const string Night = "2030-01-01";

    /// <summary>"Evidências" nas duas versões e uma playlist da casa com 3 clipes e 1 karaokê.</summary>
    private static readonly SheetSong[] Songs =
    [
        new("Tempo Perdido", House: true),
        new("Boate Azul", House: true),
        new("Pense em Mim", House: true),
        new("Fio de Cabelo", House: true, Kind: "karaoke"),
        new("Evidências", "4:38"),
        new("Evidências", "4:41", Kind: "karaoke"),
    ];

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Ligar_grava_a_noite_no_cookie_e_so_vem_karaoke_e_desligar_apaga()
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        (await phone.OpenSearchAsync(karaoke: false, "evidencias")).Songs.Should().HaveCount(2);

        // Quando a comanda 12 liga o modo com uma busca na tela
        var on = (await phone.SendAsync("/b/rock/karaoke", ("ligado", 1), ("q", "evidencias"))).ShouldGoTo("/b/rock/buscar?q=evidencias");

        // Então o cookie guarda só a data da noite, neste bar e até o navegador fechar
        var cookie = on.Cookies.Should().ContainSingle().Subject;
        (cookie.Name.ToString(), cookie.Value.ToString(), cookie.Path.ToString()).Should().Be((KaraokePhone.Cookie, Night, "/b/rock"));
        (cookie.HttpOnly, cookie.Secure, cookie.SameSite).Should().Be((true, true, SameSiteMode.Lax));
        (cookie.Expires, cookie.MaxAge).Should().Be((null, null));

        // E a busca e as sugestões só trazem karaokê
        ShouldBeOnlyKaraoke((await phone.OpenSearchAsync(karaoke: true, "evidencias")).Songs, "Evidências");
        var open = await phone.OpenSearchAsync(karaoke: true);
        ShouldBeOnlyKaraoke(open.Rows(GuestTexts.Suggestions), "Fio de Cabelo");
        open.Songs.Should().ContainSingle();

        // Outro valor não muda nada
        (await phone.SendAsync("/b/rock/karaoke", ("ligado", "x"), ("q", "evidencias"))).ShouldGoTo("/b/rock/buscar?q=evidencias");
        await phone.OpenSearchAsync(karaoke: true);

        // Quando ela desliga, então o cookie some e as duas versões voltam
        (await phone.SendAsync("/b/rock/karaoke", ("ligado", 0), ("q", "evidencias"))).ShouldGoTo("/b/rock/buscar?q=evidencias");
        phone.Cookie(KaraokePhone.Cookie, "/b/rock/buscar").Should().BeNull();
        (await phone.OpenSearchAsync(karaoke: false, "evidencias")).Songs.Should().HaveCount(2);
        (await phone.OpenSearchAsync(karaoke: false)).Rows(GuestTexts.Suggestions).Should().HaveCount(4);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task O_botao_da_tela_liga_e_desliga_levando_a_busca()
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        var page = await phone.OpenSearchAsync(karaoke: false, "evidencias");

        // Quando a pessoa toca duas vezes no botão, cada vez no da página que chegou
        foreach (var isOn in new[] { true, false })
        {
            var (action, fields) = page.SendingOf(KaraokePhone.Mode);
            (await phone.SendAsync(action, fields)).ShouldGoTo("/b/rock/buscar?q=evidencias");
            page = await phone.OpenSearchAsync(karaoke: isOn, "evidencias");
            page.Songs.Should().HaveCount(isOn ? 1 : 2);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Fica_ligado_em_qualquer_tela_ate_a_noite_virar_mesmo_ligado_de_madrugada()
    {
        // Dado a comanda 12 com um clipe pedido e, às 03:00 do dia 2, o modo ligado: a noite ainda é a do dia 1
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        await site.RequestAsync(12, "Tempo Perdido", phone.Device);
        site.Factory.Time.Advance(TimeSpan.FromHours(8));
        await phone.SetKaraokeAsync(on: true);
        phone.Cookie(KaraokePhone.Cookie, "/b/rock/buscar").Should().Be(Night);

        // Quando ela passa pela Fila e por Minhas, que continuam mostrando tudo
        (await phone.GetAsync("/b/rock/fila")).ShouldBeOk().Text.Should().Contain("Tempo Perdido");
        (await phone.GetAsync("/b/rock/minhas")).ShouldBeOk().Songs.Should().ContainSingle().Which.Should().Contain("Tempo Perdido");

        // Então Buscar continua ligado, também às 05:59
        await phone.OpenSearchAsync(karaoke: true);
        site.Factory.Time.Advance(new TimeSpan(2, 59, 0));
        await phone.OpenSearchAsync(karaoke: true);

        // E, na entrada das 06:00, o cookie da noite que acabou não vale mais
        site.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        await site.EnterAsync(phone, 12);
        phone.Cookie(KaraokePhone.Cookie, "/b/rock/buscar").Should().Be(Night);
        (await phone.OpenSearchAsync(karaoke: false, "evidencias")).Songs.Should().HaveCount(2);

        // E ligar de novo grava a noite nova
        await phone.SetKaraokeAsync(on: true);
        phone.Cookie(KaraokePhone.Cookie, "/b/rock/buscar").Should().Be("2030-01-02");
        await phone.OpenSearchAsync(karaoke: true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Cookie_com_qualquer_outro_valor_e_modo_desligado()
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        string[] others =
        [
            "sim", "", "1", "true", "2029-12-31", "2030-01-02", "2030-1-1", "01/01/2030", "20300101", $"{Night}T00:00:00", $"{Night}x", "%", "%00",
            "9999-99-99", new string('9', 3_000),
        ];

        foreach (var other in others)
        {
            phone.SetCookie(KaraokePhone.Cookie, other, "/b/rock");

            (await phone.OpenSearchAsync(karaoke: false, "evidencias")).Songs.Should().HaveCount(2, "o cookie {0} não liga nada", other);
        }

        // O par que vale: a data da noite
        phone.SetCookie(KaraokePhone.Cookie, Night, "/b/rock");
        (await phone.OpenSearchAsync(karaoke: true, "evidencias")).Songs.Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Outro_valor_em_ligado_ou_nenhum_deixa_o_modo_como_estava()
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);

        foreach (var isOn in new[] { false, true })
        {
            await phone.SetKaraokeAsync(isOn);
            foreach (var other in new[] { "x", "", "2", "-1", "10", "true", "false", "on" })
            {
                (await phone.SendAsync("/b/rock/karaoke", ("ligado", other), ("q", "evidencias"))).ShouldGoTo("/b/rock/buscar?q=evidencias");
                await phone.OpenSearchAsync(isOn);
            }

            // Sem campo nenhum, volta para Buscar sem texto
            (await phone.SendAsync("/b/rock/karaoke")).ShouldGoTo("/b/rock/buscar");
            await phone.OpenSearchAsync(isOn);
        }
    }

    [Theory]
    [InlineData("AC/DC & cia")]
    [InlineData("a=b&c=d#e?f")]
    [InlineData("100% + 1")]
    [InlineData("é ✓ 🎵")]
    [InlineData("//exemplo.com/x")]
    [InlineData("https://exemplo.com")]
    [InlineData("../../admin")]
    [InlineData("a\r\nSet-Cookie: b=c")]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task O_texto_volta_codificado_para_Buscar_deste_bar_e_de_mais_lugar_nenhum(string typed)
    {
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);

        var sent = await phone.SendAsync("/b/rock/karaoke", ("ligado", 1), ("q", typed));

        sent.Status.Should().Be(HttpStatusCode.SeeOther);
        sent.Location.Should().StartWith("/b/rock/buscar?q=").And.MatchRegex("^[!-~]+$", "o endereço só tem caracteres que podem ir nele");
        var address = new Uri(new Uri("https://localhost"), sent.Location);
        address.AbsolutePath.Should().Be("/b/rock/buscar");
        address.Fragment.Should().BeEmpty();
        QueryHelpers.ParseQuery(address.Query).Should().ContainSingle().Which.Value.ToString().Should().Be(typed);
        sent.Cookies.Select(cookie => cookie.Name.ToString()).Should().Equal(KaraokePhone.Cookie);

        // E a tela abre com ele
        (await phone.GetAsync(sent.Location!)).ShouldBeOk().SwitchState(KaraokePhone.Mode).Should().Be("true");
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Com_o_endereco_em_maiusculas_o_modo_vale_no_endereco_do_bar()
    {
        // O navegador diferencia maiúscula no caminho do cookie: com /b/ROCK, ele não voltaria em /b/rock
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);

        var on = (await phone.SendAsync("/b/ROCK/karaoke", ("ligado", 1), ("q", "evidencias"))).ShouldGoTo("/b/rock/buscar?q=evidencias");
        on.Cookies.Should().ContainSingle().Which.Path.ToString().Should().Be("/b/rock");
        (await phone.OpenSearchAsync(karaoke: true, "evidencias")).Songs.Should().ContainSingle();

        // E desligar por ele apaga o mesmo cookie
        var off = (await phone.SendAsync("/b/ROCK/karaoke", ("ligado", 0))).ShouldGoTo("/b/rock/buscar");
        off.Cookies.Should().ContainSingle().Which.Path.ToString().Should().Be("/b/rock");
        phone.Cookie(KaraokePhone.Cookie, "/b/rock/buscar").Should().BeNull();
        await phone.OpenSearchAsync(karaoke: false);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Cada_bar_tem_o_modo_dele_no_mesmo_navegador()
    {
        await using var site = await OpenAsync();
        var samba = await site.Factory.CreateSambaAsync();
        using var phone = await site.EnterAsync(12);
        await phone.SetKaraokeAsync(on: true);

        // Quando a pessoa entra no outro bar, então lá o modo está desligado
        await site.EnterAsync(phone, 12, samba);
        await ShouldBeInSambaAsync("false", songs: 2);

        // E ligar e desligar lá não mexe no do rock
        var on = await phone.SendAsync("/b/samba/karaoke", ("ligado", 1));
        on.ShouldGoTo("/b/samba/buscar").Cookies.Should().ContainSingle().Which.Path.ToString().Should().Be("/b/samba");
        await ShouldBeInSambaAsync("true", songs: 1);
        (await phone.SendAsync("/b/samba/karaoke", ("ligado", 0))).ShouldGoTo("/b/samba/buscar");
        await ShouldBeInSambaAsync("false", songs: 2);
        await site.EnterAsync(phone, 12);
        await phone.OpenSearchAsync(karaoke: true);

        async Task ShouldBeInSambaAsync(string state, int songs)
        {
            var page = (await phone.GetAsync("/b/samba/buscar?q=evidencias")).ShouldBeOk();
            page.SwitchState(KaraokePhone.Mode).Should().Be(state);
            page.Songs.Should().HaveCount(songs);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Quem_nao_entrou_no_bar_nao_liga_o_modo_e_quem_entrou_liga()
    {
        // AB-01: sem sessão, com um código inventado e, no outro bar, com a sessão do rock
        await using var site = await OpenAsync();
        await site.Factory.CreateSambaAsync();
        using var stranger = site.Phone();
        using var forger = site.Phone();
        forger.SetCookie(GuestPhone.SessionCookie, new string('A', 43));
        using var phone = await site.EnterAsync(12);

        foreach (var (person, slug) in new[] { (stranger, "rock"), (forger, "rock"), (phone, "samba") })
        {
            var refused = (await person.SendAsync($"/b/{slug}/karaoke", ("ligado", 1), ("q", "evidencias"))).ShouldGoTo($"/b/{slug}");

            refused.Cookies.Should().NotContain(cookie => cookie.Name == KaraokePhone.Cookie);
        }

        // E a comanda 12, no bar em que entrou, liga
        await phone.SetKaraokeAsync(on: true);
        await phone.OpenSearchAsync(karaoke: true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Em_localhost_sem_HTTPS_o_cookie_vale_sem_o_Secure()
    {
        await using var site = await OpenAsync();
        using var phone = site.Phone("http://localhost");
        await site.EnterAsync(phone, 12);

        var on = await phone.SetKaraokeAsync(on: true);

        var cookie = on.Cookies.Should().ContainSingle().Subject;
        (cookie.Name.ToString(), cookie.Value.ToString(), cookie.Path.ToString()).Should().Be((KaraokePhone.Cookie, Night, "/b/rock"));
        (cookie.HttpOnly, cookie.Secure, cookie.SameSite).Should().Be((true, false, SameSiteMode.Lax));
        await phone.OpenSearchAsync(karaoke: true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task Pedido_recusado_redesenha_a_busca_e_as_sugestoes_no_modo_do_cookie()
    {
        // Dado as duas versões karaokê já pedidas pela comanda 20
        await using var site = await OpenAsync();
        using var phone = await site.EnterAsync(12);
        using var other = await site.EnterAsync(20);
        var searched = await KaraokeIdAsync("evidencias");
        var suggested = await KaraokeIdAsync("fio de cabelo");
        foreach (var song in new[] { searched, suggested })
        {
            (await other.SendAsync("/b/rock/pedidos", ("mediaId", song))).Status.Should().Be(HttpStatusCode.SeeOther);
        }

        // Quando a comanda 12 pede as mesmas com o modo ligado, então só vê karaokê, com o erro
        await phone.SetKaraokeAsync(on: true);
        var search = await phone.SendAsync("/b/rock/pedidos", ("mediaId", searched), ("q", "evidencias"));
        search.ShouldRefuse(QueueErrors.RequestedByOther.Message).SwitchState(KaraokePhone.Mode).Should().Be("true");
        ShouldBeOnlyKaraoke(search.Songs, "Evidências");
        var open = await phone.SendAsync("/b/rock/pedidos", ("mediaId", suggested));
        open.ShouldRefuse(QueueErrors.RequestedByOther.Message).SwitchState(KaraokePhone.Mode).Should().Be("true");
        ShouldBeOnlyKaraoke(open.Rows(GuestTexts.Suggestions), "Fio de Cabelo");

        // E, com ele desligado, as duas versões
        await phone.SetKaraokeAsync(on: false);
        var off = await phone.SendAsync("/b/rock/pedidos", ("mediaId", searched), ("q", "evidencias"));
        off.ShouldRefuse(QueueErrors.RequestedByOther.Message).SwitchState(KaraokePhone.Mode).Should().Be("false");
        off.Songs.Should().HaveCount(2);

        async Task<Guid> KaraokeIdAsync(string text) =>
            (await site.Factory.SearchAsync(site.Rock, text, karaokeOnly: true)).Should().ContainSingle().Subject.MediaId;
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-01")]
    public async Task A_sugestao_de_karaoke_aparece_mesmo_no_fim_de_uma_playlist_comprida_e_sem_nenhuma_a_parte_some()
    {
        // Dado 25 clipes da casa e, só depois deles, um karaokê; no samba, só um clipe
        await using var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(
        [
            .. Enumerable.Range(1, 25).Select(number => new SheetSong($"Casa {number}", House: true)),
            new SheetSong("Boemia", House: true, Kind: "karaoke"),
        ]);
        var samba = await site.Factory.CreateSambaAsync();
        await site.ImportAsync([new SheetSong("Aquarela", House: true)], samba);
        using var phone = await site.EnterAsync(12);
        using var dancer = await site.EnterAsync(7, samba);

        await phone.SetKaraokeAsync(on: true);
        (await dancer.SendAsync("/b/samba/karaoke", ("ligado", 1))).ShouldGoTo("/b/samba/buscar");

        ShouldBeOnlyKaraoke((await phone.OpenSearchAsync(karaoke: true)).Rows(GuestTexts.Suggestions), "Boemia");
        var none = (await dancer.GetAsync("/b/samba/buscar")).ShouldBeOk();
        none.SwitchState(KaraokePhone.Mode).Should().Be("true");
        none.Section(GuestTexts.Suggestions).Should().BeNull();
        none.Songs.Should().BeEmpty();
    }

    private static void ShouldBeOnlyKaraoke(IReadOnlyList<string> songs, string title) =>
        songs.Should().ContainSingle().Which.Should().ContainAll(title, "Karaokê", "Banda Juker").And.NotContain(KaraokePhone.Sing);

    private async Task<GuestSite> OpenAsync()
    {
        var site = await GuestSite.OpenAsync(db);
        await site.ImportAsync(Songs);
        return site;
    }
}
