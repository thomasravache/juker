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
    [Trait("Spec", "SPEC-0045:UT-03")]
    public void Versao_nova_no_passo_em_que_o_vigia_vence_so_recarrega_a_pagina()
    {
        // Dado A carregada aos 0,5 s e que não começa, quando a resposta com B e a versão nova chega 60 s depois
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(new TvSong("A")));
        core.Tick(58).Should().ContainSingle(command => command.Is("sync"));

        // Então A não carrega de novo
        ShouldOnlyReload(core, 60.5, TvAnswer.Playing(new TvSong("B")));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Versao_nova_no_passo_em_que_a_reserva_entraria_so_recarrega_a_pagina()
    {
        // Dado o Juker fora e A, que acabou aos 8 s
        TvAnswer.ReserveSong[] house = [new("youtube", "casa-1", "Casa 1", "Artista")];
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(new TvSong("A")) with { Reserve = house });
        core.Player(1, "video-A", "playing", 0);
        core.Tick(2);
        core.Silence(3);
        core.Tick(4);
        core.Silence(5)[^1].View!.Notice.Should().Be("offline");
        core.Player(8, "video-A", "ended", 180).Should().ContainSingle(command => command.Is("sync"));
        core.Silence(13);
        core.Tick(13.5).Should().NotContain(command => command.Is("load"));

        // Quando o Juker volta com a versão nova aos 18 s, então a da casa não carrega
        ShouldOnlyReload(core, 18, TvAnswer.Playing(new TvSong("B")) with { Reserve = house });
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Versao_nova_no_passo_em_que_o_problema_recarregaria_recarrega_uma_vez_so()
    {
        // Dado o player que não abre desde 1 s, quando a versão nova chega 60 s depois
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, new TvAnswer());
        core.Problem(1, "playerNotReady").Should().ContainSingle(command => command.Is("sync"));
        core.Answer(1.5, new TvAnswer());
        core.Tick(59).Should().ContainSingle(command => command.Is("sync"));
        ShouldOnlyReload(core, 61, new TvAnswer());
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void A_mesma_versao_nunca_recarrega()
    {
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 20 }, new TvSong("B") { Seconds = 20 }));
        tv.PlayUntil("1:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:21.5 load video-B 0", "0:42.5 stop");
    }

    private static void ShouldOnlyReload(TvCore core, double at, TvAnswer answer)
    {
        core.Answer(at, answer with { Version = "ffffffffffffffff" }).Select(command => command.ToString()).Should().Equal("reloadPage");
        core.Tick(at + 2).Concat(core.Tick(at + 60)).Should().BeEmpty();
    }
}
