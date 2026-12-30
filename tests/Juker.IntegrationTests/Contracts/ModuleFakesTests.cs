using AwesomeAssertions;
using Juker.Fakes;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Os dublês de <c>Juker.Fakes</c> no lugar dos módulos, no host de teste (ADR-0026).</summary>
[Trait("Category", "Integration")]
public sealed class ModuleFakesTests(PostgresFixture db)
{
    private static readonly Type[] ModuleContracts =
    [
        typeof(IVenuesModule),
        typeof(IStaffAccounts),
        typeof(ISessionsModule),
        typeof(ICatalogModule),
        typeof(IExternalCatalog),
        typeof(IQueueModule),
        typeof(IComandaBlocks),
        typeof(IPlaybackModule),
    ];

    private static readonly VenueInfo Venue = new(new VenueId(Guid.NewGuid()), "bar-dos-dubles", "Bar dos Dublês");
    private static readonly VenueRules Rules = new() { ComandaMin = 1, ComandaMax = 300 };
    private static readonly DateOnly Night = new(2030, 1, 1);

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task AddJukerFakes_poe_os_oito_dubles_no_lugar_dos_registros_que_existirem()
    {
        // Dado o host de teste em que as oito interfaces já tinham registro, trocadas pelos dublês
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services =>
        {
            foreach (var contract in ModuleContracts)
            {
                services.AddScoped(contract, _ => throw new InvalidOperationException($"{contract.Name} não foi trocado pelo dublê."));
            }

            services.AddJukerFakes();
        });

        // Quando cada interface é resolvida, então o único registro é o dublê, o mesmo em qualquer escopo
        Resolve<IVenuesModule, FakeVenues>(factory.Services);
        Resolve<IStaffAccounts, FakeStaffAccounts>(factory.Services);
        Resolve<ISessionsModule, FakeSessions>(factory.Services);
        Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        Resolve<IExternalCatalog, FakeExternalCatalog>(factory.Services);
        Resolve<IQueueModule, FakeQueue>(factory.Services);
        Resolve<IComandaBlocks, FakeComandaBlocks>(factory.Services);
        Resolve<IPlaybackModule, FakePlayback>(factory.Services);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Bar_equipe_e_entrada_respondem_com_o_que_foi_preparado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o host com os dublês e um bar, uma pessoa da equipe e uma sessão de cliente preparados
        await using var factory = HostWithFakes();
        var now = factory.Time.GetUtcNow();
        var venues = Resolve<IVenuesModule, FakeVenues>(factory.Services);
        venues.Add(Venue, Rules);
        var staffAccounts = Resolve<IStaffAccounts, FakeStaffAccounts>(factory.Services);
        var staff = new StaffIdentity(Guid.NewGuid(), Venue.Id, "Gerente");
        var password = Guid.NewGuid().ToString("N");
        staffAccounts.Add(staff, "gerente", password);
        var sessions = Resolve<ISessionsModule, FakeSessions>(factory.Services);
        var guest = Guest(comanda: 42);
        var guestToken = sessions.Open(guest);

        // Quando cada interface é lida, então responde com os dados preparados: o bar e as regras
        (await venues.FindBySlugAsync(Venue.Slug, cancellationToken)).Should().Be(Venue);
        (await venues.FindAsync(Venue.Id, cancellationToken)).Should().Be(Venue);
        (await venues.GetRulesAsync(Venue.Id, cancellationToken)).Should().Be(Rules);
        (await venues.FindBySlugAsync("outro-bar", cancellationToken)).Should().BeNull();

        // A equipe
        var signIn = await staffAccounts.SignInAsync("gerente", password, "rede", cancellationToken);
        signIn.IsSuccess.Should().BeTrue();
        signIn.Value.Staff.Should().Be(staff);
        signIn.Value.ExpiresAt.Should().BeAfter(now);
        (await staffAccounts.FindSessionAsync(signIn.Value.Token, cancellationToken)).Should().Be(staff);
        (await staffAccounts.SignInAsync("gerente", "outra", "rede", cancellationToken)).IsFailure.Should().BeTrue();

