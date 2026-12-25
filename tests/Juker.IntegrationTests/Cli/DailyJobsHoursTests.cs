using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Juker.Infrastructure.Jobs;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Juker.IntegrationTests.Cli;

[Trait("Category", "Integration")]
public sealed class DailyJobsHoursTests(PostgresFixture db)
{
    private static readonly DateTimeOffset Start = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FirstRound = new(2030, 1, 1, 12, 1, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SecondRound = new(2030, 1, 2, 8, 15, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ThirdRound = new(2030, 1, 3, 8, 15, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-05")]
    public async Task Tarefas_rodam_1_minuto_depois_da_subida_e_as_05h15_de_Sao_Paulo()
    {
        var ct = TestContext.Current.CancellationToken;
        var clock = new SleepClock(Start);
        var runs = new Runs();

        // Dado o host sem a chave, que dorme até 1 minuto depois da subida
        await using var factory = new ModuleHostFactory(await db.CreateDatabaseAsync(), services => AddJobs(services, clock, runs));
        using var client = await factory.StartAsync(ct);
        await clock.AsleepUntilAsync(FirstRound, ct);

        // Quando passam 59 s nada roda; com mais 1 s as duas rodam, e o host dorme até as 05:15 de São Paulo
        clock.Advance(TimeSpan.FromSeconds(59));
        runs.All.Should().BeEmpty();
        clock.Advance(TimeSpan.FromSeconds(1));
        await clock.AsleepUntilAsync(SecondRound, ct);
        runs.All.Should().Equal(("primeira", FirstRound), ("segunda", FirstRound));

        // E no dia seguinte nada roda às 05:14:59, e as duas rodam às 05:15:00
        clock.Advance(SecondRound - TimeSpan.FromSeconds(1) - clock.GetUtcNow());
        runs.All.Should().HaveCount(2);
        clock.Advance(TimeSpan.FromSeconds(1));
        await clock.AsleepUntilAsync(ThirdRound, ct);
        runs.All.Should().Equal(
            ("primeira", FirstRound), ("segunda", FirstRound), ("primeira", SecondRound), ("segunda", SecondRound));
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:IT-05")]
    public async Task Com_a_chave_falsa_nenhuma_tarefa_roda_em_dois_dias()
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado que, com a chave verdadeira, as duas rodam
        var enabledClock = new SleepClock(Start);
        var enabledRuns = new Runs();
        await using (var enabled = await StartAsync("true", enabledClock, enabledRuns, ct))
        {
            await enabledClock.AsleepUntilAsync(FirstRound, ct);
            enabledClock.Advance(FirstRound - Start);
            await enabledClock.AsleepUntilAsync(SecondRound, ct);
            enabledRuns.All.Should().HaveCount(2);
        }

        // Quando a chave é falsa e passam dois dias, até o host desligar
        var clock = new SleepClock(Start);
        var runs = new Runs();
        await using (await StartAsync("false", clock, runs, ct))
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            clock.Advance(TimeSpan.FromDays(2));
        }

        // Então nenhuma rodou, e ninguém dormiu à espera da hora
        runs.All.Should().BeEmpty();
        clock.WakeUps.Should().NotContain(FirstRound);
    }

    private async Task<ModuleHostFactory> StartAsync(string enabled, SleepClock clock, Runs runs, CancellationToken ct)
    {
        var factory = new ModuleHostFactory(
            await db.CreateDatabaseAsync(), services => AddJobs(services, clock, runs), ("DailyJobs:Enabled", enabled));
        using var client = await factory.StartAsync(ct);
        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return factory;
    }

    private static void AddJobs(IServiceCollection services, SleepClock clock, Runs runs)
    {
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton(runs);
        services.AddDailyJob<FirstJob>();
        services.AddDailyJob<SecondJob>();
    }

    /// <summary>As execuções, na ordem, com a hora do relógio falso.</summary>
    private sealed class Runs
    {
        private readonly ConcurrentQueue<(string Name, DateTimeOffset At)> _all = new();

        public IReadOnlyList<(string Name, DateTimeOffset At)> All => [.. _all];

        public void Add(string name, DateTimeOffset at) => _all.Enqueue((name, at));
    }

    private sealed class FirstJob(Runs runs, TimeProvider time) : IDailyJob
    {
        public string Name => "primeira";

        public Task RunAsync(CancellationToken cancellationToken)
        {
            runs.Add(Name, time.GetUtcNow());
            return Task.CompletedTask;
        }
    }

    private sealed class SecondJob(Runs runs, TimeProvider time) : IDailyJob
    {
        public string Name => "segunda";

        public Task RunAsync(CancellationToken cancellationToken)
        {
            runs.Add(Name, time.GetUtcNow());
            return Task.CompletedTask;
        }
    }
}
