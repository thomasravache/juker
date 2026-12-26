using AwesomeAssertions;
using CsCheck;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// As três promessas da TV em 100 noites geradas de 10 minutos. As noites são tocadas uma vez só, e cada teste confere uma
/// promessa.
/// </summary>
[Trait("Category", "Unit")]
public sealed class NightTests
{
    private const string Seed = "0N0XIzNsQ0O2";
    private const int Nights = 100;

    private static readonly Lazy<IReadOnlyList<TvNightReport>> Reports = new(PlayNights);

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-11")]
    public void INV_01_a_TV_nunca_passa_de_175_segundos_sem_tocar_nem_trocar_de_musica()
    {
        foreach (var night in Reports.Value)
        {
            night.LongestStill.Should().BeLessThanOrEqualTo(175, "às {0} da {1}", TvStage.Clock(night.StillAt), night.Name);
        }

        // As noites chegaram perto do limite e passaram pelo freio, pelas recargas e pelas pausas do controle
        Reports.Value.Should().Contain(night => night.LongestStill > 150);
        Total(RepeatedVideos).Should().BeGreaterThan(20);
        Total(night => night.Bar.Brakes).Should().BeGreaterThan(20);
        Total(night => Failures(night, "stalled")).Should().BeGreaterThan(20);
        Total(night => Failures(night, "broken")).Should().BeGreaterThan(20);
        Total(night => Failures(night, "unavailable")).Should().BeGreaterThan(20);
        Total(night => night.Moves.Count(move => move.EndsWith(" play", StringComparison.Ordinal))).Should().BeGreaterThan(20);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-11")]
    public void INV_02_a_TV_nunca_avisa_fim_ou_falha_que_nao_houve()
    {
        foreach (var night in Reports.Value)
        {
            foreach (var call in night.Stage.Calls)
            {
                call.FalseWarning.Should().BeNull("às {0} da {1}", TvStage.Clock(call.StartedAt), night.Name);
            }
        }

        Total(night => night.Calls.Count(call => call.Body.Is("ended"))).Should().BeGreaterThan(100);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-11")]
    public void INV_03_uma_chamada_por_vez_e_a_seguinte_em_ate_3_segundos()
    {
        // Duas ao mesmo tempo já param o palco
        foreach (var night in Reports.Value)
        {
            var calls = night.Stage.Calls;
            foreach (var (previous, next) in calls.Zip(calls.Skip(1)))
            {
                var when = $"às {TvStage.Clock(next.StartedAt)} da {night.Name}";
                (next.StartedAt - previous.EndedAt).Should().BeInRange(0, 3, "{0}", when);

                // Antes de 2 s, só para avisar um fim ou uma falha que a anterior não contou
                var isWarning = next.Body.State is "ended" or "failed"
                    && previous.Body with { Position = 0, Played = 0 } != next.Body with { Position = 0, Played = 0 };
                (isWarning || next.StartedAt - previous.StartedAt >= 2).Should().BeTrue("{0}, {1} não tem pressa", when, next.Body);
            }

            (night.Stage.Now - calls[^1].EndedAt).Should().BeLessThanOrEqualTo(3, "a TV não pode ter parado de chamar, na {0}", night.Name);
        }
    }

    private static int Total(Func<TvStage, int> count) => Reports.Value.Sum(night => count(night.Stage));

    // Pedidos seguidos do mesmo vídeo, contados pelas batidas que o servidor recebeu.
    private static int RepeatedVideos(TvStage night)
    {
        var requests = night.Calls.Select(call => call.Body.Playing).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        return requests.Zip(requests.Skip(1)).Count(pair =>
            string.Equals(night.Bar.VideoOf(pair.First), night.Bar.VideoOf(pair.Second), StringComparison.Ordinal));
    }

    private static int Failures(TvStage night, string failure) =>
        night.Calls.Count(call => string.Equals(call.Body.Failure, failure, StringComparison.Ordinal));

    // Um motor só: o módulo é lido uma vez, e cada noite tem um TvCore novo.
    private static List<TvNightReport> PlayNights()
    {
        var core = TvCore.Load();
        return [.. TvNight.Any.Array[Nights].Single(_ => true, Seed).Select((night, index) => Play(night, index + 1, core.Renew()))];
    }

    private static TvNightReport Play(TvNight night, int number, TvCore core)
    {
        var name = $"noite {number} da semente {Seed}: {night}";
        var tv = night.Open(core);
        var touches = new Queue<(int Beat, TvTouch Touch)>(night.Touches);
        var (longest, stillAt) = (0.0, 0.0);
        try
        {
            for (var beat = 0; beat < TvNight.Beats; beat++)
            {
                tv.PlayUntil(beat / 2.0);
                while (touches.TryPeek(out var next) && next.Beat == beat)
                {
                    Do(touches.Dequeue().Touch, tv);
                }

                if (tv.Now - tv.LastProgress > longest)
                {
                    (longest, stillAt) = (tv.Now - tv.LastProgress, tv.Now);
                }
            }
        }
        catch (Exception problem)
        {
            throw new InvalidOperationException($"A TV quebrou às {TvStage.Clock(tv.Now)} da {name}", problem);
        }

        return new TvNightReport(name, longest, stillAt, tv);
    }

    private static void Do(TvTouch touch, TvStage tv)
    {
        switch (touch)
        {
            case TvTouch.Skip when tv.Bar.NowPlaying is not null:
                tv.Bar.Skip(tv.Now);
                break;
            case TvTouch.RemotePause:
                tv.Player.Pause();
                break;
            case TvTouch.RemotePlay:
                tv.Player.Play();
                break;
        }
    }
}
