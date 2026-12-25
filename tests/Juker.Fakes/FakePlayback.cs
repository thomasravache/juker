using Juker.Modules.Playback.Contracts;
using Juker.SharedKernel;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Situação e conexão da TV em memória.</summary>
public sealed class FakePlayback : IPlaybackModule
{
    public Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken) => throw new NotImplementedException();
}
