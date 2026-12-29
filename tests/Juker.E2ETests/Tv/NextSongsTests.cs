using AwesomeAssertions;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>"A seguir" com tudo comprido, com o servidor respondendo o que o teste escreve (SPEC-0049, seção 3).</summary>
[Trait("Category", "E2E")]
public sealed class NextSongsTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 90_000;
    private const string Artist = "Mulher Banda";
    private const string Comanda = "Comanda 300";
    private const string Score = "+12";

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0049:E2E-01")]
    public async Task O_artista_e_o_saldo_aparecem_inteiros_e_as_tres_musicas_cabem()
    {
        // Dado a TV tocando, com três próximas de título longo, comanda 300 e saldo +12
        var bar = await TvBar.CreateAsync(app);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        await tab.Traffic.HoldAsync();
        await bar.ConnectAsync(tab.Page);
        await Waiting.UntilAsync("a primeira batida sai", () => Task.FromResult(tab.Traffic.Held > 0));
        var title = string.Concat(Enumerable.Repeat("Canção de Nome Comprido Demais ", 6)).TrimEnd();
        await tab.Traffic.AnswerAsync(AnswerWith([.. Enumerable.Range(1, 3).Select(place => new TvNextSong($"{place} {title}", Artist, 300, 12))]));
        await Assertions.Expect(tab.Screen.Next).ToHaveCountAsync(3);

        foreach (var (width, height) in new[] { (1920, 1080), (1280, 720) })
        {
            await tab.Page.SetViewportSizeAsync(width, height);

            // Então cada uma cabe na tela, com o artista, a comanda e o saldo inteiros
            foreach (var song in await tab.Screen.Next.AllAsync())
            {
                (await TvScreen.IsWholeAsync(song)).Should().BeTrue("as três músicas cabem em {0}×{1}", width, height);
                await ShouldShowAsync(song, Artist);
                await ShouldShowAsync(song, Comanda);
                await ShouldShowAsync(song, Score);

                // E o polegar vem antes do saldo, no lugar da palavra
                await Assertions.Expect(song).Not.ToContainTextAsync("Votos", new() { UseInnerText = true });
                var icon = TvScreen.IconsIn(song);
                await Assertions.Expect(icon).ToHaveCountAsync(1);
                (await TvScreen.IsWholeAsync(icon)).Should().BeTrue("o ícone aparece inteiro em {0}×{1}", width, height);
                var (iconBox, scoreBox) = (await icon.BoundingBoxAsync(), await song.GetByText(Score, new() { Exact = true }).BoundingBoxAsync());
                (iconBox!.X + iconBox.Width).Should().BeLessThanOrEqualTo(scoreBox!.X + 1);
            }

            async Task ShouldShowAsync(ILocator song, string text) =>
                (await TvScreen.IsWholeAsync(song.GetByText(text, new() { Exact = true })))
                    .Should().BeTrue("\"{0}\" aparece inteiro em {1}×{2}", text, width, height);
        }
    }

    private static TvAnswer AnswerWith(IReadOnlyList<TvNextSong> next) => new()
    {
        Venue = "Bar do Rock",
        Now = new TvSong(Guid.NewGuid(), "youtube", FakePlayer.VideoId(), "Evidências", "Chitãozinho & Xororó", "clip", 12, 0),
        Next = next,
        Paused = false,
        Accepting = true,
        RetryIn = null,
        Code = "4821",
        Address = "juker.exemplo/b/rock",
        QrUrl = "/api/v1/tv/qr.svg?v=9f2c01ab",
        Reserve = [],
        Version = "3b1f0c77a2d94e10",
    };
}
