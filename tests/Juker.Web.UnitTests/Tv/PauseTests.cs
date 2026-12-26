using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class PauseTests
{
    [Fact]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Pausar_continuar_e_pular_na_linha_do_tempo_da_spec()
    {
        var tv = Play();

        tv.PlayUntil("0:20");
        tv.Bar.Paused = true;
        tv.PlayUntil("0:31");
        tv.Calls[^1].Body.State.Should().Be("paused");
        tv.Calls[^1].Body.Position.Should().Be(19);
        tv.Bar.Paused = false;

        // O controle remoto pausa, com o bar tocando
        tv.PlayUntil("0:40");
        tv.Player.Pause();

        tv.PlayUntil("0:45");
        tv.Bar.Paused = true;
        tv.PlayUntil("0:51");
        tv.Bar.Skip(tv.Now);
        tv.PlayUntil("1:10");

        tv.Moves.Should().Equal(
            "0:00.5 load video-A 0",
            "0:20.5 pause",
            "0:32.5 play",
            "0:40.5 play",
            "0:46.5 pause",
            "0:52.5 load video-B 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Play_no_controle_remoto_com_o_bar_em_pausa_e_desfeito_na_hora()
    {
        var tv = Play();
        tv.PlayUntil("0:20");
        tv.Bar.Paused = true;
        tv.PlayUntil("0:25");
        tv.Player.Play();
        tv.PlayUntil("0:40");

        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:20.5 pause", "0:25 pause");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Musica_que_entra_com_o_bar_em_pausa_carrega_e_para()
    {
        // Dado o bar em pausa antes de qualquer música
        var bar = new TvBar(new TvSong("A")) { Paused = true };
        var tv = new TvStage(bar);
        tv.PlayUntil("0:20");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:01 pause");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Com_o_Juker_fora_so_a_pausa_do_controle_remoto_e_desfeita()
    {
        // Dado o Juker fora desde 0:10, quando alguém pausa no controle às 0:27, então a chamada que acaba às 0:30 desfaz
        var remote = Play();
        remote.PlayUntil("0:10");
        remote.Bar.Down = true;
        remote.PlayUntil("0:27");
        remote.View!.Notice.Should().Be("offline");
        remote.Player.Pause();
        remote.PlayUntil("0:50");
        remote.Moves.Should().Equal("0:00.5 load video-A 0", "0:30 play");

        // Dado a pausa do bar, quando o Juker cai, então ela continua
        var paused = Play();
        paused.PlayUntil("0:10");
        paused.Bar.Paused = true;
        paused.PlayUntil("0:12");
        paused.Bar.Down = true;
        paused.PlayUntil("1:00");
        paused.View!.Notice.Should().Be("offline");
        paused.Moves.Should().Equal("0:00.5 load video-A 0", "0:10.5 pause");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Sem_nada_para_tocar_o_video_para_e_a_musica_pulada_nao_volta()
    {
        // Dado A tocando sozinha, quando o gerente a pula, então o player, que fica dizendo que está pausado, continua parado
        var tv = new TvStage(new TvBar(new TvSong("A")));
        tv.PlayUntil("0:20");
        tv.Bar.Skip(tv.Now);
        tv.PlayUntil("0:40");
        var body = tv.Calls[^1].Body;
        (body.Playing, body.State).Should().Be(((string?)null, "idle"));

        // E o mesmo vale para as chamadas sem resposta
        tv.Bar.Down = true;
        tv.PlayUntil("1:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:20.5 stop");
    }

    private static TvStage Play() => new(new TvBar(new TvSong("A"), new TvSong("B")));
}
