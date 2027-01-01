using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.Web.Guest;

namespace Juker.Web.UnitTests.Guest;

/// <summary>Uma noite de mentira no Bar do Rock, vista por um aparelho da comanda 12, com a TV ligada e nada tocando.</summary>
internal static class Night
{
    public const string VenueName = "Bar do Rock";

    /// <summary>O aparelho que vê a tela.</summary>
    public static readonly Guid Mine = Guid.Parse("0d1f6a52-7c1b-4e0e-9a55-3b7e6c2f9a10");

    /// <summary>Outro aparelho da mesma comanda.</summary>
    public static readonly Guid Friend = Guid.Parse("c4b8e2d7-15f3-4a6c-8d29-60a1f7be4d33");

    public static readonly VenueInfo Rock = new(new VenueId(Guid.Parse("5a1c7e90-3b2d-4f68-9c04-d7e6b81f2a35")), "rock", VenueName);

    public static readonly GuestModel Quiet = new()
    {
        Venue = Rock,
        Guest = new GuestIdentity(Rock.Id, new DateOnly(2030, 1, 1), 12, Mine),
        Rules = new VenueRules { ComandaMin = 1, ComandaMax = 300 },
        IsBlocked = false,
        Player = new PlayerStatus { Connected = true, Online = true, LastSeenAt = Utc("01:00"), Paused = false, Position = TimeSpan.Zero },
        Queue = new QueueSnapshot(null, [], AcceptingRequests: true),
    };

    /// <summary>Esta hora UTC de 2 de janeiro de 2030, que em São Paulo é três horas antes.</summary>
    public static DateTimeOffset Utc(string time) =>
        new(new DateOnly(2030, 1, 2), TimeOnly.Parse(time, CultureInfo.InvariantCulture), TimeSpan.Zero);

    /// <summary>Com esta música tocando, neste ponto dela.</summary>
    public static GuestModel Playing(this GuestModel model, QueueItem now, TimeSpan position = default) => model with
    {
        Player = model.Player with { Position = position },
        Queue = model.Queue with { Now = now with { Position = 0, WaitAhead = TimeSpan.Zero } },
    };

    /// <summary>Com estes pedidos esperando, nesta ordem: a posição e a espera de cada um saem dela.</summary>
    public static GuestModel Waiting(this GuestModel model, params QueueItem[] next)
    {
        var ahead = TimeSpan.Zero;
        List<QueueItem> placed = [];
        foreach (var item in next)
        {
            placed.Add(item with { Position = placed.Count + 1, WaitAhead = ahead });
            ahead += item.Media.Duration;
        }

        return model with { Queue = model.Queue with { Next = placed } };
    }

    public static GuestModel NotAccepting(this GuestModel model) => model with { Queue = model.Queue with { AcceptingRequests = false } };

    public static GuestModel Paused(this GuestModel model) =>
        model with { Player = model.Player with { Paused = true, PausedAt = Utc("00:57") } };

    public static GuestModel WithoutTv(this GuestModel model) => model with { Player = model.Player with { Online = false } };

    /// <summary>Num bar que desligou o karaokê (SPEC-0055).</summary>
    public static GuestModel WithoutKaraoke(this GuestModel model) => model with { Rules = model.Rules with { Karaoke = false } };

    /// <summary>Num bar que escolheu estes gêneros (SPEC-0057).</summary>
    public static GuestModel WithGenres(this GuestModel model, Genres genres) => model with { Rules = model.Rules with { Genres = genres } };

    public static GuestModel Blocked(this GuestModel model) => model with { IsBlocked = true };

    /// <summary>O pedido de uma comanda, por um aparelho novo se o teste não diz qual.</summary>
    public static QueueItem Request(int comanda, string title, double minutes = 3, Guid? device = null) => House(title, minutes) with
    {
        Comanda = comanda,
        DeviceId = device ?? Guid.NewGuid(),
    };

    /// <summary>Uma música da playlist da casa.</summary>
    public static QueueItem House(string title, double minutes = 3) => new()
    {
        RequestId = Guid.NewGuid(),
        Media = Song(title, minutes),
        RequestedAt = Utc("00:30"),
        Position = 0,
        WaitAhead = TimeSpan.Zero,
    };

    public static FinishedItem Finished(string title, FinishReason reason, string time = "00:50") =>
        new(Guid.NewGuid(), Song(title), reason, Utc(time));

    public static MediaItem Song(string title, double minutes = 3, MediaKind kind = MediaKind.Clip) => new()
    {
        MediaId = Guid.NewGuid(),
        Provider = "youtube",
        ExternalId = "abcDEF123_-",
        Title = title,
        Artist = $"Artista de {title}",
        Kind = kind,
        Duration = TimeSpan.FromMinutes(minutes),
        Thumbnail = new Uri("https://i.ytimg.com/vi_webp/abcDEF123_-/mqdefault.webp"),
        Playable = true,
    };
}
