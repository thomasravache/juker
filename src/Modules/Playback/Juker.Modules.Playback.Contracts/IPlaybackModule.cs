using Juker.SharedKernel;

namespace Juker.Modules.Playback.Contracts;

/// <summary>A TV do bar: conexão, situação e controles.</summary>
public interface IPlaybackModule
{
    Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>Pausa ou continua. A pausa vale até a virada da noite.</summary>
    Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken);

    /// <summary>Pula a que toca e tira da pausa. Se requestId não é ela, nada muda.</summary>
    Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken);

    /// <summary>Conecta uma TV nova; a anterior deste bar deixa de valer.</summary>
    Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken);

    /// <summary>De que bar é a TV, ou null se o código não vale mais.</summary>
    Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken);
}
