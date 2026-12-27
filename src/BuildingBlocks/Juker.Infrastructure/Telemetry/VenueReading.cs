using Juker.SharedKernel;

namespace Juker.Infrastructure.Telemetry;

/// <summary>O que uma leitura encontrou num bar com TV conectada.</summary>
public sealed record VenueReading
{
    public required VenueId Venue { get; init; }

    public required string Name { get; init; }

    /// <summary>A hora da leitura.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>A noite de <see cref="At"/>, pelas regras do bar.</summary>
    public required DateOnly Night { get; init; }

    /// <summary>Se a TV está com sinal.</summary>
    public required bool Online { get; init; }

    /// <summary>A última batida; nula se a TV nunca falou.</summary>
    public DateTimeOffset? LastSeenAt { get; init; }

    /// <summary>Se a música está pausada.</summary>
    public required bool Paused { get; init; }

    public required bool AcceptingRequests { get; init; }

    /// <summary>A noite em que começou a música que toca; nula se nada toca.</summary>
    public DateOnly? SongNight { get; init; }

    public VenueTrouble? Trouble { get; init; }
}
