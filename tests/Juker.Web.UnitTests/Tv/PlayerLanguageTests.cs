using AwesomeAssertions;
using Jint;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>O que o fornecedor diz, com os nomes do Juker, e o que a TV faz com cada erro.</summary>
[Trait("Category", "Unit")]
public sealed class PlayerLanguageTests
{
    private static readonly TvSong Next = new("B");

    [Theory]
    [InlineData(1, "playing")]
    [InlineData(2, "paused")]
    [InlineData(0, "ended")]
    [InlineData(-1, "unstarted")]
    [InlineData(3, "unstarted")]
    [InlineData(5, "unstarted")]
    [Trait("Spec", "SPEC-0045:UT-05")]
    public void Estado_do_fornecedor_tem_nome_do_Juker(int state, string name) =>
        TvScripts.Import("tv/youtube.js").Evaluate($"script.statusOf({state})").ToObject().Should().Be(name);

    [Theory]
    [InlineData(2, "unavailable")]
    [InlineData(100, "unavailable")]
    [InlineData(101, "unavailable")]
    [InlineData(150, "unavailable")]
    [InlineData(151, "playerNotReady")]
    [InlineData(152, "playerNotReady")]
    [InlineData(153, "playerNotReady")]
    [InlineData(5, "broken")]
    [InlineData(999, "broken")]
    [Trait("Spec", "SPEC-0045:UT-05")]
    public void Erro_do_fornecedor_tem_nome_do_Juker(int code, string name) =>
        TvScripts.Import("tv/youtube.js").Evaluate($"script.errorOf({code})").ToObject().Should().Be(name);

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-05")]
    public void Video_recusado_falha_no_mesmo_passo()
    {
        var core = PlayTo30();
        var body = BodyIn(core.Error(31, "video-A", "unavailable"));
        (body.Playing, body.State, body.Failure, body.Played).Should().Be(("pedido-A", "failed", "unavailable", 28.5));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-05")]
    public void Erro_do_player_recarrega_no_mesmo_ponto_e_na_segunda_vez_falha()
    {
        var core = PlayTo30();
        core.Error(31, "video-A", "broken").Should().Equal(new TvCommand("load", "video-A", 28.5));

        core.Player(31.5, "video-A", "playing", 28.5);
        var body = BodyIn(core.Error(31.5, "video-A", "broken"));
        (body.Playing, body.State, body.Failure, body.Played).Should().Be(("pedido-A", "failed", "broken", 28.5));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-05")]
    public void Erro_do_player_antes_de_comecar_gasta_a_unica_recarga()
    {
        // Dado A que dá erro ao carregar e, recarregada, não começa
        var tv = new TvStage(new TvBar(new TvSong("A") { Error = "broken", ErrorLoads = 1, NeverStarts = true }, Next));
        tv.PlayUntil("1:02.5");

        // Então ela recarrega na hora e falha 60 s depois, sem outra recarga
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:01 load video-A 0", "1:01.5 load video-B 0");
        tv.Bar.Finished.Should().Equal("pedido-A failed");
        tv.Calls.Should().ContainSingle(call => call.Body.Is("failed")).Which.Body.Failure.Should().Be("stalled");
    }

    // A tocou de 0 a 28,5 e a última chamada, dos 30 s, já voltou.
    private static TvCore PlayTo30()
    {
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(new TvSong("A")));
        for (var at = 1.0; at < 30; at += 0.5)
        {
            if (core.Player(at, "video-A", "playing", at - 1).Concat(core.Tick(at)).Any(command => command.Is("sync")))
            {
                core.Answer(at, TvAnswer.Playing(new TvSong("A")));
            }
        }

        core.Tick(30).Should().Contain(command => command.Is("sync"));
        core.Answer(30.5, TvAnswer.Playing(new TvSong("A")));
        return core;
    }

    private static TvBody BodyIn(IEnumerable<TvCommand> commands) =>
        commands.Should().ContainSingle(command => command.Is("sync")).Subject.Body!;
}
