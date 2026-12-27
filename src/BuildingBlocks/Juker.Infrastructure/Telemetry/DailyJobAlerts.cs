namespace Juker.Infrastructure.Telemetry;

/// <summary>Quando avisar que uma tarefa diária falhou: uma vez, até ela dar certo (SPEC-0008).</summary>
public sealed class DailyJobAlerts
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Type, JobState> _jobs = [];

    /// <summary>Como a tarefa terminou.</summary>
    /// <param name="job">A classe da tarefa, que a identifica: a que nem chega a ser criada não diz o nome dela.</param>
    /// <param name="name">O nome que vai no aviso.</param>
    /// <param name="failed">Se terminou com exceção.</param>
    public void Report(Type job, string name, bool failed)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(name);

        lock (_lock)
        {
            var wasAlerted = _jobs.TryGetValue(job, out var state) && state.Alerted;
            _jobs[job] = new JobState(name, failed, wasAlerted);
        }
    }

    /// <summary>Os textos que esta leitura gera.</summary>
    public IReadOnlyList<string> Read()
    {
        lock (_lock)
        {
            List<string> texts = [];
            foreach (var (job, state) in _jobs.Where(entry => entry.Value.Failed != entry.Value.Alerted).ToList())
            {
                texts.Add(state.Failed
                    ? $"A tarefa diária {state.Name} falhou."
                    : $"A tarefa diária {state.Name} voltou a funcionar.");
                _jobs[job] = state with { Alerted = state.Failed };
            }

            return texts;
        }
    }

    /// <param name="Name">O nome da tarefa.</param>
    /// <param name="Failed">Se a última execução falhou.</param>
    /// <param name="Alerted">Se há um aviso aberto.</param>
    private sealed record JobState(string Name, bool Failed, bool Alerted);
}
