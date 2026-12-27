using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A página dos termos de uso, aberta e enviada (SPEC-0047, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed partial class TermsTests(PostgresFixture db)
{
    private const string Address = "/admin/termos";
    private const string SignIn = "/admin/entrar";
    private const string Unchecked = "Marque a caixa para continuar.";
    private const string Outdated = "O texto mudou. Leia de novo antes de aceitar.";

    private static readonly VenueTerms NotAccepted = new(VenueTerms.CurrentVersion, AcceptedBy: null, AcceptedAt: null);

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Sem_sessao_da_equipe_os_termos_levam_a_entrar_e_nada_e_gravado()
    {
        // Dado quem não entrou e quem entrou só como cliente
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        using var anonymous = site.Browser();
        using var customer = site.Browser();
        customer.Http.UseSession(AccessPolicies.Guest, (await site.EnterAsGuestAsync(12, (await site.PinAsync()).Pass)).Value.Token);

        foreach (var browser in new[] { anonymous, customer })
        {
            using var page = await browser.Http.GetAsync(new Uri(Address, UriKind.Relative), TestContext.Current.CancellationToken);
            await page.ShouldAskToEnterAsync(SignIn);
            using var sent = await browser.PostAsync(Address, ("versao", 1), ("aceito", 1));
            await sent.ShouldAskToEnterAsync(SignIn);
        }

        (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(NotAccepted);

        // E com a sessão da Ana a página abre, e o mesmo formulário vale
        using var ana = await site.EnterAsync();
        (await ana.GetAsync(Address)).ShouldBeOk().Text.Should().Contain("Antes de começar");
        (await ana.SendAsync(Address, ("versao", 1), ("aceito", 1))).ShouldGoTo("/admin");
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Accepted.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Ana_aceita_pelo_bar_da_sessao_dela_e_o_Beto_entra_direto()
    {
        // Dado Ana e Beto no Rock, e a Carla no Samba, os dois bares sem aceite
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        var betoPassword = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        var carlaPassword = await site.Factory.CreateStaffAsync("samba", "carla", "Carla");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", betoPassword);
        using var carla = await site.EnterAsync("carla", carlaPassword);

        // Quando ela manda sem a caixa e com a versão que não é a em vigor, então a página volta com o motivo
        await ShouldRefuseAsync(site, ana, Unchecked, ("versao", 1));
        await ShouldRefuseAsync(site, ana, Outdated, ("versao", 0), ("aceito", 1));
        await ShouldRefuseAsync(site, ana, Outdated, ("versao", "abc"), ("aceito", 1));

        // Quando manda certo, com o Samba e outro nome no formulário, então vale a sessão: o Rock, a Ana e a hora
        var accepted = NotAccepted with { AcceptedBy = "Ana", AcceptedAt = site.Factory.Time.GetUtcNow() };
        (await ana.SendAsync(Address, ("versao", 1), ("aceito", 1), ("venueId", samba.Id.Value), ("nome", "Outro"))).ShouldGoTo("/admin");
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(accepted);
        (await site.Factory.GetTermsAsync(samba.Id)).Should().Be(NotAccepted);

        // E o Beto entra direto, e aceitar de novo não troca nada
        site.Factory.Time.Advance(TimeSpan.FromMinutes(30));
        (await beto.OpenAsync()).ShouldBeOk();
        (await beto.SendAsync(Address, ("versao", 1), ("aceito", 1))).ShouldGoTo("/admin");
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(accepted);

        // E a página diz quem aceitou, na hora do bar, sem formulário
        var page = (await beto.GetAsync(Address)).ShouldBeOk();
        page.Text.Should().Contain("Antes de começar").And.Contain("Aceito por Ana em 01/01/2030, às 19h00.");
        page.Html.Should().NotContain("<form");

        // E o painel do Samba continua fechado
        (await carla.OpenAsync()).ShouldGoTo(Address);
        (await carla.GetAsync(Address)).ShouldBeOk().Text.Should().NotContain("Aceito por");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2")]
    [InlineData("-1")]
    [InlineData("99999999999999999999")]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Versao_que_falta_ou_que_nao_e_a_em_vigor_e_texto_velho(string? version)
    {
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        using var ana = await site.EnterAsync();

        (string, object)[] fields = version is null ? [("aceito", 1)] : [("versao", version), ("aceito", 1)];

        await ShouldRefuseAsync(site, ana, Outdated, fields);
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Formulario_vazio_ou_com_caractere_nulo_e_recusado_sem_gravar()
    {
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        using var ana = await site.EnterAsync();
        (string, object)[][] forms = [[], [("versao", "1\0"), ("aceito", 1)], [("versao", 1), ("aceito", "1\0")]];

        foreach (var fields in forms)
        {
            var page = await ana.SendAsync(Address, fields);
            page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            page.Text.Should().Contain("Antes de começar");
            (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(NotAccepted);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Envio_recusado_de_uma_aba_antiga_mostra_quem_ja_aceitou_e_nao_troca_o_aceite()
    {
        // Dado o Beto com os termos abertos desde antes de a Ana aceitar
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        var betoPassword = await site.Factory.CreateStaffAsync("rock", "beto", "Beto");
        using var ana = await site.EnterAsync();
        using var beto = await site.EnterAsync("beto", betoPassword);
        (await beto.GetAsync(Address)).ShouldBeOk().Html.Should().Contain("<form");
        var accepted = NotAccepted with { AcceptedBy = "Ana", AcceptedAt = site.Factory.Time.GetUtcNow() };
        (await ana.SendAsync(Address, ("versao", 1), ("aceito", 1))).ShouldGoTo("/admin");
        site.Factory.Time.Advance(TimeSpan.FromMinutes(30));

        // Quando ele manda com a versão velha, sem a caixa ou com os dois erros, então é recusado e vê o aceite da Ana
        (string, object)[][] forms = [[("versao", 0), ("aceito", 1)], [("versao", 1)], [("versao", 0)]];
        foreach (var fields in forms)
        {
            var page = await beto.SendAsync(Address, fields);
            page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
            page.Text.Should().Contain("Antes de começar").And.Contain("Aceito por Ana em 01/01/2030, às 19h00.");
            page.Html.Should().NotContain("<form");
            (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(accepted);
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("abc")]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Sem_a_caixa_e_com_versao_velha_a_pagina_diz_um_dos_dois_motivos_e_nada_e_gravado(string version)
    {
        await using var site = await AdminSite.OpenAsync(db, acceptTerms: false);
        using var ana = await site.EnterAsync();

        var page = await ana.SendAsync(Address, ("versao", version));

        // A seção 6 não diz qual dos dois motivos vem primeiro.
        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Text.Should().ContainAny(Unchecked, Outdated);
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(NotAccepted);
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Ajustes_tem_no_pe_o_link_dos_termos()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        var settings = await ana.OpenSettingsAsync();

        var link = TermsLink().Matches(settings.Html).Should().ContainSingle("a página tem o link \"Termos de uso\"").Subject;
        link.Index.Should().BeGreaterThan(settings.Html.IndexOf("Gerar senha nova", StringComparison.Ordinal), "ele fica no pé");
        (await ana.GetAsync(link.Groups["address"].Value)).ShouldBeOk().Text.Should().Contain("Aceito por Ana em 01/01/2030, às 19h00.");
    }

    // 422 com a página inteira, o motivo e o formulário pronto para tentar de novo.
    private static async Task ShouldRefuseAsync(AdminSite site, PanelClient panel, string message, params (string, object)[] fields)
    {
        var page = await panel.SendAsync(Address, fields);
        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Text.Should().Contain(message).And.Contain("Antes de começar");
        page.Text.Should().NotContain(message is Outdated ? Unchecked : Outdated);
        page.ValueOf("versao").Should().Be("1");
        page.Html.Should().Contain("</html>");
        (await site.Factory.GetTermsAsync(site.Rock.Id)).Should().Be(NotAccepted);
    }

    [GeneratedRegex(
        "<a\\b[^>]*\\bhref=\"(?<address>/admin/termos)\"[^>]*>\\s*Termos de uso\\s*</a>",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1_000)]
    private static partial Regex TermsLink();
}
