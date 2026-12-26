using Juker.E2ETests.Pages.Tv;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Tv;

/// <summary>Uma aba do computador da TV, com o player falso e a conversa com o Juker anotada.</summary>
internal sealed class TvTab
{
    private TvTab(IPage page, FakePlayer player)
    {
        Page = page;
        Player = player;
        Traffic = new TvTraffic(page);
        Screen = new TvScreen(page);
    }

    public IPage Page { get; }

    public FakePlayer Player { get; }

    public TvTraffic Traffic { get; }

    public TvScreen Screen { get; }

    /// <summary>Uma aba em branco. No fim do prazo do teste ela fecha, e o que esperava por ela falha na hora.</summary>
    public static async Task<TvTab> OpenAsync(IPage page, CancellationToken cancellationToken, FakePlayerMode mode = FakePlayerMode.Ready)
    {
        cancellationToken.Register(() => _ = page.CloseAsync());
        return new TvTab(page, await FakePlayer.InstallAsync(page, mode));
    }

    public async Task<bool> IsPlayingAsync(BarSong song) =>
        await Player.GetStateAsync() is { IsPlaying: true } state && string.Equals(state.VideoId, song.VideoId, StringComparison.Ordinal);

    public Task UntilPlayingAsync(BarSong song, double seconds = 10) =>
        Waiting.UntilAsync($"{song.Title} toca", () => IsPlayingAsync(song), seconds, Describe);

    /// <summary>Espera a última batida mandada ser assim.</summary>
    public Task UntilBeatAsync(string what, Func<SentBeat, bool> matches) =>
        Waiting.UntilAsync(what, () => Task.FromResult(Traffic.Beats is [.., var last] && matches(last)), describe: Describe);

    public string Describe() => $"Últimas batidas: {string.Join(" | ", Traffic.Beats.TakeLast(4))}";
}
