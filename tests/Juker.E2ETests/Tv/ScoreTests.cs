using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Guest;
using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using Xunit;

namespace Juker.E2ETests.Tv;

/// <summary>O salão vê na TV o saldo das próximas mudar.</summary>
[Trait("Category", "E2E")]
public sealed class ScoreTests(AspireAppFixture app, PlaywrightFixture browsers)
    : IClassFixture<AspireAppFixture>, IClassFixture<PlaywrightFixture>
{
    private const int TimeoutMilliseconds = 90_000;

    // A TV pergunta a cada 2 s.
    private const int NewsMilliseconds = 10_000;

    private readonly BarSong _playing = new(TvBar.Titled("Tocando"), FakePlayer.VideoId());
    private readonly BarSong _ofThree = new(TvBar.Titled("Da Três"), FakePlayer.VideoId());
    private readonly BarSong _ofSeven = new(TvBar.Titled("Da Sete"), FakePlayer.VideoId());
    private readonly BarSong _ofNine = new(TvBar.Titled("Da Nove"), FakePlayer.VideoId());

    [Fact(Timeout = TimeoutMilliseconds)]
    [Trait("Spec", "SPEC-0019:E2E-02")]
    public async Task O_voto_do_celular_muda_a_ordem_e_o_saldo_na_TV_sem_recarregar()
    {
        // Dado a TV com a música da 12 tocando e, a seguir, a da 3, a da 7 e a da 9, sem voto nenhum
        var bar = await TvBar.CreateAsync(app, _playing, _ofThree, _ofSeven, _ofNine);
        var tab = await TvTab.OpenAsync(await browsers.NewTvPageAsync(), TestContext.Current.CancellationToken);
        await bar.ConnectAsync(tab.Page);
        await bar.RequestAsync(12, _playing);
        await tab.UntilPlayingAsync(_playing);
        await bar.RequestAsync(3, _ofThree);
        await bar.RequestAsync(7, _ofSeven);
        await bar.RequestAsync(9, _ofNine);
        await ShouldBeNextAsync(tab, (_ofThree, 3, null), (_ofSeven, 7, null), (_ofNine, 9, null));

        // Quando a 12 entra pelo celular, curte a da 9 e não curte a da 3
        var queue = await EnterAsync(bar, comanda: 12, await ReadCodeAsync(tab));
        await Assertions.Expect(queue.LikeButton(_ofNine.Title)).ToBeVisibleAsync();
        await queue.LikeAsync(_ofNine.Title);
        await queue.DislikeAsync(_ofThree.Title);

        // Então a TV mostra a nova ordem, com o saldo ao lado de quem tem
        await ShouldBeNextAsync(tab, (_ofNine, 9, "+1"), (_ofSeven, 7, null), (_ofThree, 3, "−1"));
        tab.Traffic.Pages.Should().Be(2, "a conexão e a tela");
        tab.Traffic.Problems.Should().BeEmpty();
    }

    private static async Task ShouldBeNextAsync(TvTab tab, params (BarSong Song, int Comanda, string? Score)[] expected)
    {
        await Assertions.Expect(tab.Screen.Next).ToHaveTextAsync(
            expected.Select(next => Row(next.Song, next.Comanda, next.Score)), new() { UseInnerText = true, Timeout = NewsMilliseconds });

        // O polegar só aparece ao lado do saldo (SPEC-0049)
        for (var place = 0; place < expected.Length; place++)
        {
            await Assertions.Expect(TvScreen.IconsIn(tab.Screen.Next.Nth(place))).ToHaveCountAsync(expected[place].Score is null ? 0 : 1);
        }
    }

    // O título, a comanda e, ao lado dela, o saldo, sem a palavra "Votos"; sem saldo, nem o número.
    private static Regex Row(BarSong song, int comanda, string? score)
    {
        var votes = score is null ? "(?![\\s\\S]*[+−]\\d)" : $"[\\s\\S]*{Regex.Escape(score)}(?!\\d)";
        return new Regex(
            $"{Regex.Escape(song.Title)}[\\s\\S]*Comanda {comanda}(?!\\d)(?![\\s\\S]*Votos){votes}", RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    private static async Task<string> ReadCodeAsync(TvTab tab) => (await tab.Screen.SeenAsync())
        .Should().ContainSingle(text => Regex.IsMatch(text, "^Código [0-9]{4}$", RegexOptions.None, TimeSpan.FromSeconds(1))).Which[^4..];

    private async Task<QueueScreen> EnterAsync(TvBar bar, int comanda, string code)
    {
        var page = await browsers.NewGuestPageAsync(BrowserKind.Chromium);
        var entry = new EntryScreen(page);
        await entry.OpenAsync(new Uri(app.HostUrl, $"/b/{bar.Slug}"));
        await entry.FillAsync($"{comanda}", code);
        await entry.EnterAsync();
        var queue = new QueueScreen(page);
        await queue.OpenAsync();
        return queue;
    }
}
