using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Situação e conexão da TV em memória. Pular mexe na fila pelo <see cref="IQueueModule"/> registrado.</summary>
public sealed class FakePlayback(TimeProvider time, IServiceScopeFactory scopes) : IPlaybackModule
{
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(365);

    private readonly Lock _lock = new();
    private readonly Dictionary<VenueId, Player> _players = [];

    /// <summary>A TV do bar fala com o Juker agora: fica no ar por 15 segundos, com esta posição e este problema.</summary>
    public void Report(VenueId venue, TimeSpan position, PlayerProblem? problem = null)
    {
        lock (_lock)
        {
            var player = PlayerOf(venue);
            player.LastSeenAt = time.GetUtcNow();
            player.Position = position;
            player.Problem = problem;
        }
    }

    public async Task<PlayerStatus> GetStatusAsync(VenueId venue, CancellationToken cancellationToken)
    {
        var rules = await scopes.GetRulesAsync(venue, cancellationToken);
        var now = time.GetUtcNow();
        lock (_lock)
        {
            var player = PlayerOf(venue);
            var pausedAt = player.PausedAt is { } instant && rules.NightOf(instant) == rules.NightOf(now) ? player.PausedAt : null;
            return new PlayerStatus
            {
                Connected = player.Session is not null && now < player.Session.ExpiresAt,
                Online = now - player.LastSeenAt <= OnlineWindow,
                LastSeenAt = player.LastSeenAt,
                Paused = pausedAt is not null,
                PausedAt = pausedAt,
                Position = player.Position,
                Problem = player.Problem,
            };
        }
    }

    public Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            PlayerOf(venue).PausedAt = paused ? time.GetUtcNow() : null;
        }

        return Task.CompletedTask;
    }

    public async Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IQueueModule>();
        if (!await queue.FinishAsync(venue, requestId, FinishReason.Skipped, cancellationToken))
        {
            return;
        }

        lock (_lock)
        {
            var player = PlayerOf(venue);
            player.PausedAt = null;
            player.Position = TimeSpan.Zero;
        }
    }

    public Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken)
    {
        var session = new TvSession(new TvIdentity(venue), Guid.NewGuid().ToString("N"), time.GetUtcNow() + SessionLifetime);
        lock (_lock)
        {
            PlayerOf(venue).Session = session;
        }

        return Task.FromResult(session);
    }

    public Task<TvIdentity?> FindTvAsync(string token, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var session = _players.Values
                .Select(player => player.Session)
                .FirstOrDefault(session => string.Equals(session?.Token, token, StringComparison.Ordinal));
            return Task.FromResult(session is not null && time.GetUtcNow() < session.ExpiresAt ? session.Tv : null);
        }
    }

    private Player PlayerOf(VenueId venue)
    {
        if (!_players.TryGetValue(venue, out var player))
        {
            player = new Player();
            _players[venue] = player;
        }

        return player;
    }

    private sealed class Player
    {
        public TvSession? Session { get; set; }

        public DateTimeOffset? LastSeenAt { get; set; }

        public DateTimeOffset? PausedAt { get; set; }

        public TimeSpan Position { get; set; }

        public PlayerProblem? Problem { get; set; }
    }
}
