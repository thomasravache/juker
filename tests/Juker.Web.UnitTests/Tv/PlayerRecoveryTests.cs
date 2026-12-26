using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>A página inteira da TV quando o player não abre ou o navegador não deixa tocar, com as esperas de 15 s e de 60 s.</summary>
[Trait("Category", "Unit")]
public sealed class PlayerRecoveryTests
{
    private static readonly TvSong A = new("A");
    private static readonly TvSong B = new("B");

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public void Script_do_YouTube_que_nao_carrega_avisa_em_15_s_e_60_s_depois_a_pagina_nova_toca_a_mesma_musica()
    {
        var bar = new TvBar(A, B);
        using var tv = new TvBrowser(bar) { IsYouTubeDown = true };

        // Quando o script não vem, então o aviso só aparece depois de 15 s
        tv.PlayUntil(14.5);
        tv.View.Notice.Should().BeNull();
        tv.PlayUntil(16);
        tv.View.Notice.Should().Be("playerNotReady");
        tv.Beats[^1].Problem.Should().Be("playerNotReady");
        tv.PlayUntil(74);
        tv.Moves.Should().BeEmpty();

        // Quando ele volta, então a TV toca a mesma música sozinha
        tv.IsYouTubeDown = false;
        tv.PlayUntil(80);
        tv.Moves.Should().Equal("abre /tv", $"load {A.VideoId}");
        ShouldPlay(tv, bar, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public void Script_do_YouTube_que_nao_carrega_com_o_Juker_fora_e_pedido_de_novo_na_mesma_pagina()
    {
        // Dado A já mandada pelo Juker, que cai em seguida
        var bar = new TvBar(A, B);
        using var tv = new TvBrowser(bar) { IsYouTubeDown = true };
        tv.PlayUntil(2);
        bar.Down = true;
        tv.PlayUntil(74);
        tv.View.Notice.Should().Be("playerNotReady");

        // Quando o YouTube volta e o Juker não, então A toca sem abrir outra página, que ficaria em erro
        tv.IsYouTubeDown = false;
        tv.PlayUntil(80);
        tv.Moves.Should().Equal($"load {A.VideoId}");
        tv.View.Notice.Should().Be("offline");
        bar.Down = false;
        tv.PlayUntil(90);
        ShouldPlay(tv, bar, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public void Arquivo_do_player_que_nao_chega_avisa_na_hora_e_60_s_depois_a_pagina_nova_toca_a_mesma_musica()
    {
        var bar = new TvBar(A, B);
        using var tv = new TvBrowser(bar) { IsPlayerFileMissing = true };
        tv.PlayUntil(3);
        tv.View.Notice.Should().Be("playerNotReady");
        tv.Beats[^1].Problem.Should().Be("playerNotReady");
        tv.PlayUntil(59);
        tv.Moves.Should().ContainSingle().Which.Should().StartWith("erro: ", "o defeito fica no console");

        tv.IsPlayerFileMissing = false;
        tv.PlayUntil(70);
        tv.Moves.Skip(1).Should().Equal("abre /tv", $"load {A.VideoId}");
        ShouldPlay(tv, bar, A);
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public void Musica_recusada_com_o_som_bloqueado_da_a_vez_a_proxima_em_60_s_sem_ninguem_apertar_Enter()
    {
        // Dado o som bloqueado, uma recusada e B
        var refused = new TvSong("Recusada") { Error = "unavailable" };
        var bar = new TvBar(refused, B);
        using var tv = new TvBrowser(bar) { IsSoundBlocked = true };

        // Quando a recusada falha, então ela sai, e com o problema o Juker não começa outra
        tv.PlayUntil(58);
        tv.View.Notice.Should().Be("soundBlocked");
        bar.Finished.Should().Equal($"{refused.RequestId} failed");
        tv.Moves.Should().Equal($"load {refused.VideoId}", $"stop {refused.VideoId}");

        // Então B carrega sozinha, a recusada não é tocada de novo, e o aviso volta, porque o som segue bloqueado
        tv.PlayUntil(70);
        tv.Moves.Skip(2).Should().Equal($"load {B.VideoId}");
        bar.NowPlaying.Should().Be(B.RequestId);
        tv.View.Notice.Should().Be("soundBlocked");

        // E, com B carregada, a nova tentativa e o Enter são dela
        tv.PlayUntil(128);
        tv.Moves.Skip(3).Should().Equal($"play {B.VideoId}");
        tv.IsSoundBlocked = false;
        tv.PressEnter();
        tv.PlayUntil(130);
        tv.Moves.Skip(4).Should().Equal($"play {B.VideoId}");
        ShouldPlay(tv, bar, B, before: $"{refused.RequestId} failed");
    }

    [Fact]
    [Trait("Spec", "SPEC-0021:E2E-03")]
    public void Musica_tirada_com_o_som_bloqueado_nao_ressuscita_na_nova_tentativa_nem_com_Enter()
    {
        // Dado A bloqueada, que o gerente tira, sem mais nada na fila
        var bar = new TvBar(A);
        using var tv = new TvBrowser(bar) { IsSoundBlocked = true };
        tv.PlayUntil(10);
        bar.Skip(10);
        tv.PlayUntil(12);
        string[] taken = [$"load {A.VideoId}", $"stop {A.VideoId}"];
        tv.Moves.Should().Equal(taken);

        // Quando passam os 60 s, com o som já liberado, e alguém aperta Enter
        tv.IsSoundBlocked = false;
        tv.PlayUntil(70);
        tv.PressEnter();
        tv.PlayUntil(75);

        // Então nada toca, e o aviso saiu
        tv.Moves.Should().Equal(taken);
        (tv.View.Screen, tv.View.Notice).Should().Be(("empty", (string?)null));
    }

    private static void ShouldPlay(TvBrowser tv, TvBar bar, TvSong song, params string[] before)
    {
        tv.View.Notice.Should().BeNull();
        tv.View.Song!.Title.Should().Be(song.Title);
        (tv.Beats[^1].Playing, tv.Beats[^1].State, tv.Beats[^1].Problem).Should().Be((song.RequestId, "playing", (string?)null));
        bar.Finished.Should().Equal(before, "nenhuma outra música saiu da fila");
    }
}
