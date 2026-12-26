using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

/// <summary>O player repete avisos do vídeo anterior depois que outro carregou.</summary>
[Trait("Category", "Unit")]
public sealed class StaleWarningTests
{
    private static readonly TvSong A = new("A");
    private static readonly TvSong B = new("B") { Comanda = 7 };

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Aviso_do_video_anterior_nao_encerra_nem_falha_a_musica_nova()
    {
        var core = LoadB();

        // Quando chegam o fim e o erro de A, o fim repetido já com o endereço de B e a mesma resposta, então nada sai
        core.Player(5, A.VideoId, "paused", 120).Should().BeEmpty("sinal de A não é sinal de B");
        core.Player(5, A.VideoId, "ended", 120).Should().BeEmpty();
        core.Player(5, B.VideoId, "ended", 120).Should().BeEmpty();
        core.Error(5, A.VideoId, "unavailable").Should().BeEmpty();
        core.Error(5, A.VideoId, "broken").Should().BeEmpty();
        core.Player(5.5, B.VideoId, "ended", 120).Should().BeEmpty();

        // E a batida seguinte continua falando de B, sem fim nem falha
        var beat = core.Tick(6.5).Should().ContainSingle(command => command.Is("sync")).Subject.Body!;
        (beat.Playing, beat.State, beat.Played, beat.Failure).Should().Be((B.RequestId, "loading", 0d, (string?)null));
        core.Answer(7, TvAnswer.Playing(B)).Should().BeEmpty("a mesma música não carrega de novo");

        // Quando B dá sinal e depois acaba, então o fim é avisado na hora
        core.Player(7.5, B.VideoId, "playing", 0).Should().BeEmpty();
        core.Player(7.5, A.VideoId, "ended", 120).Should().BeEmpty("B toca, e o fim é de A");
        core.Error(7.5, A.VideoId, "unavailable").Should().BeEmpty();
        var ended = core.Player(8, B.VideoId, "ended", 180).Should().ContainSingle(command => command.Is("sync")).Subject.Body!;
        (ended.Playing, ended.State).Should().Be((B.RequestId, "ended"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Posicao_em_que_a_anterior_parou_nao_da_a_musica_nova_como_comecada()
    {
        // Dado B que, logo depois do load, dá a posição 120, em que A parou
        var core = LoadB();
        core.Player(5, B.VideoId, "playing", 120).Should().BeEmpty();

        // Quando passam 55 s de propaganda, com a posição em 0, então nada recarrega e B não tocou nada
        TvBody? last = null;
        for (var at = 5.5; at <= 59.5; at += 0.5)
        {
            Beat(at, position: 0);
        }

        last!.Played.Should().Be(0);

        // Quando ela toca de verdade, então o tempo conta
        for (var at = 60.0; at <= 70; at += 0.5)
        {
            Beat(at, position: at - 59.5);
        }

        last.Played.Should().BeGreaterThanOrEqualTo(8).And.Be(last.Position);

        void Beat(double at, double position)
        {
            var commands = core.Player(at, B.VideoId, "playing", position).Concat(core.Tick(at)).ToList();
            commands.Should().NotContain(command => command.Do != "sync", "às {0} nada muda", at);
            if (commands.Count > 0)
            {
                last = commands.Should().ContainSingle().Subject.Body;
                core.Answer(at + 0.2, TvAnswer.Playing(B)).Should().BeEmpty();
            }
        }
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("undefined")]
    [InlineData("null")]
    [InlineData("-1")]
    [InlineData("86401")]
    [InlineData("'sem posição'")]
    [InlineData("'1.5'")]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Posicao_que_nao_e_um_numero_da_faixa_e_ignorada(string position)
    {
        // Dado B na posição 1, quando o player dá uma posição inválida, então a batida leva a última boa
        var core = PlayB();
        core.PlayerWithRawPosition(6, B.VideoId, "playing", position)
            .Concat(core.Tick(6)).Should().ContainSingle(command => command.Is("sync"))
            .Which.Body!.Should().BeEquivalentTo(new { State = "playing", Position = 1d, Played = 1d });

        // E a posição boa seguinte continua a conta de onde estava
        core.Answer(6.5, TvAnswer.Playing(B));
        core.Player(7, B.VideoId, "playing", 2);
        var body = core.Tick(8).Should().ContainSingle(command => command.Is("sync")).Subject.Body!;
        (body.Position, body.Played).Should().Be((2, 2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(86_400)]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Posicao_no_limite_da_rota_vale(double position)
    {
        var core = PlayB();
        var commands = core.Player(6, B.VideoId, "playing", position).Concat(core.Tick(6));
        var body = commands.Should().ContainSingle(command => command.Is("sync")).Subject.Body!;
        (body.Position, body.Played).Should().Be((position, 1), "é um salto: muda a posição e não conta como tocado");
    }

    [Theory]
    [InlineData("unavailable")]
    [InlineData("broken")]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Erro_de_musica_que_ja_acabou_e_ignorado(string failure)
    {
        // Dado B que acabou, quando o player ainda dá um erro dela, então nada sai
        var core = PlayB();
        core.Player(6, B.VideoId, "ended", 180).Should().ContainSingle(command => command.Is("sync"));
        core.Error(6.5, B.VideoId, failure).Should().BeEmpty();

        // E, sem resposta, a batida seguinte continua dizendo que ela acabou
        core.Silence(7).Should().BeEmpty();
        var body = core.Tick(8).Should().ContainSingle().Subject.Body!;
        (body.Playing, body.State, body.Failure).Should().Be((B.RequestId, "ended", (string?)null));
    }

    // B toca desde os 5 s e está na posição 1; a próxima batida é aos 6 s.
    private static TvCore PlayB()
    {
        var core = LoadB();
        core.Player(5, B.VideoId, "playing", 0);
        core.Player(5.5, B.VideoId, "playing", 1);
        return core;
    }

    // A tocou até a posição 120 e o gerente a pulou: B carregou aos 4,5 s, com a última chamada aos 4 s.
    private static TvCore LoadB()
    {
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(A, startAt: 118.5));
        core.Player(1, A.VideoId, "playing", 118.5);
        core.Player(1.5, A.VideoId, "playing", 119);
        core.Tick(2);
        core.Answer(2.5, TvAnswer.Playing(A, startAt: 118.5));
        core.Player(3, A.VideoId, "playing", 120);
        core.Tick(4).Should().Contain(command => command.Is("sync"));
        core.Answer(4.5, TvAnswer.Playing(B)).Should().Contain(new TvCommand("load", B.VideoId, 0));
        return core;
    }
}
