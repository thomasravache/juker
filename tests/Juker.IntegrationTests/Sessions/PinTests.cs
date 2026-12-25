using AwesomeAssertions;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class PinTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0013:IT-01")]
    public async Task Dez_leituras_ao_mesmo_tempo_de_um_bar_novo_dao_o_mesmo_par_ate_a_troca()
    {
        // Dado o Bar do Rock, de que ninguém leu o código ainda
        await using var host = new SessionsHost(db);

        // Quando dez leituras saem juntas
        Func<ISessionsModule, CancellationToken, Task<VenuePin>> read = (sessions, ct) => sessions.GetPinAsync(SessionsHost.Rock.Id, ct);
        var pins = await host.TogetherAsync([.. Enumerable.Repeat(read, 10)]);

        // Então todas trazem o mesmo par, até 12:15
        pins.Distinct().Should().ContainSingle();
        pins[0].ExpiresAt.Should().BeExactly(SessionsHost.Noon.AddMinutes(15));

        // E ele é o mesmo às 12:14 e outro às 12:15
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(14));
        (await host.PinAsync()).Should().Be(pins[0]);
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(15));
        var next = await host.PinAsync();
        next.Pass.Should().NotBe(pins[0].Pass);
        next.ExpiresAt.Should().BeExactly(SessionsHost.Noon.AddMinutes(30));
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-01")]
    public async Task Reiniciar_o_Juker_nao_muda_o_codigo_da_TV_nem_derruba_quem_entrou()
    {
        // Dado o par na TV e alguém dentro
        await using var before = new SessionsHost(db);
        var pin = await before.PinAsync();
        var session = await before.OpenAsync(Guid.NewGuid(), 12, pin.Pass);

        // Quando outro Juker sobe no mesmo banco, então o par é o mesmo e a sessão vale
        await using var after = new SessionsHost(db, before.ConnectionString);
        (await after.PinAsync()).Should().Be(pin);
        (await after.FindAsync(session)).Should().Be(session.Guest);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-03")]
    public async Task O_par_das_doze_horas_entra_ate_meio_dia_e_vinte_e_nove()
    {
        // Dado o par lido às 12:00
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Quando dois aparelhos tentam às 12:29, então um entra com o código e o outro com o passe
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(29));
        await host.OpenAsync(Guid.NewGuid(), 12, pin.Code);
        await host.OpenAsync(Guid.NewGuid(), 13, pin.Pass);

        // E às 12:30 o passe já não entra, e o que está na TV entra
        host.Time.SetUtcNow(SessionsHost.Noon.AddMinutes(30));
        var device = Guid.NewGuid();
        (await host.EnterAsync(device, 14, pin.Pass)).Error.Should().Be(EntryErrors.PinInvalid);
        await host.OpenAsync(device, 14, (await host.PinAsync()).Pass);
    }
}
