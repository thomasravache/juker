using AwesomeAssertions;
using CsCheck;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Queue.Contracts;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>
/// As três promessas da batida em 3.000 noites geradas. Nenhuma repete a regra: cada uma olha só o que a TV mandou, o que
/// começou, o que acabou e o que saiu do catálogo.
/// </summary>
[Trait("Category", "Unit")]
public sealed class BeatPropertyTests
{
    // Uma amostra só, com muitos casos: no CsCheck a semente fixa apenas a primeira amostra.
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Nights = 3_000;

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-08")]
    public void INV_01_so_sai_do_catalogo_o_recusado_que_um_video_diferente_desmentiu_antes_da_terceira_falha()
    {
        const string left = "vídeo que saiu do catálogo";
        const string braked = "recusado que as três falhas perdoaram";
        const string same = "o mesmo vídeo recusado e tocado em seguida";
        const string far = "vídeo que saiu com outra falha entre a recusa e a prova";
        var coverage = new TvCoverage(left, braked, same, far);

        PlayNights(night =>
        {
            var bar = night.NewBar();

            // As falhas desde a última música que tocou 5 s: que vídeo foi e se a TV disse que ele foi recusado
            var failures = new List<(string Video, bool Refused)>();
            return Play(night, bar, (beat, before) =>
            {
                var gone = bar.OffCatalog.Skip(before.OffCatalog).Select(song => song.Title).ToList();
                if (bar.Finished.Count > before.Finished && bar.Finished[^1] is { Reason: FinishReason.Failed } failed)
                {
                    failures.Add((failed.Item.Media.Title, beat.Failure == BeatFailure.Unavailable));
                }

                var proof = before.Now is not null && beat.Playing == before.Now.RequestId && beat.State == BeatState.Playing
                    && beat.Played >= TimeSpan.FromSeconds(5) ? before.Now.Media.Title : null;
                foreach (var video in gone)
                {
                    if (proof is null || string.Equals(proof, video, StringComparison.Ordinal))
                    {
                        return $"{video} saiu do catálogo sem um vídeo diferente ter tocado 5 s";
                    }

                    if (failures.Count >= 3 || !failures.Contains((video, true)))
                    {
                        return $"{video} saiu do catálogo depois de {failures.Count} falhas seguidas: {string.Join(", ", failures)}";
                    }
                }

                if (proof is not null)
                {
                    coverage.Count(left, gone.Count > 0);
                    coverage.Count(far, gone.Count > 0 && failures.Count == 2);
                    coverage.Count(braked, failures.Count >= 3 && failures.Exists(failure => failure.Refused));
                    coverage.Count(same, failures.Count == 1 && failures.Contains((proof, true)));
                    failures.Clear();
                }

                return null;
            });
        });

        coverage.ShouldHaveEveryCase();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-08")]
    public void INV_02_a_mesma_batida_duas_vezes_no_mesmo_instante_vale_por_uma()
    {
        const string ended = "fim repetido";
        const string failed = "falha repetida";
        const string braked = "terceira falha repetida";
        const string proof = "prova repetida";
        const string problem = "problema repetido";
        var coverage = new TvCoverage(ended, failed, braked, proof, problem);

        PlayNights(night =>
        {
            var bar = night.NewBar();
            return Play(night, bar, (beat, before) =>
            {
                // Dado a resposta e o que ficou guardado depois de uma batida
                var (state, starts, finished, gone) = (bar.State, bar.Starts.Count, bar.Finished.Count, bar.OffCatalog.Count);
                var once = bar.Send(beat);

                // Quando ela chega de novo, então a resposta e o estado são os mesmos, e ninguém começa, acaba nem sai do catálogo
                if (once != before.Answer)
                {
                    return $"a primeira resposta foi {before.Answer} e a segunda, {once}";
                }

                if (!AreSame(state, bar.State))
                {
                    return $"o estado era {state} e virou {bar.State}";
                }

                if ((starts, finished, gone) != (bar.Starts.Count, bar.Finished.Count, bar.OffCatalog.Count))
                {
                    return "a repetição começou, encerrou ou tirou do catálogo mais uma vez";
                }

                var acted = finished > before.Finished;
                coverage.Count(ended, acted && beat.State == BeatState.Ended);
                coverage.Count(failed, acted && beat.State == BeatState.Failed);
                coverage.Count(braked, acted && once.RetryIn == 30);
                coverage.Count(proof, gone > before.OffCatalog);
                coverage.Count(problem, beat.Problem is not null);
                return null;
            });
        });

        coverage.ShouldHaveEveryCase();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-08")]
    public void INV_03_a_TV_nunca_fica_mais_de_32_segundos_sem_musica()
    {
        const string waited = "espera do freio até o fim";
        const string again = "falha logo depois da espera";
        const string released = "pedido que começa depois de o freio soltar";
        var coverage = new TvCoverage(waited, again, released);

        PlayNights(night =>
        {
            if (!night.Calm)
            {
                return null;
            }

            var bar = night.NewBar();
            DateTimeOffset? silentSince = null;
            var retried = false;
            return Play(night, bar, (_, before) =>
            {
                var started = bar.Starts.Count > before.Starts;
                if (before.Answer.Now is null && bar.HasNext)
                {
                    silentSince ??= bar.Clock;
                    coverage.Count(again, retried);
                    retried = false;
                    return bar.Clock - silentSince >= TimeSpan.FromSeconds(32) ? $"nada toca desde {silentSince:T}, e já são {bar.Clock:T}" : null;
                }

                coverage.Count(waited, silentSince is not null && started);
                coverage.Count(released, started && !bar.Starts[^1].HouseFirst && bar.Starts.Take(before.Starts).Any(start => start.HouseFirst));
                retried = silentSince is not null || (retried && !started);
                silentSince = null;
                return null;
            });
        });

        coverage.ShouldHaveEveryCase();
    }

    // Toca as noites, as mais curtas primeiro: se a regra quebra, a que aparece na falha é pequena.
    private static void PlayNights(Func<TvNight, string?> play) => TvNight.Any.Array[Nights].Sample(
        nights =>
        {
            foreach (var night in nights.OrderBy(night => night.Steps.Length))
            {
                if (play(night) is { } problem)
                {
                    Assert.Fail($"{problem}. Noite {night}");
                }
            }
        },
        seed: Seed,
        iter: 1,
        threads: 1,
        print: nights => $"{nights.Length} noites");

    // Bate cada passo da noite. A conferência recebe a batida e como o bar estava antes, e devolve o que está errado, ou nulo.
    private static string? Play(TvNight night, TvBar bar, Func<Beat, TvBefore, string?> check)
    {
        Beat? previous = null;
        for (var index = 0; index < night.Steps.Length; index++)
        {
            bar.Advance(night.Steps[index].Seconds);
            var beat = night.Steps[index].ToBeat(bar.Now?.RequestId, previous);
            var (now, starts, finished, gone) = (bar.Now, bar.Starts.Count, bar.Finished.Count, bar.OffCatalog.Count);
            var answer = bar.Send(beat);
            if (check(beat, new TvBefore(now, starts, finished, gone, answer)) is { } problem)
            {
                return $"No passo {index + 1}, {problem}";
            }

            previous = beat;
        }

        return null;
    }

    private static bool AreSame(PlayerState one, PlayerState other) =>
        one.Suspects.SequenceEqual(other.Suspects) && one with { Suspects = other.Suspects } == other;
}
