namespace Juker.Infrastructure.Jobs;

/// <summary>Uma tarefa diária de um módulo. Rodar de novo no mesmo dia tem que dar o mesmo resultado.</summary>
public interface IDailyJob
{
    /// <summary>O nome que aparece no log.</summary>
    string Name { get; }

    Task RunAsync(CancellationToken cancellationToken);
}
