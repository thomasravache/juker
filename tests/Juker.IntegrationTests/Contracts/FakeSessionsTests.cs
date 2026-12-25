using AwesomeAssertions;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Entrada do cliente e da equipe nos dublês; textos e códigos são os da SPEC-0013.</summary>
[Trait("Category", "Integration")]
public sealed class FakeSessionsTests(PostgresFixture db)
{
    private static readonly Error PinInvalid = new(
        "PIN_INVALID", "Código inválido ou vencido. Confira o código na TV ou peça à equipe do bar.", ErrorType.Unauthorized);

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Cliente_entra_com_o_codigo_ou_com_o_passe_ate_a_virada_da_noite()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var pin = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);

        // Quando dois aparelhos entram com a comanda 12, um com o código e outro com o passe
        foreach (var code in new[] { pin.Code, pin.Pass })
        {
            var attempt = Attempt(host.Venue, 12, code);
            var session = (await host.Sessions.EnterAsync(attempt, cancellationToken)).Value;

            // Então cada um recebe a própria sessão, desta noite, que vale até a virada
            session.Guest.Should().Be(new GuestIdentity(host.Venue, FakesHost.Night, 12, attempt.DeviceId));
            session.ExpiresAt.Should().Be(FakesHost.NightEnd);
            (await host.Sessions.FindSessionAsync(session.Token, cancellationToken)).Should().Be(session.Guest);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Comanda_fora_da_faixa_e_passe_de_outro_bar_nao_entram()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var pin = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);

        // Quando a comanda não existe no bar ou o passe é de outro bar, então a entrada é recusada com o motivo
        (await host.Sessions.EnterAsync(Attempt(host.Venue, 301, pin.Pass), cancellationToken)).Error.Should().Be(
            new Error("COMANDA_OUT_OF_RANGE", "Comanda inválida. Confira o número na sua comanda.", ErrorType.Validation));
        (await host.Sessions.EnterAsync(Attempt(host.OtherVenue, 12, pin.Pass), cancellationToken)).Error.Should().Be(PinInvalid);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Codigo_e_passe_trocam_juntos_a_cada_quinze_minutos()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o par lido às 12:00
        await using var host = new FakesHost(db);
        var first = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);
        first.ExpiresAt.Should().Be(host.Time.GetUtcNow() + TimeSpan.FromMinutes(15));

        // Quando o relógio chega a um segundo do fim, então é o mesmo; no fim, os dois são outros
        host.Time.SetUtcNow(first.ExpiresAt - TimeSpan.FromSeconds(1));
        (await host.Sessions.GetPinAsync(host.Venue, cancellationToken)).Should().Be(first);
        host.Time.SetUtcNow(first.ExpiresAt);
        var second = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);
        second.Pass.Should().NotBe(first.Pass);
        second.Code.Should().NotBe(first.Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Sair_encerra_so_aquela_sessao()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado dois aparelhos dentro
        await using var host = new FakesHost(db);
        var guest = host.Guest(12);
        var leaving = host.Sessions.Open(host.Guest(12));
        var staying = host.Sessions.Open(guest);

        // Quando um sai, e um código inventado também "sai", então só a sessão do primeiro acaba
        await host.Sessions.LeaveAsync(leaving, cancellationToken);
        await host.Sessions.LeaveAsync("inventado", cancellationToken);
        (await host.Sessions.FindSessionAsync(leaving, cancellationToken)).Should().BeNull();
        (await host.Sessions.FindSessionAsync(staying, cancellationToken)).Should().Be(guest);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Recomecar_encerra_as_entradas_do_bar_e_troca_o_codigo_e_o_passe()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma pessoa dentro deste bar e outra no outro
        await using var host = new FakesHost(db);
        var old = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);
        var here = (await host.Sessions.EnterAsync(Attempt(host.Venue, 12, old.Pass), cancellationToken)).Value;
        var guestThere = host.Guest(12, host.OtherVenue);
        var there = host.Sessions.Open(guestThere);

        // Quando este bar recomeça, então só as entradas dele acabam
        await host.Sessions.ResetAsync(host.Venue, cancellationToken);
        (await host.Sessions.FindSessionAsync(here.Token, cancellationToken)).Should().BeNull();
        (await host.Sessions.FindSessionAsync(there, cancellationToken)).Should().Be(guestThere);

        // E o passe antigo deixa de valer na hora; o novo entra
        (await host.Sessions.EnterAsync(Attempt(host.Venue, 12, old.Pass), cancellationToken)).Error.Should().Be(PinInvalid);
        var renewed = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);
        renewed.Code.Should().NotBe(old.Code);
        (await host.Sessions.EnterAsync(Attempt(host.Venue, 12, renewed.Pass), cancellationToken)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Equipe_sai_do_painel_e_a_sessao_deixa_de_valer()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma pessoa da equipe com duas sessões abertas
        await using var host = new FakesHost(db);
        var staff = new StaffIdentity(Guid.NewGuid(), host.Venue, "Gerente");
        var password = Guid.NewGuid().ToString("N");
        host.Staff.Add(staff, "gerente", password);
        var leaving = (await host.Staff.SignInAsync("gerente", password, "rede", cancellationToken)).Value;
        var staying = (await host.Staff.SignInAsync("gerente", password, "rede", cancellationToken)).Value;

        // Quando sai de uma, então a outra continua, até vencer
        await host.Staff.SignOutAsync(leaving.Token, cancellationToken);
        (await host.Staff.FindSessionAsync(leaving.Token, cancellationToken)).Should().BeNull();
        (await host.Staff.FindSessionAsync(staying.Token, cancellationToken)).Should().Be(staff);
        host.Time.SetUtcNow(staying.ExpiresAt);
        (await host.Staff.FindSessionAsync(staying.Token, cancellationToken)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Espaco_nas_pontas_do_codigo_e_do_passe_e_ignorado()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var pin = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);

        // Quando o código ou o passe chega com espaço nas pontas, então entra
        foreach (var code in new[] { $" {pin.Code}  ", $" {pin.Pass} " })
        {
            var entry = await host.Sessions.EnterAsync(Attempt(host.Venue, 12, code), cancellationToken);
            entry.IsSuccess.Should().BeTrue("o texto enviado foi \"{0}\"", code);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Entrar_de_novo_pelo_mesmo_aparelho_encerra_so_a_sessao_anterior_dele_neste_bar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um aparelho dentro dos dois bares e outro aparelho na mesma comanda deste
        await using var host = new FakesHost(db);
        var device = Guid.NewGuid();
        var old = await EnterAsync(host, host.Venue, device, cancellationToken);
        var otherVenue = await EnterAsync(host, host.OtherVenue, device, cancellationToken);
        var otherDevice = await EnterAsync(host, host.Venue, Guid.NewGuid(), cancellationToken);

        // Quando o primeiro entra outra vez neste bar
        var current = await EnterAsync(host, host.Venue, device, cancellationToken);

        // Então só a sessão antiga dele neste bar acaba
        (await host.Sessions.FindSessionAsync(old.Token, cancellationToken)).Should().BeNull();
        foreach (var session in new[] { current, otherVenue, otherDevice })
        {
            (await host.Sessions.FindSessionAsync(session.Token, cancellationToken)).Should().Be(session.Guest);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Codigo_anterior_vale_ate_quinze_minutos_depois_de_ExpiresAt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado o par lido às 12:00, que a TV já trocou às 12:15; no outro bar, ninguém leu mais nada desde as 12:00
        await using var host = new FakesHost(db);
        var old = await host.Sessions.GetPinAsync(host.Venue, cancellationToken);
        var unread = await host.Sessions.GetPinAsync(host.OtherVenue, cancellationToken);
        host.Time.SetUtcNow(old.ExpiresAt);
        await host.Sessions.GetPinAsync(host.Venue, cancellationToken);

        // Quando falta um segundo para 12:30, então o código e o passe antigos ainda entram
        host.Time.SetUtcNow(old.ExpiresAt + TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        foreach (var code in new[] { old.Code, old.Pass })
        {
            var entry = await host.Sessions.EnterAsync(Attempt(host.Venue, 12, code), cancellationToken);
            entry.IsSuccess.Should().BeTrue("\"{0}\" ainda vale", code);
        }

        // E às 12:30 o passe antigo é recusado nos dois bares
        host.Time.SetUtcNow(old.ExpiresAt + TimeSpan.FromMinutes(15));
        (await host.Sessions.EnterAsync(Attempt(host.Venue, 12, old.Pass), cancellationToken)).Error.Should().Be(PinInvalid);
        (await host.Sessions.EnterAsync(Attempt(host.OtherVenue, 12, unread.Pass), cancellationToken)).Error.Should().Be(PinInvalid);
    }

    private static async Task<GuestSession> EnterAsync(FakesHost host, VenueId venue, Guid device, CancellationToken cancellationToken)
    {
        var pin = await host.Sessions.GetPinAsync(venue, cancellationToken);
        return (await host.Sessions.EnterAsync(Attempt(venue, 12, pin.Pass, device), cancellationToken)).Value;
    }

    private static EntryAttempt Attempt(VenueId venue, int comanda, string code, Guid? device = null) =>
        new(venue, comanda, code, device ?? Guid.NewGuid(), "rede");
}
