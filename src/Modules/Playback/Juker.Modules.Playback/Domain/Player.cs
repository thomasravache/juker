using Juker.SharedKernel;

namespace Juker.Modules.Playback.Domain;

/// <summary>A TV de um bar: o código que vale e o que ficou guardado da última batida. Uma linha por bar.</summary>
internal sealed class Player : ITenantScoped
{
    private Player()
    {
    }

    public VenueId VenueId { get; private set; }

    /// <summary>O hash do código da TV conectada; nulo se não há nenhuma. O da anterior é substituído.</summary>
    public byte[]? TokenHash { get; private set; }

    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset? LastSeenAt { get; private set; }

    public BeatProblem? Problem { get; private set; }

    public DateTimeOffset? PausedAt { get; private set; }

    public Guid? PositionOf { get; private set; }

    public TimeSpan Position { get; private set; }

    public DateTimeOffset? StillSince { get; private set; }

    public int Failures { get; private set; }

    public Guid[] Suspects { get; private set; } = [];

    public DateTimeOffset? RetryAt { get; private set; }

    public void Connect(byte[] tokenHash, DateTimeOffset expiresAt)
    {
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
    }

    /// <summary>O código deixa de valer. A pausa e o ponto da música ficam para a próxima TV.</summary>
    public void Disconnect()
    {
        TokenHash = null;
        ExpiresAt = null;
    }

    public PlayerState ToState() => new()
    {
        LastSeenAt = LastSeenAt,
        Problem = Problem,
        PausedAt = PausedAt,
        PositionOf = PositionOf,
        Position = Position,
        StillSince = StillSince,
        Failures = Failures,
        Suspects = Suspects,
        RetryAt = RetryAt,
    };

    public void Keep(PlayerState state)
    {
        LastSeenAt = state.LastSeenAt;
        Problem = state.Problem;
        PausedAt = state.PausedAt;
        PositionOf = state.PositionOf;
        Position = state.Position;
        StillSince = state.StillSince;
        Failures = state.Failures;
        Suspects = [.. state.Suspects];
        RetryAt = state.RetryAt;
    }
}
