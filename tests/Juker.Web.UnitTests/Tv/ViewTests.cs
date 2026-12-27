using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>O que a tela mostra em cada situação da tabela da <c>view</c>.</summary>
[Trait("Category", "Unit")]
public sealed class ViewTests
{
    private static readonly TvSong A = new("A");

    // Três recusados em seguida: às 0:03,5 a TV recebe a espera de 30 s do freio.
    private static readonly TvSong[] Refused =
        [.. new[] { "X", "Y", "Z" }.Select(title => new TvSong(title) { Error = "unavailable" })];

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Antes_da_primeira_resposta_a_tela_espera()
    {
        var tv = new TvStage(new TvBar(A) { Down = true });
        tv.PlayUntil("0:01");
        tv.View!.Choice.Should().Be("waiting - -");
        tv.View.Song.Should().BeNull();

        tv.PlayUntil("0:12");
        tv.View.Choice.Should().Be("waiting offline -");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Musica_tocando_mostra_os_dados_da_ultima_resposta()
    {
        var core = TvCore.Load();
        core.Tick(0);
        var answer = TvAnswer.Playing(A) with { Next = [new("B", "Artista de B", 7, Score: 3), new("C", "Artista de C", 9, Score: -2)] };
        var view = core.Answer(0.5, answer)[^1].View!;

        view.Should().BeEquivalentTo(new TvView
        {
            Screen = "song",
            Notice = null,
            RetryIn = null,
            Venue = "Bar do Rock",
            Song = new TvView.Current { Title = "A", Artist = "Artista de A", Kind = "clip", Comanda = 12 },
            Next = answer.Next,
            Invite = "open",
            Code = "4821",
            Address = "juker.exemplo/b/rock",
            QrUrl = "/api/v1/tv/qr.svg?v=9f2c01ab",
        });

        // Quando a resposta seguinte muda o código, as próximas e os pedidos, então a tela muda junto
        core.Tick(2);
        var changed = answer with { Next = [new("C", "Artista de C", null)], Code = "9034", QrUrl = "/api/v1/tv/qr.svg?v=00000000", Accepting = false };
        var second = core.Answer(2.5, changed)[^1].View!;
        (second.Code, second.QrUrl, second.Invite).Should().Be(("9034", "/api/v1/tv/qr.svg?v=00000000", "closed"));
        second.Next.Should().Equal(changed.Next);

        // E a da casa, quando é a fila que a manda, tem tipo e não tem comanda
        core.Tick(4);
        var house = core.Answer(4.5, TvAnswer.Playing(new TvSong("Casa") { Comanda = null }))[^1].View!;
        house.Song.Should().Be(new TvView.Current { Title = "Casa", Artist = "Artista de Casa", Kind = "clip", Comanda = null });
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Musica_que_acabou_fica_na_tela_ate_a_resposta_dizer_o_que_vem()
    {
        // Dado A de 10 s, com chamadas de 2 s: ela carrega às 0:02, acaba às 0:12,5 e o aviso viaja das 0:14 às 0:16
        var tv = new TvStage(new TvBar(A with { Seconds = 10 })) { NextCall = () => (2, false) };
        tv.PlayUntil("0:15.5");
        tv.Calls[^1].Body.State.Should().Be("ended");
        (tv.View!.Screen, tv.View.Song!.Title).Should().Be(("song", "A"));

        tv.PlayUntil("0:20");
        tv.View.Choice.Should().Be("empty - open");
        tv.View.Song.Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Freio_esperando_mostra_os_segundos_que_faltam()
    {
        // Dado três recusados: o terceiro falha aos 3 s e a resposta chega aos 3,5
        var tv = new TvStage(new TvBar(Refused));
        tv.PlayUntil("0:04");
        tv.View!.Choice.Should().Be("waiting retry open");
        tv.View.RetryIn.Should().Be(30);
        tv.View.Song.Should().BeNull();

        // Dado uma resposta com 30, quando passa 1 s sem outra, então são 29
        var core = TvCore.Load();
        core.Tick(0);
        var braked = new TvAnswer { RetryIn = 30 };
        core.Answer(0.5, braked)[^1].View!.RetryIn.Should().Be(30);
        core.Tick(1).Should().BeEmpty("faltam 29,5, que são 30");
        core.Tick(1.5).Should().ContainSingle().Which.View!.RetryIn.Should().Be(29);

        // Dado uma resposta com 2, quando a chamada seguinte demora, então a conta para em 1
        core.Tick(2);
        core.Answer(2.5, braked with { RetryIn = 2 })[^1].View!.RetryIn.Should().Be(2);
        core.Tick(3.5)[^1].View!.RetryIn.Should().Be(1);
        core.Tick(4.5).Concat(core.Tick(5.5)).Concat(core.Tick(6.5)).Should().NotContain(command => command.Is("show"));
    }

    [Theory]
    [InlineData("playerNotReady")]
    [InlineData("soundBlocked")]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Problema_vem_antes_de_todo_outro_aviso(string problem)
    {
        // Dado nada tocando
        var tv = new TvStage(new TvBar());
        tv.PlayUntil("0:01");
        tv.View!.Choice.Should().Be("empty - open");
        tv.Report(problem);
        tv.View.Choice.Should().Be($"waiting {problem} open");

        // Quando o Juker cai, então o problema continua na frente; quando o problema acaba, aparece a queda
        tv.Bar.Down = true;
        tv.PlayUntil("0:20");
        tv.View.Choice.Should().Be($"waiting {problem} open");
        tv.Report(null);
        tv.View.Choice.Should().Be("empty offline open");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Queda_vem_antes_da_pausa_e_a_pausa_antes_do_freio()
    {
        // Dado o freio esperando com o bar em pausa
        var tv = new TvStage(new TvBar(Refused) { Paused = true });
        tv.PlayUntil("0:04");
        tv.View!.Choice.Should().Be("waiting paused open");
        tv.View.RetryIn.Should().BeNull("a conta só aparece com o aviso dela");

        tv.Bar.Down = true;
        tv.PlayUntil("0:20");
        tv.View.Choice.Should().Be("waiting offline open");
        tv.View.RetryIn.Should().BeNull();

        // Dado A tocando, quando o bar pausa, então ela continua na tela
        var playing = new TvStage(new TvBar(A));
        playing.PlayUntil("0:10");
        playing.Bar.Paused = true;
        playing.PlayUntil("0:11");
        playing.View!.Choice.Should().Be("song paused open");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Codigo_some_com_o_Juker_calado_ha_15_minutos()
    {
        // Dado a última resposta aos 0,5 s
        var tv = new TvStage(new TvBar());
        tv.PlayUntil("0:01");
        tv.Bar.Down = true;
        tv.PlayUntil("15:00");
        tv.View!.Choice.Should().Be("empty offline open", "são 14 min 59 s");
        tv.PlayUntil("15:01");
        tv.View.Choice.Should().Be("empty offline askStaff");

        tv.Bar.Down = false;
        tv.PlayUntil("15:12");
        tv.View.Choice.Should().Be("empty - open");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Nada_mudou_nada_e_desenhado()
    {
        // Dado A tocando com a tela pronta, quando ela toca 1 min e as respostas são iguais, então nenhum show sai
        var tv = new TvStage(new TvBar(A, new TvSong("B")));
        tv.PlayUntil("0:02");
        var shows = tv.Shows;
        tv.PlayUntil("1:02");
        tv.Shows.Should().Be(shows);
        tv.Calls.Should().HaveCount(31);
    }
}
