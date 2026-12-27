using System.Globalization;
using AwesomeAssertions;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>
/// As promessas da fila em 10.000 noites geradas. As que valem também com votos não repetem a regra da ordem: olham só o
/// histórico do que começou e de quem esperava.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FairOrderPropertyTests
{
    [Fact]
    [Trait("Spec", "SPEC-0019:UT-02")]
    public void Sem_votos_vem_primeiro_quem_esta_ha_mais_tempo_sem_comecar()
    {
        Nights.Play(votes: false, (run, _) =>
        {
            var expected = OldestFirst(run);
            var order = run.Order();
            return order.SequenceEqual(expected) ? null : $"a fila era {Text(order)} e não {Text(expected)}";
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0018:UT-02")]
    [Trait("Spec", "SPEC-0019:UT-03")]
    public void Uma_comanda_nunca_comeca_duas_seguidas_enquanto_outra_espera(bool votes)
    {
        var alone = 0;

        // Quando cada começo segue a ordem
        Nights.Play(votes, (run, step) =>
        {
            if (step.Action != NightAction.Next || run.Starts is not [.., { End: null } start])
            {
                return null;
            }

            // Então quem começou só é quem tinha começado antes, sem contar a que falhou, se ninguém mais esperava
            var previous = run.Starts.SkipLast(1).LastOrDefault(earlier => earlier.Counts);
            if (previous?.Comanda != start.Comanda)
            {
                return null;
            }

            alone += start.OthersWaited ? 0 : 1;
            return start.OthersWaited ? $"a {start.Comanda} começou duas seguidas com outra comanda esperando" : null;
        });

        alone.Should().BePositive("sem uma comanda sozinha na fila, a exceção da regra não é exercitada");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0018:UT-03")]
    [Trait("Spec", "SPEC-0019:UT-04")]
    public void As_musicas_comecam_na_ordem_mostrada(bool votes)
    {
        var longest = 0;

        Nights.Play(votes, (run, step) =>
        {
            // Dado a fila mostrada depois de um passo
            var shown = run.Order();
            longest = Math.Max(longest, shown.Count);

            // Quando ela toca até o fim sem pedido novo, voto, saída nem falha
            var copy = run.Copy();
            var next = new NightStep(NightAction.Next, Comanda: 0, NightEnd.Played, step.Minutes);
            while (copy.Waiting.Count > 0)
            {
                copy.Do(next);
            }

            // Então os começos seguem a lista
            var started = copy.Starts.Skip(run.Starts.Count).Select(start => start.Request);
            return started.SequenceEqual(shown) ? null : $"a fila mostrava {Text(shown)} e tocou {Text(started)}";
        });

        longest.Should().BeGreaterThan(15, "a fila precisa encher para a ordem dela dizer alguma coisa");
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    [Trait("Spec", "SPEC-0018:UT-04")]
    [Trait("Spec", "SPEC-0019:UT-03")]
    public void Quem_espera_ve_cada_outra_comanda_comecar_no_maximo_uma_musica_ou_duas_com_votos(bool votes, int most)
    {
        var once = 0;

        Nights.Play(votes, (run, _) =>
        {
            foreach (var comanda in run.Waiting.Select(request => request.Comanda).Distinct())
            {
                // Desde a última música dela que não falhou, ou desde que passou a esperar, o que for mais recente
                var since = run.WaitingSince(comanda);
                var counts = new Dictionary<int, int>();
                foreach (var start in run.Starts.Skip(since).Where(start => start.Counts))
                {
                    if (start.Comanda == comanda)
                    {
                        counts.Clear();
                        continue;
                    }

                    counts[start.Comanda] = counts.GetValueOrDefault(start.Comanda) + 1;
                }

                // Então cada outra começou no máximo uma, ou duas com votos
                foreach (var (other, count) in counts)
                {
                    once += count;
                    if (count > most)
                    {
                        return $"a {comanda} esperava e a {other} começou {count} músicas";
                    }
                }
            }

            return null;
        });

        once.Should().BePositive("sem outra comanda começando na frente de quem espera, a conta não prova nada");
    }

    // A fila justa do jeito mais simples: a próxima é sempre o primeiro pedido da comanda que está há mais tempo sem começar.
    private static List<NightRequest> OldestFirst(NightRun run)
    {
        var comandas = run.Starts.Where(start => start.Counts).Select(start => start.Comanda).ToList();
        var waiting = run.Waiting.ToList();
        var order = new List<NightRequest>(waiting.Count);
        while (waiting.Count > 0)
        {
            // Quem nunca começou tem -1, e no empate o MinBy fica com o pedido que chegou primeiro.
            var next = waiting.MinBy(request => comandas.LastIndexOf(request.Comanda))!;
            waiting.Remove(next);
            comandas.Add(next.Comanda);
            order.Add(next);
        }

        return order;
    }

    private static string Text(IEnumerable<NightRequest> requests) => string.Join(
        ", ", requests.Select(request => string.Create(CultureInfo.InvariantCulture, $"{request.Comanda} (pedido {request.Number})")));
}
