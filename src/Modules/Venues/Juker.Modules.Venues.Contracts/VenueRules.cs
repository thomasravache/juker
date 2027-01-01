namespace Juker.Modules.Venues.Contracts;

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

    /// <summary>Buscas fora do catálogo por comanda em cada noite. Com 0, o bar não tem músicas de fora.</summary>
    public int ExternalSearchesPerComanda { get; init; } = 5;

    /// <summary>O voto que baixa o saldo de um pedido para menos este número, ou para menos que isso, o tira da fila. Com 0, ninguém sai.</summary>
    public int VotesToRemove { get; init; } = 5;

    /// <summary>Se o bar tem karaokê. Sem ele, o cliente não vê nem pede as versões karaokê; a TV e a fila não mudam.</summary>
    public bool Karaoke { get; init; } = true;

    /// <summary>Se o número está na faixa de comandas do bar.</summary>
    public bool AcceptsComanda(int comanda) => comanda >= ComandaMin && comanda <= ComandaMax;

    /// <summary>A noite do instante: a data local depois de descontar a virada.</summary>
    public DateOnly NightOf(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));
        return DateOnly.FromDateTime(local.DateTime - NightCutoff.ToTimeSpan());
    }

    /// <summary>O instante em que a noite deste instante acaba.</summary>
    public DateTimeOffset NightEndsAt(DateTimeOffset instant)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        var end = NightOf(instant).AddDays(1).ToDateTime(NightCutoff);
        return new DateTimeOffset(end, zone.GetUtcOffset(end));
    }
}
