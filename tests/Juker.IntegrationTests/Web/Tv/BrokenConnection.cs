using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>
/// O módulo de verdade, com <c>ConnectTvAsync</c> quebrado enquanto o teste quiser, ou com algo que acontece depois de a TV
/// conectar e antes de ele responder. Esse recebe o cancelamento do pedido.
/// </summary>
internal sealed class BrokenConnection(IPlaybackModule inner, Func<bool> isBroken, Func<CancellationToken, Task> onConnected) : IPlaybackModule
{
    public async Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken)
    {
        if (isBroken())
        {
            throw new InvalidOperationException("A TV não conecta neste teste.");
        }

        var session = await inner.ConnectTvAsync(venue, cancellationToken);
        await onConnected(cancellationToken);
        return session;
    }

    public Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken) => inner.GetStatusAsync(venue, cancellationToken);

    public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken) => inner.SetPausedAsync(venue, paused, cancellationToken);

    public Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) => inner.SkipAsync(venue, requestId, cancellationToken);

    public Task DisconnectTvAsync(VenueId venue, CancellationToken cancellationToken) => inner.DisconnectTvAsync(venue, cancellationToken);

    public Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken) => inner.FindTvAsync(token, cancellationToken);
}
