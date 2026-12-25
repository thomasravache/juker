using System.Threading.Channels;
using AwesomeAssertions;
using Juker.Infrastructure;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TestModules.Outbox;
using Xunit;

namespace Juker.IntegrationTests.BuildingBlocks;

[Trait("Category", "Integration")]
public sealed class OutboxRetryTests(PostgresFixture db)
{
    private const int MaxAttempts = 5;
    private const string Pending = "pending";
    private const string Processed = "processed";

    [Fact]
    [Trait("Spec", "SPEC-0004:IT-03")]
    [Trait("Spec", "SPEC-0033:CH-01")]
    public async Task Consumidor_que_sempre_falha_leva_a_mensagem_a_failed_apos_5_tentativas_com_backoff()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma mensagem cujo consumidor sempre falha e outra mensagem saudável, com o dispatcher ligado
        var connectionString = await db.CreateDatabaseAsync();
        var time = new PassByPassClock();
        var probe = new ConsumerProbe(time);
        var venue = new VenueId(Guid.NewGuid());
        await using var host = await OutboxTestHost.StartAsync(
            connectionString, new OutboxTestHostOptions(probe, DispatcherEnabled: true, time, venue), ct);
        await time.DispatcherAsleepAsync(ct);
        await host.PublishAsync(
            venue,
            [new PoisonEvent(Guid.NewGuid(), time.GetUtcNow(), 1), new HealthyEvent(Guid.NewGuid(), time.GetUtcNow(), 2)],
            ct);
        var rows = await OutboxTables.OutboxAsync(connectionString, ct);
        var poisonId = rows.Single(row => row.Type.StartsWith(typeof(PoisonEvent).FullName + ",", StringComparison.Ordinal)).Id;
        var healthyId = rows.Single(row => row.Type.StartsWith(typeof(HealthyEvent).FullName + ",", StringComparison.Ordinal)).Id;

        // Quando o dispatcher faz a primeira entrega das duas
        await time.RunNextPassAsync(ct);

        // E o relógio avança, uma passada do dispatcher por vez, até cada próxima tentativa agendada (next_attempt_at)
        await RetryUntilExhaustedAsync(poisonId, time, probe, Row, ct);

        // Então, após 5 tentativas, a mensagem fica failed com o erro registrado
        var failed = await Row(poisonId);
        failed.Status.Should().Be("failed");
        failed.Attempts.Should().Be(MaxAttempts);
        failed.ProcessedAt.Should().BeNull();
        failed.LastError.Should().NotBeNullOrWhiteSpace().And.Contain("Falha configurada");

        // E cada nova tentativa aconteceu exatamente no fim do backoff (1, 2, 4, 8 s entre as execuções)
        var attempts = probe.Of<PoisonConsumer>();
        attempts.Should().HaveCount(MaxAttempts).And.OnlyContain(delivery => !delivery.Succeeded);
        for (var retry = 1; retry < MaxAttempts; retry++)
        {
            (attempts[retry].At - attempts[retry - 1].At).Should().Be(Backoff(retry));
        }

        // E a outra mensagem foi entregue normalmente, uma vez
        probe.Of<HealthyConsumer>().Select(delivery => delivery.Succeeded).Should().Equal(true);
        var healthy = await Row(healthyId);
        healthy.Status.Should().Be(Processed);
        healthy.ProcessedAt.Should().NotBeNull();

        // E a mensagem failed não é mais entregue
        (await host.Services.GetRequiredService<IOutboxDrainer>().DrainAsync(ct)).Should().Be(0);
        probe.Of<PoisonConsumer>().Should().HaveCount(MaxAttempts);

        Task<OutboxRow> Row(Guid id) => OutboxTables.OutboxMessageAsync(connectionString, id, ct);
    }

    // next_attempt_at = agora + 2^(attempts-1) s: 1, 2, 4 e 8 s depois das tentativas 1 a 4.
    private static TimeSpan Backoff(int attempts) => TimeSpan.FromSeconds(Math.Pow(2, attempts - 1));

    private static async Task RetryUntilExhaustedAsync(
        Guid messageId,
        PassByPassClock time,
        ConsumerProbe probe,
        Func<Guid, Task<OutboxRow>> row,
        CancellationToken ct)
    {
        for (var attempt = 1; attempt < MaxAttempts; attempt++)
        {
            var current = await row(messageId);
            current.Status.Should().Be(Pending, "a tentativa {0} de {1} falhou, mas ainda há tentativas", attempt, MaxAttempts);
            current.Attempts.Should().Be(attempt);

            var failedAt = probe.Of<PoisonConsumer>()[attempt - 1].At;
            (current.NextAttemptAt - failedAt).Should().Be(Backoff(attempt));

            while (time.GetUtcNow() < current.NextAttemptAt)
            {
                probe.Of<PoisonConsumer>().Should().HaveCount(attempt, "a próxima tentativa é só em {0:O}", current.NextAttemptAt);
                await time.RunNextPassAsync(ct);
            }

            probe.Of<PoisonConsumer>().Should().HaveCount(attempt + 1, "a tentativa agendada para {0:O} venceu", current.NextAttemptAt);
        }
    }

    /// <summary>
    /// Relógio que só anda com o dispatcher dormindo: a passada inteira, do registro da entrega ao cálculo de
    /// <c>next_attempt_at</c>, acontece num instante só, por mais lenta que a máquina esteja.
    /// </summary>
    private sealed class PassByPassClock() : FakeTimeProvider(TestClock.New().GetUtcNow())
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

        private readonly Channel<TimeSpan> _sleeps = Channel.CreateUnbounded<TimeSpan>();

        /// <summary>O único timer deste host é a espera do dispatcher entre duas passadas.</summary>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _sleeps.Writer.TryWrite(dueTime);
            return timer;
        }

        /// <summary>Espera o dispatcher terminar a passada e dormir.</summary>
        public async Task DispatcherAsleepAsync(CancellationToken ct)
        {
            var sleep = await _sleeps.Reader.ReadAsync(ct).AsTask().WaitAsync(Timeout, ct);
            sleep.Should().Be(TestClock.DispatcherInterval);
        }

        /// <summary>Acorda o dispatcher, que está dormindo, e espera a passada terminar com o relógio parado.</summary>
        public Task RunNextPassAsync(CancellationToken ct)
        {
            Advance(TestClock.DispatcherInterval);
            return DispatcherAsleepAsync(ct);
        }
    }
}
