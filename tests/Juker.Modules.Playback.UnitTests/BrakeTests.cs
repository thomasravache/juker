using AwesomeAssertions;
using Juker.Modules.Playback.Domain;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>O freio: três falhas seguidas, 30 segundos de espera e a música da casa na tentativa.</summary>
[Trait("Category", "Unit")]
public sealed class BrakeTests
{
    private static readonly BarAnswer JustBraked = new(null, null, 0, 30);

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Tres_falhas_esperam_trinta_segundos_e_a_da_casa_vem_primeiro()
    {
        // Dado A, B e C falhando às 20:00:01, 20:00:03 e 20:00:05
        var bar = Braked();

        // Quando as batidas seguem a cada 2 s, então a espera diminui e nada começa até as 20:00:35
        for (var left = 28; left > 0; left -= 2)
        {
            bar.Advance(2);
            bar.Idle().Should().Be(new BarAnswer(null, null, 0, left));
        }

        bar.Starts.Should().HaveCount(3);
        bar.Advance(2);
        var retry = bar.Idle();
        retry.Now.Should().Be("H");
        retry.RetryIn.Should().BeNull();
        bar.Starts[^1].HouseFirst.Should().BeTrue();
        bar.OffCatalog.Should().BeEmpty();

        // Quando H toca 5 s, então o freio solta, e a seguinte é a primeira que esperava
        bar.MoveTo("20:00:42");
        bar.Play(5);
        bar.Advance(180);
        bar.Beat(BeatState.Ended).Now.Should().Be("D");
        bar.Starts[^1].HouseFirst.Should().BeFalse();
        bar.OffCatalog.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Quarta_falha_espera_mais_trinta_segundos_contados_dela()
    {
        // Dado H, da casa, tentada às 20:00:35
        var bar = Braked();
        bar.MoveTo("20:00:35");
        bar.Idle().Now.Should().Be("H");

        // Quando ela falha às 20:00:36, então a próxima tentativa é às 20:01:06, de novo com a da casa
        bar.MoveTo("20:00:36");
        bar.Fail(BeatFailure.Unavailable).Should().Be(JustBraked);
        bar.MoveTo("20:01:05");
        bar.Idle().Should().Be(new BarAnswer(null, null, 0, 1));
        bar.MoveTo("20:01:06");
        bar.Idle().Now.Should().Be("I");
        bar.Starts[^1].HouseFirst.Should().BeTrue();

        // E a recusada na tentativa não vira suspeita: I toca e ninguém sai do catálogo
        bar.Advance(6);
        bar.Play(5);
        bar.OffCatalog.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Espera_e_arredondada_para_cima()
    {
        var bar = Braked();
        foreach (var (hour, left) in new[] { ("20:00:05.001", 30), ("20:00:06", 29), ("20:00:06.2", 29), ("20:00:34.999", 1) })
        {
            bar.MoveTo(hour);
            bar.Idle().RetryIn.Should().Be(left, "são {0}", hour);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Freio_e_problema_juntos_nada_comeca_ate_os_dois_acabarem()
    {
        // Dado o freio esperando e a TV com o som bloqueado, então a espera continua contada
        var bar = Braked();
        bar.MoveTo("20:00:07");
        bar.Beat(BeatState.Idle, problem: BeatProblem.SoundBlocked).Should().Be(new BarAnswer(null, null, 0, 28));

        // Quando a hora chega e o som continua bloqueado, então nada começa e não há mais o que esperar
        bar.MoveTo("20:00:35");
        bar.Beat(BeatState.Idle, problem: BeatProblem.SoundBlocked).Should().Be(new BarAnswer(null, null, 0, null));
        bar.MoveTo("20:00:37");
        bar.Idle().Now.Should().Be("H");
        bar.Starts[^1].HouseFirst.Should().BeTrue();
    }

    [Theory]
    [InlineData(BeatState.Ended)]
    [InlineData(BeatState.Failed)]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void So_uma_musica_que_toca_cinco_segundos_solta_o_freio(BeatState end)
    {
        // Dado H, da casa, tentada com o freio ligado, sem nenhuma batida de que ela tocou
        var bar = Braked();
        bar.MoveTo("20:00:35");
        bar.Idle();
        bar.MoveTo("20:03:35");

        // Quando ela chega ao fim, então outra da casa começa na hora, porque o freio continua ligado
        bar.Beat(end, played: 180, failure: end == BeatState.Failed ? BeatFailure.Stalled : null).Now.Should().Be("I");
        bar.Starts[^1].HouseFirst.Should().BeTrue();
        bar.Fail(BeatFailure.Broken).Should().Be(JustBraked);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Sem_musica_da_casa_a_tentativa_e_com_o_primeiro_pedido()
    {
        var bar = Braked();
        bar.SetHouse();
        bar.MoveTo("20:00:35");
        bar.Idle().Now.Should().Be("D");
        bar.Starts[^1].HouseFirst.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-02")]
    public void Freio_com_nada_para_tocar_nao_mostra_espera_depois_da_hora()
    {
        // Dado três falhas e nem pedido nem playlist da casa
        var bar = TvBar.Playing("A", "B", "C");
        bar.Fail(BeatFailure.Broken);
        bar.Fail(BeatFailure.Broken);
        bar.Fail(BeatFailure.Broken).Should().Be(JustBraked);

        // Quando a hora chega, então não há espera; o pedido que chega depois começa na batida seguinte
        bar.Advance(30);
        bar.Idle().Should().Be(new BarAnswer(null, null, 0, null));
        bar.Request("D");
        bar.Advance(2);
        bar.Idle().Now.Should().Be("D");
    }

    // Os pedidos A, B e C falharam, e D e E esperam; H e I são da casa. São 20:00:05.
    private static TvBar Braked()
    {
        var bar = TvBar.Playing("A", "B", "C", "D", "E");
        bar.SetHouse("H", "I");
        bar.MoveTo("20:00:01");
        bar.Fail(BeatFailure.Unavailable).Now.Should().Be("B");
        bar.MoveTo("20:00:03");
        bar.Fail(BeatFailure.Stalled).Now.Should().Be("C");
        bar.MoveTo("20:00:05");
        bar.Fail(BeatFailure.Unavailable).Should().Be(JustBraked);
        return bar;
    }
}
