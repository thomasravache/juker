using CsCheck;
using Xunit;

namespace Juker.Modules.Queue.UnitTests;

/// <summary>Toca 10.000 noites geradas, passo a passo.</summary>
internal static class Nights
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Count = 10_000;

    /// <param name="votes">Se as noites têm votos e bloqueios.</param>
    /// <param name="check">Roda depois de cada passo que mudou algo e devolve o que está errado, ou nulo.</param>
    public static void Play(bool votes, Func<NightRun, NightStep, string?> check)
    {
        var coverage = new NightCoverage(votes);
        (votes ? Night.WithVotes : Night.Any).Array[Count].Sample(
            nights =>
            {
                // As mais curtas primeiro: se a regra quebra, a noite que aparece na falha é pequena.
                foreach (var night in nights.OrderBy(night => night.Steps.Length))
                {
                    var run = new NightRun();
                    for (var index = 0; index < night.Steps.Length; index++)
                    {
                        coverage.SeeBefore(night.Steps[index], run);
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
