using AwesomeAssertions;
using Juker.Fakes;
using Juker.IntegrationTests.Queue;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O dublê da busca fora do catálogo faz o que o contrato diz (SPEC-0014, seção 6; ADR-0026).</summary>
[Trait("Category", "Integration")]
public sealed class FakeExternalCatalogTests(PostgresFixture db)
{
    private static readonly VenueInfo Rock = new(new VenueId(Guid.NewGuid()), "rock", "Bar do Rock");
    private static readonly VenueInfo Samba = new(new VenueId(Guid.NewGuid()), "samba", "Bar do Samba");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-03")]
    public async Task O_duble_guarda_o_texto_conta_por_comanda_e_recusa_na_ordem_do_contrato()
    {
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        external.SetResults("Boate Azul", Song);
        var twelve = Guest(Rock, 12);

        // A primeira busca gasta; repetir ou buscar o mesmo de outra comanda, não
        var first = (await external.SearchAsync(twelve, "Boate Azul", karaoke: false, Ct)).Value;
        first.Items.Should().Equal(Song);
        first.SearchesLeft.Should().Be(1);
        (await external.SearchAsync(twelve, " boate azul ", karaoke: false, Ct)).Value.SearchId.Should().Be(first.SearchId);
        (await external.SearchAsync(Guest(Rock, 7), "BOATE AZUL", karaoke: false, Ct)).Value.SearchesLeft.Should().Be(2);
        (await external.SearchAsync(twelve, "a", karaoke: false, Ct)).Value.Should().Be(new ExternalResults(Guid.Empty, "a", [], 1, Karaoke: false));

        // Só a comanda dela acha a busca
        (await external.FindSearchAsync(twelve, first.SearchId, Ct))!.Items.Should().Equal(Song);
        (await external.FindSearchAsync(Guest(Rock, 7), first.SearchId, Ct)).Should().BeNull();
        (await external.FindSearchAsync(Guest(Samba, 12), first.SearchId, Ct)).Should().BeNull();

        // Fornecedor fora do ar não gasta; no limite, só o texto guardado responde
        external.IsAvailable = false;
        (await external.SearchAsync(twelve, "outra", karaoke: false, Ct)).Error.Should().Be(ExternalShortcuts.Unavailable);
        external.IsAvailable = true;
        (await external.SearchAsync(twelve, "outra", karaoke: false, Ct)).Value.SearchesLeft.Should().Be(0);
        (await external.SearchAsync(twelve, "mais uma", karaoke: false, Ct)).Error.Should().Be(ExternalShortcuts.LimitReached("as 2 buscas"));
        (await external.SearchAsync(twelve, "Boate Azul", karaoke: false, Ct)).Value.Items.Should().Equal(Song);

        // Na noite seguinte a conta recomeça, e a busca antiga some
        factory.Time.Advance(TimeSpan.FromDays(1));
        (await external.FindSearchAsync(twelve, first.SearchId, Ct)).Should().BeNull();
        (await external.CountSearchesLeftAsync(twelve with { Night = twelve.Night.AddDays(1) }, Ct)).Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task O_duble_desliga_por_bar_sem_chave_e_para_a_comanda_bloqueada()
    {
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();

        // Bloqueada, a comanda 12 não busca; a 7 busca
        (await factory.Services.GetRequiredService<IComandaBlocks>().BlockAsync(Rock.Id, 12, Ct)).IsSuccess.Should().BeTrue();
        (await external.SearchAsync(Guest(Rock, 12), "Boate Azul", karaoke: false, Ct)).Error!.Code.Should().Be("COMANDA_BLOCKED");
        (await external.SearchAsync(Guest(Rock, 7), "Boate Azul", karaoke: false, Ct)).IsSuccess.Should().BeTrue();

        // Desligar vale só neste bar, e vem antes do bloqueio
        await external.SetEnabledAsync(Rock.Id, enabled: false, Ct);
        (await external.IsEnabledAsync(Rock.Id, Ct)).Should().BeFalse();
        (await external.IsEnabledAsync(Samba.Id, Ct)).Should().BeTrue();
        (await external.SearchAsync(Guest(Rock, 12), "Boate Azul", karaoke: false, Ct)).Error.Should().Be(ExternalShortcuts.Off);
        await external.SetEnabledAsync(Rock.Id, enabled: true, Ct);
        (await external.IsEnabledAsync(Rock.Id, Ct)).Should().BeTrue();

        // Sem chave, nenhum bar está ligado
        external.IsConfigured = false;
        (await external.IsEnabledAsync(Samba.Id, Ct)).Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-03")]
    public async Task O_duble_separa_os_dois_modos_e_soma_os_dois_no_limite()
    {
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        external.SetResults("Boate Azul", Song);
        var twelve = Guest(Rock, 12);
        (await external.SearchAsync(twelve, "a", karaoke: true, Ct)).Value.Should().BeEquivalentTo(new ExternalResults(Guid.Empty, "a", [], 2, Karaoke: true));

        // O mesmo texto nos dois modos são duas buscas; repetir em cada um não gasta
        var karaoke = (await external.SearchAsync(twelve, "Boate Azul", karaoke: true, Ct)).Value;
        var plain = (await external.SearchAsync(twelve, "Boate Azul", karaoke: false, Ct)).Value;
        (karaoke.Text, karaoke.Karaoke, karaoke.SearchesLeft).Should().Be(("Boate Azul", true, 1));
        (plain.Text, plain.Karaoke, plain.SearchesLeft).Should().Be(("Boate Azul", false, 0));
        foreach (var made in new[] { karaoke, plain })
        {
            made.Items.Should().Equal(Song);
            (await external.SearchAsync(twelve, "boate azul", made.Karaoke, Ct)).Value.SearchId.Should().Be(made.SearchId);
            (await external.FindSearchAsync(twelve, made.SearchId, Ct))!.Karaoke.Should().Be(made.Karaoke);
            (await external.SearchAsync(twelve, "outra", made.Karaoke, Ct)).Error.Should().Be(ExternalShortcuts.LimitReached("as 2 buscas"));
        }

        karaoke.SearchId.Should().NotBe(plain.SearchId);
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task O_duble_so_marca_como_karaoke_o_que_a_comanda_achou_cantando()
    {
        // Dado, no catálogo do dublê, a música de fora e um clipe, que a busca de karaokê da comanda 12 acha
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        var catalog = (FakeCatalog)factory.Services.GetRequiredService<ICatalogModule>();
        var clip = Song with { MediaId = Guid.NewGuid(), ExternalId = "importado01", Kind = MediaKind.Clip };
        var plain = Song with { MediaId = Guid.NewGuid(), ExternalId = "normal00001" };
        foreach (var song in new[] { Song, clip, plain })
        {
            catalog.Add(song);
        }

        external.SetResults("Boate Azul", Song, clip);
        external.SetResults("Evidências", plain, Song);
        var twelve = Guest(Rock, 12);
        var found = (await external.SearchAsync(twelve, "Boate Azul", karaoke: true, Ct)).Value;
        await external.SearchAsync(twelve, "Evidências", karaoke: false, Ct);
        await external.SearchAsync(Guest(Rock, 7), "Evidências", karaoke: false, Ct);

        // Quando outra comanda, outro bar e a 12 com o que não vale marcam, então nada muda
        await external.MarkKaraokeAsync(Guest(Rock, 7), Song.MediaId, Ct);
        await external.MarkKaraokeAsync(Guest(Samba, 12), Song.MediaId, Ct);
        await external.MarkKaraokeAsync(twelve, clip.MediaId, Ct);
        await external.MarkKaraokeAsync(twelve, plain.MediaId, Ct);
        await external.MarkKaraokeAsync(twelve, Guid.NewGuid(), Ct);
        (await KindsAsync()).Should().Equal(MediaKind.Other, MediaKind.Clip, MediaKind.Other);

        // E a 12 marca a que achou, também para quem lê a busca de novo
        await external.MarkKaraokeAsync(twelve, Song.MediaId, Ct);
        (await KindsAsync()).Should().Equal(MediaKind.Karaoke, MediaKind.Clip, MediaKind.Other);
        (await external.FindSearchAsync(twelve, found.SearchId, Ct))!.Items.Select(item => item.Kind).Should().Equal(MediaKind.Karaoke, MediaKind.Clip);

        async Task<List<MediaKind>> KindsAsync()
        {
            List<MediaKind> kinds = [];
            foreach (var song in new[] { Song, clip, plain })
            {
                kinds.Add((await catalog.FindAsync(Rock.Id, song.MediaId, Ct))!.Kind);
            }

            return kinds;
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0017:IT-04")]
    public async Task O_duble_nao_marca_para_quem_entrou_numa_noite_que_ja_acabou()
    {
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        var catalog = (FakeCatalog)factory.Services.GetRequiredService<ICatalogModule>();
        var late = Song with { MediaId = Guid.NewGuid(), ExternalId = "estudio0002" };
        catalog.Add(Song);
        catalog.Add(late);
        external.SetResults("Boate Azul", Song, late);
        var twelve = Guest(Rock, 12);
        await external.SearchAsync(twelve, "Boate Azul", karaoke: true, Ct);

        // Às 05:59 a noite dela ainda vale; às 06:00, não
        factory.Time.Advance(new TimeSpan(20, 59, 0));
        await external.MarkKaraokeAsync(twelve, Song.MediaId, Ct);
        factory.Time.Advance(TimeSpan.FromMinutes(1));
        await external.MarkKaraokeAsync(twelve, late.MediaId, Ct);

        (await catalog.FindAsync(Rock.Id, Song.MediaId, Ct))!.Kind.Should().Be(MediaKind.Karaoke);
        (await catalog.FindAsync(Rock.Id, late.MediaId, Ct))!.Kind.Should().Be(MediaKind.Other);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-02")]
    public async Task O_duble_da_10_links_por_comanda_e_nao_gasta_com_o_que_ja_conhece()
    {
        // Dado, no catálogo do dublê, uma música importada, e fora dele, mais 11
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        var catalog = (FakeCatalog)factory.Services.GetRequiredService<ICatalogModule>();
        catalog.Add(Song);
        external.SetLink("importada", Song);
        var outside = Enumerable.Range(1, 11).Select(number => Song with { MediaId = Guid.NewGuid(), Title = $"Fora {number}" }).ToList();
        foreach (var song in outside)
        {
            external.SetLink(song.Title, song);
        }

        var twelve = Guest(Rock, 12);

        // Inválido, importada e fornecedor fora do ar não gastam
        (await external.AddByLinkAsync(twelve, "https://vimeo.com/1", Ct)).Error.Should().Be(LinkShortcuts.Invalid);
        (await external.AddByLinkAsync(twelve, " importada ", Ct)).Value.Should().Be(Song);
        external.IsAvailable = false;
        (await external.AddByLinkAsync(twelve, "Fora 1", Ct)).Error.Should().Be(LinkShortcuts.Unavailable);
        (await external.AddByLinkAsync(twelve, "importada", Ct)).Value.Should().Be(Song);
        external.IsAvailable = true;

        // Dez novos gastam os 10; o 11º é recusado, e os conhecidos continuam valendo
        foreach (var song in outside[..10])
        {
            (await external.AddByLinkAsync(twelve, song.Title, Ct)).Value.Should().Be(song);
        }

        (await external.AddByLinkAsync(Guest(Rock, 12), "Fora 11", Ct)).Error.Should().Be(LinkShortcuts.LimitReached);
        (await external.AddByLinkAsync(twelve, "Fora 1", Ct)).Value.Should().Be(outside[0]);
        (await external.AddByLinkAsync(twelve, "importada", Ct)).Value.Should().Be(Song);

        // A conta é da comanda, no bar e na noite, e não mexe na das buscas
        (await external.CountSearchesLeftAsync(twelve, Ct)).Should().Be(2);
        (await external.AddByLinkAsync(Guest(Samba, 12), "Fora 11", Ct)).Value.Should().Be(outside[10]);
        external.SetLink("outra", Song with { MediaId = Guid.NewGuid() });
        (await external.AddByLinkAsync(twelve, "outra", Ct)).Error.Should().Be(LinkShortcuts.LimitReached);
        (await external.AddByLinkAsync(twelve with { Night = twelve.Night.AddDays(1) }, "outra", Ct)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-01")]
    public async Task O_duble_recusa_o_link_na_ordem_do_contrato()
    {
        await using var factory = HostWithFakes();
        var external = (FakeExternalCatalog)factory.Services.GetRequiredService<IExternalCatalog>();
        var catalog = (FakeCatalog)factory.Services.GetRequiredService<ICatalogModule>();
        catalog.Add(Song);
        external.SetLink("importada", Song);
        external.SetLink("comprida", Song with { MediaId = Guid.NewGuid(), Duration = TimeSpan.FromMinutes(12) });
        external.SetLink("privada", null);
        var seven = Guest(Rock, 7);

        // O vídeo que não serve gasta o link; o vetado, só no bar que vetou, não
        (await external.AddByLinkAsync(seven, "comprida", Ct)).Error.Should().Be(QueueErrors.MediaTooLong);
        await catalog.SetBannedAsync(Rock.Id, Song.MediaId, banned: true, Ct);
        (await external.AddByLinkAsync(seven, "importada", Ct)).Error.Should().Be(QueueErrors.MediaUnavailable);
        (await external.AddByLinkAsync(Guest(Samba, 7), "importada", Ct)).Value.Should().Be(Song);
        for (var spent = 1; spent < LinkShortcuts.Limit; spent++)
        {
            (await external.AddByLinkAsync(seven, "privada", Ct)).Error.Should().Be(QueueErrors.MediaUnavailable);
        }

        (await external.AddByLinkAsync(seven, "privada", Ct)).Error.Should().Be(LinkShortcuts.LimitReached);

        // O bloqueio vem antes do link, e o bar desligado, antes do bloqueio
        (await factory.Services.GetRequiredService<IComandaBlocks>().BlockAsync(Rock.Id, 7, Ct)).IsSuccess.Should().BeTrue();
        (await external.AddByLinkAsync(seven, "https://vimeo.com/1", Ct)).Error.Should().Be(QueueErrors.ComandaBlocked);
        await external.SetEnabledAsync(Rock.Id, enabled: false, Ct);
        (await external.AddByLinkAsync(seven, "https://vimeo.com/1", Ct)).Error.Should().Be(ExternalShortcuts.Off);
    }

    private static MediaItem Song { get; } = new()
    {
        MediaId = Guid.NewGuid(),
        Provider = "youtube",
        ExternalId = "estudio0001",
        Title = "Boate Azul de Fora",
        Artist = "Canal de Fora",
        Kind = MediaKind.Other,
        Duration = TimeSpan.FromMinutes(3),
        Playable = true,
    };

    private static GuestIdentity Guest(VenueInfo venue, int comanda) => new(venue.Id, new DateOnly(2030, 1, 1), comanda, Guid.NewGuid());

    // Os dois bares aceitam 2 buscas por comanda.
    private JukerApiFactory HostWithFakes()
    {
        var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddJukerFakes());
        var venues = (FakeVenues)factory.Services.GetRequiredService<IVenuesModule>();
        foreach (var venue in new[] { Rock, Samba })
        {
            venues.Add(venue, new VenueRules { ComandaMin = 1, ComandaMax = 300, ExternalSearchesPerComanda = 2 });
        }

        return factory;
    }
}
