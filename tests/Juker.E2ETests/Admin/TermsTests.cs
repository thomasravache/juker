using AwesomeAssertions;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Tv;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>Na primeira vez que o painel abre, a Ana aceita os termos de uso em nome do bar (SPEC-0047).</summary>
[Trait("Category", "E2E")]
public sealed class TermsTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 120_000;

    /// <summary>Folga para a pergunta que o painel aberto faz sozinho a cada 3 s.</summary>
    private const int UntilPanelAsks = 15_000;

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0047:E2E-01")]
    public async Task Ana_aceita_no_celular_o_Beto_entra_direto_no_tablet_e_a_TV_nao_para()
    {
        // Dado um bar novo, sem aceite, com a TV tocando
        var bar = await AdminBar.CreateAsync(app);
        var beto = await bar.AddStaffAsync("Beto");
        var song = new BarSong(TvBar.Titled("Evidências"), FakePlayer.VideoId());
        await bar.AddSongsAsync((song.Title, song.VideoId));
        await bar.RequestAsync(12, song.Title);
        var tv = await TvTab.OpenAsync(await playwright.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var connect = new ConnectTvPage(tv.Page);
        await connect.OpenAsync(app.HostUrl);
        await connect.ConnectAsync(bar.UserName, bar.Password);
        await tv.UntilPlayingAsync(song);
        await WatchAsync(tv.Page);

        // Quando a Ana entra no celular, então vê os termos, e não o painel
        var phone = await playwright.NewAdminPageAsync(mobile: true);
        var terms = await SignInAsync(phone, bar.UserName, bar.Password);
        await Expect(terms.Title).ToBeVisibleAsync();
        await ShouldFitAsync(phone, terms);

        // Quando ela não marca a caixa, então a página diz o que falta
        await terms.SubmitAsync();
        await Expect(terms.Shown("Marque a caixa para continuar.")).ToBeVisibleAsync();
        await Expect(terms.Agree).Not.ToBeCheckedAsync();
        await ShouldFitAsync(phone, terms);

        // Quando marca, então chega ao painel
        await terms.AcceptAsync();
        await Expect(new NowScreen(phone).Shown(bar.Name)).ToBeVisibleAsync();
        await Expect(new NowScreen(phone).NowPlaying).ToContainTextAsync(song.Title);

        // E o Beto, no tablet, entra direto
        var tablet = await playwright.NewAdminPageAsync(mobile: false);
        var skipped = await SignInAsync(tablet, beto.UserName, beto.Password);
        await Expect(new NowScreen(tablet).Shown(bar.Name)).ToBeVisibleAsync();
        await Expect(skipped.Title).ToHaveCountAsync(0);

        // E lá os termos, que ele abre pelo pé de Ajustes, dizem quem aceitou
        await new NowScreen(tablet).OpenSettingsAsync();
        await tablet.GetByRole(AriaRole.Link, new() { Name = "Termos de uso", Exact = true }).ClickAsync();
        await Expect(skipped.Title).ToBeVisibleAsync();
        await Expect(skipped.Shown("Aceito por Ana em")).ToBeVisibleAsync();
        await ShouldFitAsync(tablet, skipped);

        // Quando o painel aberto no celular passa a ser o de um bar sem aceite, então a página inteira vai para os termos
        await LoseAcceptanceAsync(phone);
        await ShouldLeaveForTermsAsync(phone, terms, bar.Name);

        // E a TV não parou em nenhum momento
        (await tv.Page.EvaluateAsync<string[]>("() => window.__paradas ?? ['a página recarregou']")).Should().BeEmpty();
        (await tv.IsPlayingAsync(song)).Should().BeTrue();
        (await tv.Player.GetLoadsAsync()).Should().Equal(song.VideoId);
    }

    /// <summary>Entra e para na página que vier, sem aceitar os termos.</summary>
    private async Task<TermsScreen> SignInAsync(IPage page, string userName, string password)
    {
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(userName, password);
        await signIn.SubmitAsync();
        return new TermsScreen(page);
    }

    /// <summary>
    /// Troca a sessão do painel aberto pela de um bar novo, que não aceitou os termos, sem mexer na página. Nenhuma tela desfaz um
    /// aceite; para o painel aberto dá no mesmo: a próxima pergunta dele já encontra a trava.
    /// </summary>
    private async Task LoseAcceptanceAsync(IPage panel)
    {
        var other = await AdminBar.CreateAsync(app);
        var page = await playwright.NewAdminPageAsync(mobile: true);
        await Expect((await SignInAsync(page, other.UserName, other.Password)).Title).ToBeVisibleAsync();
        var session = await page.Context.CookiesAsync();
        await panel.Context.AddCookiesAsync(session.Select(cookie => new Cookie
        {
            Name = cookie.Name,
            Value = cookie.Value,
            Domain = cookie.Domain,
            Path = cookie.Path,
            Expires = cookie.Expires,
            HttpOnly = cookie.HttpOnly,
            Secure = cookie.Secure,
            SameSite = cookie.SameSite,
        }));
    }

    /// <summary>Sozinho, o painel aberto dá lugar à página dos termos, e nada dele sobra em volta dela.</summary>
    private async Task ShouldLeaveForTermsAsync(IPage panel, TermsScreen terms, string barName)
    {
        await Expect(panel).ToHaveURLAsync(new Uri(app.HostUrl, "/admin/termos").ToString(), new() { Timeout = UntilPanelAsks });
        await Expect(terms.Title).ToBeVisibleAsync();
        await Expect(terms.AcceptButton).ToBeVisibleAsync();
        await Expect(panel.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveCountAsync(1);
        await Expect(panel.Locator("[data-live]")).ToHaveCountAsync(0);
        await Expect(new NowScreen(panel).Shown(barName)).ToHaveCountAsync(0);
    }

    private async Task ShouldFitAsync(IPage page, TermsScreen terms)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        (await terms.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura da tela");
        (await terms.TooSmallAsync()).Should().BeEmpty();
    }

    /// <summary>Anota, daqui em diante, toda vez que o player da TV não está tocando.</summary>
    private static async Task WatchAsync(IPage tv) => await tv.EvaluateAsync(
        """
        () => {
          window.__paradas = [];
          setInterval(() => {
            const state = window.fakePlayer?.state()?.state;
            if (state !== 1) {
              window.__paradas.push(`${state}`);
            }
          }, 50);
        }
        """);
}
