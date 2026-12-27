using Juker.Infrastructure.Jobs;

namespace Juker.IntegrationTests.Alerts;

/// <summary>A tarefa diária <c>prova</c>, que falha quando o teste manda.</summary>
internal sealed class ProofJob(ProofJob.Outcome outcome) : IDailyJob
{
    public string Name => "prova";

    public Task RunAsync(CancellationToken cancellationToken) =>
        outcome.Fails ? throw new InvalidOperationException("sem espaço") : Task.CompletedTask;

    /// <summary>Como a próxima execução acaba.</summary>
    public sealed class Outcome
    {
        public bool Fails { get; set; }
    }
}
