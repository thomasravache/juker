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

    private static TvStage Open(bool starts = true) => new(new TvBar(new TvSong("A") { NeverStarts = !starts }, new TvSong("B")));
}
