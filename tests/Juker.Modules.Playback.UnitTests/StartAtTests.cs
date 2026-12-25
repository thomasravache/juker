using AwesomeAssertions;
using Juker.Modules.Playback.Domain;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

[Trait("Category", "Unit")]
public sealed class StartAtTests
{
    [Theory]
    [InlineData(62.4, 62.4)]
    [InlineData(5, 5)]
    [InlineData(4.9, 0)]
    [InlineData(0, 0)]
    [Trait("Spec", "SPEC-0020:UT-04")]
    public void TV_recarregada_volta_no_ponto_guardado_ou_do_comeco_se_ele_e_menor_que_cinco(double position, double expected)
    {
        // Dado a música atual neste ponto
        var bar = TvBar.Playing("A", "B");
        bar.Advance(70);
        bar.Beat(BeatState.Playing, position, played: 4);

        // Quando a página recarrega e bate sem pedido, então a resposta traz a música com o ponto certo
        bar.Advance(2);
        var answer = bar.Idle();
        answer.Now.Should().Be("A");
        answer.StartAt.Should().Be(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-04")]
    public void Ponto_de_outro_pedido_nao_vale_nem_que_seja_do_mesmo_video()
    {
        // Dado 62,4 guardado de um pedido que acabou, e outro pedido do mesmo vídeo que começou
        var bar = TvBar.Playing("A", "A");
        bar.Advance(70);
        bar.Play(62.4);
        bar.Beat(BeatState.Ended);

        // Quando a TV bate sem pedido, então ela começa do zero
        bar.Advance(2);
        var answer = bar.Idle();
        answer.Now.Should().Be("A");
        answer.StartAt.Should().Be(0);
        bar.Status().Position.Should().Be(TimeSpan.Zero);
    }
}
