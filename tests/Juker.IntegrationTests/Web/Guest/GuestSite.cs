using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Tv;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>
/// O Juker inteiro, só com módulos de verdade, às 19h de São Paulo, com o <c>Bar do Rock</c> de comandas 1 a 300. Cada chamada
/// direta a um módulo tem um escopo próprio, como uma requisição.
/// </summary>
internal sealed class GuestSite : IAsyncDisposable
{
    public const string Artist = "Banda Juker";

    /// <summary>De onde vem todo pedido: o endereço da rede do bar.</summary>
    public const string Network = "203.0.113.7";

    private int _songs;

    private GuestSite(JukerApiFactory factory) => Factory = factory;

    public JukerApiFactory Factory { get; }

    public VenueInfo Rock { get; private set; } = null!;

    public static async Task<GuestSite> OpenAsync(PostgresFixture db, Action<JukerApiFactory>? configure = null)
    {
        var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new FixedAddress(IPAddress.Parse(Network))));
        configure?.Invoke(factory);
        factory.Time.Advance(TimeSpan.FromHours(10));
        var site = new GuestSite(factory);
        site.Rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        return site;
    }

    /// <summary>Um celular que nunca abriu o Juker.</summary>
    public GuestPhone Phone(string address = "https://localhost") => new(Client(address), Factory.Time);

    /// <summary>Um celular que já entrou com esta comanda, pela tela, com o código da TV.</summary>
    public async Task<GuestPhone> EnterAsync(int comanda, VenueInfo? venue = null)
    {
        var phone = Phone();
        await EnterAsync(phone, comanda, venue);
        return phone;
    }

    /// <summary>Este celular entra com esta comanda, pela tela, com o código da TV.</summary>
    public async Task EnterAsync(GuestPhone phone, int comanda, VenueInfo? venue = null)
    {
        var bar = venue ?? Rock;
        var page = await phone.SendAsync($"/b/{bar.Slug}", ("comanda", comanda), ("codigo", (await PinAsync(bar)).Code));
        page.ShouldGoTo($"/b/{bar.Slug}/buscar");
    }

    /// <summary>Põe músicas no catálogo; as da casa entram na playlist do bar, nesta ordem.</summary>
    public Task AddSongsAsync(IEnumerable<string> toRequest, IEnumerable<string>? house = null, VenueInfo? venue = null) =>
        ImportAsync(
            [
                .. (house ?? []).Select(title => new SheetSong(title, House: true)),
                .. toRequest.Select(title => new SheetSong(title)),
            ],
            venue);

    public async Task ImportAsync(IEnumerable<SheetSong> songs, VenueInfo? venue = null)
    {
        var lines = songs.Select(song =>
            $"{song.Title};{song.Artist};{song.Kind};juker{++_songs:D6};{song.Duration};{(song.House ? "sim" : "")};{song.Genre}");
        await Factory.ImportAsync(GenreShortcuts.Sheet([.. lines]), (venue ?? Rock).Slug);
    }

    public Task<MediaItem> SongAsync(string title, VenueInfo? venue = null) => Factory.SearchByTitleAsync(venue ?? Rock, title);

    /// <summary>Um pedido direto no módulo, que tem de ser aceito, por um aparelho novo se o teste não diz qual.</summary>
    public async Task<QueueItem> RequestAsync(int comanda, string title, Guid? device = null, VenueInfo? venue = null)
    {
        var bar = venue ?? Rock;
        var song = await SongAsync(title, bar);
        var guest = await GuestAsync(comanda, device ?? Guid.NewGuid(), bar);
        var result = await CallAsync((IQueueModule queue, CancellationToken ct) => queue.AddAsync(guest, song.MediaId, ct));
        result.Error.Should().BeNull("a comanda {0} tem de conseguir pedir {1}", comanda, title);
        return result.Value;
    }

    /// <summary>Quem fez o pedido, pelo mesmo aparelho, tira ele da fila.</summary>
    public async Task RemoveOwnAsync(QueueItem request, VenueInfo? venue = null)
    {
        var guest = await GuestAsync(request.Comanda!.Value, request.DeviceId!.Value, venue);
        var result = await CallAsync((IQueueModule queue, CancellationToken ct) => queue.RemoveOwnAsync(guest, request.RequestId, ct));
        result.Error.Should().BeNull("{0} ainda espera", request.Media.Title);
    }

    /// <summary>Esta comanda, por este aparelho, na noite de agora.</summary>
    public async Task<GuestIdentity> GuestAsync(int comanda, Guid device, VenueInfo? venue = null)
    {
        var bar = venue ?? Rock;
        return new GuestIdentity(bar.Id, (await Factory.GetRulesAsync(bar.Id)).NightOf(Factory.Time.GetUtcNow()), comanda, device);
    }

    public Task<QueueSnapshot> QueueAsync(VenueInfo? venue = null) =>
        CallAsync((IQueueModule queue, CancellationToken ct) => queue.GetAsync((venue ?? Rock).Id, ct));

    /// <summary>O que toca e o que espera, com a comanda, o aparelho e o pedido, para comparar o antes com o depois.</summary>
    public async Task<IReadOnlyList<string>> ReadQueueAsync()
    {
        var queue = await QueueAsync();
        return [Describe(queue.Now), .. queue.Next.Select(Describe), $"recebe pedidos: {queue.AcceptingRequests}"];
    }

    /// <summary>Os títulos que esperam, em ordem alfabética.</summary>
    public async Task<IEnumerable<string>> WaitingAsync() =>
        (await QueueAsync()).Next.Select(item => item.Media.Title).Order(StringComparer.Ordinal);

    public Task AcceptRequestsAsync(bool accepting) => RunAsync((IQueueModule queue, CancellationToken ct) =>
        queue.SetAcceptingRequestsAsync(Rock.Id, accepting, ct));

    public async Task BlockAsync(int comanda) =>
        (await CallAsync((IComandaBlocks blocks, CancellationToken ct) => blocks.BlockAsync(Rock.Id, comanda, ct))).Error.Should().BeNull();

    public Task UnblockAsync(int comanda) => RunAsync((IComandaBlocks blocks, CancellationToken ct) => blocks.UnblockAsync(Rock.Id, comanda, ct));

    public Task<VenuePin> PinAsync(VenueInfo? venue = null) =>
        CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.GetPinAsync((venue ?? Rock).Id, ct));

    /// <summary>De quem é a sessão deste celular agora, ou nulo se ela não vale.</summary>
    public async Task<GuestIdentity?> WhoIsAsync(string? session) => session is null
        ? null
        : await CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.FindSessionAsync(session, ct));

    /// <summary>O que "Recomeçar a fila" faz com as entradas.</summary>
    public Task ResetEntriesAsync() => RunAsync((ISessionsModule sessions, CancellationToken ct) => sessions.ResetAsync(Rock.Id, ct));

    /// <summary>Conecta uma TV de mentira, que ainda não falou.</summary>
    public async Task<TvClient> ConnectTvAsync()
    {
        var tv = await CallAsync((IPlaybackModule playback, CancellationToken ct) => playback.ConnectTvAsync(Rock.Id, ct));
        return new TvClient(Client("https://localhost").UseSession(AccessPolicies.Tv, tv.Token));
    }

    /// <summary>Uma chamada direta a um módulo, no escopo dela.</summary>
    public async Task<TResult> CallAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>(), TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();

    private static string Describe(QueueItem? item) =>
        item is null ? "nada" : $"{item.Position} {item.Media.Title} ({item.RequestId}), comanda {item.Comanda}, aparelho {item.DeviceId}";

    private HttpClient Client(string address) => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(address),
        AllowAutoRedirect = false,
        HandleCookies = false,
    });

    private Task<bool> RunAsync<TService>(Func<TService, CancellationToken, Task> call)
        where TService : notnull =>
        CallAsync(async (TService service, CancellationToken ct) =>
        {
            await call(service, ct);
            return true;
        });
}
