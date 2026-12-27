using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;

namespace Juker.Modules.Queue.Domain;

/// <summary>
/// Um pedido, ou uma música da casa que começou, com os dados da música como estavam na hora. Espera, toca e acaba; a linha
/// fica guardada até a limpeza diária.
/// </summary>
internal sealed class SongRequest : ITenantScoped
{
    /// <summary>Por quanto tempo um pedido vale: depois disso ele não aparece mais, e a limpeza diária o apaga.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private SongRequest()
    {
    }

    private SongRequest(Guid id, VenueId venueId, MediaItem media, NightMoment moment)
    {
        Id = id;
        VenueId = venueId;
        Night = moment.Night;
        RequestedAt = moment.Now;
        MediaId = media.MediaId;
        Provider = media.Provider;
        ExternalId = media.ExternalId;
        Title = media.Title;
        Artist = media.Artist;
        Kind = media.Kind;
        Duration = media.Duration;
        Thumbnail = media.Thumbnail;
    }

    public Guid Id { get; private set; }

    /// <summary>Dado pelo banco, na ordem em que os pedidos foram gravados: dois podem ter o mesmo horário.</summary>
    public long Sequence { get; private set; }

    public VenueId VenueId { get; private set; }

    /// <summary>A noite em que nasceu. Mudar a hora da virada não a muda.</summary>
    public DateOnly Night { get; private set; }

    /// <summary>Nula na música da casa.</summary>
    public int? Comanda { get; private set; }

    /// <summary>O aparelho que pediu; nulo na música da casa.</summary>
    public Guid? DeviceId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid MediaId { get; private set; }

    public string Provider { get; private set; } = null!;

    public string ExternalId { get; private set; } = null!;

    public string Title { get; private set; } = null!;

    public string Artist { get; private set; } = null!;

    public MediaKind Kind { get; private set; }

    public TimeSpan Duration { get; private set; }

    public Uri? Thumbnail { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>A ordem em que os começos foram gravados, que não é a dos pedidos; nula em quem não começou.</summary>
    public long? StartOrder { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public FinishReason? FinishReason { get; private set; }

    /// <summary>Se foi o próprio cliente que tirou: aí o pedido não aparece no que acabou.</summary>
    public bool RemovedByGuest { get; private set; }

    /// <summary>O pedido de uma comanda, que entra na fila.</summary>
    public static SongRequest FromGuest(Guid id, GuestIdentity guest, MediaItem media, NightMoment moment) =>
        new(id, guest.Venue, media, moment) { Comanda = guest.Comanda, DeviceId = guest.DeviceId };

    /// <summary>Uma música da playlist da casa, que nunca espera: quem a cria a começa em seguida.</summary>
    public static SongRequest FromHouse(Guid id, VenueId venue, MediaItem media, NightMoment moment) => new(id, venue, media, moment);

    /// <summary>Se ainda espera nesta noite. O pedido de outra noite não espera mais, mesmo sem ter tocado.</summary>
    public bool IsWaiting(DateOnly night) => StartedAt is null && FinishedAt is null && Night == night;

    public void Start(NightMoment moment, long startOrder)
    {
        StartedAt = moment.Now;
        StartOrder = startOrder;
    }

    public void Finish(FinishReason reason, NightMoment moment)
    {
        FinishReason = reason;
        FinishedAt = moment.Now;
    }

    /// <summary>O próprio cliente tira o pedido dele.</summary>
    public void RemoveByGuest(NightMoment moment)
    {
        Finish(Contracts.FinishReason.Removed, moment);
        RemovedByGuest = true;
    }

    /// <summary>A música como estava na hora do pedido. Só se pede a que toca, e o que o catálogo muda depois não vale aqui.</summary>
    public MediaItem ToMedia() => new()
    {
        MediaId = MediaId,
        Provider = Provider,
        ExternalId = ExternalId,
        Title = Title,
        Artist = Artist,
        Kind = Kind,
        Duration = Duration,
        Thumbnail = Thumbnail,
        Playable = true,
    };

    /// <param name="position">1 é a próxima; 0 é a que toca.</param>
    /// <param name="waitAhead">Quanto falta para a vez dela, sem contar a que toca.</param>
    /// <param name="score">Os votos a favor menos os votos contra.</param>
    public QueueItem ToItem(int position, TimeSpan waitAhead, int score) => new()
    {
        RequestId = Id,
        Media = ToMedia(),
        Comanda = Comanda,
        DeviceId = DeviceId,
        RequestedAt = RequestedAt,
        StartedAt = StartedAt,
        Position = position,
        WaitAhead = waitAhead,
        Score = score,
    };

    public QueueItem ToPlayingItem(int score) => ToItem(position: 0, TimeSpan.Zero, score);
}
