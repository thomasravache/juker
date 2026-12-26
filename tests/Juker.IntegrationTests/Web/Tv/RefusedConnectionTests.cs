using System.Net;
using System.Text;
using AwesomeAssertions;
using Juker.TestKit;
using Juker.TestKit.Access;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>Quem não pode trocar a TV do bar, e o texto de cada recusa.</summary>
[Trait("Category", "Integration")]
public sealed class RefusedConnectionTests(PostgresFixture db)
{
    private const string Invalid = "Usuário ou senha inválidos.";
    private const string TooMany = "Muitas tentativas. Espere 15 minutos e tente de novo.";

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Senha_errada_volta_ao_formulario_e_a_sexta_tentativa_espera_mesmo_com_a_senha_certa()
    {
        // Dado uma TV conectada
        await using var site = await TvSite.OpenAsync(db);
        var tv = await site.ConnectAsync();
        using var browser = site.Browser();

        // Quando a senha está errada cinco vezes, então volta o formulário com o texto
        for (var time = 1; time <= 5; time++)
        {
            using var refused = await browser.EnterAsync(TvSite.UserName, TvSite.WrongPassword);
            await refused.ShouldRefuseAsync(HttpStatusCode.UnprocessableEntity, Invalid, TvSite.UserName);
        }

        // E a sexta, com a senha certa, espera, com o texto da TV, que não tem dados móveis
        using (var blocked = await browser.EnterAsync(TvSite.UserName, site.Password))
        {
            await blocked.ShouldRefuseAsync(HttpStatusCode.TooManyRequests, TooMany, TvSite.UserName);
            (await blocked.ReadPageAsync()).Should().NotContain("dados móveis");
        }

        // E a TV do bar continua, e depois da espera a senha certa conecta
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();
        site.Factory.Time.Advance(TimeSpan.FromMinutes(16));
        using var accepted = await browser.EnterAsync(TvSite.UserName, site.Password);
        accepted.StatusCode.Should().Be(HttpStatusCode.SeeOther);
    }

    [Theory]
    [InlineData("usuario=ana", "ana")]
    [InlineData("senha=0000-0000-0000-0000", "")]
    [InlineData("usuario=&senha=", "")]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Formulario_sem_os_campos_e_como_senha_errada(string body, string userName)
    {
        await using var site = await TvSite.OpenAsync(db);
        var tv = await site.ConnectAsync();
        using var browser = site.Browser();
        using var form = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded");

        using var refused = await browser.PostAsync(new Uri("/tv/entrar", UriKind.Relative), form, TestContext.Current.CancellationToken);

        await refused.ShouldRefuseAsync(HttpStatusCode.UnprocessableEntity, Invalid, userName);
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Corpo_vazio_e_recusado_com_400_sem_conferir_senha_gravar_cookie_ou_trocar_a_TV()
    {
        await using var site = await TvSite.OpenAsync(db);
        var tv = await site.ConnectAsync();
        using var browser = site.Browser();
        using var form = new FormUrlEncodedContent([]);

        using var refused = await browser.PostAsync(new Uri("/tv/entrar", UriKind.Relative), form, TestContext.Current.CancellationToken);

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        refused.SetCookies().Select(cookie => cookie.Name.ToString()).Should().BeEmpty();
        site.Attempts.Should().BeEmpty();
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Usuario_com_HTML_volta_escrito_e_nao_vira_pagina()
    {
        await using var site = await TvSite.OpenAsync(db);
        using var browser = site.Browser();
        using var refused = await browser.EnterAsync("ana\"><b>oi</b>", TvSite.WrongPassword);
        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("ana").And.NotContain("<b>oi");
    }

    [Theory]
    [InlineData("http://192.168.0.10", null, "Abra esta página pelo endereço do Juker, não pelo número.")]
    [InlineData("http://127.0.0.1", null, "Abra esta página pelo endereço do Juker, não pelo número.")]
    [InlineData("https://[::1]", "https://juker.exemplo", "Abra juker.exemplo/tv. Pelo número, o YouTube não toca.")]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Por_numero_de_IP_a_senha_nem_e_conferida(string address, string? publicUrl, string text)
    {
        await using var site = await TvSite.OpenAsync(db, publicUrl);
        var tv = await site.ConnectAsync();
        using var browser = site.Browser(address).FromSite("same-origin", address);

        using var response = await browser.EnterAsync(TvSite.UserName, site.Password);

        await response.ShouldOnlySayAsync(HttpStatusCode.UnprocessableEntity, text);
        site.Attempts.Should().BeEmpty();
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();
    }

    [Theory]
    [InlineData("cross-site", "https://outro.exemplo")]
    [InlineData(null, "https://outro.exemplo")]
    [Trait("Spec", "SPEC-0021:IT-03")]
    public async Task Formulario_de_outro_site_nao_troca_a_TV_do_bar(string? secFetchSite, string origin)
    {
        await using var site = await TvSite.OpenAsync(db);
        var tv = await site.ConnectAsync();
        using var otherSite = site.Browser().FromSite(secFetchSite, origin);

        using var response = await otherSite.EnterAsync(TvSite.UserName, site.Password);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        response.SetCookies().Select(cookie => cookie.Name.ToString()).Should().BeEmpty();
        site.Attempts.Should().BeEmpty();
        (await site.BeatAsync(tv.Token)).Should().NotBeNull();

        // E do próprio site a rota existe e conecta
        using var ownSite = site.Browser().FromSite("same-origin", TvSite.Localhost);
        using var accepted = await ownSite.EnterAsync(TvSite.UserName, site.Password);
        accepted.StatusCode.Should().Be(HttpStatusCode.SeeOther);
    }
}
