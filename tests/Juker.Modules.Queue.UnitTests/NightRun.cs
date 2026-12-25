using Juker.Modules.Queue.Domain;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Um bar que toca a noite gerada pela ordem justa e guarda o histórico: o que começou, como acabou e quem esperava.</summary>
internal sealed class NightRun
{
    private const int MaxPending = 3;

    private readonly List<NightRequest> _waiting = [];
    private readonly List<NightStart> _starts = [];
    private readonly Dictionary<int, int> _waitingSince = [];
    private DateTimeOffset _clock = new(2030, 1, 1, 20, 0, 0, TimeSpan.Zero);
    private int _requests;

    public NightRun()
    {
    }

    private NightRun(NightRun other)
    {
        _waiting = [.. other._waiting];
        _starts = [.. other._starts];
        _waitingSince = new Dictionary<int, int>(other._waitingSince);
        _clock = other._clock;
        _requests = other._requests;
    }

    public IReadOnlyList<NightRequest> Waiting => _waiting;

    public IReadOnlyList<NightStart> Starts => _starts;

    private bool IsPlaying => _starts is [.., { End: null }];

    public NightRun Copy() => new(this);

    /// <summary>A fila que os clientes veem agora.</summary>
    public IReadOnlyList<NightRequest> Order() => FairOrder.Sort(
        [.. _starts.Where(start => start.Counts).Select(start => new ComandaMoment(start.Comanda, start.At))],
        _waiting,
        request => new ComandaMoment(request.Comanda, request.At));

    /// <summary>Quantas músicas já tinham começado quando a comanda passou a esperar, sem parar desde então.</summary>
    public int WaitingSince(int comanda) => _waitingSince[comanda];

    /// <summary>Faz o passo e diz se ele mudou alguma coisa.</summary>
    public bool Do(NightStep step)
    {
        _clock = _clock.AddMinutes(step.Minutes);
        return step.Action switch
        {
            NightAction.Request => Request(step.Comanda),
            NightAction.Leave => Leave(step.Comanda),
            NightAction.Next => Finish(step.End) | StartNext(),
            _ => Finish(step.End),
        };
    }

    private bool Request(int comanda)
    {
        var pending = _waiting.Count(request => request.Comanda == comanda);
        if (pending == MaxPending)
        {
            return false;
        }

        if (pending == 0)
        {
            _waitingSince[comanda] = _starts.Count;
        }

        _waiting.Add(new NightRequest(++_requests, comanda, _clock));
        return true;
    }

    private bool Leave(int comanda)
    {
        var index = _waiting.FindIndex(request => request.Comanda == comanda);
        if (index < 0)
        {
            return false;
        }

        _waiting.RemoveAt(index);
        return true;
    }

    private bool Finish(NightEnd end)
    {
        if (!IsPlaying)
        {
            return false;
        }

        _starts[^1] = _starts[^1] with { End = end };
        return true;
    }

    private bool StartNext()
    {
        if (_waiting.Count == 0)
        {
            return false;
        }

        var next = Order()[0];
        _waiting.Remove(next);
        _starts.Add(new NightStart(next, _clock, _waiting.Exists(request => request.Comanda != next.Comanda), End: null));
        return true;
    }
}
