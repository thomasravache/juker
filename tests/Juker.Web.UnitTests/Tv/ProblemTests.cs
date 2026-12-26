using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class ProblemTests
{
    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Som_bloqueado_na_linha_do_tempo_da_spec()
    {
        // Dado A que o navegador carrega pausada, sem som liberado
        var tv = Open();
        tv.Player.Blocked = true;
        tv.PlayUntil("0:02");
        tv.Report("soundBlocked");
        tv.Calls[^1].StartedAt.Should().Be(2);
        (tv.Calls[^1].Body.Playing, tv.Calls[^1].Body.Problem).Should().Be(("pedido-A", "soundBlocked"));

        tv.PlayUntil("1:35");
        (tv.View!.Screen, tv.View.Notice, tv.View.Song!.Title).Should().Be(("song", "soundBlocked", "A"));

        // Quando alguém aperta Enter, então o vídeo toca e a batida avisa na hora
        var before = tv.Calls.Count;
        tv.Player.Blocked = false;
        tv.PlayUntil("1:35.5");
        tv.Calls.Skip(before).Should().ContainSingle().Which.Body.Problem.Should().BeNull();
        tv.View.Notice.Should().BeNull();
        tv.PlayUntil("2:30");

        // E A não falhou nem recarregou, e ninguém mandou tocar o que o navegador não deixa
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:02 retryPlayer");
        tv.Bar.NowPlaying.Should().Be("pedido-A");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Som_que_continua_bloqueado_tenta_de_novo_a_cada_60_s_e_o_mesmo_problema_nao_recomeca_a_conta()
    {
        var tv = Open();
        tv.Player.Blocked = true;
        tv.PlayUntil("0:02");
        tv.Report("soundBlocked");
        tv.PlayUntil("0:31");
        var before = tv.Calls.Count;
        tv.Report("soundBlocked");
        tv.Calls.Should().HaveCount(before, "o servidor já sabe");
        tv.PlayUntil("2:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:02 retryPlayer", "2:02 retryPlayer");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Player_que_nao_abre_recarrega_a_pagina_em_60_s_e_nada_sai_depois()
    {
        var tv = Open(starts: false);
        tv.PlayUntil("0:15");
        tv.Report("playerNotReady");
        tv.Calls[^1].Body.Problem.Should().Be("playerNotReady");
        tv.Calls[^1].StartedAt.Should().Be(15);

        // O palco falha se algum comando sair depois do reloadPage
        tv.PlayUntil("1:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:15 reloadPage");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Player_que_nao_abre_com_o_Juker_fora_so_tenta_de_novo()
    {
        // Recarregar sem o Juker deixaria a TV numa página de erro
        var tv = Open(starts: false);
        tv.PlayUntil("0:02");
        tv.Report("playerNotReady");
        tv.Bar.Down = true;
        tv.PlayUntil("2:10");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:02 retryPlayer", "2:02 retryPlayer");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Player_que_abre_depois_tira_o_problema_na_hora()
    {
        var tv = Open(starts: false);
        tv.PlayUntil("0:15");
        tv.Report("playerNotReady");
        tv.PlayUntil("0:25");
        tv.Report(null);
        tv.Calls[^1].StartedAt.Should().Be(25);
        tv.Calls[^1].Body.Problem.Should().BeNull();
        tv.PlayUntil("2:00");
        tv.Moves.Should().NotContain(move => move.Contains("reloadPage", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Problema_durante_a_reserva_para_o_vigia_dela_que_depois_segue_de_onde_parou()
    {
        // Dado o Juker fora e uma da casa que carrega às 0:41 e não começa
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 30 })
            .WithHouse(new TvSong("Casa 1") { VideoId = "casa-1", NeverStarts = true }, new TvSong("Casa 2") { VideoId = "casa-2" }));
        tv.PlayUntil("0:10");
        tv.Bar.Down = true;

        // Quando o som fica bloqueado de 1:01 a 2:21, então nada carrega; depois, faltam os 40 s que faltavam
        tv.PlayUntil("1:01");
        tv.Report("soundBlocked");
        tv.PlayUntil("2:21");
        tv.Report(null);
        tv.PlayUntil("3:05");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:41 load casa-1 0", "2:01 retryPlayer", "3:01 load casa-2 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-08")]
    [Trait("Spec", "SPEC-0045:UT-06")]
    public void Ultimo_video_que_toca_depois_do_stop_tira_o_problema_e_ninguem_o_manda_tocar()
    {
        // Dado A pulada sem nada na fila, e o som bloqueado
        var tv = new TvStage(new TvBar(new TvSong("A")));
        tv.PlayUntil("0:20");
        tv.Bar.Skip(tv.Now);
        tv.PlayUntil("0:21");
        tv.Report("soundBlocked");
        tv.Calls[^1].Body.Problem.Should().Be("soundBlocked");

        // Quando alguém dá play no controle às 0:26, entre duas batidas, então o som está liberado e a batida avisa na hora
        tv.PlayUntil("0:26");
        tv.Player.Play();
        tv.PlayUntil("0:26.5");
        var call = tv.Calls[^1];
        call.StartedAt.Should().Be(26);
        (call.Body.Playing, call.Body.State, call.Body.Problem).Should().Be(((string?)null, "idle", (string?)null));

        // E, parado de novo, ele continua parado
        tv.Player.Pause();
        tv.PlayUntil("0:40");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:20.5 stop");
    }

    private static TvStage Open(bool starts = true) => new(new TvBar(new TvSong("A") { NeverStarts = !starts }, new TvSong("B")));
}
