using Juker.Fakes;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Juker.IntegrationTests.Security;

/// <summary>
/// Host de teste com os dublês, as rotas de prova e dois bares, <c>rock</c> e <c>samba</c>. O relógio começa em
/// 2030-01-01 12:00 UTC.
/// </summary>
internal sealed class AccessHost : IAsyncDisposable
{
    /// <summary>O site em HTTPS, como no bar.</summary>
    public const string Site = "https://juker.test";

    /// <summary>O site em desenvolvimento.</summary>
    public const string Localhost = "http://localhost";

    public const string GuestProbe = "/b/rock/_prova";
    public const string StaffProbe = "/admin/_prova";
    public const string TvProbe = "/api/v1/tv/_prova";

    private static readonly DateOnly Night = new(2030, 1, 1);

    private readonly JukerApiFactory _factory;
    private readonly TestServer _server;

    // Guardado assim porque o tipo da factory leva o Program do host, e este projeto também enxerga o do AppHost.
    private readonly Func<WebApplicationFactoryClientOptions, HttpClient> _createClient;

    /// <param name="db">O Postgres da execução.</param>
    /// <param name="configureServices">Trocas feitas depois dos dublês e das rotas de prova.</param>
    /// <param name="configureHost">Ambiente e configuração (<c>UseSetting</c>).</param>
    public AccessHost(
        PostgresFixture db,
        Action<IServiceCollection>? configureServices = null,
        Action<IWebHostBuilder>? configureHost = null)
    {
        _factory = new JukerApiFactory(db);
        _factory.ConfigureServices(services =>
        {
            services.AddJukerFakes();
            services.AddAccessProbes();
            configureServices?.Invoke(services);
        });
        var host = _factory.WithWebHostBuilder(builder => configureHost?.Invoke(builder));
        _createClient = host.CreateClient;
        _server = host.Server;
        Services = host.Services;

        var venues = (FakeVenues)Get<IVenuesModule>();
        foreach (var venue in new[] { Rock, Samba })
        {
            venues.Add(venue, new VenueRules { ComandaMin = 1, ComandaMax = 300 });
        }
    }

    public VenueInfo Rock { get; } = new(new VenueId(Guid.NewGuid()), "rock", "Bar do Rock");

    public VenueInfo Samba { get; } = new(new VenueId(Guid.NewGuid()), "samba", "Bar do Samba");

    public FakeTimeProvider Time => _factory.Time;

    public IServiceProvider Services { get; }

    public FakeSessions Sessions => (FakeSessions)Get<ISessionsModule>();

    public FakeStaffAccounts Staff => (FakeStaffAccounts)Get<IStaffAccounts>();

    public FakePlayback Playback => (FakePlayback)Get<IPlaybackModule>();

    /// <summary>Um navegador neste endereço, sem seguir redirecionamento e sem guardar cookie sozinho.</summary>
    public HttpClient Client(string address = Site) => _createClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(address),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    /// <summary>Uma requisição montada à mão, para escolher o endereço de rede e ler a resposta sem conversão.</summary>
    public Task<HttpContext> SendAsync(Action<HttpContext> configure) =>
        _server.SendAsync(configure, TestContext.Current.CancellationToken);

    /// <summary>Abre no <c>rock</c> uma sessão desta política e devolve o código dela.</summary>
    public async Task<string> OpenAsync(string policy)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        switch (policy)
        {
            case AccessPolicies.Guest:
                return OpenGuest();

            case AccessPolicies.Staff:
                var password = Guid.NewGuid().ToString("N");
                Staff.Add(new StaffIdentity(Guid.NewGuid(), Rock.Id, "Ana"), "ana", password);
                return (await Staff.SignInAsync("ana", password, "rede", cancellationToken)).Value.Token;

            default:
                return (await Playback.ConnectTvAsync(Rock.Id, cancellationToken)).Token;
        }
    }

    /// <summary>Abre uma sessão de cliente da comanda no <c>rock</c>, cada uma de um aparelho.</summary>
    public string OpenGuest(int comanda = 12) => Sessions.Open(new GuestIdentity(Rock.Id, Night, comanda, Guid.NewGuid()));

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    private T Get<T>()
        where T : notnull => Services.GetRequiredService<T>();
}
