using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>O módulo de verdade, com <c>ConnectTvAsync</c> quebrado enquanto o teste quiser.</summary>
internal sealed class BrokenConnection(IPlaybackModule inner, Func<bool> isBroken) : IPlaybackModule
{
    public Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken) =>
        isBroken() ? throw new InvalidOperationException("A TV não conecta neste teste.") : inner.ConnectTvAsync(venue, cancellationToken);

    public Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken) => inner.GetStatusAsync(venue, cancellationToken);

    public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken) => inner.SetPausedAsync(venue, paused, cancellationToken);

    public Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) => inner.SkipAsync(venue, requestId, cancellationToken);

    public Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken) => inner.FindTvAsync(token, cancellationToken);
}
