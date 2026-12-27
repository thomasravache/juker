using Juker.Infrastructure.Telemetry;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>
/// O Juker inteiro, só com módulos de verdade, com o destino dos avisos que o teste diz e o console guardado. O laço fica
/// desligado, a não ser que o teste o ligue. As horas são de São Paulo, a partir de 1º de janeiro de 2030 às 09:00.
/// </summary>
internal sealed class AlertsHost : IAsyncDisposable
{
    private int _songs;

    /// <param name="db">O Postgres da execução.</param>
    /// <param name="webhook">O <c>Alerts:WebhookUrl</c>.</param>
    /// <param name="start">A hora em que o Juker sobe.</param>
    /// <param name="day">O dia de janeiro em que ele sobe.</param>
    /// <param name="loop">Se o laço de 30 s fica ligado.</param>
    /// <param name="configure">O que mais o teste muda no host.</param>
    public AlertsHost(
        PostgresFixture db,
        string webhook,
        string start = "09:00:00",
        int day = 1,
        bool loop = false,
        Action<JukerApiFactory>? configure = null)
    {
        Clock = new SleepClock(PlaybackHost.At(start, day));
        Factory = new JukerApiFactory(db);
        Factory.UseSetting("Alerts:WebhookUrl", webhook);
        if (!loop)
        {
            Factory.UseSetting("Alerts:MonitorEnabled", "false");
        }

        Factory.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            Log.Attach(services);
        });
        configure?.Invoke(Factory);
    }

    public JukerApiFactory Factory { get; }

    public SleepClock Clock { get; }

    /// <summary>O que o host escreveu no console.</summary>
    public ConsoleLog Log { get; } = new();

    /// <summary>Um bar com cinco músicas na playlist da casa.</summary>
    public async Task<VenueInfo> AddBarAsync(string slug, string name)
    {
        var venue = await AddSilentBarAsync(slug, name);
        await ImportAsync(venue, house: true, [.. Enumerable.Range(1, 5).Select(number => $"Da casa {number}")]);
        return venue;
    }

    /// <summary>Um bar sem playlist da casa: sem pedido, nada toca.</summary>
    public Task<VenueInfo> AddSilentBarAsync(string slug, string name) => Factory.CreateVenueAsync(slug, name);

    /// <summary>Põe músicas no catálogo; as da casa entram na playlist do bar.</summary>
    public Task ImportAsync(VenueInfo venue, bool house, params string[] titles) => Factory.ImportAsync(
        CatalogShortcuts.Sheet([.. titles.Select(title => $"{title};Banda Juker;clipe;juker{++_songs:D6};3:00;{(house ? "sim" : "")}")]),
        venue.Slug);

    /// <summary>Conecta uma TV ao bar, que ainda não falou.</summary>
    public async Task<BarTv> ConnectTvAsync(VenueInfo venue)
    {
        var session = await CallAsync((IPlaybackModule playback, CancellationToken ct) => playback.ConnectTvAsync(venue.Id, ct));
        return new BarTv(new TvClient(Client().UseSession(AccessPolicies.Tv, session.Token)), Clock);
    }

    /// <summary>Um navegador, sem seguir redirecionamento nem guardar cookie sozinho.</summary>
    public HttpClient Client(string address = "https://localhost") => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(address),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    /// <summary>"Pausar pedidos".</summary>
    public Task PauseRequestsAsync(VenueInfo venue) => CallAsync(async (IQueueModule queue, CancellationToken ct) =>
    {
        await queue.SetAcceptingRequestsAsync(venue.Id, accepting: false, ct);
        return true;
    });

    /// <summary>"Pausar".</summary>
    public Task PauseMusicAsync(VenueInfo venue) => CallAsync(async (IPlaybackModule playback, CancellationToken ct) =>
    {
        await playback.SetPausedAsync(venue.Id, paused: true, ct);
        return true;
    });

    public void MoveTo(string hour, int day = 1) => Clock.SetUtcNow(PlaybackHost.At(hour, day));

    /// <summary>Uma leitura, chamada como o laço a chamaria.</summary>
    public Task CheckAsync() => Factory.Services.GetRequiredService<IAlertMonitor>().CheckAsync(TestContext.Current.CancellationToken);

    /// <summary>Uma leitura a esta hora.</summary>
    public Task CheckAtAsync(string hour, int day = 1)
    {
        MoveTo(hour, day);
        return CheckAsync();
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();

    /// <summary>Uma chamada num escopo próprio, como uma requisição.</summary>
    public async Task<TResult> CallAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>(), TestContext.Current.CancellationToken);
    }
}
