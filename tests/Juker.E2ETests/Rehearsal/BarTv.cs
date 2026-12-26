using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.E2ETests.Pages.Admin;
using Juker.E2ETests.Pages.Tv;
using Juker.E2ETests.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Juker.E2ETests.Rehearsal;

/// <summary>A TV do bar, com o player falso, e o que uma jornada confere e faz nela.</summary>
internal sealed partial class BarTv(TvTab tab)
{
    public const string House = TvScreen.HouseSong;

    public TvTab Tab => tab;

    public TvScreen Screen => tab.Screen;

    /// <summary>Conecta pela página, com usuário e senha. No fim do prazo a aba fecha.</summary>
    public static async Task<BarTv> ConnectAsync(IPage page, RehearsalBar bar, CancellationToken cancellationToken)
    {
        var tab = await TvTab.OpenAsync(page, cancellationToken);
        var connect = new ConnectTvPage(page);
        (await connect.OpenAsync(bar.HostUrl)).Should().Be(200);
        await connect.ConnectAsync(bar.UserName, bar.Password);
        return new BarTv(tab);
    }

    /// <summary>Os 4 números que a tela mostra.</summary>
    public async Task<string> ReadCodeAsync()
    {
        var code = "";
        await Waiting.UntilAsync("a TV mostra o código", async () =>
        {
            code = (await Screen.SeenAsync()).Select(text => Code().Match(text)).FirstOrDefault(match => match.Success)?.Groups["code"].Value ?? "";
            return code.Length > 0;
        }, describe: tab.Describe);
        return code;
    }

    /// <summary>A TV toca este vídeo e mostra o título, com quem pediu ou "Playlist da casa".</summary>
    public async Task ShouldPlayAsync(BarSong song, string who, double seconds = 10)
    {
        await tab.UntilPlayingAsync(song, seconds);
        await ShouldSayAsync(song.Title, who);
    }

    /// <summary>A TV toca uma destas, da casa, e o teste fica sabendo qual.</summary>
    public async Task<BarSong> ShouldPlayHouseAsync(IReadOnlyList<BarSong> house, double seconds = 10)
    {
        BarSong? playing = null;
        await Waiting.UntilAsync("a TV toca uma da casa", async () => (playing = await PlayingAsync(house)) is not null, seconds, tab.Describe);
        await ShouldSayAsync(playing!.Title, House);
        return playing;
    }

    /// <summary>Qual destas toca agora, ou nulo.</summary>
    public async Task<BarSong?> PlayingAsync(IReadOnlyList<BarSong> songs) => await tab.Player.GetStateAsync() is { IsPlaying: true } state
        ? songs.FirstOrDefault(song => string.Equals(song.VideoId, state.VideoId, StringComparison.Ordinal))
        : null;

    /// <summary>A faixa diz o título e, ao lado, de quem é a música.</summary>
    public Task ShouldSayAsync(string title, string who) => Waiting.UntilAsync(
        $"a TV mostra “{title}” e “{who}”",
        async () => await Screen.SeenAsync() is var seen && seen.Contains(title) && seen.Contains(who),
        describe: tab.Describe);

    /// <summary>Espera o player passar deste ponto do vídeo que toca.</summary>
    public Task UntilPositionAsync(BarSong song, double seconds) => Waiting.UntilAsync(
        $"{song.Title} chega a {seconds} s",
        async () => await tab.Player.GetStateAsync() is { IsPlaying: true } state
            && string.Equals(state.VideoId, song.VideoId, StringComparison.Ordinal) && state.Position >= seconds,
        seconds + 10,
        tab.Describe);

    /// <summary>
    /// Espera o Juker responder a uma batida mandada daqui em diante, e a TV fazer o que a resposta disse: a seguinte só sai depois.
    /// </summary>
    public Task UntilHeardAsync()
    {
        var (beats, answers) = (tab.Traffic.Beats.Count, tab.Traffic.Statuses.Count);
        return Waiting.UntilAsync(
            "o Juker responde à TV",
            () => Task.FromResult(tab.Traffic.Beats.Count >= beats + 2 && tab.Traffic.Statuses.Count > answers),
            describe: tab.Describe);
    }

    [GeneratedRegex(@"^Código (?<code>\d{4})$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1_000)]
    private static partial Regex Code();
}
