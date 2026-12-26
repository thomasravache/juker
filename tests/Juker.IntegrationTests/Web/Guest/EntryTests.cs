using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Sessions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>A tela Entrar por HTTP, com o módulo de entrada de verdade (SPEC-0024, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class EntryTests(PostgresFixture db)
{
    private const string WrongCode = "xxxx";

    private static readonly TimeSpan DeviceLifetime = TimeSpan.FromDays(30);

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-01")]
    public async Task Codigo_e_passe_abrem_a_sessao_e_o_cookie_do_aparelho_nasce_uma_vez_so()
    {
        // Dado o bar rock e dois celulares que nunca entraram
        await using var site = await GuestSite.OpenAsync(db);
        var pin = await site.PinAsync();
        using var one = site.Phone();
        using var other = site.Phone();
        var first = (await one.GetAsync("/b/rock")).ShouldBeOk();
        first.Text.Should().ContainAll("Juker", "Bar do Rock", "Você escolhe o som da noite").And.NotContain(GuestTexts.Ended);
        first.Cookies.Should().BeEmpty("o cookie do aparelho só nasce no primeiro POST");

        // Quando um entra com o código digitado e o outro com o passe do QR Code
        var byCode = await one.SendAsync("/b/rock", ("comanda", 12), ("codigo", pin.Code));
        var byPass = await other.SendAsync("/b/rock", ("comanda", 7), ("codigo", pin.Pass));

        // Então cada um recebe a própria sessão, até a virada da noite, e o próprio código de aparelho, por 30 dias
        foreach (var (phone, entered, comanda) in new[] { (one, byCode, 12), (other, byPass, 7) })
        {
            entered.ShouldGoTo("/b/rock/buscar");
            entered.Cookies.Select(cookie => cookie.Name.ToString()).Should().BeEquivalentTo(GuestPhone.SessionCookie, GuestPhone.DeviceCookie);
            entered.Cookies.Should().AllSatisfy(ShouldBeLocked);
            LifetimeOf(entered, GuestPhone.SessionCookie, site).Should().Be(TimeSpan.FromHours(11), "a noite vira às 06:00");
            LifetimeOf(entered, GuestPhone.DeviceCookie, site).Should().Be(DeviceLifetime);
            var guest = await site.WhoIsAsync(phone.Session);
            guest!.Comanda.Should().Be(comanda);
            guest.DeviceId.Should().Be(phone.Device, "o cookie vai na tentativa de entrada");
            (await phone.GetAsync("/b/rock")).ShouldGoTo("/b/rock/fila");
        }

        one.Device.Should().NotBe(other.Device);

        // E entrar de novo troca a sessão e não mexe no cookie do aparelho
        var (session, device) = (one.Session, one.Device);
        site.Factory.Time.Advance(TimeSpan.FromMinutes(5));
        var again = await one.SendAsync("/b/rock", ("comanda", 12), ("codigo", (await site.PinAsync()).Code));
        again.ShouldGoTo("/b/rock/buscar");
        again.Cookies.Select(cookie => cookie.Name.ToString()).Should().Equal(GuestPhone.SessionCookie);
        one.Session.Should().NotBe(session);
        one.Device.Should().Be(device);
        (await one.GetAsync("/b/rock/fila")).ShouldBeOk().Cookies.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-01")]
    public async Task O_cookie_do_aparelho_nasce_tambem_na_entrada_recusada_e_o_malformado_e_trocado()
    {
        await using var site = await GuestSite.OpenAsync(db);

        // Recusada pelo módulo e recusada antes dele
        foreach (var (comanda, code) in new[] { ("12", WrongCode), ("12a", WrongCode), ("301", WrongCode) })
        {
            using var phone = site.Phone();
            var refused = await phone.SendAsync("/b/rock", ("comanda", comanda), ("codigo", code));
            refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            refused.Cookies.Select(cookie => cookie.Name.ToString()).Should().Equal(GuestPhone.DeviceCookie);
            LifetimeOf(refused, GuestPhone.DeviceCookie, site).Should().Be(DeviceLifetime);

            // E o mesmo aparelho segue na tentativa que dá certo
            var device = phone.Device;
            await site.EnterAsync(phone, 12);
            phone.Device.Should().Be(device);
            (await site.WhoIsAsync(phone.Session))!.DeviceId.Should().Be(device);
        }

        foreach (var malformed in new[] { "abc", "", "0d1f6a52-7c1b-4e0e-9a55-3b7e6c2f9a1" })
        {
            using var phone = site.Phone();
            phone.SetCookie(GuestPhone.DeviceCookie, malformed);
            await site.EnterAsync(phone, 12);
            phone.Cookie(GuestPhone.DeviceCookie).Should().NotBe(malformed);
            (await site.WhoIsAsync(phone.Session))!.DeviceId.Should().Be(phone.Device);
        }
    }

    // Em localhost sem HTTPS o navegador recusaria o __Host-; em outro endereço o código passaria aberto pela rede.
    [Theory]
    [InlineData("http://localhost", new[] { "juker-aparelho", "juker-cliente" })]
    [InlineData("http://juker.test", new string[0])]
    [Trait("Spec", "SPEC-0024:IT-01")]
    public async Task Sem_HTTPS_o_cookie_do_aparelho_segue_a_regra_dos_da_sessao(string address, string[] expected)
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone(address);

        var entered = await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", (await site.PinAsync()).Code));

        entered.ShouldGoTo("/b/rock/buscar");
        entered.Cookies.Select(cookie => cookie.Name.ToString()).Should().BeEquivalentTo(expected);
        entered.Cookies.Should().OnlyContain(cookie => cookie.HttpOnly && !cookie.Secure);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-01")]
    public async Task Endereco_em_maiusculas_leva_ao_mesmo_bar()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        // Entrar
        (await phone.GetAsync("/b/ROCK")).ShouldBeOk().Text.Should().Contain("Bar do Rock");
        (await phone.SendAsync("/b/ROCK", ("comanda", 12), ("codigo", (await site.PinAsync()).Code))).ShouldGoTo("/b/rock/buscar");

        // E, já dentro, a sessão vale do mesmo jeito
        (await phone.GetAsync("/b/ROCK")).ShouldGoTo("/b/rock/fila");
        (await phone.GetAsync("/b/ROCK/fila")).ShouldBeOk().Text.Should().ContainAll("Bar do Rock", "Comanda 12");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Bar_que_nao_existe_e_404_ao_abrir_e_ao_entrar()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();

        foreach (var page in new[]
        {
            await phone.GetAsync("/b/nao-existe"),
            await phone.SendAsync("/b/nao-existe", ("comanda", 12), ("codigo", (await site.PinAsync()).Code)),
        })
        {
            page.Status.Should().Be(HttpStatusCode.NotFound);
            page.Text.Should().Contain(GuestTexts.VenueNotFound);
            page.Html.Should().NotContain("name=\"codigo\"");
        }

        phone.Session.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Comanda_invalida_nao_gasta_tentativa_e_do_sexto_codigo_errado_em_diante_so_o_passe_entra()
    {
        // Dado um celular que já errou a comanda mais vezes do que os códigos errados que ele pode mandar
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = site.Phone();
        foreach (var comanda in new[] { "301", "", "12a", "0", "-1", "1,5", "99999999999", "doze" })
        {
            var refused = await phone.SendAsync("/b/rock", ("comanda", comanda), ("codigo", WrongCode));
            refused.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.ComandaOutOfRange.Message);
            refused.ValuesOf("comanda").Should().Equal(comanda);
        }

        (await phone.SendAsync("/b/rock", ("codigo", WrongCode))).ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.ComandaOutOfRange.Message);

        // Quando ele erra o código seis vezes
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var wrong = await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", WrongCode));
            wrong.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.PinInvalid.Message);
            wrong.ValuesOf("comanda").Should().Equal("12");
            wrong.ValuesOf("codigo").Should().NotBeEmpty().And.OnlyContain(value => value.Length == 0);
        }

        var sixth = await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", WrongCode));

        // Então a sexta é 429, o código certo também, e o passe do QR Code ainda entra
        sixth.ShouldRefuseEntry(HttpStatusCode.TooManyRequests, EntryErrors.TooManyAttempts.Message);
        var pin = await site.PinAsync();
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", pin.Code)))
            .ShouldRefuseEntry(HttpStatusCode.TooManyRequests, EntryErrors.TooManyAttempts.Message);
        phone.Session.Should().BeNull();
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", pin.Pass))).ShouldGoTo("/b/rock/buscar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Comanda_errada_com_o_passe_mantem_o_passe_e_codigo_errado_nao_mantem_nada()
    {
        await using var site = await GuestSite.OpenAsync(db);
        var pin = await site.PinAsync();
        using var phone = site.Phone();

        // Erro de comanda: o passe volta e a segunda tentativa entra com ele
        var refused = await phone.SendAsync("/b/rock", ("comanda", 301), ("codigo", pin.Pass));
        refused.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.ComandaOutOfRange.Message);
        refused.Text.Should().Contain(GuestTexts.PassRead);
        refused.SentIn("codigo").Should().Equal(pin.Pass);

        // O código digitado não volta nem em erro de comanda
        (await phone.SendAsync("/b/rock", ("comanda", 301), ("codigo", pin.Code)))
            .ValuesOf("codigo").Should().NotBeEmpty().And.OnlyContain(value => value.Length == 0);

        // Erro de código: um passe vencido não volta
        var expired = new string('A', 22);
        var wrong = await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", expired));
        wrong.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.PinInvalid.Message);
        wrong.Html.Should().NotContain(expired);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task Digitar_o_codigo_funciona_sem_JavaScript()
    {
        // Dado a tela que voltou com o passe por causa da comanda
        await using var site = await GuestSite.OpenAsync(db);
        var pin = await site.PinAsync();
        using var phone = site.Phone();
        var refused = await phone.SendAsync("/b/rock", ("comanda", 301), ("codigo", pin.Pass));
        refused.SentIn("codigo").Should().Equal(pin.Pass);

        // Quando o botão abre o formulário dele, então a tela vem sem o passe e o que vale é o campo
        var clean = (await phone.GetAsync($"{refused.AddressOpenedBy("Digitar o código")}?")).ShouldBeOk();
        clean.Html.Should().NotContain(pin.Pass);
        clean.SentIn("codigo").Should().Equal("");
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-02")]
    public async Task O_terceiro_numero_do_mesmo_aparelho_e_recusado_com_o_ultimo_que_vale()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = await site.EnterAsync(12);
        await site.EnterAsync(phone, 13);
        var pin = await site.PinAsync();

        var third = await phone.SendAsync("/b/rock", ("comanda", 14), ("codigo", pin.Pass));

        third.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, EntryErrors.DeviceComandaLimit(13).Message);
        third.ValuesOf("comanda").Should().Equal("14");
        third.SentIn("codigo").Should().Equal([pin.Pass], "o erro é da comanda, e o passe continua");
        (await site.WhoIsAsync(phone.Session))!.Comanda.Should().Be(13);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-09")]
    public async Task Bloqueada_nao_entra_com_outro_numero_nem_gasta_tentativa()
    {
        await using var site = await GuestSite.OpenAsync(db);
        using var phone = await site.EnterAsync(12);
        await site.BlockAsync(12);
        var session = phone.Session;

        // Mais vezes do que o limite de códigos errados: a tentativa nem chega ao módulo
        for (var attempt = 0; attempt < 7; attempt++)
        {
            var refused = await phone.SendAsync("/b/rock", ("comanda", 13), ("codigo", WrongCode));
            refused.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, QueueErrors.ComandaBlocked.Message);
            refused.Alerts.Should().Equal(QueueErrors.ComandaBlocked.Message);
        }

        var pin = await site.PinAsync();
        foreach (var code in new[] { pin.Code, pin.Pass })
        {
            var refused = await phone.SendAsync("/b/rock", ("comanda", 13), ("codigo", code));
            refused.ShouldRefuseEntry(HttpStatusCode.UnprocessableEntity, QueueErrors.ComandaBlocked.Message);
            refused.Html.Should().NotContain(pin.Pass, "o passe só continua em erro de comanda");
            refused.SentIn("codigo").Should().Equal("");
        }

        phone.Session.Should().Be(session);
        (await site.WhoIsAsync(session))!.Comanda.Should().Be(12);

        await site.UnblockAsync(12);
        await site.EnterAsync(phone, 13);
        (await site.WhoIsAsync(phone.Session))!.Comanda.Should().Be(13);
    }

    [Fact]
    [Trait("Spec", "SPEC-0024:IT-10")]
    public async Task O_bloqueio_num_bar_nao_impede_a_mesma_pessoa_de_entrar_em_outro()
    {
        // Dado a comanda 12 bloqueada no rock, com a sessão de lá no celular
        await using var site = await GuestSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        using var phone = await site.EnterAsync(12);
        await site.BlockAsync(12);

        // Quando ela entra no samba, então a sessão do rock vale como nenhuma
        await site.EnterAsync(phone, 12, samba);
        (await site.WhoIsAsync(phone.Session))!.Venue.Should().Be(samba.Id);
        (await phone.GetAsync("/b/samba/fila")).ShouldBeOk().Text.Should().Contain("Bar do Samba").And.NotContain(QueueErrors.ComandaBlocked.Message);
        (await phone.GetAsync("/b/rock/fila")).ShouldGoTo("/b/rock");
    }

    private static void ShouldBeLocked(SetCookieHeaderValue cookie)
    {
        (cookie.HttpOnly, cookie.Secure, cookie.SameSite).Should().Be((true, true, SameSiteMode.Lax), "é o {0}", cookie.Name);
        cookie.Path.ToString().Should().Be("/");
        cookie.Domain.HasValue.Should().BeFalse("com Domain, o navegador recusa o __Host-");
    }

    private static TimeSpan? LifetimeOf(GuestPage page, string name, GuestSite site)
    {
        var cookie = page.Cookies.Should().ContainSingle(cookie => cookie.Name.Equals(name, StringComparison.Ordinal)).Subject;
        return cookie.MaxAge ?? (cookie.Expires - site.Factory.Time.GetUtcNow());
    }
}
