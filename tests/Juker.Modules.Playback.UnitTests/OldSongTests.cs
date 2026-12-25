using AwesomeAssertions;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Queue.Contracts;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>A música que começou numa noite anterior. O dia 5 é um sábado, e a noite vira às 06:00.</summary>
[Trait("Category", "Unit")]
public sealed class OldSongTests
{
    [Theory]
    [InlineData("02:00:00", "18:00:00", true)]
    [InlineData("05:54:59", "06:05:00", true)]
    [InlineData("05:55:00", "06:05:00", false)]
    [InlineData("05:59:59", "06:00:01", false)]
    //// Três horas calada na mesma noite.
    [InlineData("02:00:00", "05:00:00", false)]
    [Trait("Spec", "SPEC-0020:UT-05")]
    public void So_e_pulada_a_de_outra_noite_com_a_TV_calada_ha_mais_de_dez_minutos(string lastBeat, string beat, bool skipped)
    {
        // Dado A, que começou às 01:40 de sábado, e a última batida
        var bar = new TvBar();
        bar.Request("A", "B");
        bar.MoveTo("01:40:00", day: 5);
        bar.Idle().Now.Should().Be("A");
        bar.MoveTo(lastBeat, day: 5);
        bar.Beat(BeatState.Playing, position: 62.4, played: 4);

        // Quando a TV bate de novo, então A foi pulada e B começou, ou A continua no ponto dela
        bar.MoveTo(beat, day: 5);
        var answer = bar.Idle();
        answer.Now.Should().Be(skipped ? "B" : "A");
        answer.StartAt.Should().Be(skipped ? 0 : 62.4);
        bar.Finished.Select(finish => finish.Reason).Should().Equal(skipped ? [FinishReason.Skipped] : []);
    }

    [Theory]
    [InlineData(BeatState.Failed)]
    [InlineData(BeatState.Ended)]
    [InlineData(BeatState.Playing)]
    [Trait("Spec", "SPEC-0020:UT-05")]
    public void Pulada_a_de_ontem_o_que_a_TV_contou_dela_nao_vale(BeatState state)
    {
        // Dado A de ontem, com uma falha contada e um vídeo suspeito
        var bar = new TvBar();
        bar.Request("S", "A", "B");
        bar.MoveTo("01:40:00", day: 5);
        bar.Idle();
        bar.Fail(BeatFailure.Unavailable).Now.Should().Be("A");

        // Quando a TV acorda às 18:00 ainda falando de A, então A acaba como pulada, e não como tocada nem com falha
        bar.MoveTo("18:00:00", day: 5);
        bar.Beat(state, position: 40, played: 20, failure: state == BeatState.Failed ? BeatFailure.Unavailable : null)
            .Now.Should().Be("B");
        bar.Finished.Select(finish => finish.Reason).Should().Equal(FinishReason.Failed, FinishReason.Skipped);
        bar.State.Failures.Should().Be(1, "pular não conta falha nem zera a conta");
        bar.OffCatalog.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-05")]
    public void TV_que_nunca_bateu_pula_a_de_ontem_e_deixa_a_de_hoje()
    {
        // Dado uma música que começou às 01:40 e nenhuma batida guardada
        var bar = TvBar.Playing("A");
        var playing = bar.Now! with { StartedAt = new DateTimeOffset(2030, 1, 5, 1, 40, 0, TimeSpan.FromHours(-3)).ToUniversalTime() };

        // Quando a primeira batida chega na mesma noite ou na seguinte, então só na seguinte A é pulada
        DecideAt(5).Finish.Should().BeNull();
        DecideAt(18).Finish.Should().Be(FinishReason.Skipped);

        PlayerDecision DecideAt(int hour) => PlayerRule.Decide(
            new Beat(), playing, new PlayerState(), TvBar.Rules, new DateTimeOffset(2030, 1, 5, hour, 0, 0, TimeSpan.FromHours(-3)).ToUniversalTime());
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-05")]
    public void Com_problema_a_de_ontem_acaba_e_a_proxima_espera()
    {
        var bar = new TvBar();
        bar.Request("A", "B");
        bar.MoveTo("01:40:00", day: 5);
        bar.Idle();
        bar.MoveTo("18:00:00", day: 5);
        bar.Beat(BeatState.Idle, problem: BeatProblem.SoundBlocked).Now.Should().BeNull();
        bar.Finished.Should().ContainSingle().Which.Reason.Should().Be(FinishReason.Skipped);
        bar.Starts.Should().ContainSingle();
    }
}
