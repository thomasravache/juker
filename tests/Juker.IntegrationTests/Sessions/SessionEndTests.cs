using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class SessionEndTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0013:IT-10")]
    public async Task A_sessao_vale_ate_a_virada_da_noite()
    {
        await using var host = await SessionsHost.StartAsync(db);
        var session = await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync()).Pass);

        // Então ela vale às 05:59 e não mais às 06:00 em São Paulo
        host.Time.SetUtcNow(InSaoPaulo(2, 5, 59));
        (await host.FindAsync(session)).Should().Be(session.Guest);
        host.Time.SetUtcNow(InSaoPaulo(2, 6, 0));
        (await host.FindAsync(session)).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-10")]
    public async Task Virada_mudada_no_meio_da_noite_vale_para_quem_ja_entrou()
    {
        // Dado uma sessão aberta às 23:00 e outra às 02:00, da mesma noite
        await using var host = await SessionsHost.StartAsync(db);
        host.Time.SetUtcNow(InSaoPaulo(4, 23, 0));
        var early = await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync()).Pass);
        host.Time.SetUtcNow(InSaoPaulo(5, 2, 0));
        var late = await host.OpenAsync(Guid.NewGuid(), 15, (await host.PinAsync()).Pass);

        // Então elas valem com a virada às 06:00 e às 05:00, e não com a virada à 01:00, que já passou
        await ShouldBeInAsync(true);
        host.SetNightCutoff(SessionsHost.Rock, new TimeOnly(5, 0));
        await ShouldBeInAsync(true);
        host.SetNightCutoff(SessionsHost.Rock, new TimeOnly(1, 0));
        await ShouldBeInAsync(false);

        // E, se a virada passa para as 08:00, elas valem além das 06:00 em que acabariam
        host.SetNightCutoff(SessionsHost.Rock, new TimeOnly(8, 0));
        host.Time.SetUtcNow(InSaoPaulo(5, 7, 59));
        await ShouldBeInAsync(true);
        host.Time.SetUtcNow(InSaoPaulo(5, 8, 0));
        await ShouldBeInAsync(false);

        async Task ShouldBeInAsync(bool inside)
        {
            foreach (var session in new[] { early, late })
            {
                (await host.FindAsync(session)).Should().Be(inside ? session.Guest : null);
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-11")]
    public async Task Sair_encerra_so_aquela_sessao_e_nao_zera_a_conta_de_numeros()
    {
        // Dado dois aparelhos dentro, um deles com a 12 já corrigida para a 15
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();
        await host.OpenAsync(device, 12, pin.Pass);
        var session = await host.OpenAsync(device, 15, pin.Pass);
        var other = await host.OpenAsync(Guid.NewGuid(), 15, pin.Pass);
        (await host.FindAsync(session)).Should().Be(session.Guest);

        // Quando ele sai, duas vezes, e um código inventado também "sai"
        await host.LeaveAsync(session.Token);
        await host.LeaveAsync(session.Token);
        await host.LeaveAsync("codigo-inventado");

        // Então só a sessão dele acabou
        (await host.FindAsync(session)).Should().BeNull();
        (await host.FindAsync("codigo-inventado")).Should().BeNull();
        (await host.FindAsync(other)).Should().Be(other.Guest);

        // E, ao voltar, a 16 é recusada e a 15 entra
        (await host.EnterAsync(device, 16, pin.Pass)).Error.Should().Be(EntryErrors.DeviceComandaLimit(15));
        await host.OpenAsync(device, 15, pin.Pass);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-12")]
    public async Task Recomecar_encerra_todas_as_entradas_do_bar_mesmo_as_que_chegam_junto()
    {
        const int Entries = 10;
        await using var host = await SessionsHost.StartAsync(db);

        // Dado duas pessoas no Bar do Rock e uma no Bar do Samba
        var firstPin = await host.PinAsync();
        var inside = new List<GuestSession>
        {
            await host.OpenAsync(Guid.NewGuid(), 12, firstPin.Pass),
            await host.OpenAsync(Guid.NewGuid(), 15, firstPin.Pass),
        };
        var sambaPin = await host.PinAsync(SessionsHost.Samba);
        var inSamba = await host.OpenAsync(Guid.NewGuid(), 40, sambaPin.Pass, venue: SessionsHost.Samba);

        // Várias vezes: uma corrida só poderia dar certo por sorte. Cada rodada numa rede, para as recusas não chegarem ao limite.
        for (var round = 1; round <= 10; round++)
        {
            var network = $"rede-{round}";
            var oldPin = await host.PinAsync();

            // Quando o bar recomeça junto com dez entradas de aparelhos novos com o passe antigo
            Func<ISessionsModule, CancellationToken, Task<Result<GuestSession>?>> enter = async (sessions, ct) =>
                await sessions.EnterAsync(new EntryAttempt(SessionsHost.Rock.Id, 12, oldPin.Pass, Guid.NewGuid(), network), ct);
            Func<ISessionsModule, CancellationToken, Task<Result<GuestSession>?>> reset = async (sessions, ct) =>
            {
                await sessions.ResetAsync(SessionsHost.Rock.Id, ct);
                return null;
            };
            var results = await host.TogetherAsync<Result<GuestSession>?>([.. Enumerable.Repeat(enter, Entries), reset]);

            // Então quem chegou depois foi recusado, e nenhuma sessão aberta com o passe antigo vale
            var entries = results.OfType<Result<GuestSession>>().ToList();
            entries.Should().HaveCount(Entries);
            entries.Where(entry => entry.IsFailure).Should().AllSatisfy(entry => entry.Error.Should().Be(EntryErrors.PinInvalid));
            inside.AddRange(entries.Where(entry => entry.IsSuccess).Select(entry => entry.Value));
            foreach (var session in inside)
            {
                (await host.FindAsync(session)).Should().BeNull("rodada {0}", round);
            }

            // E o passe antigo não entra mais, e o novo entra
            var newPin = await host.PinAsync();
            newPin.Pass.Should().NotBe(oldPin.Pass);
            (await host.EnterAsync(Guid.NewGuid(), 12, oldPin.Pass, network)).Error.Should().Be(EntryErrors.PinInvalid);
            var newcomer = await host.OpenAsync(Guid.NewGuid(), 12, newPin.Pass, network);
            (await host.FindAsync(newcomer)).Should().Be(newcomer.Guest);
            inside = [newcomer];
        }

        // E nada mudou no Bar do Samba
        (await host.FindAsync(inSamba)).Should().Be(inSamba.Guest);
        (await host.PinAsync(SessionsHost.Samba)).Should().Be(sambaPin);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-12")]
    public async Task Recomecar_nao_zera_a_conta_de_numeros_do_aparelho()
    {
        // Dado um aparelho com a 12 já corrigida para a 15
        await using var host = await SessionsHost.StartAsync(db);
        var pin = await host.PinAsync();
        var device = Guid.NewGuid();
        await host.OpenAsync(device, 12, pin.Pass);
        await host.OpenAsync(device, 15, pin.Pass);

        // Quando o bar recomeça, então a 16 continua recusada e a 15 entra
        await host.ResetAsync(SessionsHost.Rock);
        var newPin = await host.PinAsync();
        (await host.EnterAsync(device, 16, newPin.Pass)).Error.Should().Be(EntryErrors.DeviceComandaLimit(15));
        await host.OpenAsync(device, 15, newPin.Pass);
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-14")]
    public async Task Limpeza_diaria_apaga_so_a_entrada_com_mais_de_trinta_dias()
    {
        await using var host = await SessionsHost.StartAsync(db);

        // Dado uma entrada de 1º de janeiro e outra do dia 20, as duas no banco
        var old = await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync()).Pass);
        host.Time.SetUtcNow(new DateTimeOffset(2030, 1, 20, 12, 0, 0, TimeSpan.Zero));
        var recent = await host.OpenAsync(Guid.NewGuid(), 15, (await host.PinAsync()).Pass);
        var table = await TableOfAsync(host, old);
        (await RowsOfAsync(host, table)).Should().HaveCount(2);

        // Quando a limpeza roda duas vezes em 5 de fevereiro
        host.Time.SetUtcNow(new DateTimeOffset(2030, 2, 5, 12, 0, 0, TimeSpan.Zero));
        await host.Factory.RunDailyJobsAsync();
        await host.Factory.RunDailyJobsAsync();

        // Então a tabela de entradas tem só a segunda
        (await RowsOfAsync(host, table)).Should().ContainSingle()
            .Which.Mentions(DatabaseRows.HashText(recent.Token)).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-14")]
    public async Task Limpeza_diaria_conta_trinta_dias_e_vale_para_todos_os_bares()
    {
        // Dado uma entrada em cada bar, no mesmo instante
        await using var host = await SessionsHost.StartAsync(db);
        var inRock = await host.OpenAsync(Guid.NewGuid(), 12, (await host.PinAsync(SessionsHost.Rock)).Pass, venue: SessionsHost.Rock);
        await host.OpenAsync(Guid.NewGuid(), 40, (await host.PinAsync(SessionsHost.Samba)).Pass, venue: SessionsHost.Samba);
        var table = await TableOfAsync(host, inRock);

        // Quando a limpeza roda um dia antes dos 30 e um dia depois, então as duas ficam e depois somem juntas
        host.Time.SetUtcNow(SessionsHost.Noon.AddDays(29));
        await host.Factory.RunDailyJobsAsync();
        (await RowsOfAsync(host, table)).Should().HaveCount(2);
        host.Time.SetUtcNow(SessionsHost.Noon.AddDays(31));
        await host.Factory.RunDailyJobsAsync();
        (await RowsOfAsync(host, table)).Should().BeEmpty();
    }

    // Em janeiro de 2030, com o instante em UTC, como o relógio de verdade o devolve.
    private static DateTimeOffset InSaoPaulo(int day, int hour, int minute) =>
        new DateTimeOffset(2030, 1, day, hour, minute, 0, TimeSpan.FromHours(-3)).ToUniversalTime();

    private static async Task<string> TableOfAsync(SessionsHost host, GuestSession session) =>
        (await DatabaseRows.ReadAsync(host.Factory))
            .Should().ContainSingle(row => row.Mentions(DatabaseRows.HashText(session.Token))).Subject.Table;

    private static async Task<IReadOnlyList<DatabaseRow>> RowsOfAsync(SessionsHost host, string table) =>
        [.. (await DatabaseRows.ReadAsync(host.Factory)).Where(row => string.Equals(row.Table, table, StringComparison.Ordinal))];
}
