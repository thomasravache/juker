using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>A noite de um cliente no celular: entrar, pedir, acompanhar, tirar o pedido e sair.</summary>
[Trait("Category", "E2E")]
public sealed class GuestNightTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int PhoneWidth = 390;
    private const int NarrowWidth = 320;
    private const int Height = 844;

    public static TheoryData<BrowserKind> Browsers => [BrowserKind.Chromium, BrowserKind.WebKit];

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0024:E2E-01")]
    public async Task Entra_com_o_codigo_pede_uma_musica_e_a_ve_tocar(BrowserKind browser)
    {
        // Dado um bar com a música da casa tocando
        var bar = await GuestBar.CreateAsync(app);
        var page = await playwright.NewGuestPageAsync(browser);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));

        // Quando o cliente lê o aviso de privacidade e entra com o código da TV
        await entry.OpenAsync(bar.Address);
        await Expect(entry.Shown(bar.Name)).ToBeVisibleAsync();
        await ShouldFitAsync(page, entry);
        var privacy = await entry.OpenPrivacyAsync();
        await Expect(privacy.Title).ToBeVisibleAsync();
        await ShouldFitAsync(page, privacy);
        await privacy.GoBackAsync();
        await Expect(entry.Title).ToBeVisibleAsync();
        await entry.FillAsync("12", bar.Code);
        await entry.EnterAsync();

        // E busca e pede
        await Expect(search.SongOf(bar.HouseTitle, bar.Artist)).ToContainTextAsync("Tocando agora");
        await search.SearchAsync("evidencias");
        await Expect(search.RequestButton("Evidências", bar.Artist)).ToBeVisibleAsync();
        await ShouldFitAsync(page, search);
        await search.RequestAsync("Evidências", bar.Artist);

        // Então ele vê o lugar do pedido e, com a TV falando, a previsão
        await Expect(queue.Shown("Pedido feito! É a 1ª da fila.")).ToBeVisibleAsync();
        await Expect(queue.Shown("1 de 3 esperando")).ToBeVisibleAsync();
        await Expect(queue.NowPlaying).ToContainTextAsync("Playlist da casa");
        await bar.SpeakAsync();
        await queue.WaitForNewsAsync();
        await Expect(queue.Shown("Deve tocar em cerca de")).ToBeVisibleAsync();
        await ShouldFitAsync(page, queue);
        (await queue.CoveredByNavigationAsync()).Should().Be(0, "a navegação fixa não cobre o fim da página");

        // E, quando a da casa acaba, a dele começa sem recarregar
        await bar.FinishSongAsync();
        await queue.WaitForNewsAsync();
        await Expect(queue.NowPlaying).ToContainTextAsync("Evidências");
        await Expect(queue.NowPlaying).ToContainTextAsync("Comanda 12");
        await Expect(queue.Shown("Pedido feito!")).ToHaveCountAsync(0);
        await queue.ShouldNotHaveReloadedAsync();
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0024:E2E-02")]
    public async Task Pelo_QR_Code_o_passe_sai_do_endereco_e_o_pedido_e_a_entrada_se_desfazem(BrowserKind browser)
    {
        // Dado um bar igual, e tudo o que a página pede e escreve anotado
        var pass = new string('A', 22);
        var bar = await GuestBar.CreateAsync(app);
        var page = await playwright.NewGuestPageAsync(browser);
        var (entry, search, queue) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page));
        var seen = new ConcurrentQueue<string>();
        page.Request += (_, request) => seen.Enqueue($"{new Uri(request.Url).PathAndQuery} {request.Headers.GetValueOrDefault("referer")}");
        page.Console += (_, message) => seen.Enqueue(message.Text);

        // Quando ele abre o endereço do QR Code, então o passe sai do endereço e entra no formulário
        await entry.OpenAsync(new Uri($"{bar.Address}#k={pass}"));
        await Expect(entry.PassRead).ToBeVisibleAsync();
        await Expect(entry.Code).ToHaveCountAsync(0);
        page.Url.Should().Be(bar.Address.ToString());

        // E continua nele quando a comanda está errada
        await entry.Comanda.FillAsync("301");
        await entry.EnterAsync();
        await Expect(entry.Shown("Comanda inválida.")).ToBeVisibleAsync();
        await Expect(entry.PassRead).ToBeVisibleAsync();
        await Expect(entry.Comanda).ToHaveValueAsync("301");

        // Quando ele prefere digitar, o campo volta vazio, e a entrada vale
        await entry.TypeCodeButton.ClickAsync();
        await Expect(entry.PassRead).ToHaveCountAsync(0);
        await Expect(entry.Code).ToHaveValueAsync("");
        await entry.FillAsync("12", bar.Code);
        await entry.EnterAsync();
        await search.SearchAsync(bar.Artist);
        await search.RequestAsync("Evidências", bar.Artist);
        await Expect(queue.Shown("1 de 3 esperando")).ToBeVisibleAsync();

        // E tirar o pedido pergunta antes
        await queue.AskToRemoveAsync("Evidências");
        await queue.CancelAsync();
        await Expect(queue.Shown("1 de 3 esperando")).ToBeVisibleAsync();
        await queue.AskToRemoveAsync("Evidências");
        await queue.ConfirmAsync();
        await Expect(queue.Shown("0 de 3 esperando")).ToBeVisibleAsync();

        // E "Sair" volta para a entrada, sem rastro do passe
        await queue.LeaveAsync();
        await Expect(entry.Title).ToBeVisibleAsync();
        await Expect(entry.PassRead).ToHaveCountAsync(0);
        seen.Should().NotBeEmpty().And.NotContain(text => text.Contains(pass, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Browsers))]
    [Trait("Spec", "SPEC-0024:E2E-02")]
    public async Task O_passe_sai_do_endereco_tambem_quando_chega_tarde_com_a_pagina_aberta_ou_ja_dentro_do_bar(BrowserKind browser)
    {
        // Dado o sinal ruim: quem leu o QR Code já digita, e o arquivo que lê o passe ainda não chegou
        var (first, second) = (new string('A', 22), new string('B', 22));
        var bar = await GuestBar.CreateAsync(app);
        var page = await playwright.NewGuestPageAsync(browser);
        var entry = new EntryScreen(page);
        var sent = new ConcurrentQueue<string?>();
        page.Request += (_, request) => sent.Enqueue(request.PostData);
        var arrival = new TaskCompletionSource();
        await entry.HoldPassScriptAsync(arrival.Task);
        await entry.OpenAsync(new Uri($"{bar.Address}#k={first}"), until: WaitUntilState.DOMContentLoaded);
        await entry.FillAsync("12", "99");
        await Expect(page).ToHaveURLAsync(new Regex("#k=", RegexOptions.None, TimeSpan.FromSeconds(1)));

        // Quando ele chega, então o passe toma o lugar do que foi digitado
        arrival.SetResult();
        await Expect(entry.PassRead).ToBeVisibleAsync();
        await Expect(entry.Code).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(bar.Address.ToString());

        // E, com outro QR Code lido na página aberta, é o passe dele que vai no envio
        await entry.TypeCodeButton.ClickAsync();
        await entry.Code.FillAsync("99");
        await entry.ReadQrCodeAsync(new Uri($"{bar.Address}#k={second}"));
        await Expect(entry.PassRead).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(bar.Address.ToString());
        await Expect(entry.Comanda).ToHaveValueAsync("12");
        await entry.EnterAsync();
        await Expect(entry.Shown("Código inválido ou vencido.")).ToBeVisibleAsync();
        sent.Should().ContainSingle(body => body != null).Which.Should().Be($"comanda=12&codigo={second}");

        // E quem já está dentro lê de novo e cai na fila, sem o passe
        await entry.FillAsync("12", bar.Code);
        await entry.EnterAsync();
        await Expect(page).ToHaveURLAsync($"{bar.Address}/buscar");
        await entry.ReadQrCodeAsync(new Uri($"{bar.Address}#k={first}"));
        await Expect(new QueueScreen(page).Shown("0 de 3 esperando")).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync($"{bar.Address}/fila");
    }

    /// <summary>O axe não acha nada, e a tela cabe também no celular mais estreito.</summary>
    private async Task ShouldFitAsync(IPage page, GuestScreen screen)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        (await screen.TooSmallAsync()).Should().BeEmpty();
        await page.SetViewportSizeAsync(NarrowWidth, Height);
        (await screen.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "{0} cabe em {1} px", page.Url, NarrowWidth);
        await page.SetViewportSizeAsync(PhoneWidth, Height);
    }
}
