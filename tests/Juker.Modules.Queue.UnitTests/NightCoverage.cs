using AwesomeAssertions;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Conta o que as noites geradas exercitaram: sem estes casos, as propriedades valeriam à toa.</summary>
internal sealed class NightCoverage
{
    private const string Reopened = "escolha numa volta que uma comanda abriu repetindo";
    private const string FreshTied = "candidatas empatadas no maior saldo";
    private const string FreshMostVoted = "candidata mais votada que não é a que espera há mais tempo";
    private const string PlayedMostVoted = "a mais votada da fila já tocou nesta volta";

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
    private readonly bool _votes;
    private int _waitingBefore;

    /// <param name="votes">Se as noites têm votos e bloqueios, e os casos deles também contam.</param>
    public NightCoverage(bool votes)
    {
        _votes = votes;
        string[] cases = votes
            ?
            [
                Reopened, FreshTied, FreshMostVoted, PlayedMostVoted, "volta que acabou com duas comandas esperando", "voto a favor que vira contra",
                "voto no segundo ou no terceiro pedido", "saldo de +20", "saldo de −20", "bloqueio que tira pedidos", "bloqueio que pula a que toca",
            ]
            : [];
        foreach (var one in cases)
        {
            _seen[one] = 0;
        }
    }

    /// <summary>Um passo que vai acontecer. Só olha os que mexem com votos e com a volta.</summary>
    public void SeeBefore(NightStep step, NightRun run)
    {
        if (!_votes)
        {
            return;
        }

        var ofComanda = run.Waiting.Where(request => request.Comanda == step.Comanda).ToList();
        switch (step.Action)
        {
            case NightAction.Next when run.Waiting.Count > 0:
                SeeChoice(step, run);
                break;
            case NightAction.Vote when ofComanda.Count > 0:
                var place = Math.Min(step.Place, ofComanda.Count - 1);
                Count("voto a favor que vira contra", run.ScoreOf(ofComanda[place]) > 0 && step.Score < 0);
                Count("voto no segundo ou no terceiro pedido", place > 0);
                Count("saldo de +20", step.Score == Night.MaxScore);
                Count("saldo de −20", step.Score == -Night.MaxScore);
                break;
            case NightAction.Block:
                Count("bloqueio que tira pedidos", ofComanda.Count > 0);
                Count("bloqueio que pula a que toca", run.Starts is [.., { End: null } playing] && playing.Comanda == step.Comanda);
                break;
        }
    }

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

    // Entre quem a próxima vai ser escolhida.
    private void SeeChoice(NightStep step, NightRun run)
    {
        var starts = run.Starts
            .Where(start => (start.End ?? step.End) != NightEnd.Failed)
            .Select(start => start.Comanda)
            .ToList();
        HashSet<int> round = [];
        var isReopened = false;
        foreach (var comanda in starts.Where(comanda => !round.Add(comanda)))
        {
            isReopened = true;
            round.Clear();
            round.Add(comanda);
        }

        Count(Reopened, isReopened);
        var first = run.Waiting.DistinctBy(request => request.Comanda).ToList();
        var fresh = first.Where(request => !round.Contains(request.Comanda)).ToList();
        Count("volta que acabou com duas comandas esperando", fresh.Count == 0 && first.Count > 1);
        if (fresh.Count == 0)
        {
            return;
        }

        var top = fresh.Max(run.ScoreOf);
        Count(FreshTied, fresh.Count(request => run.ScoreOf(request) == top) > 1);
        Count(FreshMostVoted, run.ScoreOf(fresh.MinBy(request => starts.LastIndexOf(request.Comanda))!) < top);
        Count(PlayedMostVoted, first.Exists(request => run.ScoreOf(request) > top));
    }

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
