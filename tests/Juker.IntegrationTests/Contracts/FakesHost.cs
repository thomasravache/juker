using Juker.Fakes;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Juker.IntegrationTests.Contracts;

/// <summary>
/// Host de teste com os oito dublês e dois bares de comandas 1–300 e virada às 06:00. O relógio começa em 2030-01-01
/// 12:00 UTC, que é 09:00 em São Paulo.
/// </summary>
internal sealed class FakesHost : IAsyncDisposable
{
    /// <summary>A noite em que o relógio começa.</summary>
    public static readonly DateOnly Night = new(2030, 1, 1);

    /// <summary>Quando ela acaba: 06:00 de 2 de janeiro em São Paulo.</summary>
    public static readonly DateTimeOffset NightEnd = new(2030, 1, 2, 9, 0, 0, TimeSpan.Zero);

    private readonly JukerApiFactory _factory;

    public FakesHost(PostgresFixture db)
    {
        _factory = new JukerApiFactory(db);
        _factory.ConfigureServices(services => services.AddJukerFakes());
        Venue = AddVenue();
        OtherVenue = AddVenue();
    }

    public VenueId Venue { get; }

    public VenueId OtherVenue { get; }

    public FakeTimeProvider Time => _factory.Time;

    public FakeVenues Venues => (FakeVenues)Get<IVenuesModule>();

    public FakeStaffAccounts Staff => (FakeStaffAccounts)Get<IStaffAccounts>();

    public FakeSessions Sessions => (FakeSessions)Get<ISessionsModule>();

    public FakeCatalog Catalog => (FakeCatalog)Get<ICatalogModule>();

    public FakeExternalCatalog Externals => (FakeExternalCatalog)Get<IExternalCatalog>();

    public FakePlayback Playback => (FakePlayback)Get<IPlaybackModule>();

    public IQueueModule Queue => Get<IQueueModule>();

    public IComandaBlocks Blocks => Get<IComandaBlocks>();

    public VenueId AddVenue()
    {
        var venue = new VenueId(Guid.NewGuid());
        Venues.Add(new VenueInfo(venue, $"bar-{venue.Value:N}", "Bar de Teste"), new VenueRules { ComandaMin = 1, ComandaMax = 300 });
        return venue;
    }

    public GuestIdentity Guest(int comanda, VenueId? venue = null) => new(venue ?? Venue, Night, comanda, Guid.NewGuid());

    /// <summary>Acrescenta ao catálogo uma música para cada título.</summary>
    public MediaItem[] AddSongs(params string[] titles) => [.. titles.Select(title => AddSong(title))];

    public MediaItem AddSong(string title, MediaKind kind = MediaKind.Clip)
    {
        var media = NewSong(title, kind);
        Catalog.Add(media);
        return media;
    }

    /// <summary>Acrescenta ao catálogo uma música com estes gêneros.</summary>
    public MediaItem AddSong(string title, Genres genres)
    {
        var media = NewSong(title, MediaKind.Clip);
        Catalog.Add(media, genres);
        return media;
    }

    /// <summary>Acrescenta uma música que veio de fora do catálogo.</summary>
    public MediaItem AddExternalSong(string title)
    {
        var media = NewSong(title, MediaKind.Other);
        Catalog.AddExternal(media);
        return media;
    }

    /// <summary>Uma música que toca e que ninguém acrescentou.</summary>
    public static MediaItem NewSong(string title, MediaKind kind) => new()
    {
        MediaId = Guid.NewGuid(),
        Provider = "youtube",
        ExternalId = $"video-{title}",
        Title = title,
        Artist = "Artista de Teste",
        Kind = kind,
        Duration = TimeSpan.FromMinutes(3),
        Playable = true,
    };

    /// <summary>Pede a música e devolve o pedido aceito.</summary>
    public async Task<QueueItem> RequestAsync(GuestIdentity guest, MediaItem media, CancellationToken cancellationToken) =>
        (await Queue.AddAsync(guest, media.MediaId, cancellationToken)).Value;

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private T Get<T>()
        where T : notnull => _factory.Services.GetRequiredService<T>();
}
