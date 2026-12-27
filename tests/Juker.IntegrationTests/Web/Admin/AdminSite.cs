using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>
/// O Juker inteiro, só com módulos de verdade, às 19h de São Paulo: o <c>Bar do Rock</c> e a Ana, criada pelo comando
/// <c>staff</c>, que já aceitou os termos de uso. Cada chamada direta a um módulo tem um escopo próprio, como uma requisição.
/// </summary>
internal sealed class AdminSite : IAsyncDisposable
{
    /// <summary>O artista de todas as músicas: procurar por ele traz todas as que tocam no bar.</summary>
    public const string Artist = "Banda Juker";

    public const string UserName = "ana";

    private int _songs;

    private AdminSite(JukerApiFactory factory) => Factory = factory;

    public JukerApiFactory Factory { get; }

    public VenueInfo Rock { get; private set; } = null!;

    /// <summary>A senha da Ana, como o comando a mostrou.</summary>
    public string Password { get; private set; } = "";

    /// <param name="db">O Postgres da execução.</param>
    /// <param name="configure">Trocas feitas antes de o host subir.</param>
    /// <param name="acceptTerms">Falso deixa o bar como novo, com o painel fechado até alguém aceitar os termos (SPEC-0047).</param>
    public static async Task<AdminSite> OpenAsync(
        PostgresFixture db, Action<JukerApiFactory>? configure = null, bool acceptTerms = true)
    {
        var factory = new JukerApiFactory(db);
        configure?.Invoke(factory);
        factory.Time.Advance(TimeSpan.FromHours(10));
        var site = new AdminSite(factory);
        site.Rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        site.Password = await factory.CreateStaffAsync("rock", UserName, "Ana");
        if (acceptTerms)
        {
            await factory.OpenPanelSessionAsync(UserName, site.Password);
        }

        return site;
    }

