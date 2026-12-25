namespace Juker.Modules.Venues.Contracts;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Regras da noite de um bar.</summary>
public sealed record VenueRules
{
    public required int ComandaMin { get; init; }

    public required int ComandaMax { get; init; }

    /// <summary>Músicas esperando por comanda, somando os aparelhos dela.</summary>
    public int MaxPendingPerComanda { get; init; } = 3;

    public TimeSpan MaxVideoDuration { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Tempo até a mesma música poder ser pedida de novo.</summary>
    public TimeSpan RepeatWindow { get; init; } = TimeSpan.FromMinutes(60);

    /// <summary>Hora em que a noite vira.</summary>
    public TimeOnly NightCutoff { get; init; } = new(6, 0);

    public string TimeZoneId { get; init; } = "America/Sao_Paulo";

    /// <summary>Se o número está na faixa de comandas do bar.</summary>
    public bool AcceptsComanda(int comanda) => throw new NotImplementedException();

    /// <summary>A noite do instante: a data local depois de descontar a virada.</summary>
    public DateOnly NightOf(DateTimeOffset instant) => throw new NotImplementedException();

    /// <summary>O instante em que a noite deste instante acaba.</summary>
    public DateTimeOffset NightEndsAt(DateTimeOffset instant) => throw new NotImplementedException();
}
