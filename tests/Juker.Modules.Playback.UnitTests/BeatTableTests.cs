using AwesomeAssertions;
using Juker.Modules.Playback.Domain;
using Juker.Modules.Queue.Contracts;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>A tabela da batida, linha por linha, e as linhas que podem valer na mesma batida.</summary>
[Trait("Category", "Unit")]
public sealed class BeatTableTests
{
    private static readonly Guid OtherRequest = Guid.NewGuid();

    public static TheoryData<BeatState> States => [.. Enum.GetValues<BeatState>()];

    [Theory]
    [MemberData(nameof(States))]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Batida_sem_pedido_ou_de_outro_pedido_devolve_a_atual_e_nada_muda(BeatState state)
    {
        foreach (var playing in new Guid?[] { null, OtherRequest })
        {
            // Dado A tocando há 1 minuto, no ponto 62,4
            var bar = TvBar.Playing("A", "B");
            bar.Advance(60);
            bar.Play(62.4);

            // Quando a TV fala de nada ou de outro pedido, então volta A, no ponto guardado, e ninguém acaba nem começa
            var answer = bar.Send(new Beat
            {
                Playing = playing,
                State = state,
                Position = TimeSpan.FromSeconds(99),
                Played = TimeSpan.FromSeconds(40),
                Failure = state == BeatState.Failed ? BeatFailure.Unavailable : null,
            });
            answer.Now.Should().Be("A");
            answer.StartAt.Should().Be(62.4);
            answer.RetryIn.Should().BeNull();
            bar.Finished.Should().BeEmpty();
            bar.Starts.Should().ContainSingle();
            bar.State.Failures.Should().Be(0);
        }
    }

    [Theory]
    [InlineData(BeatState.Idle)]
    [InlineData(BeatState.Loading)]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void A_atual_carregando_nao_muda_a_posicao_nem_as_falhas(BeatState state)
    {
        // Dado uma falha e B tocando no ponto 62,4
        var bar = TvBar.Playing("A", "B", "C");
        bar.Fail(BeatFailure.Broken);
        bar.Beat(BeatState.Paused, position: 62.4);

        // Quando a TV carrega B de novo, então ela volta ao ponto guardado, e a falha continua contada
        var answer = bar.Beat(state, position: 1, played: 40);
        answer.Now.Should().Be("B");
        answer.StartAt.Should().Be(62.4);
        bar.State.Failures.Should().Be(1);
        bar.Finished.Should().ContainSingle();
    }

