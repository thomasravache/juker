using System.Globalization;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Web.Admin;

namespace Juker.Web.UnitTests.Admin;

/// <summary>Um bar de mentira às 22h de São Paulo (01:00 UTC), com a TV ligada, playlist da casa e nada tocando.</summary>
internal static class Bar
{
    public static readonly DateTimeOffset At = Utc("01:00");

    public static readonly PlayerStatus TvOn = new()
    {
        Connected = true,
        Online = true,
        LastSeenAt = At,
        Paused = false,
        Position = TimeSpan.Zero,
    };

    /// <summary>A TV conectada que parou de falar há 12 minutos.</summary>
    public static readonly PlayerStatus TvLost = TvOn with { Online = false, LastSeenAt = At.AddMinutes(-12) };

    public static readonly NowModel Quiet = new()
    {
        At = At,
        TimeZoneId = "America/Sao_Paulo",
        Address = "juker.exemplo",
        TvCode = "4821",
        Player = TvOn,
        Queue = new QueueSnapshot(null, [], AcceptingRequests: true),
        BlockedComandas = [],
        HasHousePlaylist = true,
    };

    /// <summary>Esta hora UTC de 2 de janeiro de 2030.</summary>
    public static DateTimeOffset Utc(string time) =>
        new(new DateOnly(2030, 1, 2), TimeOnly.Parse(time, CultureInfo.InvariantCulture), TimeSpan.Zero);

    public static NowModel Playing(this NowModel model, QueueItem now) => model with { Queue = model.Queue with { Now = now } };

    /// <summary>Com estes pedidos esperando, nesta ordem.</summary>
    public static NowModel Waiting(this NowModel model, params QueueItem[] next) =>
        model with { Queue = model.Queue with { Next = [.. next.Select((item, index) => item with { Position = index + 1 })] } };

    public static NowModel NotAccepting(this NowModel model) => model with { Queue = model.Queue with { AcceptingRequests = false } };

    public static NowModel Paused(this NowModel model, TimeSpan ago) =>
        model with { Player = model.Player with { Paused = true, PausedAt = model.At - ago } };

    public static NowModel WithTv(this NowModel model, PlayerStatus tv) => model with { Player = tv };

    /// <summary>O pedido de uma comanda, por um aparelho novo se o teste não diz qual.</summary>
    public static QueueItem Request(int comanda, string title, string time = "00:30", Guid? device = null) => House(title) with
    {
        Comanda = comanda,
        DeviceId = device ?? Guid.NewGuid(),
        RequestedAt = Utc(time),
    };

    /// <summary>Uma música da playlist da casa.</summary>
    public static QueueItem House(string title) => new()
    {
        RequestId = Guid.NewGuid(),
        Media = new MediaItem
        {
            MediaId = Guid.NewGuid(),
            Provider = "youtube",
            ExternalId = "abcDEF123_-",
            Title = title,
            Artist = $"Artista de {title}",
            Kind = MediaKind.Clip,
            Duration = TimeSpan.FromMinutes(3),
            Thumbnail = new Uri("https://i.ytimg.com/vi_webp/abcDEF123_-/mqdefault.webp"),
            Playable = true,
        },
        RequestedAt = Utc("00:30"),
        Position = 0,
        WaitAhead = TimeSpan.Zero,
    };
}
