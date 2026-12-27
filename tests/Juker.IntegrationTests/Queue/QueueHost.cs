using System.Globalization;
using AwesomeAssertions;
using Juker.Fakes;
using Juker.Infrastructure;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>
/// O módulo Queue de verdade no host de teste, com o <see cref="FakeVenues"/> e o <see cref="FakeCatalog"/>. Cada chamada usa o
/// próprio escopo de DI, como uma requisição. Horas são de São Paulo, a partir de 1º de janeiro de 2030 às 09:00.
/// </summary>
internal sealed class QueueHost : IAsyncDisposable
{
    /// <summary>Comandas 1–300, 3 músicas esperando, vídeo de até 10 minutos, uma hora para repetir e virada às 06:00.</summary>
    public static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };

    private readonly FakeVenues _venues;

    /// <param name="connectionString">O banco de outro host, para ser o mesmo Juker depois de reiniciar; nulo é um banco novo.</param>
    public QueueHost(PostgresFixture db, string? connectionString = null, Action<IServiceCollection>? configure = null)
    {
        Factory = new JukerApiFactory(db);
        if (connectionString is not null)
        {
            Factory.UseSetting("ConnectionStrings:juker", connectionString);
        }

        Factory.ConfigureServices(services =>
        {
            services.AddJukerFake<FakeVenues>().AddJukerFake<FakeCatalog>();
            services.AddSingleton<IIdGenerator, DescendingIds>();
            configure?.Invoke(services);
        });

        _venues = (FakeVenues)Factory.Services.GetRequiredService<IVenuesModule>();
        Catalog = (FakeCatalog)Factory.Services.GetRequiredService<ICatalogModule>();
        Rock = AddVenue();
        Samba = AddVenue();
    }

    public JukerApiFactory Factory { get; }

    public FakeCatalog Catalog { get; }

    /// <summary>O bar das chamadas que não dizem qual é.</summary>
    public VenueId Rock { get; }

    public VenueId Samba { get; }

    public DateTimeOffset Now => Factory.Time.GetUtcNow();

    public string ConnectionString => Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;

    /// <summary>O instante desta hora de São Paulo, em UTC, como o relógio de verdade o devolve.</summary>
    public static DateTimeOffset At(int day, string hour) =>
        new DateTimeOffset(new DateOnly(2030, 1, day), TimeOnly.Parse(hour, CultureInfo.InvariantCulture), TimeSpan.FromHours(-3)).ToUniversalTime();

    /// <summary>Um bar que nunca gravou nada na fila.</summary>
    public VenueId AddVenue()
    {
        var venue = new VenueId(Guid.NewGuid());
        SetRules(venue, Rules);
        return venue;
    }

    /// <summary>Muda as regras do bar, como o comando <c>venue</c> faria com o Juker no ar.</summary>
    public void SetRules(VenueId venue, VenueRules rules) =>
        _venues.Add(new VenueInfo(venue, $"bar-{venue.Value:N}", "Bar de Teste"), rules);

    /// <summary>Adianta o relógio até esta hora do dia 1º, ou do dia dito.</summary>
    public void MoveTo(string hour, int day = 1) => Factory.Time.SetUtcNow(At(day, hour));

    public void Advance(int minutes) => Factory.Time.Advance(TimeSpan.FromMinutes(minutes));

    /// <summary>Um aparelho novo da comanda. A noite da identidade é sempre outra: a fila usa a do relógio.</summary>
    public GuestIdentity Guest(int comanda, VenueId? venue = null) => new(venue ?? Rock, new DateOnly(2029, 12, 1), comanda, Guid.NewGuid());

    /// <summary>Uma música nova no catálogo de todos os bares.</summary>
    public MediaItem AddSong(string title, string duration = "3:00", bool playable = true)
    {
        var song = new MediaItem
        {
            MediaId = Guid.NewGuid(),
            Provider = "youtube",
            ExternalId = $"video-{title}",
            Title = title,
            Artist = $"Artista de {title}",
            Kind = MediaKind.Karaoke,
            Duration = TimeSpan.ParseExact(duration, @"m\:ss", CultureInfo.InvariantCulture),
            Thumbnail = new Uri($"https://imagens.example/{Uri.EscapeDataString(title)}.jpg"),
            Playable = playable,
        };
        Catalog.Add(song);
        return song;
    }

    public MediaItem[] AddSongs(params string[] titles) => [.. titles.Select(title => AddSong(title))];

    public void SetHousePlaylist(VenueId venue, params MediaItem[] songs) =>
        Catalog.SetHousePlaylist(venue, [.. songs.Select(song => song.ExternalId)]);

    public Task<QueueSnapshot> GetAsync(VenueId? venue = null) => CallAsync((queue, ct) => queue.GetAsync(venue ?? Rock, ct));

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, MediaItem song) => AddAsync(guest, song.MediaId);

    public Task<Result<QueueItem>> AddAsync(GuestIdentity guest, Guid mediaId) => CallAsync((queue, ct) => queue.AddAsync(guest, mediaId, ct));

    /// <summary>Pede uma música que tem de ser aceita e devolve o pedido.</summary>
    public async Task<QueueItem> RequestAsync(GuestIdentity guest, MediaItem song)
    {
        var result = await AddAsync(guest, song);
        result.Error.Should().BeNull("a comanda {0} tem de conseguir pedir {1}", guest.Comanda, song.Title);
        return result.Value;
    }

    /// <summary>Pede uma música que tem de ser recusada com este erro, sem mudar nada na fila.</summary>
    public async Task ShouldRefuseAsync(GuestIdentity guest, Guid mediaId, Error expected)
    {
        var before = await GetAsync(guest.Venue);
        (await AddAsync(guest, mediaId)).Error.Should().Be(expected);
        await ShouldBeAsync(before, guest.Venue);
    }

    public Task ShouldRefuseAsync(GuestIdentity guest, MediaItem song, Error expected) => ShouldRefuseAsync(guest, song.MediaId, expected);

    /// <summary>Confere que a fila do bar continua como esta.</summary>
    public async Task ShouldBeAsync(QueueSnapshot expected, VenueId? venue = null)
    {
        var current = await GetAsync(venue);
        current.Now.Should().Be(expected.Now);
        current.Next.Should().Equal(expected.Next);
        current.AcceptingRequests.Should().Be(expected.AcceptingRequests);
    }

    public Task<Result> RemoveOwnAsync(GuestIdentity guest, Guid requestId) =>
        CallAsync((queue, ct) => queue.RemoveOwnAsync(guest, requestId, ct));

    public Task<Result> RemoveAsync(Guid requestId, VenueId? venue = null) =>
        CallAsync((queue, ct) => queue.RemoveAsync(venue ?? Rock, requestId, ct));

    public Task<Result> VoteAsync(GuestIdentity guest, QueueItem request, int value) =>
        CallAsync((queue, ct) => queue.VoteAsync(guest, request.RequestId, value, ct));

    /// <summary>Cada comanda dá este voto, por um aparelho novo, e todas têm de conseguir.</summary>
    public async Task VoteAsync(QueueItem request, int value, params int[] comandas)
    {
        foreach (var comanda in comandas)
        {
            (await VoteAsync(Guest(comanda), request, value)).Error.Should().BeNull("a comanda {0} tem de conseguir votar", comanda);
        }
    }

    public Task<IReadOnlyDictionary<Guid, int>> ListVotesAsync(GuestIdentity guest) => CallAsync((queue, ct) => queue.ListVotesAsync(guest, ct));

    public Task<IReadOnlyList<VotesAgainst>> ListVotesAgainstAsync(VenueId? venue = null) =>
        CallAsync((queue, ct) => queue.ListVotesAgainstAsync(venue ?? Rock, ct));

    /// <summary>Os títulos que esperam, na ordem da fila, com o saldo de cada um: "A 0, B -2".</summary>
    public async Task<string> ScoresAsync(VenueId? venue = null) => string.Join(
        ", ", (await GetAsync(venue)).Next.Select(item => string.Create(CultureInfo.InvariantCulture, $"{item.Media.Title} {item.Score}")));

    public Task<int> ForgetAsync(DateOnly night, int comanda) => CallAsync((queue, ct) => queue.ForgetAsync(Rock, night, comanda, ct));

    public Task<IReadOnlyList<FinishedItem>> ListFinishedAsync(GuestIdentity guest, int limit = 50) =>
        CallAsync((queue, ct) => queue.ListFinishedAsync(guest, limit, ct));

    public Task<NightSummary> SummaryAsync(DateOnly? night, VenueId? venue = null) =>
        CallAsync((queue, ct) => queue.GetNightSummaryAsync(venue ?? Rock, night, ct));

    public Task SetAcceptingAsync(bool accepting, VenueId? venue = null) =>
        CallAsync((queue, ct) => DoneAsync(queue.SetAcceptingRequestsAsync(venue ?? Rock, accepting, ct)));

    public Task ClearAsync(VenueId? venue = null) => CallAsync((queue, ct) => DoneAsync(queue.ClearAsync(venue ?? Rock, ct)));

    public Task<QueueItem?> StartAsync(bool houseFirst = false, VenueId? venue = null) =>
        CallAsync((queue, ct) => queue.StartAsync(venue ?? Rock, houseFirst, ct));

    public Task<bool> FinishAsync(Guid requestId, FinishReason reason = FinishReason.Played, VenueId? venue = null) =>
        CallAsync((queue, ct) => queue.FinishAsync(venue ?? Rock, requestId, reason, ct));

    /// <summary>Começa a próxima, que tem de ser esta música, e devolve o que está tocando.</summary>
    public async Task<QueueItem> StartAsync(MediaItem expected, bool houseFirst = false, VenueId? venue = null)
    {
        var started = await StartAsync(houseFirst, venue);
        started.Should().NotBeNull("{0} tem de começar", expected.Title);
        started.Media.Title.Should().Be(expected.Title);
        return started;
    }

    /// <summary>Encerra a que toca, que tem de existir.</summary>
    public async Task FinishNowAsync(FinishReason reason = FinishReason.Played, VenueId? venue = null)
    {
        var now = (await GetAsync(venue)).Now;
        now.Should().NotBeNull("tem de haver música tocando para encerrar");
        (await FinishAsync(now.RequestId, reason, venue)).Should().BeTrue();
    }

    public Task<Result> BlockAsync(int comanda, VenueId? venue = null) =>
        CallBlocksAsync((blocks, ct) => blocks.BlockAsync(venue ?? Rock, comanda, ct));

    public Task UnblockAsync(int comanda, VenueId? venue = null) =>
        CallBlocksAsync((blocks, ct) => DoneAsync(blocks.UnblockAsync(venue ?? Rock, comanda, ct)));

    public Task<bool> IsBlockedAsync(int comanda, VenueId? venue = null) =>
        CallBlocksAsync((blocks, ct) => blocks.IsBlockedAsync(venue ?? Rock, comanda, ct));

    public Task<IReadOnlyList<int>> ListBlockedAsync(VenueId? venue = null) =>
        CallBlocksAsync((blocks, ct) => blocks.ListAsync(venue ?? Rock, ct));

    /// <summary>Faz as chamadas ao mesmo tempo: cada uma espera, já no próprio escopo, todas as outras chegarem.</summary>
    public Task<T[]> TogetherAsync<T>(IReadOnlyCollection<Func<IQueueModule, IComandaBlocks, CancellationToken, Task<T>>> calls)
    {
        var together = new Rendezvous(calls.Count);
        return Task.WhenAll(calls.Select(call => Task.Run(
            () => InScopeAsync(async (services, ct) =>
            {
                var (queue, blocks) = (services.GetRequiredService<IQueueModule>(), services.GetRequiredService<IComandaBlocks>());
                await together.ArriveAsync(ct);
                return await call(queue, blocks, ct);
            }),
            TestContext.Current.CancellationToken)));
    }

    /// <summary>
    /// Encerra o host e as conexões dele. Sem isso, as dezenas que as chamadas juntas abrem ficariam paradas no Postgres, que é
    /// um só para toda a execução, e faltariam para as outras classes.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await Factory.DisposeAsync();
        NpgsqlConnection.ClearPool(connection);
    }

    private static async Task<bool> DoneAsync(Task call)
    {
        await call;
        return true;
    }

    private Task<T> CallAsync<T>(Func<IQueueModule, CancellationToken, Task<T>> call) =>
        InScopeAsync((services, ct) => call(services.GetRequiredService<IQueueModule>(), ct));

    private Task<T> CallBlocksAsync<T>(Func<IComandaBlocks, CancellationToken, Task<T>> call) =>
        InScopeAsync((services, ct) => call(services.GetRequiredService<IComandaBlocks>(), ct));

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, CancellationToken, Task<T>> call)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider, TestContext.Current.CancellationToken);
    }
}
