using System.Globalization;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>
/// O módulo Playback de verdade no host de teste, com os dublês de bares, código da TV, catálogo e fila, e os bares
/// <c>rock</c> e <c>samba</c>. A TV fala por HTTP; as outras chamadas usam o próprio escopo de DI, como uma requisição. Horas
/// são de São Paulo, a partir de 1º de janeiro de 2030 às 09:00.
/// </summary>
internal sealed class PlaybackHost : IAsyncDisposable
{
    private readonly PlaybackHost? _original;

    /// <param name="db">O Postgres da execução.</param>
    /// <param name="original">
    /// O host que este substitui, para ser o mesmo Juker depois de reiniciar: mesmo banco, mesmo relógio e mesmos dublês. Ele
    /// continua de pé até o fim do teste, porque os dublês são dele.
    /// </param>
    /// <param name="publicUrl">O <c>Juker:PublicUrl</c>; nulo é sem a chave.</param>
    /// <param name="configure">Trocas feitas depois dos dublês.</param>
    public PlaybackHost(
        PostgresFixture db, PlaybackHost? original = null, string? publicUrl = null, Action<IServiceCollection>? configure = null)
    {
        _original = original;
        Factory = new JukerApiFactory(db);
        if (original is not null)
        {
            Factory.UseSetting("ConnectionStrings:juker", original.ConnectionString);
        }

        if (publicUrl is not null)
        {
            Factory.UseSetting("Juker:PublicUrl", publicUrl);
        }

        Factory.ConfigureServices(services =>
        {
            if (original is null)
            {
                AddFakes(services);
            }
            else
            {
                ShareFakes(services, original);
            }

            configure?.Invoke(services);
        });

        if (original is null)
        {
            Rock = AddVenue("rock", "Bar do Rock");
            Samba = AddVenue("samba", "Bar do Samba");
        }
        else
        {
            (Rock, Samba) = (original.Rock, original.Samba);
        }
    }

    public JukerApiFactory Factory { get; }

    public VenueInfo Rock { get; }

    public VenueInfo Samba { get; }

    public FakeSessions Sessions => (FakeSessions)Get<ISessionsModule>();

    public ObservedQueue Queue => (ObservedQueue)Get<IQueueModule>();

    public FlakyCatalog Catalog => (FlakyCatalog)Get<ICatalogModule>();

    public DateTimeOffset Now => (_original ?? this).Factory.Time.GetUtcNow();

    public string ConnectionString => Get<IConfiguration>().GetConnectionString("juker")!;

    /// <summary>O instante desta hora de São Paulo, em UTC, como o relógio de verdade o devolve.</summary>
    public static DateTimeOffset At(string hour, int day = 1) =>
        new DateTimeOffset(new DateOnly(2030, 1, day), TimeOnly.Parse(hour, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3)).ToUniversalTime();

    /// <summary>Adianta o relógio até esta hora do dia 1º, ou do dia dito.</summary>
    public void MoveTo(string hour, int day = 1) => (_original ?? this).Factory.Time.SetUtcNow(At(hour, day));

    public void Advance(double seconds) => (_original ?? this).Factory.Time.Advance(TimeSpan.FromSeconds(seconds));

    /// <summary>Um bar que nunca gravou nada.</summary>
    public VenueInfo AddVenue(string? slug = null, string name = "Bar de Teste")
    {
        var id = new VenueId(Guid.NewGuid());
        var venue = new VenueInfo(id, slug ?? $"bar-{id.Value:N}", name);
        ((FakeVenues)Get<IVenuesModule>()).Add(venue, new VenueRules { ComandaMin = 1, ComandaMax = 300 });
        return venue;
    }

    /// <summary>A música com este título, igual para todos os bares. Repetir o título é outra música.</summary>
    public MediaItem AddSong(string title, MediaKind kind = MediaKind.Clip)
    {
        var id = Guid.NewGuid();
        var song = new MediaItem
        {
            MediaId = id,
            Provider = "youtube",
            ExternalId = $"video-{id:N}",
            Title = title,
            Artist = $"Artista de {title}",
            Kind = kind,
            Duration = TimeSpan.FromMinutes(3),
            Playable = true,
        };
        Catalog.Inner.Add(song);
        return song;
    }

    /// <summary>Põe estas músicas novas na playlist da casa, nesta ordem.</summary>
    public MediaItem[] SetHousePlaylist(VenueInfo venue, params string[] titles)
    {
        MediaItem[] songs = [.. titles.Select(title => AddSong(title))];
        Catalog.Inner.SetHousePlaylist(venue.Id, [.. songs.Select(song => song.ExternalId)]);
        return songs;
    }

