using AwesomeAssertions;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

/// <summary>Quantas comandas entraram numa noite (SPEC-0039, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ComandaCountTests(PostgresFixture db)
{
    private static readonly DateOnly Night = new(2030, 1, 1);

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-03")]
    public async Task Cada_numero_conta_uma_vez_e_sair_ou_recomecar_nao_desconta()
    {
        await using var host = await SessionsHost.StartAsync(db);
        (await CountAsync(host, Night)).Should().Be(0);

        // Dado a 12 em dois aparelhos, a 7 que sai e volta e a 20 corrigida para 30
        var code = (await host.PinAsync()).Code;
        var (seven, twenty) = (Guid.NewGuid(), Guid.NewGuid());
        await host.OpenAsync(Guid.NewGuid(), 12, code);
        await host.OpenAsync(Guid.NewGuid(), 12, code);
        await host.LeaveAsync((await host.OpenAsync(seven, 7, code)).Token);
        await host.OpenAsync(seven, 7, code);
        await host.OpenAsync(twenty, 20, code);
        await host.OpenAsync(twenty, 30, code);

        // E, depois de recomeçar a fila, a 12 de novo
        await host.ResetAsync(SessionsHost.Rock);
        await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync()).Code);

        // Então são a 7, a 12, a 20 e a 30, só neste bar
        (await CountAsync(host, Night)).Should().Be(4);
        (await CountAsync(host, Night, SessionsHost.Samba)).Should().Be(0);

        // E a 7 que entra na noite seguinte conta só nela
        host.Time.Advance(TimeSpan.FromDays(1));
        await host.OpenAsync(seven, 7, (await host.PinAsync()).Code);
        (await CountAsync(host, Night.AddDays(1))).Should().Be(1);
        (await CountAsync(host, Night)).Should().Be(4);
    }

    private static Task<int> CountAsync(SessionsHost host, DateOnly night, VenueInfo? venue = null) =>
        host.CallAsync((sessions, ct) => sessions.CountComandasAsync((venue ?? SessionsHost.Rock).Id, night, ct));
}
