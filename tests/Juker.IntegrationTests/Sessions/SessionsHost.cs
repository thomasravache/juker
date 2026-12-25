using AwesomeAssertions;
using Juker.Fakes;
using Juker.Infrastructure.Security;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

/// <summary>
/// O módulo Sessions de verdade no host de teste, com o <see cref="FakeVenues"/> e dois bares de comandas 1–300 e virada às
/// 06:00. Cada chamada usa o próprio escopo de DI, como uma requisição.
/// </summary>
internal sealed class SessionsHost : IAsyncDisposable
{
    public const string BarNetwork = "rede-do-bar";

    public static readonly VenueInfo Rock = new(new VenueId(Guid.NewGuid()), "rock", "Bar do Rock");
    public static readonly VenueInfo Samba = new(new VenueId(Guid.NewGuid()), "samba", "Bar do Samba");

    /// <summary>2030-01-01 12:00 UTC, 09:00 em São Paulo.</summary>
    public static readonly DateTimeOffset Noon = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // São três, e no máximo dois valem ao mesmo tempo.
    private static readonly string[] WrongCodes = ["0000", "0001", "0002"];

    private readonly FakeVenues _venues;
    private string? _wrongCode;

    /// <summary>Um host às 12:00 em que ninguém leu o código da TV ainda.</summary>
    /// <param name="connectionString">O banco de outro host, para ser o mesmo Juker depois de reiniciar; nulo é um banco novo.</param>
    public SessionsHost(PostgresFixture db, string? connectionString = null)
        : this(db, Noon, configure: null, connectionString)
    {
    }

    private SessionsHost(PostgresFixture db, DateTimeOffset start, Action<IServiceCollection>? configure, string? connectionString)
    {
        Time = new FakeTimeProvider(start);
        Limiter = new ObservedAttemptLimiter(Time);
        Factory = new JukerApiFactory(db);
        if (connectionString is not null)
        {
            Factory.UseSetting("ConnectionStrings:juker", connectionString);
        }

        Factory.ConfigureServices(services =>
        {
            // O relógio da factory já nasce às 12:00, e para saber qual era o código anterior é preciso começar antes.
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.AddSingleton<IAttemptLimiter>(Limiter);
            services.AddJukerFake<FakeVenues>();
            configure?.Invoke(services);
        });

        _venues = (FakeVenues)Factory.Services.GetRequiredService<IVenuesModule>();
        SetNightCutoff(Rock, new TimeOnly(6, 0));
        SetNightCutoff(Samba, new TimeOnly(6, 0));
    }

    public JukerApiFactory Factory { get; }

    public FakeTimeProvider Time { get; }

    /// <summary>O limite de tentativas verdadeiro, observado.</summary>
    public ObservedAttemptLimiter Limiter { get; }

    public string ConnectionString => Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;

    /// <summary>Um código de 4 dígitos que não vale no Bar do Rock às 12:00: nem o da hora, nem o anterior.</summary>
    public string WrongCode => _wrongCode ?? throw new InvalidOperationException("Só o host do StartAsync sabe qual código é errado.");

    /// <summary>Um host às 12:00 em que a TV do Bar do Rock já mostra o código desde antes.</summary>
    public static async Task<SessionsHost> StartAsync(PostgresFixture db, Action<IServiceCollection>? configure = null)
    {
        var host = new SessionsHost(db, Noon.AddMinutes(-15), configure, connectionString: null);
        try
        {
            var previous = await host.PinAsync();
            host.Time.SetUtcNow(Noon);
            var current = await host.PinAsync();
            host._wrongCode = WrongCodes.Except([previous.Code, current.Code], StringComparer.Ordinal).First();
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    /// <summary>Muda a hora em que a noite vira, como o comando <c>venue</c> faria com o Juker no ar.</summary>
    public void SetNightCutoff(VenueInfo venue, TimeOnly cutoff) =>
        _venues.Add(venue, new VenueRules { ComandaMin = 1, ComandaMax = 300, NightCutoff = cutoff });

    public Task<VenuePin> PinAsync(VenueInfo? venue = null) =>
        CallAsync((sessions, ct) => sessions.GetPinAsync((venue ?? Rock).Id, ct));

    public Task<Result<GuestSession>> EnterAsync(
        Guid device, int comanda, string code, string network = BarNetwork, VenueInfo? venue = null) =>
        CallAsync((sessions, ct) => sessions.EnterAsync(new EntryAttempt((venue ?? Rock).Id, comanda, code, device, network), ct));

    /// <summary>Entra, com um código ou passe que vale, e devolve a sessão aberta.</summary>
    public async Task<GuestSession> OpenAsync(
        Guid device, int comanda, string code, string network = BarNetwork, VenueInfo? venue = null)
    {
        var result = await EnterAsync(device, comanda, code, network, venue);
        result.Error.Should().BeNull("a comanda {0} tem de entrar", comanda);
        return result.Value;
    }

    public Task<GuestIdentity?> FindAsync(GuestSession session) => FindAsync(session.Token);

    public Task<GuestIdentity?> FindAsync(string token) => CallAsync((sessions, ct) => sessions.FindSessionAsync(token, ct));

    public Task LeaveAsync(string token) => CallAsync(async (sessions, ct) =>
    {
        await sessions.LeaveAsync(token, ct);
        return true;
    });

    public Task ResetAsync(VenueInfo venue) => CallAsync(async (sessions, ct) =>
    {
        await sessions.ResetAsync(venue.Id, ct);
        return true;
    });

    public async Task<T> CallAsync<T>(Func<ISessionsModule, CancellationToken, Task<T>> call)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<ISessionsModule>(), TestContext.Current.CancellationToken);
    }

    /// <summary>Faz as chamadas ao mesmo tempo: cada uma espera, já no próprio escopo, todas as outras chegarem.</summary>
    public Task<T[]> TogetherAsync<T>(IReadOnlyCollection<Func<ISessionsModule, CancellationToken, Task<T>>> calls)
    {
        var together = new Rendezvous(calls.Count);
        return Task.WhenAll(calls.Select(call => Task.Run(
            () => CallAsync(async (sessions, ct) =>
            {
                await together.ArriveAsync(ct);
                return await call(sessions, ct);
            }),
            TestContext.Current.CancellationToken)));
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();
}
