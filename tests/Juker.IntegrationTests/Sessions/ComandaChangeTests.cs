using AwesomeAssertions;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class ComandaChangeTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0013:IT-07")]
    public async Task O_aparelho_corrige_a_comanda_uma_vez_por_noite()
    {
        // Dado um aparelho que entrou com a 12, de novo com a 12 e depois com a 15
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();
        await host.OpenAsync(device, 12, pin.Pass);
        await host.OpenAsync(device, 12, pin.Pass);
        var corrected = await host.OpenAsync(device, 15, pin.Pass);
        corrected.Guest.Comanda.Should().Be(15);

        // Quando tenta a 16 e a 12, então as duas são recusadas e a sessão da 15 continua
        (await host.EnterAsync(device, 16, pin.Pass)).Error.Should().Be(EntryErrors.DeviceComandaLimit(15));
        (await host.EnterAsync(device, 12, pin.Pass)).Error.Should().Be(EntryErrors.DeviceComandaLimit(15));
        (await host.FindAsync(corrected)).Should().Be(corrected.Guest);

        // E com a 15 ele entra, quantas vezes quiser, e outro aparelho entra com a 16
        await host.OpenAsync(device, 15, pin.Pass);
        await host.OpenAsync(device, 15, pin.Pass);
        await host.OpenAsync(Guid.NewGuid(), 16, pin.Pass);

        // E às 06:00 do dia seguinte em São Paulo a conta recomeça
        host.Time.SetUtcNow(new DateTimeOffset(2030, 1, 2, 9, 0, 0, TimeSpan.Zero));
        var nextNight = await host.OpenAsync(device, 12, (await host.PinAsync()).Code);
        nextNight.Guest.Should().Be(new GuestIdentity(SessionsHost.Rock.Id, new DateOnly(2030, 1, 2), 12, device));
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-07")]
    public async Task Troca_recusada_com_o_codigo_certo_nao_gasta_tentativa_e_o_codigo_errado_e_recusado_antes()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();
        await host.OpenAsync(device, 12, pin.Code);
        await host.OpenAsync(device, 15, pin.Code);

        // Quando ele insiste na 16 com o código certo mais vezes do que os 5 erros que o limite aguenta
        for (var time = 1; time <= 6; time++)
        {
            (await host.EnterAsync(device, 16, pin.Code)).Error.Should().Be(EntryErrors.DeviceComandaLimit(15));
        }

        // Então a recusa é sempre a da troca, e só com o código errado é a do código
        (await host.EnterAsync(device, 16, host.WrongCode)).Error.Should().Be(EntryErrors.PinInvalid);
        await host.OpenAsync(device, 15, pin.Code);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-09")]
    public async Task Tres_comandas_ao_mesmo_tempo_no_mesmo_aparelho_dao_duas_entradas_e_uma_sessao()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();

        // Várias vezes, cada uma com um aparelho novo: uma corrida só poderia dar certo por sorte.
        for (var round = 1; round <= 10; round++)
        {
            // Quando o aparelho entra com 12, 15 e 16 ao mesmo tempo
            var device = Guid.NewGuid();
            var results = await host.TogetherAsync([EnterWith(12), EnterWith(15), EnterWith(16)]);

            // Então duas são aceitas e só uma das duas sessões vale
            var opened = results.Where(result => result.IsSuccess).Select(result => result.Value).ToList();
            opened.Should().HaveCount(2, "rodada {0}", round);
            var found = new List<GuestIdentity>();
            foreach (var session in opened)
            {
                if (await host.FindAsync(session) is { } guest)
                {
                    guest.Should().Be(session.Guest);
                    found.Add(guest);
                }
            }

            // E a recusada cita a comanda da sessão que ficou, que é a última aceita
            var current = found.Should().ContainSingle("rodada {0}", round).Subject;
            results.Should().ContainSingle(result => result.IsFailure)
                .Which.Error.Should().Be(EntryErrors.DeviceComandaLimit(current.Comanda));

            Func<ISessionsModule, CancellationToken, Task<Result<GuestSession>>> EnterWith(int comanda) => (sessions, ct) =>
                sessions.EnterAsync(new EntryAttempt(SessionsHost.Rock.Id, comanda, pin.Pass, device, SessionsHost.BarNetwork), ct);
        }
    }
}