    /// <summary>Um navegador sem sessão, que não segue redirecionamento nem guarda cookie sozinho.</summary>
    public PanelClient Browser() => new(Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("http://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = false,
    }));

    /// <summary>O painel da Ana, já com a sessão dela.</summary>
    public Task<PanelClient> EnterAsync() => EnterAsync(UserName, Password);

    /// <summary>O painel de quem entra com este usuário e esta senha, numa sessão nova.</summary>
    public async Task<PanelClient> EnterAsync(string userName, string password)
    {
        var session = await Factory.OpenSessionAsync(userName, password);
        var panel = Browser();
        panel.Http.UseSession(AccessPolicies.Staff, session.Token);
        return panel;
    }

    /// <summary>Um celular de cliente que nunca abriu o Juker. Os cookies dele só andam por https.</summary>
    public GuestPhone Phone() => new(
        Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false,
        }),
        Factory.Time);

    /// <summary>Põe músicas no catálogo; as da casa entram na playlist do bar, nesta ordem.</summary>
    public async Task AddSongsAsync(IEnumerable<string> toRequest, IEnumerable<string>? house = null, VenueInfo? venue = null)
    {
        string Line(string title, string casa) => $"{title};{Artist};clipe;juker{++_songs:D6};3:00;{casa}";
        var lines = (house ?? []).Select(title => Line(title, "sim")).Concat(toRequest.Select(title => Line(title, "")));
        await Factory.ImportAsync(CatalogShortcuts.Sheet([.. lines]), (venue ?? Rock).Slug);
    }

    public Task<MediaItem> SongAsync(string title, VenueInfo? venue = null) => Factory.SearchByTitleAsync(venue ?? Rock, title);

    /// <summary>As músicas que a busca traz neste bar.</summary>
    public Task<IEnumerable<string>> PlayableAsync(VenueInfo? venue = null) => Factory.SearchTitlesAsync(venue ?? Rock, Artist);

    /// <summary>Um pedido da comanda, que tem de ser aceito, por um aparelho novo se o teste não diz qual.</summary>
    public async Task<QueueItem> RequestAsync(int comanda, string title, VenueInfo? venue = null, Guid? device = null)
    {
        var result = await TryRequestAsync(comanda, title, venue, device);
        result.Error.Should().BeNull("a comanda {0} tem de conseguir pedir {1}", comanda, title);
        return result.Value;
    }

    public async Task<Result<QueueItem>> TryRequestAsync(int comanda, string title, VenueInfo? venue = null, Guid? device = null)
    {
        var bar = venue ?? Rock;
        var song = await SongAsync(title, bar);
        var night = (await Factory.GetRulesAsync(bar.Id)).NightOf(Factory.Time.GetUtcNow());
        var guest = new GuestIdentity(bar.Id, night, comanda, device ?? Guid.NewGuid());
        return await CallAsync((IQueueModule queue, CancellationToken ct) => queue.AddAsync(guest, song.MediaId, ct));
    }

    public Task<QueueSnapshot> QueueAsync(VenueInfo? venue = null) =>
        CallAsync((IQueueModule queue, CancellationToken ct) => queue.GetAsync((venue ?? Rock).Id, ct));

    /// <summary>Os títulos: o que toca, ou nulo, e os que esperam.</summary>
    public async Task ShouldPlayAsync(string? now, params string[] next)
    {
        var queue = await QueueAsync();
        queue.Now?.Media.Title.Should().Be(now);
        queue.Next.Select(item => item.Media.Title).Should().Equal(next);
    }

    public Task<VenuePin> PinAsync(VenueInfo? venue = null) =>
        CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.GetPinAsync((venue ?? Rock).Id, ct));

    /// <summary>Entra no bar com o passe do QR Code, de um aparelho novo.</summary>
    public async Task<Result<GuestSession>> EnterAsGuestAsync(int comanda, string pass) => await CallAsync(
        (ISessionsModule sessions, CancellationToken ct) =>
            sessions.EnterAsync(new EntryAttempt(Rock.Id, comanda, pass, Guid.NewGuid(), "rede-do-salao"), ct));

    public Task<GuestIdentity?> FindGuestAsync(string token) =>
        CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.FindSessionAsync(token, ct));

    /// <summary>Conecta uma TV de mentira, que ainda não falou.</summary>
    public async Task<TvClient> ConnectTvAsync(VenueInfo? venue = null)
    {
        var tv = await CallAsync((IPlaybackModule playback, CancellationToken ct) => playback.ConnectTvAsync((venue ?? Rock).Id, ct));
        return new TvClient(Browser().Http.UseSession(AccessPolicies.Tv, tv.Token));
    }

    public Task<PlayerStatus> PlayerAsync(VenueInfo? venue = null) =>
        CallAsync((IPlaybackModule playback, CancellationToken ct) => playback.GetStatusAsync((venue ?? Rock).Id, ct));

    /// <summary>Tudo o que o painel muda neste bar, em texto, para comparar o antes com o depois.</summary>
    public async Task<IReadOnlyList<string>> ReadStateAsync(VenueInfo venue)
    {
        var queue = await QueueAsync(venue);
        var player = await CallAsync((IPlaybackModule playback, CancellationToken ct) => playback.GetStatusAsync(venue.Id, ct));
        var blocked = await CallAsync((IComandaBlocks blocks, CancellationToken ct) => blocks.ListAsync(venue.Id, ct));
        return
        [
            $"toca {queue.Now?.Media.Title} ({queue.Now?.RequestId})",
            .. queue.Next.Select(item => $"espera {item.Media.Title} ({item.RequestId})"),
            $"recebe pedidos: {queue.AcceptingRequests}",
            $"pausada: {player.Paused}",
            $"bloqueadas: {string.Join(", ", blocked)}",
            $"código: {(await PinAsync(venue)).Code}",
            $"na busca: {string.Join(", ", await PlayableAsync(venue))}",
        ];
    }

    public ValueTask DisposeAsync() => Factory.DisposeAsync();

    private async Task<TResult> CallAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> call)
        where TService : notnull
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<TService>(), TestContext.Current.CancellationToken);
    }
}
