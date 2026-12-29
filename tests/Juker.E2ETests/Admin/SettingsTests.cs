using AwesomeAssertions;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Guest;
using Juker.E2ETests.Pages.Tv;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>A Ana muda as regras da noite, a senha dela e a TV, sem chamar ninguém.</summary>
[Trait("Category", "E2E")]
public sealed class SettingsTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Artist = "Banda Juker";
    private const int TimeoutMilliseconds = 120_000;
    private const string Saved = "Ajustes salvos. Já estão valendo.";
    private const string Changed =
        "Outra pessoa mudou os ajustes enquanto você editava. Os campos já mostram o que vale agora: refaça a sua mudança e salve.";

    // O painel pergunta a cada 3 s, e a TV, a cada 2 s.
    private const float UntilNoticed = 20_000;

    [Fact]
    [Trait("Spec", "SPEC-0040:E2E-01")]
    public async Task Do_celular_ela_baixa_o_limite_e_o_pedido_seguinte_ja_e_recusado()
    {
        // Dado a Ana no celular e a comanda 12 com dois pedidos, na frente de uma terceira música
        var bar = await AdminBar.CreateAsync(app);
        await bar.RequestAsync(12, 1);
        await bar.RequestAsync(12, 2);
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var now = await SignInAsync(page, bar);
        await ShouldFitTheSmallestPhoneAsync(page, now);
        var phone = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var entry = new EntryScreen(phone);
        await entry.OpenAsync(new Uri(app.HostUrl, bar.Path));
        await entry.FillAsync("12", await now.ReadTvCodeAsync());
        await entry.EnterAsync();
        var search = new SearchScreen(phone);
        await search.SearchAsync(bar.P(3));
        await Expect(search.RequestButton(bar.P(3), Artist)).ToBeVisibleAsync();

        // Quando ela abre os ajustes, troca 3 por 2 e salva
        var settings = await now.OpenSettingsAsync();
        await Expect(settings.Title).ToBeVisibleAsync();
        await Expect(settings.MaxPending).ToHaveValueAsync("3");
        (await settings.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura da tela");
        (await settings.TooSmallAsync()).Should().BeEmpty();
        await playwright.AssertNoA11yViolationsAsync(page);
        await settings.MaxPending.FillAsync("2");
        await settings.SaveAsync();

        // Então a página confirma
        await Expect(settings.Shown(Saved)).ToBeVisibleAsync();
        await Expect(settings.MaxPending).ToHaveValueAsync("2");
        await playwright.AssertNoA11yViolationsAsync(page);

        // E o pedido seguinte da 12 é recusado no celular dela
        await search.RequestAsync(bar.P(3), Artist);
        await Expect(search.Shown("Sua comanda já tem 2 músicas esperando.")).ToBeVisibleAsync();
    }

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0040:E2E-02")]
    public async Task Do_tablet_ela_troca_a_senha_e_desconecta_a_TV_e_os_outros_aparelhos_saem_sozinhos()
    {
        // Dado o painel aberto no tablet e no celular, e a TV conectada
        var bar = await AdminBar.CreateAsync(app);
        var tablet = await SignInAsync(await playwright.NewAdminPageAsync(mobile: false), bar);
        var phonePage = await playwright.NewAdminPageAsync(mobile: true);
        await SignInAsync(phonePage, bar);
        var tv = await TvTab.OpenAsync(await playwright.NewTvPageAsync(), TestContext.Current.CancellationToken);
        var connect = new ConnectTvPage(tv.Page);
        await connect.OpenAsync(app.HostUrl);
        var screen = await connect.ConnectAsync(bar.UserName, bar.Password);
        await Expect(screen.Text(TvScreen.Credit)).ToBeVisibleAsync();

        // Quando ela gera a senha nova, conferindo a atual antes
        var settings = await tablet.OpenSettingsAsync();
        await settings.CurrentPassword.FillAsync(bar.Password);
        await Expect(settings.CurrentPassword).ToHaveAttributeAsync("type", "password");
        await settings.ShowPassword.CheckAsync();
        await Expect(settings.CurrentPassword).ToHaveAttributeAsync("type", "text");
        var password = await settings.ChangePasswordAsync(bar.Password);

        // Então o celular cai sozinho na tela de entrar, e a senha que o tablet mostrou o abre
        var signIn = new SignInScreen(phonePage);
        await Expect(signIn.Title).ToBeVisibleAsync(new() { Timeout = UntilNoticed });
        await signIn.FillAsync(bar.UserName, password);
        await signIn.EnterAsync();
        await Expect(new NowScreen(phonePage).Shown(bar.Name)).ToBeVisibleAsync();

        // E, quando ela desconecta a TV, a página da TV volta sozinha para o começo
        await settings.GoBackAsync();
        await settings.DisconnectTvAsync();
        await Expect(settings.Shown("TV desconectada.")).ToBeVisibleAsync();
        await Expect(settings.Shown("Nenhuma TV conectada.")).ToBeVisibleAsync();
        await Expect(connect.Heading).ToBeVisibleAsync(new() { Timeout = UntilNoticed });
    }

    [Fact]
    [Trait("Spec", "SPEC-0050:E2E-01")]
    public async Task Quem_salva_por_cima_de_outra_pessoa_ve_o_aviso_e_o_que_vale_agora_e_salva_de_novo()
    {
        // Dado os ajustes abertos no celular e no tablet, com o limite 3
        var bar = await AdminBar.CreateAsync(app);
        var phonePage = await playwright.NewAdminPageAsync(mobile: true);
        var phone = await (await SignInAsync(phonePage, bar)).OpenSettingsAsync();
        var tablet = await (await SignInAsync(await playwright.NewAdminPageAsync(mobile: false), bar)).OpenSettingsAsync();
        await Expect(phone.MaxPending).ToHaveValueAsync("3");

        // Quando o tablet salva o limite 2 e, depois, o celular salva outra coisa
        await tablet.MaxPending.FillAsync("2");
        await tablet.SaveAsync();
        await Expect(tablet.Shown(Saved)).ToBeVisibleAsync();
        await RepeatMinutes(phonePage).FillAsync("45");
        await phone.SaveAsync();

        // Então o celular mostra o aviso no alto, sem ninguém rolar a tela, e o que vale agora
        await Expect(phone.Shown(Changed)).ToBeInViewportAsync();
        await Expect(phone.Shown(Saved)).ToHaveCountAsync(0);
        await Expect(phone.MaxPending).ToHaveValueAsync("2");
        await Expect(RepeatMinutes(phonePage)).ToHaveValueAsync("60");
        (await phone.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura da tela");
        await playwright.AssertNoA11yViolationsAsync(phonePage);

        // E, refeita a mudança ali mesmo, o segundo envio vale, com o limite do tablet
        await RepeatMinutes(phonePage).FillAsync("45");
        await phone.SaveAsync();
        await Expect(phone.Shown(Saved)).ToBeVisibleAsync();
        await Expect(phone.MaxPending).ToHaveValueAsync("2");
        await Expect(RepeatMinutes(phonePage)).ToHaveValueAsync("45");
    }

    // O objeto de página fica fora do que a SPEC-0050 toca.
    private static ILocator RepeatMinutes(IPage page) =>
        page.GetByLabel("Minutos até a mesma música poder ser pedida de novo", new() { Exact = true });

    /// <summary>Em 320 px, as três ações do alto do painel aparecem inteiras, no tamanho do dedo e sem rolagem lateral.</summary>
    private static async Task ShouldFitTheSmallestPhoneAsync(IPage page, NowScreen now)
    {
        var usual = page.ViewportSize!;
        await page.SetViewportSizeAsync(320, 640);
        ILocator[] actions =
        [
            page.GetByRole(AriaRole.Link, new() { Name = "Resumo da noite", Exact = true }), now.SettingsLink, now.Button("Sair"),
        ];
        foreach (var action in actions)
        {
            await Expect(action).ToBeInViewportAsync(new() { Ratio = 1 });
        }

        (await now.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "nada passa da largura de 320 px");
        (await now.TooSmallAsync()).Should().BeEmpty();
        await page.SetViewportSizeAsync(usual.Width, usual.Height);
    }

    private async Task<NowScreen> SignInAsync(IPage page, AdminBar bar)
    {
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        var now = new NowScreen(page);
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();
        return now;
    }
}
