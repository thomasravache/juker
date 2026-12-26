using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class NewVersionTests
{
    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void Versao_nova_espera_a_musica_acabar_e_recarrega_a_pagina_no_lugar_da_proxima()
    {
        // Dado A de 1:20 tocando, quando o Juker troca de versão às 0:20, então A vai até o fim, à 1:21
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 80 }, new TvSong("B")));
        tv.PlayUntil("0:20");
        tv.Bar.Version = "ffffffffffffffff";
        tv.PlayUntil("2:00");

        // E a resposta que traz B recarrega a página; o palco falha se algo sair depois
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:21.5 reloadPage");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void Versao_nova_com_nada_tocando_recarrega_na_hora()
    {
        var tv = new TvStage(new TvBar());
        tv.PlayUntil("0:20");
        tv.Bar.Version = "ffffffffffffffff";
        tv.PlayUntil("0:40");
        tv.Moves.Should().Equal("0:20.5 reloadPage");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void Versao_nova_que_chega_com_o_fim_da_ultima_musica_recarrega_na_hora()
    {
        // Dado A tocando, quando a resposta seguinte não tem música e já é de outra versão
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(new TvSong("A")));
        core.Player(1, "video-A", "playing", 0);
        core.Tick(2);
        var commands = core.Answer(2.5, new TvAnswer { Version = "ffffffffffffffff" });

        // Então a página recarrega, e nada sai depois
        commands[^1].Do.Should().Be("reloadPage");
        commands.Should().NotContain(command => command.Is("load") || command.Is("sync"));
        core.Tick(3).Concat(core.Tick(10)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Versao_nova_que_chega_com_a_reserva_tocando_recarrega_na_hora()
    {
        // Dado o Juker que cai às 0:10, troca de versão e volta à 1:00, com uma da casa tocando e B na fila
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 30 }, new TvSong("B")).WithHouse(new TvSong("Casa") { VideoId = "casa" }));
        tv.PlayUntil("0:10");
        tv.Bar.Down = true;
        tv.PlayUntil("1:00");
        (tv.Bar.Down, tv.Bar.Version) = (false, "ffffffffffffffff");
        tv.PlayUntil("1:20");

        // Então a página recarrega no lugar de carregar B
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:41 load casa 0", "1:00.5 reloadPage");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void A_mesma_versao_nunca_recarrega()
    {
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 20 }, new TvSong("B") { Seconds = 20 }));
        tv.PlayUntil("1:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:21.5 load video-B 0", "0:42.5 stop");
    }
}
