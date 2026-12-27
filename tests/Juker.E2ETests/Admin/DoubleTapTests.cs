using Juker.E2ETests.Pages.Admin;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Admin;

/// <summary>
/// O segundo toque chega quando a página seguinte já abriu, com outra coisa debaixo do dedo. No primeiro segundo da página ele
/// não vale; depois, vale.
/// </summary>
[Trait("Category", "E2E")]
public sealed class DoubleTapTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task Dois_toques_em_Pular_pulam_uma_musica_so_e_um_segundo_depois_o_toque_vale()
    {
        var (bar, page) = await OpenAsync();
        var now = new NowScreen(page);
        await RequestAsync(bar, page, songs: 3);

        var skip = await now.Button("Pular").CenterAsync();
        await DoubleTapAsync(page, skip);
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(1));

        await page.WaitForFormsAsync();
        await page.TapAsync(skip);
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(2));
        await Expect(now.Waiting).ToContainTextAsync([bar.P(3)]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task Dois_toques_em_Remover_tiram_um_pedido_so_e_nao_pausam_a_musica()
    {
        var (bar, page) = await OpenAsync();
        var now = new NowScreen(page);
        await RequestAsync(bar, page, songs: 8);

        // Na 1ª, a 2ª sobe para o lugar dela
        var first = now.Button("Remover", now.RowOf(bar.P(1)));
        await first.ScrollIntoViewIfNeededAsync();
        await DoubleTapAsync(page, await first.CenterAsync());
        await Expect(now.Waiting).ToContainTextAsync([.. Enumerable.Range(2, 7).Select(bar.P)]);

        // Na 5ª, com a fila rolada até o botão ficar onde "Pausar" fica no alto da página
        await page.ReloadAsync();
        await page.WaitForFormsAsync();
        await page.EvaluateAsync("() => scrollTo(0, 0)");
        var pause = await now.Button("Pausar").CenterAsync();
        var middle = now.Button("Remover", now.RowOf(bar.P(5)));
        double distance = (await middle.CenterAsync()).Y - pause.Y; // Um float chega ao navegador como nada.
        await page.EvaluateAsync("distance => scrollBy(0, distance)", distance);
        await DoubleTapAsync(page, await middle.CenterAsync());
        await Expect(now.Waiting).ToContainTextAsync([bar.P(2), bar.P(3), bar.P(4), bar.P(6), bar.P(7), bar.P(8)]);
        await Expect(now.Button("Pausar")).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task Entrar_e_sair_tambem_so_valem_um_segundo_depois_de_a_pagina_abrir()
    {
        var bar = await CreateAcceptedAsync();
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var signIn = new SignInScreen(page);
        var now = new NowScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await page.StopClockAsync();
        await signIn.FillAsync(bar.UserName, bar.Password);
        var enter = await signIn.EnterButton.CenterAsync();

        await page.TapAsync(enter);
        await Expect(signIn.Title).ToBeVisibleAsync();
        await page.WaitForFormsAsync();
        await page.TapAsync(enter);
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();

        var leave = await now.Button("Sair").CenterAsync();
        await page.TapAsync(leave);
        await Expect(now.Shown(bar.Name)).ToBeVisibleAsync();
        await page.WaitForFormsAsync();
        await page.TapAsync(leave);
        await Expect(signIn.Title).ToBeVisibleAsync();
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task No_sinal_ruim_o_segundo_conta_de_quando_a_pagina_aparece_na_tela()
    {
        var (bar, page) = await OpenOnBadSignalAsync();
        var now = new NowScreen(page);
        var skip = await now.Button("Pular").CenterAsync();

        // Quando o segundo toque chega logo que a página nova aparece
        await bar.SpeakAsync();
        await page.TapAsync(skip);
        await page.WaitOnScreenAsync(milliseconds: 0);
        await page.TapAsync(skip);

        // Então ele não pula outra música, e o toque de um segundo depois pula
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(1));
        await page.WaitOnScreenAsync(milliseconds: 1_000);
        await bar.SpeakAsync();
        await page.TapAsync(skip);
        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(2));
    }

    [Fact]
    [Trait("Spec", "SPEC-0023:E2E-01")]
    public async Task No_sinal_ruim_o_toque_duplo_nao_vale_antes_de_o_navegador_registrar_a_pagina()
    {
        var (bar, page) = await OpenOnBadSignalAsync();
        var now = new NowScreen(page);
        var skip = await now.Button("Pular").CenterAsync();

        // Dado que a página nova já está na tela, e o navegador ainda não diz desde quando
        await page.AddInitScriptAsync("performance.getEntriesByName = () => [];");
        await bar.SpeakAsync();
        await page.TapAsync(skip);
        await Expect(now.Button("Pular")).ToBeVisibleAsync();
        await page.TapAsync(skip);

        await Expect(now.NowPlaying).ToContainTextAsync(bar.P(1));
    }

    /// <summary>
    /// Com o relógio de verdade, a Ana entrou pelo celular, com duas músicas na fila e os botões já valendo. A resposta do primeiro
    /// "Pular" vai demorar mais que o segundo da trava.
    /// </summary>
    private async Task<(AdminBar Bar, IPage Page)> OpenOnBadSignalAsync()
    {
        var bar = await CreateAcceptedAsync();
        await bar.SpeakAsync();
        await bar.RequestAsync(7, 1);
        await bar.RequestAsync(12, 2);
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl, realClock: true);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await page.WaitOnScreenAsync(milliseconds: 1_000);
        await signIn.EnterButton.ClickAsync();
        await Expect(new NowScreen(page).Waiting).ToHaveCountAsync(2);
        await page.RouteAsync("**/admin/pular", HoldAsync, new() { Times = 1 });
        await page.WaitOnScreenAsync(milliseconds: 1_000);
        return (bar, page);

        // A demora é o sinal ruim, e não uma espera por alguma coisa.
        async Task HoldAsync(IRoute route)
        {
            await page.WaitForTimeoutAsync(1_500);
            await route.ContinueAsync();
        }
    }

    /// <summary>
    /// Um bar que já aceitou os termos de uso, noutro navegador: o toque em "Entrar" leva direto ao painel, também com o relógio de
    /// verdade.
    /// </summary>
    private async Task<AdminBar> CreateAcceptedAsync()
    {
        var bar = await AdminBar.CreateAsync(app);
        var page = await playwright.NewAdminPageAsync(mobile: false);
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        await Expect(new NowScreen(page).Shown(bar.Name)).ToBeVisibleAsync();
        await page.CloseAsync();
        return bar;
    }

    /// <summary>A Ana entrou pelo celular, e a TV do bar está ligada.</summary>
    private async Task<(AdminBar Bar, IPage Page)> OpenAsync()
    {
        var bar = await AdminBar.CreateAsync(app);
        var page = await playwright.NewAdminPageAsync(mobile: true);
        var signIn = new SignInScreen(page);
        await signIn.OpenAsync(app.HostUrl);
        await signIn.FillAsync(bar.UserName, bar.Password);
        await signIn.EnterAsync();
        await Expect(new NowScreen(page).Shown(bar.Name)).ToBeVisibleAsync();
        await bar.SpeakAsync();
        return (bar, page);
    }

    /// <summary>Cada comanda pede uma música, e a tela mostra todas, parada e já valendo.</summary>
    private static async Task RequestAsync(AdminBar bar, IPage page, int songs)
    {
        for (var number = 1; number <= songs; number++)
        {
            await bar.RequestAsync(comanda: number, number);
        }

        await page.StopClockAsync();
        await Expect(new NowScreen(page).Waiting).ToHaveCountAsync(songs);
        await page.WaitForFormsAsync();
    }

    /// <summary>Dois toques no mesmo ponto, o segundo assim que a página nova abre.</summary>
    private static async Task DoubleTapAsync(IPage page, (float X, float Y) point)
    {
        await page.TapAsync(point);
        await page.TapAsync(point);
    }
}