    /// <summary>Pede músicas novas com estes títulos, por um aparelho da comanda, e devolve os pedidos.</summary>
    public async Task<IReadOnlyList<QueueItem>> RequestAsync(VenueInfo venue, int comanda, params string[] titles)
    {
        var items = new List<QueueItem>();
        foreach (var title in titles)
        {
            var guest = new GuestIdentity(venue.Id, new DateOnly(2030, 1, 1), comanda, Guid.NewGuid());
            var result = await Queue.AddAsync(guest, AddSong(title).MediaId, TestContext.Current.CancellationToken);
            result.Error.Should().BeNull("{0} tem de entrar na fila", title);
            items.Add(result.Value);
        }

        return items;
    }

    /// <summary>Conecta uma TV ao bar e devolve o código dela.</summary>
    public async Task<string> ConnectAsync(VenueInfo venue) => (await CallAsync((playback, ct) => playback.ConnectTvAsync(venue.Id, ct))).Token;

    /// <summary>A TV com este código.</summary>
    public TvClient Tv(string token, string address = "http://localhost") => new(Client(address).UseSession(AccessPolicies.Tv, token));

    /// <summary>Uma TV conectada ao bar agora.</summary>
    public async Task<TvClient> OpenTvAsync(VenueInfo venue, string address = "http://localhost") => Tv(await ConnectAsync(venue), address);

    /// <summary>Um navegador neste endereço, sem guardar cookie sozinho.</summary>
    public HttpClient Client(string address = "http://localhost") => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(address),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    public Task<PlayerStatus> StatusAsync(VenueInfo venue) => CallAsync((playback, ct) => playback.GetStatusAsync(venue.Id, ct));

    public Task SetPausedAsync(VenueInfo venue, bool paused) =>
        CallAsync((playback, ct) => DoneAsync(playback.SetPausedAsync(venue.Id, paused, ct)));

    public Task SkipAsync(VenueInfo venue, Guid requestId) => CallAsync((playback, ct) => DoneAsync(playback.SkipAsync(venue.Id, requestId, ct)));

    public async Task<QueueItem?> NowAsync(VenueInfo venue) => (await Queue.GetAsync(venue.Id, TestContext.Current.CancellationToken)).Now;

    /// <summary>Uma chamada no próprio escopo.</summary>
    public async Task<T> CallAsync<T>(Func<IPlaybackModule, CancellationToken, Task<T>> call)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<IPlaybackModule>(), TestContext.Current.CancellationToken);
    }

    /// <summary>Faz as chamadas ao mesmo tempo: cada uma espera todas as outras chegarem.</summary>
    public static Task TogetherAsync(params Func<Task>[] calls)
    {
        var together = new Rendezvous(calls.Length);
        return Task.WhenAll(calls.Select(call => Task.Run(
            async () =>
            {
                await together.ArriveAsync(TestContext.Current.CancellationToken);
                await call();
            },
            TestContext.Current.CancellationToken)));
    }

    /// <summary>Espera estas operações estarem paradas na trava da linha do bar, ou uma delas acabar sem ter esperado.</summary>
    public async Task WaitForTurnAsync(params Task[] waiting)
    {
        await using var dataSource = NpgsqlDataSource.Create(ConnectionString);
        await Eventually.UntilAsync(
            $"{waiting.Length} operações esperando a vez do bar",
            async () =>
            {
                await using var command = dataSource.CreateCommand(
                    "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND state = 'active' " +
                    "AND wait_event_type = 'Lock' AND query LIKE '%playback.players%'");
                return waiting.Any(call => call.IsCompleted)
                    || (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))! >= waiting.Length;
            },
            TimeSpan.FromSeconds(15),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Encerra o host e as conexões dele, que senão ficariam paradas no Postgres de toda a execução.</summary>
    public async ValueTask DisposeAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await Factory.DisposeAsync();
        NpgsqlConnection.ClearPool(connection);
    }

    private static void AddFakes(IServiceCollection services)
    {
        services.AddJukerFake<FakeVenues>().AddJukerFake<FakeSessions>().AddJukerFake<FakeCatalog>().AddJukerFake<FakeQueue>();

        // Os mesmos dublês, observados.
        services.AddSingleton<ICatalogModule>(_ => new FlakyCatalog(new FakeCatalog()));
        services.AddSingleton<IQueueModule>(provider => new ObservedQueue(ActivatorUtilities.CreateInstance<FakeQueue>(provider)));
    }

    private static void ShareFakes(IServiceCollection services, PlaybackHost original)
    {
        services.AddSingleton<TimeProvider>(original.Factory.Time);
        services.AddSingleton(original.Get<IVenuesModule>());
        services.AddSingleton(original.Get<ISessionsModule>());
        services.AddSingleton(original.Get<ICatalogModule>());
        services.AddSingleton(original.Get<IQueueModule>());
    }

    private static async Task<bool> DoneAsync(Task call)
    {
        await call;
        return true;
    }

    private T Get<T>()
        where T : notnull => Factory.Services.GetRequiredService<T>();
}
