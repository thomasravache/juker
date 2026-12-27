using AwesomeAssertions;
using Juker.Fakes;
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