    [Theory]
    [MemberData(nameof(States))]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Com_nada_tocando_qualquer_batida_comeca_a_proxima_mesmo_em_pausa(BeatState state)
    {
        foreach (var playing in new Guid?[] { null, OtherRequest })
        {
            // Dado nada tocando, com a TV em pausa e um pedido que chegou depois
            var bar = new TvBar();
            bar.Idle().Should().Be(new BarAnswer(null, null, 0, null), "não há o que tocar");
            bar.SetPaused(true);
            bar.Request("A");
            bar.Advance(2);

            // Quando a TV bate, então A começa, do começo, e a pausa continua
            var answer = bar.Send(new Beat { Playing = playing, State = state, Position = TimeSpan.FromSeconds(50) });
            answer.Now.Should().Be("A");
            answer.StartAt.Should().Be(0);
            bar.Starts.Should().ContainSingle().Which.HouseFirst.Should().BeFalse();
            bar.Status().Paused.Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(BeatProblem.SoundBlocked)]
    [InlineData(BeatProblem.PlayerNotReady)]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Com_problema_nada_comeca_e_a_atual_fica(BeatProblem problem)
    {
        // Dado nada tocando e A esperando, quando a TV conta um problema, então A não começa
        var bar = new TvBar();
        bar.Request("A", "B");
        bar.Beat(BeatState.Idle, problem: problem).Should().Be(new BarAnswer(null, null, 0, null));
        bar.Starts.Should().BeEmpty();

        // Quando o problema passa, então A começa; se ele volta, A continua e guarda a posição
        bar.Advance(2);
        bar.Idle().Now.Should().Be("A");
        bar.Advance(10);
        bar.Beat(BeatState.Playing, position: 8, played: 4, problem: problem).Now.Should().Be("A");
        bar.State.Position.Should().Be(TimeSpan.FromSeconds(8));

        // E se A acaba com o problema, então ela é encerrada e B espera
        bar.Beat(BeatState.Ended, problem: problem).Now.Should().BeNull();
        bar.Finished.Should().ContainSingle().Which.Reason.Should().Be(FinishReason.Played);
        bar.Starts.Should().ContainSingle();
        bar.Advance(2);
        bar.Idle().Now.Should().Be("B");
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Falha_com_problema_conta_e_nada_comeca()
    {
        var bar = TvBar.Playing("A", "B");
        bar.Advance(1);

        // Quando A falha junto com um problema, então conta a falha e B espera o problema passar, sem espera do freio
        bar.Beat(BeatState.Failed, failure: BeatFailure.Unavailable, problem: BeatProblem.PlayerNotReady)
            .Should().Be(new BarAnswer(null, null, 0, null));
        bar.Finished.Should().ContainSingle().Which.Reason.Should().Be(FinishReason.Failed);
        bar.State.Failures.Should().Be(1);
        bar.Advance(2);
        bar.Idle().Now.Should().Be("B");
    }

    [Theory]
    [InlineData(BeatState.Paused, 0)]
    [InlineData(BeatState.Paused, 40)]
    [InlineData(BeatState.Playing, 4.9)]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Pausada_ou_no_comeco_a_atual_so_guarda_a_posicao(BeatState state, double played)
    {
        // Dado A recusada, uma falha contada e B tocando
        var bar = TvBar.Playing("A", "B", "C");
        bar.Fail(BeatFailure.Unavailable);
        bar.Advance(60);

        // Quando a TV conta que B está neste ponto, então ele fica guardado, e a falha e a suspeita continuam
        bar.Beat(state, position: 62.4, played: played).Now.Should().Be("B");
        bar.Idle().StartAt.Should().Be(62.4);
        bar.State.Failures.Should().Be(1);
        bar.OffCatalog.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Musica_que_tocou_cinco_segundos_zera_as_falhas_e_guarda_a_posicao()
    {
        var bar = TvBar.Playing("A", "B", "C");
        bar.Fail(BeatFailure.Unavailable);
        bar.Advance(5);

        // O que conta é quanto tocou desde que carregou, e não o ponto do vídeo
        bar.Beat(BeatState.Playing, position: 62.4, played: 5).Now.Should().Be("B");
        bar.Idle().StartAt.Should().Be(62.4);
        bar.State.Failures.Should().Be(0);
        bar.OffCatalog.Select(song => song.Title).Should().Equal("A");
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Fim_antes_de_cinco_segundos_e_ignorado_e_aos_cinco_vale()
    {
        // Dado A que começou há 4,9 s, quando a TV avisa o fim, então A continua e o aviso é anotado
        var bar = TvBar.Playing("A", "B");
        bar.Advance(4.9);
        bar.Beat(BeatState.Ended, played: 180).Now.Should().Be("A");
        bar.EndIgnored.Should().BeTrue();
        bar.Finished.Should().BeEmpty();

        // Quando ela repete aos 5 s, então A acabou e B começa
        bar.Advance(0.1);
        var answer = bar.Beat(BeatState.Ended, position: 180, played: 180);
        answer.Now.Should().Be("B");
        answer.StartAt.Should().Be(0);
        answer.RetryIn.Should().BeNull();
        bar.EndIgnored.Should().BeFalse();
        bar.Finished.Should().ContainSingle().Which.Reason.Should().Be(FinishReason.Played);
        bar.Starts[^1].HouseFirst.Should().BeFalse();
    }

    [Theory]
    [InlineData(29.9, FinishReason.Failed, 1)]
    [InlineData(30, FinishReason.Played, 0)]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Falha_antes_dos_trinta_segundos_e_falha_e_depois_vale_como_tocada(double played, FinishReason reason, int failures)
    {
        foreach (var failure in Enum.GetValues<BeatFailure>())
        {
            var bar = TvBar.Playing("A", "B", "C");
            bar.Advance(31);

            bar.Fail(failure, played).Now.Should().Be("B");
            bar.Finished.Should().ContainSingle().Which.Reason.Should().Be(reason);
            bar.State.Failures.Should().Be(failures);

            // Quando B toca 5 s, então A só sai do catálogo se foi recusada e a falha contou
            bar.Advance(5);
            bar.Play(5);
            bar.OffCatalog.Should().HaveCount(failure == BeatFailure.Unavailable && reason == FinishReason.Failed ? 1 : 0);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Falha_depois_dos_trinta_segundos_nao_liga_o_freio_nem_zera_as_falhas()
    {
        // Dado duas falhas seguidas e C, que tocou sem nenhuma batida dela ter chegado
        var bar = TvBar.Playing("A", "B", "C", "D", "E");
        bar.Fail(BeatFailure.Broken);
        bar.Fail(BeatFailure.Broken);
        bar.Advance(40);

        // Quando C falha depois de 30 s, então D começa na hora; a falha de D, no começo, é a terceira
        bar.Fail(BeatFailure.Stalled, played: 30).Now.Should().Be("D");
        bar.Fail(BeatFailure.Broken).Should().Be(new BarAnswer(null, null, 0, 30));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-01")]
    public void Aviso_repetido_nao_encerra_a_que_comecou()
    {
        var bar = TvBar.Playing("A", "B", "C");
        bar.Advance(180);
        var ended = new Beat { Playing = bar.Now!.RequestId, State = BeatState.Ended };

        // Quando o fim de A chega duas vezes, na hora e 2 s depois, então as três respostas trazem B
        var first = bar.Send(ended);
        first.Now.Should().Be("B");
        bar.Send(ended).Should().Be(first);
        bar.Advance(6);
        bar.Send(ended).Should().Be(first);
        bar.Finished.Should().ContainSingle();
        bar.Starts.Should().HaveCount(2);
    }
}
