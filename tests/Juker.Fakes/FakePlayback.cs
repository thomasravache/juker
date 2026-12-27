#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0040): o membro novo do dublê chega com os testes dele
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Situação e conexão da TV em memória. A música que toca é a do <see cref="IQueueModule"/> registrado.</summary>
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
        await using var scope = scopes.CreateAsyncScope();
        var playing = (await scope.ServiceProvider.GetRequiredService<IQueueModule>().GetAsync(venue, cancellationToken)).Now;
        var now = time.GetUtcNow();
        lock (_lock)
        {
            var player = PlayerOf(venue);
            var online = IsOnline(player, now);
            var pausedAt = PausedTonight(player, rules, now);
            return new PlayerStatus
            {
                Connected = player.Session is not null && now < player.Session.ExpiresAt,
                Online = online,
                LastSeenAt = player.LastSeenAt,
                Paused = pausedAt is not null,
                PausedAt = pausedAt,

                // A posição contada antes de esta música começar era de outra.
                Position = player.LastSeenAt >= playing?.StartedAt ? player.Position : TimeSpan.Zero,
                Problem = online ? player.Problem : null,
            };
        }
    }

    public async Task SetPausedAsync(VenueId venue, bool paused, CancellationToken cancellationToken)
    {
        var rules = await scopes.GetRulesAsync(venue, cancellationToken);
        var now = time.GetUtcNow();
        lock (_lock)
        {
            var player = PlayerOf(venue);
            player.PausedAt = paused ? PausedTonight(player, rules, now) ?? now : null;
        }
    }

    public async Task SkipAsync(VenueId venue, Guid requestId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IQueueModule>();
        if (!await queue.FinishAsync(venue, requestId, FinishReason.Skipped, cancellationToken))
        {
            return;
        }

        bool ready;
        bool braked;
        lock (_lock)
        {
            var player = PlayerOf(venue);
            player.PausedAt = null;
            player.Position = TimeSpan.Zero;

            // A conta da posição parada recomeça com a música nova; o freio só solta quando uma música toca.
            if (player.Problem is PlayerProblem.NotAdvancing)
            {
                player.Problem = null;
            }

            braked = player.Problem is PlayerProblem.VideosFailing;

            // Só o que a TV informa a impede de tocar: vídeo falhando ou parado não segura a próxima.
            ready = IsOnline(player, time.GetUtcNow())
                && player.Problem is not (PlayerProblem.SoundBlocked or PlayerProblem.PlayerNotReady);
        }

        // Sem TV pronta para tocar, a próxima espera. Com o freio ligado, a da casa vem primeiro.
        if (ready)
        {
            await queue.StartAsync(venue, houseFirst: braked, cancellationToken);
        }
    }

    public Task<TvSession> ConnectTvAsync(VenueId venue, CancellationToken cancellationToken)
    {
        var session = new TvSession(new TvIdentity(venue), Guid.NewGuid().ToString("N"), time.GetUtcNow() + SessionLifetime);
        lock (_lock)
        {
            var player = PlayerOf(venue);
            player.Session = session;
            player.Problem = null;
        }

        return Task.FromResult(session);
    }

    public Task DisconnectTvAsync(VenueId venue, CancellationToken cancellationToken) => throw new NotImplementedException();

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

    private static bool IsOnline(Player player, DateTimeOffset now) => now - player.LastSeenAt <= OnlineWindow;

    // A pausa de outra noite não vale.
    private static DateTimeOffset? PausedTonight(Player player, VenueRules rules, DateTimeOffset now) =>
        player.PausedAt is { } pausedAt && rules.NightOf(pausedAt) == rules.NightOf(now) ? pausedAt : null;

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
