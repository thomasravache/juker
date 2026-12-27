using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>Entrar no painel, sair dele e a tela de entrar.</summary>
[Trait("Category", "Integration")]
public sealed class SignInTests(PostgresFixture db)
{
    private const string SignIn = "/admin/entrar";
    private const string CookieName = "juker-equipe";

    // Tem um símbolo que o Juker nunca sorteia: não é a senha de ninguém.
    private const string WrongPassword = "0000-0000-0000-0000";

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Ana_entra_por_30_dias_e_depois_de_Sair_o_cookie_copiado_nao_vale_mais()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = site.Browser();

        // Quando ela digita a senha como a anotou, em maiúsculas e sem os hífens
        var typed = site.Password.ToUpperInvariant().Replace("-", "", StringComparison.Ordinal);
        using var entered = await ana.PostAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", typed));

        // Então vai para o painel, com o cookie da equipe por 30 dias
        (await PanelPage.ReadAsync(entered)).ShouldGoTo("/admin");
        var cookie = CookieOf(entered);
        cookie.Expires.Should().BeCloseTo(site.Factory.Time.GetUtcNow().AddDays(30), TimeSpan.FromSeconds(1));
        cookie.HttpOnly.Should().BeTrue();

        // E, já dentro, a tela de entrar leva ao painel
        ana.Http.UseSession(AccessPolicies.Staff, cookie.Value.ToString());
        (await ana.OpenAsync()).ShouldBeOk().Text.Should().Contain("Bar do Rock");
        (await ana.GetAsync(SignIn)).ShouldGoTo("/admin");

