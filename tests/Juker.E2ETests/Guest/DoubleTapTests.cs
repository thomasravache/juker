using System.Collections.Concurrent;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>
/// O segundo toque de um toque duplo chega quando a página seguinte já abriu, com outra coisa debaixo do dedo. No primeiro
/// segundo da página ele não pede, não tira e não sai; depois, vale. A busca vale sempre.
/// </summary>
[Trait("Category", "E2E")]
public sealed class DoubleTapTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    public static TheoryData<BrowserKind> Browsers => [BrowserKind.Chromium, BrowserKind.WebKit];

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0024:E2E-01")]
    public async Task O_toque_do_primeiro_segundo_nao_entra_nao_pede_e_nao_sai(BrowserKind browser)
    {
        // Dado a comanda e o código digitados, com o relógio da página parado
        var bar = await GuestBar.CreateAsync(app);
        var page = await playwright.NewGuestPageAsync(browser);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        var posts = PostsOf(page);
        await entry.OpenAsync(bar.Address);
        await page.StopClockAsync();
        await entry.FillAsync("12", bar.Code);

        // "Entrar" só vale um segundo depois
        var enter = await entry.EnterButton.CenterAsync();
        await page.TapAsync(enter);
        await Expect(entry.Title).ToBeVisibleAsync();
        posts.Should().BeEmpty();
        await page.WaitForFormsAsync();
        await page.TapAsync(enter);

        // O segundo toque em cima de "Pedir" não vale, e a busca vale na hora
        await page.TapAsync(await search.RequestButton(bar.Suggestion, bar.Artist).CenterAsync());
        await Expect(search.RequestButton(bar.Suggestion, bar.Artist)).ToBeEnabledAsync();
        await search.SearchAsync("evidencias");
        posts.Should().Equal($"/b/{bar.Slug}");
        var request = await search.RequestButton("Evidências", bar.Artist).CenterAsync();
        await page.WaitForFormsAsync();
        await page.TapAsync(request);
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();

        // Nem em cima de "Remover" ou de "Sair"
        await page.TapAsync(await queue.Button("Remover", queue.Mine).CenterAsync());
        await Expect(queue.Question).ToHaveCountAsync(0);
        var leave = await queue.Button("Sair").CenterAsync();
        await page.TapAsync(leave);
        await Expect(queue.Shown("1 de 3 esperando")).ToBeVisibleAsync();
        posts.Should().Equal($"/b/{bar.Slug}", $"/b/{bar.Slug}/pedidos");
        await page.WaitForFormsAsync();
        await page.TapAsync(leave);
        await Expect(entry.Title).ToBeVisibleAsync();
    }

    // Só no Chromium: o relógio é o de verdade, e o WebKit do Linux pode não dizer quando a página apareceu.
    [Fact]
    [Trait("Spec", "SPEC-0024:E2E-01")]
    public async Task No_sinal_ruim_dois_toques_em_Entrar_nao_pedem_musica()
    {
        // Dado o 4G ruim: a resposta de "Entrar" demora mais que o segundo da trava
        var bar = await GuestBar.CreateAsync(app);
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        var posts = PostsOf(page);
        await entry.OpenAsync(bar.Address, realClock: true);
        await entry.FillAsync("12", bar.Code);
        await page.WaitOnScreenAsync(milliseconds: 1_000);
        await page.RouteAsync($"**/b/{bar.Slug}", HoldAsync, new() { Times = 1 });
        await page.TapAsync(await entry.EnterButton.CenterAsync());

        // Quando o segundo toque cai em "Pedir" logo que a tela Buscar aparece
        var request = await search.RequestButton(bar.Suggestion, bar.Artist).CenterAsync();
        await page.WaitOnScreenAsync(milliseconds: 0);
        await page.TapAsync(request);

        // Então nada é pedido, e o toque de um segundo depois pede
        await Expect(search.RequestButton(bar.Suggestion, bar.Artist)).ToBeEnabledAsync();
        posts.Should().Equal($"/b/{bar.Slug}");
        await page.WaitOnScreenAsync(milliseconds: 1_000);
        await page.TapAsync(request);
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();

        // A demora é o sinal ruim, e não uma espera por alguma coisa.
        async Task HoldAsync(IRoute route)
        {
            await page.WaitForTimeoutAsync(1_500);
            await route.ContinueAsync();
        }
    }

    /// <summary>O endereço de cada POST que sair desta página, na ordem.</summary>
    private static ConcurrentQueue<string> PostsOf(IPage page)
    {
        var posts = new ConcurrentQueue<string>();
        page.Request += (_, request) =>
        {
            if (string.Equals(request.Method, "POST", StringComparison.Ordinal))
            {
                posts.Enqueue(new Uri(request.Url).AbsolutePath);
            }
        };
        return posts;
    }
}
