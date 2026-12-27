using System.Globalization;
using Juker.Infrastructure.Telemetry;
using Juker.SharedKernel;

namespace Juker.BuildingBlocks.UnitTests.Telemetry;

/// <summary>
/// O Bar do Rock lido de 30 em 30 s, com a virada às 06:00. As horas são de São Paulo: do meio-dia em diante é dia 1º de
/// janeiro de 2030, e antes disso é o dia 2. Guarda cada mensagem com a hora da leitura que a gerou.
/// </summary>
internal sealed class BarNight
{
    private static readonly TimeSpan Step = TimeSpan.FromSeconds(30);
    private static readonly VenueId Rock = new(Guid.Parse("6c0f0c1e-8f0b-4c53-9d0e-0d5c5f0f7a01"));

    private readonly VenueAlerts _alerts = new();
    private readonly List<string> _sent = [];

    /// <summary>As mensagens, como em <c>22:05:00 TV do Bar do Rock sem sinal há 5 min.</c></summary>
    public IReadOnlyList<string> Sent => _sent;

    public static DateTimeOffset At(string hour)
    {
        var time = TimeOnly.Parse(hour, CultureInfo.InvariantCulture);
        var day = new DateOnly(2030, 1, time.Hour < 12 ? 2 : 1);
        return new DateTimeOffset(day, time, TimeSpan.FromHours(-3)).ToUniversalTime();
    }

    /// <summary>A noite do instante, com a virada às 06:00 de São Paulo.</summary>
    public static DateOnly NightOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime.AddHours(-9));

    /// <summary>A leitura de um bar em que tudo vai bem: TV com sinal e uma música desta noite tocando.</summary>
    public static VenueReading Fine(DateTimeOffset at) => new()
    {
        Venue = Rock,
        Name = "Bar do Rock",
        At = at,
        Night = NightOf(at),
        Online = true,
        LastSeenAt = at,
        Paused = false,
        AcceptingRequests = true,
        SongNight = NightOf(at),
    };

    /// <summary>TV com sinal e nada tocando.</summary>
    public static VenueReading Silent(VenueReading reading) => reading with { SongNight = null };

    /// <summary>TV com sinal e uma música que não sai.</summary>
    public static VenueReading NoSound(VenueReading reading) => reading with { Trouble = VenueTrouble.NoSound };

    /// <summary>TV com sinal e os vídeos falhando: entre uma tentativa e outra, nada toca.</summary>
    public static VenueReading Failing(VenueReading reading) => reading with { Trouble = VenueTrouble.VideosFailing, SongNight = null };

    /// <summary>TV que bateu pela última vez a esta hora; nula se nunca bateu.</summary>
    public static Func<VenueReading, VenueReading> QuietSince(string? hour) =>
        reading => reading with { Online = false, LastSeenAt = hour is null ? null : At(hour) };

    /// <summary>Uma leitura a esta hora; sem o estado, tudo vai bem.</summary>
    public BarNight Read(string hour, Func<VenueReading, VenueReading>? state = null) => Read(hour, hour, state);

    /// <summary>Leituras de 30 em 30 s, da primeira à última hora, com as duas.</summary>
    public BarNight Read(string from, string to, Func<VenueReading, VenueReading>? state = null)
    {
        for (var at = At(from); at <= At(to); at += Step)
        {
            var reading = Fine(at);
            foreach (var text in _alerts.Read(state?.Invoke(reading) ?? reading))
            {
                _sent.Add($"{at.ToOffset(TimeSpan.FromHours(-3)):HH:mm:ss} {text}");
            }
        }

        return this;
    }

    /// <summary>O bar sai da lista dos que têm TV conectada.</summary>
    public BarNight Disconnect()
    {
        _alerts.Keep([]);
        return this;
    }
}