        // O cliente e o código da TV
        (await sessions.FindSessionAsync(guestToken, cancellationToken)).Should().Be(guest);
        (await sessions.FindSessionAsync("código que não existe", cancellationToken)).Should().BeNull();
        var pin = await sessions.GetPinAsync(Venue.Id, cancellationToken);
        pin.Code.Should().MatchRegex("^[0-9]{4}$");
        pin.ExpiresAt.Should().BeAfter(now);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Catalogo_fila_bloqueios_e_TV_respondem_com_o_que_foi_preparado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o host com os dublês, um bar, um cliente e duas músicas preparados
        await using var factory = HostWithFakes();
        var now = factory.Time.GetUtcNow();
        Resolve<IVenuesModule, FakeVenues>(factory.Services).Add(Venue, Rules);
        var guest = Guest(comanda: 42);
        var catalog = Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        var first = Song("video-1", "Primeira Canção");
        var second = Song("video-2", "Segunda Melodia");
        catalog.Add(first);
        catalog.Add(second);
        catalog.SetHousePlaylist(Venue.Id, second.ExternalId, first.ExternalId);

        // Quando cada interface é lida, então responde com os dados preparados: as músicas e a playlist da casa, na ordem
        (await catalog.FindAsync(Venue.Id, first.MediaId, cancellationToken)).Should().Be(first);
        (await catalog.SearchAsync(Venue.Id, first.Title, karaokeOnly: false, countMiss: true, cancellationToken)).Should().Equal(first);
        (await catalog.GetHousePlaylistAsync(Venue.Id, cancellationToken)).Should().Equal(second, first);

        // A fila
        var queue = Resolve<IQueueModule, FakeQueue>(factory.Services);
        var request = await queue.AddAsync(guest, first.MediaId, cancellationToken);
        request.IsSuccess.Should().BeTrue();
        var snapshot = await queue.GetAsync(Venue.Id, cancellationToken);
        snapshot.Now.Should().BeNull();
        snapshot.AcceptingRequests.Should().BeTrue();
        var waiting = snapshot.Next.Should().ContainSingle().Subject;
        waiting.RequestId.Should().Be(request.Value.RequestId);
        waiting.Media.Should().Be(first);
        waiting.Comanda.Should().Be(guest.Comanda);
        waiting.DeviceId.Should().Be(guest.DeviceId);
        waiting.RequestedAt.Should().Be(now);
        waiting.Position.Should().Be(1);

        // As comandas bloqueadas, em ordem crescente
        var blocks = Resolve<IComandaBlocks, FakeComandaBlocks>(factory.Services);
        (await blocks.BlockAsync(Venue.Id, 12, cancellationToken)).IsSuccess.Should().BeTrue();
        (await blocks.BlockAsync(Venue.Id, 7, cancellationToken)).IsSuccess.Should().BeTrue();
        (await blocks.ListAsync(Venue.Id, cancellationToken)).Should().Equal(7, 12);
        (await blocks.IsBlockedAsync(Venue.Id, 7, cancellationToken)).Should().BeTrue();
        (await blocks.IsBlockedAsync(Venue.Id, 8, cancellationToken)).Should().BeFalse();

        // E a TV
        var playback = Resolve<IPlaybackModule, FakePlayback>(factory.Services);
        (await playback.GetStatusAsync(Venue.Id, cancellationToken)).Connected.Should().BeFalse();
        var tv = await playback.ConnectTvAsync(Venue.Id, cancellationToken);
        (await playback.FindTvAsync(tv.Token, cancellationToken)).Should().Be(new TvIdentity(Venue.Id));
        (await playback.GetStatusAsync(Venue.Id, cancellationToken)).Connected.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task FakeQueue_toca_por_ordem_de_chegada_e_obedece_a_houseFirst()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o host com os dublês, uma playlist da casa e três pedidos: dois da comanda 1 e, depois, um da 2
        await using var factory = HostWithFakes();
        Resolve<IVenuesModule, FakeVenues>(factory.Services).Add(Venue, Rules);
        var catalog = Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        var house = Song("casa", "Música da Casa");
        MediaItem[] requested = [Song("video-1", "Um"), Song("video-2", "Dois"), Song("video-3", "Três")];
        foreach (var song in requested.Append(house))
        {
            catalog.Add(song);
        }

