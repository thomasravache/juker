namespace Juker.Infrastructure.Telemetry;

/// <summary>Quando avisar que o Juker responde com erro: conta as respostas 500 dos últimos 5 minutos (SPEC-0008).</summary>
public sealed class ServerErrorAlerts
{
    private const int Tolerated = 10;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private readonly Queue<DateTimeOffset> _errors = new();
    private DateTimeOffset? _troubledSince;

    /// <summary>Uma resposta 500, a esta hora.</summary>
    public void Add(DateTimeOffset at)
    {
        lock (_lock)
        {
            Forget(at);
            _errors.Enqueue(at);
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
                return [$"O Juker voltou a responder sem erro ({AlertText.Minutes(since, now)} min)."];
            }

            if (_errors.Count <= Tolerated)
            {
                return [];
            }

            _troubledSince = _errors.Peek();
            return [$"O Juker respondeu com erro {_errors.Count} vezes em 5 min."];
        }
    }

    private void Forget(DateTimeOffset now)
    {
        while (_errors.TryPeek(out var oldest) && now - oldest >= Window)
        {
            _errors.Dequeue();
        }
    }
}
