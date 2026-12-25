#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0034): lança NotImplementedException até a implementação
namespace Juker.Infrastructure.Jobs;

/// <summary>Uma rodada das tarefas diárias: uma de cada vez, na ordem do registro, cada uma num escopo próprio.</summary>
public sealed class DailyJobRunner
{
    /// <summary>Roda todas as tarefas uma vez e devolve o <see cref="IDailyJob.Name"/> das que falharam.</summary>
    public Task<IReadOnlyList<string>> RunAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
}