        catalog.SetHousePlaylist(Venue.Id, house.ExternalId);
        var queue = Resolve<IQueueModule, FakeQueue>(factory.Services);
        var one = Guest(comanda: 1);
        (await queue.AddAsync(one, requested[0].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();
        (await queue.AddAsync(one, requested[1].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();
        (await queue.AddAsync(Guest(comanda: 2), requested[2].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();

        // Quando a fila é lida, então vale a ordem de chegada
        var snapshot = await queue.GetAsync(Venue.Id, cancellationToken);
        snapshot.Next.Select(item => item.Media).Should().Equal(requested);

        // Quando começa com houseFirst, então a da casa vem antes dos pedidos
        var playing = await queue.StartAsync(Venue.Id, houseFirst: true, cancellationToken);
        playing!.Media.Should().Be(house);
        playing.Comanda.Should().BeNull();
        (await queue.FinishAsync(Venue.Id, playing.RequestId, FinishReason.Played, cancellationToken)).Should().BeTrue();

        // E sem houseFirst, vem o primeiro pedido
        playing = await queue.StartAsync(Venue.Id, houseFirst: false, cancellationToken);
        playing!.Media.Should().Be(requested[0]);
        playing.Comanda.Should().Be(1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0041:IT-01")]
    [Trait("Spec", "SPEC-0041:IT-02")]
    public async Task FakeQueue_lista_as_musicas_do_aparelho_neste_bar_uma_vez_cada_por_30_dias()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o host com os dublês, dois bares, quatro músicas e dois aparelhos da comanda 12
        await using var factory = HostWithFakes();
        var venues = Resolve<IVenuesModule, FakeVenues>(factory.Services);
        var other = new VenueInfo(new VenueId(Guid.NewGuid()), "outro-bar", "Outro Bar");
        venues.Add(Venue, Rules);
        venues.Add(other, Rules);
        var catalog = Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        var (old, repeated, single, shared) = (Song("video-1", "Um"), Song("video-2", "Dois"), Song("video-3", "Três"), Song("video-4", "Quatro"));
        foreach (var song in new[] { old, repeated, single, shared })
        {
            catalog.Add(song);
        }

        var queue = Resolve<IQueueModule, FakeQueue>(factory.Services);
        var (mine, friend) = (Guest(comanda: 12), Guest(comanda: 12));

        // E uma música pedida um dia antes das outras, e uma tirada e pedida de novo com outra comanda
        await RequestAsync(mine, old);
        var requestedOld = factory.Time.GetUtcNow();
        factory.Time.Advance(TimeSpan.FromDays(1));
        var removed = await RequestAsync(mine, repeated);
        (await queue.RemoveOwnAsync(mine, removed, cancellationToken)).IsSuccess.Should().BeTrue();
        await RequestAsync(mine, single);
        await RequestAsync(mine with { Comanda = 30 }, repeated);
        await RequestAsync(friend, shared);
        await RequestAsync(mine with { Venue = other.Id }, shared);

        // Quando a lista é lida, então vem cada música uma vez, a pedida por último primeiro, e o limite conta músicas
        (await ListAsync(mine, limit: 50)).Should().Equal(repeated, single, old);
        (await ListAsync(mine, limit: 3)).Should().Equal(repeated, single, old);
        (await ListAsync(mine, limit: 1)).Should().Equal(repeated);

        // E o outro aparelho e o outro bar têm só o que é deles
        (await ListAsync(friend, limit: 50)).Should().Equal(shared);
        (await ListAsync(mine with { Venue = other.Id }, limit: 50)).Should().Equal(shared);

        // E o pedido some quando passa de 30 dias
        factory.Time.SetUtcNow(requestedOld.AddDays(30));
        (await ListAsync(mine, limit: 50)).Should().Equal(repeated, single, old);
        factory.Time.Advance(TimeSpan.FromSeconds(1));
        (await ListAsync(mine, limit: 50)).Should().Equal(repeated, single);

        Task<IReadOnlyList<MediaItem>> ListAsync(GuestIdentity guest, int limit) => queue.ListByDeviceAsync(guest, limit, cancellationToken);

        async Task<Guid> RequestAsync(GuestIdentity guest, MediaItem song)
        {
            factory.Time.Advance(TimeSpan.FromMinutes(1));
            var request = await queue.AddAsync(guest, song.MediaId, cancellationToken);
            request.Error.Should().BeNull();
            return request.Value.RequestId;
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-01")]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task FakeQueue_e_FakeCatalog_respondem_o_resumo_e_as_buscas_preparadas()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o host com os dublês, o resumo de hoje e três buscas sem resultado preparados
        await using var factory = HostWithFakes();
        Resolve<IVenuesModule, FakeVenues>(factory.Services).Add(Venue, Rules);
        var queue = Resolve<IQueueModule, FakeQueue>(factory.Services);
        var catalog = Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        var empty = await queue.GetNightSummaryAsync(Venue.Id, Night, cancellationToken);
        var prepared = empty with { Requests = 6, TopSongs = [new RequestedSong("Evidências", "Artista de Teste", 6)] };
        queue.SetNightSummary(Venue.Id, prepared);
        SearchMiss[] misses = [new("zzzz", 3), new("forro", 2), new("xote", 1)];
        catalog.SetSearchMisses(Venue.Id, Night, misses);

        // Então a noite preparada vem como foi preparada, também quando ninguém diz qual é
        (await queue.GetNightSummaryAsync(Venue.Id, Night, cancellationToken)).Should().Be(prepared);
        (await queue.GetNightSummaryAsync(Venue.Id, night: null, cancellationToken)).Should().Be(prepared);
        (await catalog.ListSearchMissesAsync(Venue.Id, Night, limit: 10, cancellationToken)).Should().Equal(misses);
        (await catalog.ListSearchMissesAsync(Venue.Id, Night, limit: 2, cancellationToken)).Should().Equal(misses.Take(2));

        // E a outra noite vem vazia, com a faixa de 30 noites
        var before = await queue.GetNightSummaryAsync(Venue.Id, Night.AddDays(-1), cancellationToken);
        before.Night.Should().Be(Night.AddDays(-1));
        before.FirstNight.Should().Be(new DateOnly(2029, 12, 3));
        before.LastNight.Should().Be(Night);
        before.Requests.Should().Be(0);
        before.TopSongs.Should().BeEmpty();
        (await catalog.ListSearchMissesAsync(Venue.Id, Night.AddDays(-1), limit: 10, cancellationToken)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-03")]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task FakeSessions_conta_as_comandas_da_noite_e_apaga_so_as_entradas_pedidas()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a 12 em dois aparelhos, a 7 que saiu, a 12 em outro bar e, na noite seguinte, a 12 de novo
        await using var factory = HostWithFakes();
        var venues = Resolve<IVenuesModule, FakeVenues>(factory.Services);
        var other = new VenueInfo(new VenueId(Guid.NewGuid()), "outro-bar", "Outro Bar");
        venues.Add(Venue, Rules);
        venues.Add(other, Rules);
        var sessions = Resolve<ISessionsModule, FakeSessions>(factory.Services);
        await EnterAsync(Venue.Id, 12);
        await EnterAsync(Venue.Id, 12);
        await sessions.LeaveAsync(await EnterAsync(Venue.Id, 7), cancellationToken);
        await EnterAsync(other.Id, 12);
        await sessions.ResetAsync(Venue.Id, cancellationToken);
        factory.Time.Advance(TimeSpan.FromDays(1));
        await EnterAsync(Venue.Id, 12);

        // Então cada número conta uma vez, na noite e no bar dele
        (await CountAsync(Venue.Id, Night)).Should().Be(2);
        (await CountAsync(other.Id, Night)).Should().Be(1);
        (await CountAsync(Venue.Id, Night.AddDays(1))).Should().Be(1);

        // E apagar a 12 tira as duas entradas dela, uma vez só, e mais nada
        (await sessions.ForgetAsync(Venue.Id, Night, 12, cancellationToken)).Should().Be(2);
        (await sessions.ForgetAsync(Venue.Id, Night, 12, cancellationToken)).Should().Be(0);
        (await CountAsync(Venue.Id, Night)).Should().Be(1);
        (await CountAsync(other.Id, Night)).Should().Be(1);
        (await CountAsync(Venue.Id, Night.AddDays(1))).Should().Be(1);

        Task<int> CountAsync(VenueId venue, DateOnly night) => sessions.CountComandasAsync(venue, night, cancellationToken);

        async Task<string> EnterAsync(VenueId venue, int comanda)
        {
            var pin = await sessions.GetPinAsync(venue, cancellationToken);
            var entered = await sessions.EnterAsync(new EntryAttempt(venue, comanda, pin.Code, Guid.NewGuid(), "rede"), cancellationToken);
            entered.Error.Should().BeNull();
            return entered.Value.Token;
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-07")]
    public async Task FakeQueue_apaga_so_os_pedidos_da_comanda_naquela_noite_e_naquele_bar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado quatro músicas e, na primeira noite, a 12 com um pedido tirado, um tocado e um esperando, e a 7 com um esperando
        await using var factory = HostWithFakes();
        var venues = Resolve<IVenuesModule, FakeVenues>(factory.Services);
        var other = new VenueInfo(new VenueId(Guid.NewGuid()), "outro-bar", "Outro Bar");
        venues.Add(Venue, Rules);
        venues.Add(other, Rules);
        var catalog = Resolve<ICatalogModule, FakeCatalog>(factory.Services);
        MediaItem[] songs = [Song("video-1", "Um"), Song("video-2", "Dois"), Song("video-3", "Três"), Song("video-4", "Quatro")];
        foreach (var song in songs)
        {
            catalog.Add(song);
        }

        var queue = Resolve<IQueueModule, FakeQueue>(factory.Services);
        var (twelve, seven) = (Guest(comanda: 12), Guest(comanda: 7));
        var removed = await RequestAsync(twelve, songs[0]);
        (await queue.RemoveOwnAsync(twelve, removed, cancellationToken)).Error.Should().BeNull();
        var played = await RequestAsync(twelve, songs[1]);
        (await queue.StartAsync(Venue.Id, houseFirst: false, cancellationToken))!.RequestId.Should().Be(played);
        (await queue.FinishAsync(Venue.Id, played, FinishReason.Played, cancellationToken)).Should().BeTrue();
        await RequestAsync(twelve, songs[2]);
        await RequestAsync(seven, songs[2]);

        // E a 12 em outro bar e, com o mesmo aparelho, na noite seguinte
        await RequestAsync(twelve with { Venue = other.Id }, songs[2]);
        factory.Time.Advance(TimeSpan.FromDays(1));
        await RequestAsync(twelve, songs[3]);

        // Quando a primeira noite da 12 é apagada, então saem os três pedidos dela, uma vez só, e mais nada
        (await queue.ForgetAsync(Venue.Id, Night, 12, cancellationToken)).Should().Be(3);
        (await queue.ForgetAsync(Venue.Id, Night, 12, cancellationToken)).Should().Be(0);
        (await ListAsync(twelve)).Should().Equal(songs[3]);
        (await ListAsync(seven)).Should().Equal(songs[2]);
        (await ListAsync(twelve with { Venue = other.Id })).Should().Equal(songs[2]);
        (await queue.GetAsync(Venue.Id, cancellationToken)).Next.Select(item => item.Media).Should().Equal(songs[3]);

        Task<IReadOnlyList<MediaItem>> ListAsync(GuestIdentity guest) => queue.ListByDeviceAsync(guest, limit: 50, cancellationToken);

        async Task<Guid> RequestAsync(GuestIdentity guest, MediaItem song)
        {
            var request = await queue.AddAsync(guest, song.MediaId, cancellationToken);
            request.Error.Should().BeNull();
            return request.Value.RequestId;
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task AddJukerFake_troca_um_contrato_so()
    {
        // Dado um host só com o dublê do bar
        await using var factory = new JukerApiFactory(db);
        List<ServiceDescriptor> registrations = [];
        factory.ConfigureServices(services =>
        {
            services.AddJukerFake<FakeVenues>();
            registrations.AddRange(services.Where(service => ModuleContracts.Contains(service.ServiceType)));
        });

        // Quando IVenuesModule é resolvido, então é o dublê
        Resolve<IVenuesModule, FakeVenues>(factory.Services);

        // E nenhuma das outras sete é de Juker.Fakes. Lido nos registros: um módulo de verdade pode entrar antes dos que ele usa.
        registrations.Where(IsFake).Select(service => service.ServiceType).Should().Equal(typeof(IVenuesModule));
    }

    private JukerApiFactory HostWithFakes()
    {
        var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddJukerFakes());
        return factory;
    }

    // O dublê registrado: o único do contrato e o mesmo em qualquer escopo.
    private static TFake Resolve<TContract, TFake>(IServiceProvider services)
        where TContract : notnull
    {
        using var scope = services.CreateScope();
        var fake = scope.ServiceProvider.GetServices<TContract>().Should().ContainSingle().Which.Should().BeOfType<TFake>().Subject;
        services.GetRequiredService<TContract>().Should().BeSameAs(fake);
        return fake;
    }

    private static bool IsFake(ServiceDescriptor service)
    {
        var implementation = service.ImplementationType
            ?? service.ImplementationInstance?.GetType()
            ?? service.ImplementationFactory?.Method.DeclaringType;
        return implementation?.Assembly == typeof(FakeVenues).Assembly;
    }

    private static GuestIdentity Guest(int comanda) => new(Venue.Id, Night, comanda, Guid.NewGuid());

    private static MediaItem Song(string videoId, string title) => new()
    {
        MediaId = Guid.NewGuid(),
        Provider = "youtube",
        ExternalId = videoId,
        Title = title,
        Artist = "Artista de Teste",
        Kind = MediaKind.Clip,
        Duration = TimeSpan.FromMinutes(3),
        Playable = true,
    };
}
