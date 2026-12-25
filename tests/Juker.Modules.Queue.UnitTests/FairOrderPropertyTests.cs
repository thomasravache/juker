using System.Globalization;
using AwesomeAssertions;
using CsCheck;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>
/// As três promessas da fila em 10.000 noites geradas. Nenhuma repete a regra da ordem: cada uma olha só o histórico do que
/// começou e de quem esperava.
/// </summary>
[Trait("Category", "Unit")]
public sealed class FairOrderPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Nights = 10_000;

    [Fact]
    [Trait("Spec", "SPEC-0018:UT-02")]
    public void Uma_comanda_nunca_comeca_duas_seguidas_enquanto_outra_espera()
    {
        var alone = 0;

        // Quando cada começo segue a ordem justa
        PlayNights((run, step) =>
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

    [Fact]
    [Trait("Spec", "SPEC-0018:UT-03")]
    public void As_musicas_comecam_na_ordem_mostrada()
    {
        var longest = 0;

        PlayNights((run, step) =>
        {
            // Dado a fila mostrada depois de um passo
            var shown = run.Order();
            longest = Math.Max(longest, shown.Count);

            // Quando ela toca até o fim sem pedido novo, saída nem falha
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

        static string Text(IEnumerable<NightRequest> requests) => string.Join(
            ", ", requests.Select(request => string.Create(CultureInfo.InvariantCulture, $"{request.Comanda} (pedido {request.Number})")));
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:UT-04")]
    public void Quem_espera_ve_cada_outra_comanda_comecar_no_maximo_uma_musica()
    {
        var once = 0;

        PlayNights((run, _) =>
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

                // Então cada outra começou no máximo uma
                foreach (var (other, count) in counts)
                {
                    once += count;
                    if (count > 1)
                    {
                        return $"a {comanda} esperava e a {other} começou {count} músicas";
                    }
                }
            }

            return null;
        });

        once.Should().BePositive("sem outra comanda começando na frente de quem espera, a conta não prova nada");
    }

    // Toca as noites passo a passo. A conferência roda depois de cada passo que mudou algo e devolve o que está errado, ou nulo.
    private static void PlayNights(Func<NightRun, NightStep, string?> check)
    {
        var coverage = new NightCoverage();
        Night.Any.Array[Nights].Sample(
            nights =>
            {
                // As mais curtas primeiro: se a regra quebra, a noite que aparece na falha é pequena.
                foreach (var night in nights.OrderBy(night => night.Steps.Length))
                {
                    var run = new NightRun();
                    for (var index = 0; index < night.Steps.Length; index++)
                    {
                        if (run.Do(night.Steps[index]) && check(run, night.Steps[index]) is { } problem)
                        {
                            Assert.Fail($"No passo {index + 1}, {problem}. {night}");
                        }

                        coverage.See(night.Steps[index], run);
                    }

                    coverage.See(night);
                }
            },
            seed: Seed,
            iter: 1,
            threads: 1,
            print: nights => $"{nights.Length} noites");

        coverage.ShouldHaveEveryCase();
    }
}
