using System.Security.Cryptography;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Guest;

/// <summary>Quem gostou de uma música a pede de novo, sem procurar outra vez.</summary>
[Trait("Category", "E2E")]
public sealed class MySongsTests(AspireAppFixture app, PlaywrightFixture playwright)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyz";
    private const string Song = "Evidências";
    private const string Placed = "Pedido feito! É a 1ª da fila.";
    private const int Height = 844;

    [Fact]
    [Trait("Spec", "SPEC-0041:E2E-01")]
    public async Task Pede_ouve_e_pede_de_novo_em_Minhas()
    {
        // Dado um bar que repete música depois de 5 min, sem playlist da casa, e a comanda 12 dentro dele
        var ct = TestContext.Current.CancellationToken;
        var slug = RandomNumberGenerator.GetString(Letters, 10);
        var artist = $"Banda {slug}";
        await CreateBarAsync(slug, artist);
        var tv = await app.Control.ConnectTvAsync(slug, ct);
        var code = (await tv.SyncAsync(new TvBeat(), ct)).Code;
        var page = await playwright.NewGuestPageAsync(BrowserKind.Chromium);
        var (entry, search, queue, mine) = (new EntryScreen(page), new SearchScreen(page), new QueueScreen(page), new MySongsScreen(page));
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{slug}"));
        await entry.FillAsync("12", code);
        await entry.EnterAsync();

        // Quando ela abre "Minhas" antes de pedir, a tela diz que não há nada
        await mine.OpenAsync();
        await Expect(mine.Title).ToBeVisibleAsync();
        await Expect(mine.Shown("Você ainda não pediu nada aqui.")).ToBeVisibleAsync();

        // E ela pede uma música, que toca até o fim
        await search.OpenAsync();
        await search.SearchAsync(artist);
        await search.RequestAsync(Song, artist);
        await Expect(queue.Shown(Placed)).ToBeVisibleAsync();
        var playing = (await tv.SyncAsync(new TvBeat(), ct)).Now;
        playing.Should().NotBeNull("a fila tem o pedido dela");
        playing.Title.Should().Be(Song);
        await app.Control.AdvanceClockAsync(TimeSpan.FromSeconds(5));
        (await tv.SyncAsync(new TvBeat(playing.RequestId, "ended"), ct)).Now.Should().BeNull();

        // Então a música está em "Minhas", e a tela cabe em qualquer celular
        await mine.OpenAsync();
        await Expect(mine.Songs).ToHaveCountAsync(1);
        await Expect(mine.Songs).ToContainTextAsync(artist);
        await Expect(mine.RequestAgainButton(Song)).ToBeVisibleAsync();
        await ShouldFitAsync(page, mine);

        // E pedir logo depois de tocar é recusado ali mesmo
        await mine.RequestAgainAsync(Song);
        await Expect(mine.Refusal).ToContainTextAsync("Essa música já passou pela TV há pouco. Tente de novo mais tarde.");
        await Expect(mine.Title).ToBeVisibleAsync();

        // E, 5 min depois, o mesmo botão pede
        await app.Control.AdvanceClockAsync(TimeSpan.FromMinutes(5));
        await mine.RequestAgainAsync(Song);
        await Expect(queue.Shown(Placed)).ToBeVisibleAsync();
    }

    private async Task CreateBarAsync(string slug, string artist)
    {
        var video = RandomNumberGenerator.GetString(Letters, 11);
        await RunAsync(["venue", "--slug", slug, "--name", $"Bar {slug}", "--comandas", "1-300", "--repeat-minutes", "5"]);
        await RunAsync(
            ["import-catalog", "--file", "-", "--venue", slug],
            $"titulo;artista;tipo;youtube;duracao;casa\n{Song};{artist};clipe;{video};3:00;");
    }

    private async Task RunAsync(string[] args, string input = "")
    {
        var result = await app.Control.RunAdminAsync(args, input);
        result.ExitCode.Should().Be(0, "o comando {0} prepara o bar. Erros: {1}", args[0], result.Error);
    }

    /// <summary>O axe não acha nada e, de 320 a 430 px, nada passa da largura e os três itens da navegação ficam lado a lado.</summary>
    private async Task ShouldFitAsync(IPage page, MySongsScreen screen)
    {
        await playwright.AssertNoA11yViolationsAsync(page);
        foreach (var width in new[] { 320, 390, 430 })
        {
            await page.SetViewportSizeAsync(width, Height);
            (await screen.OverflowAsync()).Should().BeLessThanOrEqualTo(0, "a tela cabe em {0} px", width);
            (await screen.TooSmallAsync()).Should().BeEmpty("em {0} px dá para tocar em tudo", width);
            await Expect(screen.Tabs).ToHaveTextAsync(["Buscar", "Fila", "Minhas"]);
            var tops = new List<float>();
            foreach (var tab in await screen.Tabs.AllAsync())
            {
                tops.Add((await tab.BoundingBoxAsync())!.Y);
            }

            tops.Distinct().Should().ContainSingle("os itens ficam lado a lado em {0} px", width);
        }

        await page.SetViewportSizeAsync(390, Height);
    }
}
