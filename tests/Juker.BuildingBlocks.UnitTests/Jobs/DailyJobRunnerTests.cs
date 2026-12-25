using AwesomeAssertions;
using Juker.BuildingBlocks.UnitTests.Cli;
using Juker.Infrastructure;
using Juker.Infrastructure.Jobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.BuildingBlocks.UnitTests.Jobs;

[Trait("Category", "Unit")]
public sealed class DailyJobRunnerTests
{
    // Só contra impasse: nada aqui espera o tempo passar.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0034:UT-06")]
    public async Task Tarefa_que_falha_nao_para_as_outras_e_o_log_ganha_um_erro_com_o_nome_dela(bool timesOut)
    {
        // Dado três tarefas, com a segunda falhando (também quando a falha é um cancelamento que ninguém pediu)
        Exception failure = timesOut ? new TaskCanceledException("tempo esgotado") : new InvalidOperationException("sem espaço");
        var round = new Round { Failure = failure };
        using var log = new RecordedLog();
        await using var provider = BuildProvider(round, log, services => services
            .AddDailyJob<FirstJob>()
            .AddDailyJob<SecondJob>()
            .AddDailyJob<ThirdJob>());

        // Quando a rodada acontece
        var failed = await provider.GetRequiredService<DailyJobRunner>()
            .RunAsync(TestContext.Current.CancellationToken).WaitAsync(Timeout, TestContext.Current.CancellationToken);

        // Então as três rodam na ordem do registro, uma de cada vez, cada uma com o seu serviço, já descartado
        round.Steps.Should().Equal(
            "primeira começa", "primeira acaba", "segunda começa", "segunda acaba", "terceira começa", "terceira acaba");
        round.Tools.Should().HaveCount(3).And.OnlyHaveUniqueItems().And.OnlyContain(tool => tool.Disposed);

        // E só a segunda aparece como falha
        failed.Should().Equal("segunda");
        var error = log.Errors.Should().ContainSingle().Subject;
        error.Message.Should().Contain("segunda");
        error.Exception.Should().BeSameAs(failure);

        // E cada tarefa terminada deixa uma linha de informação com o nome
        foreach (var name in new[] { "primeira", "terceira" })
        {
            log.Entries.Should().ContainSingle(entry =>
                entry.Level == LogLevel.Information && entry.Message.Contains(name, StringComparison.Ordinal));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0034:UT-06")]
    public async Task Rodada_cancelada_no_meio_da_primeira_nao_roda_as_outras_nem_registra_erro()
    {
        var round = new Round();
        using var log = new RecordedLog();
        await using var provider = BuildProvider(round, log, services => services
            .AddDailyJob<WaitingJob>()
            .AddDailyJob<SecondJob>()
            .AddDailyJob<ThirdJob>());
        using var shutdown = new CancellationTokenSource();

        // Quando o servidor desliga com a primeira tarefa no meio
        var running = provider.GetRequiredService<DailyJobRunner>().RunAsync(shutdown.Token);
        await round.Waiting.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await shutdown.CancelAsync();
        await EndAsync(running);

        // Então as outras não rodam e o log não ganha erro
        round.Steps.Should().Equal("espera começa");
        log.Errors.Should().BeEmpty();
    }

    // O contrato não diz se a rodada cancelada volta ou lança o cancelamento: aqui valem os dois.
    private static async Task EndAsync(Task running)
    {
        try
        {
            await running.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }
        catch (OperationCanceledException) when (running.IsCanceled)
        {
            // rodada cancelada
        }
    }

    private static ServiceProvider BuildProvider(Round round, RecordedLog log, Action<IServiceCollection> addJobs)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(log));
        services.AddJukerInfrastructure(new ConfigurationBuilder().Build());
        services.AddSingleton(round);
        services.AddScoped<ScopedTool>();
        addJobs(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    /// <summary>O que as tarefas de uma rodada anotaram.</summary>
    private sealed class Round
    {
        private readonly Lock _lock = new();
        private readonly List<string> _steps = [];
        private readonly List<ScopedTool> _tools = [];

        /// <summary>A falha da segunda tarefa, se ela falha.</summary>
        public Exception? Failure { get; init; }

        /// <summary>Completa quando a <see cref="WaitingJob"/> está no meio do trabalho.</summary>
        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<string> Steps
        {
            get
            {
                lock (_lock)
                {
                    return [.. _steps];
                }
            }
        }

        public IReadOnlyList<ScopedTool> Tools
        {
            get
            {
                lock (_lock)
                {
                    return [.. _tools];
                }
            }
        }

        public void Begin(string name, ScopedTool tool)
        {
            lock (_lock)
            {
                _steps.Add($"{name} começa");
                _tools.Add(tool);
            }
        }

        public void End(string name)
        {
            lock (_lock)
            {
                _steps.Add($"{name} acaba");
            }
        }
    }

    private sealed class ScopedTool : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class FirstJob(Round round, ScopedTool tool) : IDailyJob
    {
        public string Name => "primeira";

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            round.Begin(Name, tool);
            await Task.Yield();
            round.End(Name);
        }
    }

    private sealed class SecondJob(Round round, ScopedTool tool) : IDailyJob
    {
        public string Name => "segunda";

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            round.Begin(Name, tool);
            await Task.Yield();
            round.End(Name);
            if (round.Failure is { } failure)
            {
                throw failure;
            }
        }
    }

    private sealed class ThirdJob(Round round, ScopedTool tool) : IDailyJob
    {
        public string Name => "terceira";

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            round.Begin(Name, tool);
            await Task.Yield();
            round.End(Name);
        }
    }

    /// <summary>Fica no meio do trabalho até o servidor desligar.</summary>
    private sealed class WaitingJob(Round round, ScopedTool tool) : IDailyJob
    {
        public string Name => "espera";

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            round.Begin(Name, tool);
            round.Waiting.SetResult();
            await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            round.End(Name);
        }
    }
}