        // Quando ela sai, então o cookie some do navegador e o que alguém copiou antes não abre mais nada
        using var left = await ana.PostAsync("/admin/sair");
        (await PanelPage.ReadAsync(left)).ShouldGoTo(SignIn);
        CookieOf(left).Expires.Should().BeBefore(site.Factory.Time.GetUtcNow());
        (await ana.OpenAsync()).ShouldGoTo(SignIn);
        (await ana.GetAsync(SignIn)).ShouldBeOk();
        (await site.Factory.FindSessionAsync(cookie.Value.ToString())).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Sair_vale_mesmo_que_a_pessoa_feche_a_pagina_no_meio()
    {
        // Dado que a pessoa vai embora assim que o Juker começa a encerrar a sessão
        using var connection = new ConnectionStub();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter>(connection);
            var real = services.Last(service => service.ServiceType == typeof(IStaffAccounts));
            services.Replace(new ServiceDescriptor(
                typeof(IStaffAccounts),
                provider => new LeavingStaff((IStaffAccounts)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!), connection),
                real.Lifetime));
        }));
        var session = await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password);
        using var ana = site.Browser();
        ana.Http.UseSession(AccessPolicies.Staff, session.Token);

        (await ana.SendAsync("/admin/sair")).ShouldGoTo(SignIn);

        (await site.Factory.FindSessionAsync(session.Token)).Should().BeNull();
    }

    [Theory]
    [InlineData(AdminSite.UserName, WrongPassword)]
    [InlineData("ninguem", WrongPassword)]
    [InlineData("<b>\"ana\"</b>", WrongPassword)]
    [InlineData(AdminSite.UserName, "")]
    [InlineData("", "")]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Senha_errada_da_422_com_o_usuario_no_campo_e_sem_a_senha(string user, string password)
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var browser = site.Browser();

        using var response = await browser.PostAsync(SignIn, ("usuario", user), ("senha", password));

        var page = await PanelPage.ReadAsync(response);
        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Alerts().Should().Equal("Usuário ou senha inválidos.");
        (page.ValueOf("usuario") ?? "").Should().Be(user);
        page.ValueOf("senha").Should().BeEmpty();
        page.Html.Should().NotContain(WrongPassword).And.NotContain("<b>");
        response.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Formulario_sem_os_campos_tambem_e_so_uma_senha_errada()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var browser = site.Browser();

        var page = await browser.SendAsync(SignIn, ("outro", "x"));

        page.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        page.Alerts().Should().Equal("Usuário ou senha inválidos.");
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", "203.0.113.8")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:aaaa::9", "2001:db8:1:3::1")]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Da_sexta_tentativa_em_diante_nem_a_senha_certa_entra_por_aquela_rede(string first, string sameNetwork, string otherNetwork)
    {
        using var connection = new ConnectionStub { Address = IPAddress.Parse(first) };
        await using var site = await AdminSite.OpenAsync(
            db, factory => factory.ConfigureServices(services => services.AddSingleton<IStartupFilter>(connection)));
        using var browser = site.Browser();

        // Dado cinco senhas erradas
        for (var attempt = 0; attempt < 5; attempt++)
        {
            (await browser.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", WrongPassword)))
                .Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        // Quando a sexta traz a senha certa, da mesma rede, então ainda é recusada
        connection.Address = IPAddress.Parse(sameNetwork);
        using (var refused = await browser.PostAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", site.Password)))
        {
            var page = await PanelPage.ReadAsync(refused);
            page.Status.Should().Be(HttpStatusCode.TooManyRequests);
            page.Alerts().Should().Equal("Muitas tentativas. Tente em 15 minutos ou use os dados móveis.");
            page.ValueOf("usuario").Should().Be(AdminSite.UserName);
            page.ValueOf("senha").Should().BeEmpty();
            refused.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        }

        // E pelos dados móveis ela entra
        connection.Address = IPAddress.Parse(otherNetwork);
        (await browser.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", site.Password))).ShouldGoTo("/admin");
    }

    [Theory]
    [InlineData("juker@exemplo.com", "juker@exemplo.com")]
    [InlineData(null, "não configurado")]
    [InlineData("", "não configurado")]
    [Trait("Spec", "SPEC-0023:IT-01")]
    public async Task Tela_de_entrar_diz_com_quem_falar_tambem_depois_de_recusar(string? contact, string shown)
    {
        await using var site = await AdminSite.OpenAsync(db, factory =>
        {
            if (contact is not null)
            {
                factory.UseSetting("Juker:Contact", contact);
            }
        });
        using var browser = site.Browser();

        var page = (await browser.GetAsync(SignIn)).ShouldBeOk();
        var refused = await browser.SendAsync(SignIn, ("usuario", AdminSite.UserName), ("senha", WrongPassword));

        page.Text.Should().ContainAll("Juker", "Painel do bar", "Usuário", "Senha", "Mostrar senha", "Entrar");
        page.Alerts().Should().BeEmpty();
        page.Html.Should().Contain("autocomplete=\"username\"").And.Contain("autocomplete=\"current-password\"").And.Contain("type=\"password\"");
        foreach (var text in new[] { page.Text, refused.Text })
        {
            text.Should().Contain($"Esqueceu a senha? Fale com quem instalou o Juker: {shown}.");
        }
    }

    private static SetCookieHeaderValue CookieOf(HttpResponseMessage response) =>
        SetCookieHeaderValue.ParseList([.. response.Headers.GetValues(HeaderNames.SetCookie)])
            .Should().ContainSingle(cookie => cookie.Name.Equals(CookieName, StringComparison.Ordinal)).Subject;

    /// <summary>As contas de verdade, com a pessoa indo embora quando a sessão começa a ser encerrada.</summary>
    private sealed class LeavingStaff(IStaffAccounts inner, ConnectionStub connection) : IStaffAccounts
    {
        public Task<Result<StaffSession>> SignInAsync(string userName, string password, string network, CancellationToken cancellationToken) =>
            inner.SignInAsync(userName, password, network, cancellationToken);

        public Task<StaffIdentity?> FindSessionAsync(string token, CancellationToken cancellationToken) =>
            inner.FindSessionAsync(token, cancellationToken);

        public async Task SignOutAsync(string token, CancellationToken cancellationToken)
        {
            await connection.LeaveAsync();
            await inner.SignOutAsync(token, cancellationToken);
        }

        public Task<Result<string>> ChangePasswordAsync(
            StaffIdentity staff, string current, string keepToken, CancellationToken cancellationToken) =>
            inner.ChangePasswordAsync(staff, current, keepToken, cancellationToken);
    }
}
