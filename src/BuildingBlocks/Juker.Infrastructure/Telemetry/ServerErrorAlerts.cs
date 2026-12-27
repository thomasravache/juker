namespace Juker.Infrastructure.Telemetry;

/// <summary>Quando avisar que o Juker responde com erro: conta as respostas 500 dos últimos 5 minutos (SPEC-0008).</summary>
public sealed class ServerErrorAlerts
{
    private const int Tolerated = 10;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    // A hora é lida antes da trava: numa rajada, um erro pode entrar com a hora um pouco depois da de quem conta.
    private static readonly TimeSpan Disorder = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private readonly List<DateTimeOffset> _errors = [];
    private DateTimeOffset? _troubledSince;

    /// <summary>Uma resposta 500, a esta hora.</summary>
    public void Add(DateTimeOffset at)
    {
        lock (_lock)
        {
            Forget(at);
            _errors.Add(at);
        }
    }

    /// <summary>Os textos que a leitura desta hora gera.</summary>
    public IReadOnlyList<string> Read(DateTimeOffset now)
    {
        lock (_lock)
        {
            Forget(now);
            if (_troubledSince is { } since)
            {
                if (_errors.Count > 0)
                {
                    return [];
                }

                _troubledSince = null;
                return [$"O Juker voltou a responder sem erro ({Math.Max(1, AlertText.Minutes(since, now))} min)."];
            }

            if (_errors.Count <= Tolerated)
            {
                return [];
            }

            _troubledSince = _errors[0];
            return [$"O Juker respondeu com erro {_errors.Count} vezes em 5 min."];
        }
    }

    // Hora no futuro é de antes de o relógio do servidor ser acertado para trás: não dá para saber se é dos últimos 5 minutos.
    private void Forget(DateTimeOffset now) => _errors.RemoveAll(at => now - at >= Window || at - now > Disorder);
}
