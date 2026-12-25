using AwesomeAssertions;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Conta o que as noites geradas exercitaram: sem estes casos, as propriedades valeriam à toa.</summary>
internal sealed class NightCoverage
{
    private readonly Dictionary<string, int> _seen = new(StringComparer.Ordinal)
    {
        ["noite de uma comanda só"] = 0,
        ["noite de oito comandas"] = 0,
        ["noite de sessenta passos"] = 0,
        ["pedidos de duas comandas no mesmo instante"] = 0,
        ["começos de duas comandas no mesmo instante"] = 0,
        ["música pulada"] = 0,
        ["música que falhou com outra comanda esperando"] = 0,
        ["pedido tirado da fila"] = 0,
        ["comanda com três esperando"] = 0,
        ["comanda que tocou, parou de esperar e voltou"] = 0,
        ["comanda que saiu da fila sem tocar e voltou"] = 0,
    };

    private readonly HashSet<int> _left = [];
    private int _waitingBefore;

    /// <summary>Uma noite que acabou.</summary>
    public void See(Night night)
    {
        Count("noite de uma comanda só", night.Comandas == 1);
        Count("noite de oito comandas", night.Steps.DistinctBy(step => step.Comanda).Count() == 8);
        Count("noite de sessenta passos", night.Steps.Length == 60);
        _left.Clear();
        _waitingBefore = 0;
    }

    /// <summary>Um passo que acabou de acontecer.</summary>
    public void See(NightStep step, NightRun run)
    {
        switch (step.Action)
        {
            case NightAction.Request when run.Waiting.Count > _waitingBefore:
                SeeRequest(run);
                break;
            case NightAction.Leave when run.Waiting.Count < _waitingBefore:
                Count("pedido tirado da fila", true);
                if (run.Waiting.All(request => request.Comanda != step.Comanda))
                {
                    _left.Add(step.Comanda);
                }

                break;
            case NightAction.Next when run.Starts is [.., var previous, { End: null } last]:
                Count("começos de duas comandas no mesmo instante", previous.Counts && previous.At == last.At && previous.Comanda != last.Comanda);
                Count("música pulada", previous.End == NightEnd.Skipped);
                Count("música que falhou com outra comanda esperando", previous is { Counts: false, OthersWaited: true });
                break;
        }

        _waitingBefore = run.Waiting.Count;
    }

    public void ShouldHaveEveryCase() => _seen.Should().AllSatisfy(seen =>
        seen.Value.Should().BeGreaterThan(100, "as noites geradas precisam ter bastante de: {0}", seen.Key));

    private void SeeRequest(NightRun run)
    {
        var request = run.Waiting[^1];
        var own = run.Waiting.Count(other => other.Comanda == request.Comanda);
        Count("pedidos de duas comandas no mesmo instante", run.Waiting.Any(other => other.At == request.At && other.Comanda != request.Comanda));
        Count("comanda com três esperando", own == 3);
        Count("comanda que tocou, parou de esperar e voltou", own == 1 && run.Starts.Any(start => start.Comanda == request.Comanda));
        Count("comanda que saiu da fila sem tocar e voltou", own == 1 && _left.Remove(request.Comanda));
    }

    private void Count(string what, bool happened) => _seen[what] += happened ? 1 : 0;
}
