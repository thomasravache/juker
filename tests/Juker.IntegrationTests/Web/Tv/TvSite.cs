using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>
/// O Juker inteiro, só com módulos de verdade: o <c>Bar do Rock</c>, a Ana, criada pelo comando <c>staff</c>, e o navegador da TV.
/// </summary>
internal sealed class TvSite : IAsyncDisposable
{
    public const string Localhost = "http://localhost";

    /// <summary>A Ana, com a senha que o comando mostrou.</summary>
    public const string UserName = "ana";

    /// <summary>De onde vem todo pedido.</summary>
    public static readonly IPAddress Network = IPAddress.Parse("203.0.113.7");

    // Tem um símbolo que o Juker nunca sorteia: não é a senha de ninguém.
    public const string WrongPassword = "0000-0000-0000-0000";

    private readonly ConcurrentQueue<SignInAttempt> _attempts = new();

    private TvSite(JukerApiFactory factory, RecordingLoggerProvider? logs)
    {
        Factory = factory;
        factory.ConfigureServices(services =>
        {
            services.AddSingleton<IStartupFilter>(EnterEnd);
            services.AddSingleton<IStartupFilter>(new FixedAddress(Network));
            Wrap<IStaffAccounts>(services, inner => new ObservedStaffAccounts(inner, _attempts));
            Wrap<IPlaybackModule>(services, inner => new BrokenConnection(inner, () => IsConnectionBroken, ct => OnConnected(ct)));
            if (logs is not null)
            {
                RecordEverything(services, logs);
            }
        });
    }

    public JukerApiFactory Factory { get; }

    public VenueInfo Rock { get; private set; } = null!;

    public string Password { get; private set; } = "";

    /// <summary>Se <c>ConnectTvAsync</c> lança.</summary>
    public bool IsConnectionBroken { get; set; }

    /// <summary>O que acontece dentro de <c>ConnectTvAsync</c>, depois de a TV conectar.</summary>
    public Func<CancellationToken, Task> OnConnected { get; set; } = _ => Task.CompletedTask;

    /// <summary>Quando o servidor acaba a conexão pela página.</summary>
    public RequestEnd EnterEnd { get; } = new();

    /// <summary>As chamadas a <c>SignInAsync</c>, na ordem.</summary>
    public IReadOnlyList<SignInAttempt> Attempts => [.. _attempts];

    public static async Task<TvSite> OpenAsync(PostgresFixture db, string? publicUrl = null, RecordingLoggerProvider? logs = null)
    {
        var factory = new JukerApiFactory(db);
        if (publicUrl is not null)
        {
            factory.UseSetting("Juker:PublicUrl", publicUrl);
        }

        var site = new TvSite(factory, logs);
        site.Rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        site.Password = await factory.CreateStaffAsync("rock", UserName, "Ana");
        return site;
    }

    /// <summary>Um navegador neste endereço, sem seguir redirecionamento e sem guardar cookie sozinho.</summary>
    public HttpClient Browser(string address = Localhost) => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(address),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    /// <summary>Conecta uma TV ao bar sem passar pela tela, e devolve a sessão dela.</summary>
    public async Task<TvSession> ConnectAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPlaybackModule>().ConnectTvAsync(Rock.Id, TestContext.Current.CancellationToken);
    }

    /// <summary>A batida da TV com este código: a do bar, ou nulo se ela recebe 401.</summary>
    public async Task<TvReply?> BeatAsync(string token)
    {
        using var tv = new TvClient(Browser().UseSession(AccessPolicies.Tv, token));
        using (var response = await tv.PostAsync(new TvMessage()))
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return null;
            }
        }

        return await tv.IdleAsync();
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();

    private static void Wrap<T>(IServiceCollection services, Func<T, T> wrap)
        where T : class
    {
        var real = services.Last(service => service.ServiceType == typeof(T));
        real.ImplementationType.Should().NotBeNull("{0} é registrado pelo módulo com a classe dele", typeof(T).Name);
        services.Replace(new ServiceDescriptor(
            typeof(T), provider => wrap((T)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!)), real.Lifetime));
    }

    private static void RecordEverything(IServiceCollection services, RecordingLoggerProvider logs)
    {
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerProvider>(logs);
        services.PostConfigure<LoggerFilterOptions>(options =>
        {
            options.Rules.Clear();
            options.MinLevel = LogLevel.Trace;
        });
    }
}
