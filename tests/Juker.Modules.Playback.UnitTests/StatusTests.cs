using AwesomeAssertions;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Domain;
using Xunit;

namespace Juker.Modules.Playback.UnitTests;

/// <summary>A situação da TV: no ar por 15 segundos e o primeiro problema que vale.</summary>
[Trait("Category", "Unit")]
public sealed class StatusTests
{
    [Theory]
    [InlineData(15, true)]
    [InlineData(15.001, false)]
    [InlineData(16, false)]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void No_ar_ate_quinze_segundos_da_ultima_batida_e_fora_dele_sem_problema(double silence, bool online)
    {
        // Dado a última batida com o som bloqueado
        var bar = Moving();
        bar.Beat(BeatState.Playing, 10, 4, problem: BeatProblem.SoundBlocked);
        var seenAt = bar.Clock;

        // Quando a TV passa este tempo calada, então está no ar ou não, e só no ar o problema aparece
        bar.Advance(silence);
        bar.Status().Should().Be(new PlayerStatus
        {
            Connected = true,
            Online = online,
            LastSeenAt = seenAt,
            Paused = false,
            Position = TimeSpan.FromSeconds(10),
            Problem = online ? PlayerProblem.SoundBlocked : null,
        });
        bar.Status(connected: false).Connected.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Bar_que_nunca_teve_TV_esta_fora_do_ar() =>
        new TvBar().Status(connected: false).Should().Be(new PlayerStatus
        {
            Connected = false,
            Online = false,
            Paused = false,
            Position = TimeSpan.Zero,
        });

    [Theory]
    [InlineData(28, null)]
    [InlineData(29, null)]
    [InlineData(30, PlayerProblem.NotAdvancing)]
    [InlineData(40, PlayerProblem.NotAdvancing)]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Posicao_parada_ha_trinta_segundos_nao_avanca(double seconds, PlayerProblem? expected)
    {
        var bar = Moving();
        Stand(bar, seconds);
        bar.Status().Problem.Should().Be(expected);

        // Quando a posição muda, para a frente ou para trás, então a conta recomeça
        bar.Beat(BeatState.Playing, 9, 4);
        bar.Status().Problem.Should().BeNull();
    }

    [Theory]
    [InlineData(BeatProblem.SoundBlocked, PlayerProblem.SoundBlocked)]
    [InlineData(BeatProblem.PlayerNotReady, PlayerProblem.PlayerNotReady)]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void O_que_a_TV_informa_vem_antes_do_freio_e_o_freio_antes_da_posicao_parada(BeatProblem problem, PlayerProblem expected)
    {
        // Dado o freio ligado e H, a tentativa, parada há 40 s
        var bar = TvBar.Playing("A", "B", "C");
        bar.SetHouse("H");
        bar.Fail(BeatFailure.Broken);
        bar.Fail(BeatFailure.Broken);
        bar.Status().Problem.Should().BeNull("são duas falhas");
        bar.Fail(BeatFailure.Broken);
        bar.Status().Problem.Should().Be(PlayerProblem.VideosFailing, "nada toca, mas o freio está ligado");
        bar.Advance(30);
        bar.Idle().Now.Should().Be("H");
        bar.Beat(BeatState.Playing, 3, 3);
        Stand(bar, 40, position: 3, played: 3);
        bar.Status().Problem.Should().Be(PlayerProblem.VideosFailing);

        // Quando a TV informa um problema, então é ele que aparece
        bar.Beat(BeatState.Playing, 3, 3, problem: problem);
        bar.Status().Problem.Should().Be(expected);

        // E com o freio solto e a posição parada, continua sendo ele
        var still = Moving();
        Stand(still, 40);
        still.Beat(BeatState.Playing, 10, 4, problem: problem);
        still.Status().Problem.Should().Be(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Em_pausa_a_posicao_parada_nao_e_problema_e_a_conta_recomeca_no_fim_dela()
    {
        // Dado a posição parada há 40 s, em pausa há 30
        var bar = Moving();
        Stand(bar, 10);
        bar.SetPaused(true);
        var pausedAt = bar.Clock;
        Stand(bar, 30);
        bar.Status().Problem.Should().BeNull();
        bar.Status().PausedAt.Should().Be(pausedAt);

        // Quando a pausa acaba, então são mais 30 s até ser problema
        bar.SetPaused(false);
        Stand(bar, 10);
        bar.Status().Problem.Should().BeNull();
        Stand(bar, 18);
        bar.Status().Problem.Should().BeNull();
        Stand(bar, 2);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing);

        // E continuar o que não estava em pausa não recomeça a conta
        bar.SetPaused(false);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Pausa_que_acaba_na_virada_da_noite_recomeca_a_conta()
    {
        // Dado a música pausada às 05:59 de sábado
        var bar = new TvBar();
        bar.Request("A");
        bar.MoveTo("05:58:00", day: 5);
        bar.Idle();
        bar.Beat(BeatState.Playing, 10, 4);
        bar.MoveTo("05:59:00", day: 5);
        bar.SetPaused(true);
        Stand(bar, 58);
        bar.Status().Paused.Should().BeTrue();

        // Quando a noite vira, então ela não está mais em pausa, e a conta é a partir das 06:00
        Stand(bar, 4);
        bar.Status().Paused.Should().BeFalse();
        bar.Status().PausedAt.Should().BeNull();
        bar.Status().Problem.Should().BeNull();
        Stand(bar, 26);
        bar.Status().Problem.Should().BeNull();
        Stand(bar, 2);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Pausar_de_novo_mantem_a_primeira_hora_so_na_mesma_noite()
    {
        var bar = new TvBar();
        bar.MoveTo("22:00:00");
        bar.SetPaused(true);
        var first = bar.Clock;
        bar.MoveTo("22:05:00");
        bar.SetPaused(true);
        bar.Status().PausedAt.Should().Be(first);

        // Na noite seguinte, a pausa é outra
        bar.MoveTo("21:00:00", day: 5);
        bar.Status().Paused.Should().BeFalse();
        bar.SetPaused(true);
        bar.Status().PausedAt.Should().Be(bar.Clock);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Volta_da_TV_e_fim_do_problema_recomecam_a_conta()
    {
        // Dado a posição parada há 40 s e a TV calada durante quase todo esse tempo
        var bar = Moving();
        bar.Advance(38);
        bar.Beat(BeatState.Playing, 10, 4);
        bar.Advance(2);
        bar.Status().Problem.Should().BeNull("a TV voltou há 2 s");
        Stand(bar, 28);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing, "a TV voltou há 30 s");

        // Dado a posição parada com o som bloqueado, quando ele volta, então são mais 30 s
        var blocked = Moving();
        for (var elapsed = 0; elapsed < 40; elapsed += 2)
        {
            blocked.Advance(2);
            blocked.Beat(BeatState.Playing, 10, 4, problem: BeatProblem.SoundBlocked);
        }

        blocked.Advance(2);
        blocked.Beat(BeatState.Playing, 10, 4);
        Stand(blocked, 28);
        blocked.Status().Problem.Should().BeNull();
        Stand(blocked, 2);
        blocked.Status().Problem.Should().Be(PlayerProblem.NotAdvancing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Quinze_segundos_de_silencio_nao_recomecam_a_conta()
    {
        var bar = Moving();
        bar.Advance(15);
        bar.Beat(BeatState.Playing, 10, 4);
        bar.Advance(15);
        bar.Beat(BeatState.Playing, 10, 4);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing, "a TV nunca saiu do ar");
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Musica_nova_recomeca_a_conta_e_a_que_nunca_anda_vira_problema()
    {
        // Dado A parada há 28 s, que acaba, e B, que a TV só carrega
        var bar = Moving();
        Stand(bar, 28);
        bar.Beat(BeatState.Ended).Now.Should().Be("B");
        for (var elapsed = 0; elapsed < 28; elapsed += 2)
        {
            bar.Advance(2);
            bar.Beat(BeatState.Loading);
        }

        bar.Status().Problem.Should().BeNull("B começou há 28 s");
        bar.Status().Position.Should().Be(TimeSpan.Zero, "a posição guardada era de A");
        bar.Advance(2);
        bar.Beat(BeatState.Loading);
        bar.Status().Problem.Should().Be(PlayerProblem.NotAdvancing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:UT-06")]
    public void Sem_musica_nao_ha_o_que_avancar()
    {
        var bar = new TvBar();
        for (var elapsed = 0; elapsed <= 60; elapsed += 2)
        {
            bar.Idle();
            bar.Status().Problem.Should().BeNull();
            bar.Status().Position.Should().Be(TimeSpan.Zero);
            bar.Advance(2);
        }
    }

    // A que toca acabou de chegar ao ponto 10; B espera. A posição só muda quando o teste diz.
    private static TvBar Moving()
    {
        var bar = TvBar.Playing("A", "B");
        for (var position = 2; position <= 10; position += 2)
        {
            bar.Advance(2);
            bar.Beat(BeatState.Playing, position, played: 4);
        }

        return bar;
    }

    // Batidas a cada 2 s, sem a posição mudar, e uma leitura no fim do tempo pedido.
    private static void Stand(TvBar bar, double seconds, double position = 10, double played = 4)
    {
        for (var left = seconds; left > 0; left -= 2)
        {
            bar.Advance(Math.Min(left, 2));
            bar.Beat(BeatState.Playing, position, played);
        }
    }
}
