using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class StuckVideoTests
{
    private static readonly TvSong Stuck = new("A") { NeverStarts = true };
    private static readonly TvSong Next = new("B");

    [Theory]
    [InlineData(0.5)]
    [InlineData(4.5)]
    [Trait("Spec", "SPEC-0045:UT-03")]
    public void Video_que_nao_comeca_recarrega_em_60_s_e_falha_em_120(double callSeconds)
    {
        // Dado A guardada no ponto 62, que carrega e não começa, com chamadas curtas ou compridas
        var tv = new TvStage(new TvBar(Stuck, Next).StartedAt(62)) { NextCall = () => (callSeconds, false) };
        tv.PlayUntil(callSeconds + 125.5);

        // Então ela recarrega uma vez, no mesmo ponto, e depois falha: a resposta desse aviso traz B
        var loaded = TvStage.Clock(callSeconds);
        tv.Moves.Take(2).Should().Equal($"{loaded} load video-A 62", $"{TvStage.Clock(callSeconds + 60)} load video-A 62");
        var warning = tv.Calls.First(call => call.Body.Is("failed"));
        (warning.Body.Playing, warning.Body.Failure, warning.Body.Played).Should().Be((Stuck.RequestId, "stalled", 0d));
        warning.StartedAt.Should().BeInRange(callSeconds + 120, callSeconds + 120 + callSeconds, "só espera a chamada em curso");
        tv.PlayUntil(callSeconds + 135);
        tv.Moves.Skip(2).Should().ContainSingle().Which.Should().EndWith("load video-B 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-03")]
    public void Propaganda_de_55_s_nao_faz_nada()
    {
        var tv = new TvStage(new TvBar(new TvSong("A") { AdSeconds = 55 }, Next));
        tv.PlayUntil("2:30");
        tv.Moves.Should().Equal("0:00.5 load video-A 0");
        tv.Calls[^1].Body.State.Should().Be("playing");
    }

    [Theory]
    [InlineData("juker fora")]
    [InlineData("pausa do bar")]
    [InlineData("problema")]
    [Trait("Spec", "SPEC-0045:UT-03")]
    public void Vigia_para_de_contar_e_depois_segue_de_onde_parou(string cause)
    {
        // Dado A que não começa há uns 40 s
        var tv = new TvStage(new TvBar(Stuck, Next));
        tv.PlayUntil("0:40");

        // Quando a causa aparece e dura 100 s, então nada recarrega
        Set(on: true);
        tv.PlayUntil("2:20");
        tv.Moves.Where(move => !move.EndsWith("retryPlayer", StringComparison.Ordinal)).Should().Equal("0:00.5 load video-A 0");
        Set(on: false);

        // Então conta só o que faltava, de 10 a 21 s (a TV leva até 10 s para dar pela queda)
        tv.PlayUntil("2:29");
        Loads().Should().HaveCount(1, "ainda não deu 60 s");
        tv.PlayUntil("2:42.5");
        Loads().Should().HaveCount(2, "contou os 40 s de antes").And.HaveElementAt(1, "video-A 0");

        // E o prazo da segunda carga é inteiro
        tv.PlayUntil("3:28");
        Loads().Should().HaveCount(2);
        tv.PlayUntil("3:45");
        Loads().Should().HaveCount(3).And.HaveElementAt(2, "video-B 0");

        void Set(bool on)
        {
            switch (cause)
            {
                case "juker fora":
                    tv.Bar.Down = on;
                    break;
                case "pausa do bar":
                    tv.Bar.Paused = on;
                    break;
                default:
                    tv.Report(on ? "soundBlocked" : null);
                    break;
            }
        }

        List<string> Loads() => LoadsOf(tv);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-03")]
    public void Rede_que_cai_e_volta_por_10_minutos_nao_prende_a_TV_num_video_morto()
    {
        // Dado A que não começa e uma rede que perde duas chamadas a cada três, até a TV avisar a falha
        var tv = new TvStage(new TvBar(Stuck, Next));
        var calls = 0;
        for (var at = 0.5; at < 600 && !tv.Calls.Any(call => call.Body.Is("failed")); at += 0.5)
        {
            tv.PlayUntil(at);
            calls = tv.Calls.Count;
            tv.Bar.Down = calls % 3 != 0;
        }

        // Então ela avisa, e a música seguinte entra
        tv.Calls.Count(call => call.Answer is null).Should().BeGreaterThan(calls / 2, "a rede tem de ter caído de verdade");
        var warning = tv.Calls[^1].Body;
        (warning.Playing, warning.State, warning.Failure).Should().Be((Stuck.RequestId, "failed", "stalled"));
        tv.Bar.Down = false;
        tv.PlayUntil(tv.Now + 20);
        LoadsOf(tv).Should().Equal("video-A 0", "video-A 0", "video-B 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-04")]
    public void Video_que_trava_volta_duas_vezes_no_mesmo_ponto_e_depois_falha()
    {
        // Dado A que para na posição 41, aos 0:42
        var tv = new TvStage(new TvBar(new TvSong("A") { StallsAt = 41 }, Next));
        tv.PlayUntil("1:42.5");

        // Então ela recarrega aos 20 e aos 40 s parada, e falha aos 60
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "1:02 load video-A 41", "1:22 load video-A 41");
        var warning = tv.Calls[^1];
        warning.StartedAt.Should().Be(102);
        warning.Body.Should().Be(new TvBody
        {
            Playing = "pedido-A",
            State = "failed",
            Position = 41,
            Played = 41,
            Failure = "stalled",
            Problem = null,
        });
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-03")]
    [Trait("Spec", "SPEC-0045:UT-04")]
    public void Musica_comeca_quando_toca_1_segundo()
    {
        // Dado A que para tendo tocado meio segundo, à 0:01,5, então ainda não começou: 60 s, e volta ao começo
        var before = new TvStage(new TvBar(new TvSong("A") { StallsAt = 0.5 }, Next));
        before.PlayUntil("1:02");
        before.Moves.Should().Equal("0:00.5 load video-A 0", "1:01.5 load video-A 0");

        // Dado A que para tendo tocado 1 s, às 0:02, então já começou: 20 s, duas recargas no mesmo ponto e a falha
        var after = new TvStage(new TvBar(new TvSong("A") { StallsAt = 1 }, Next));
        after.PlayUntil("1:03");
        after.Moves.Should().Equal(
            "0:00.5 load video-A 0", "0:22 load video-A 1", "0:42 load video-A 1", "1:02.5 load video-B 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-04")]
    public void Avanco_no_meio_zera_o_vigia_e_nao_devolve_recargas()
    {
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(new TvSong("A")));
        var moves = new List<string>();
        for (var at = 1.0; at <= 100; at += 0.5)
        {
            // Dado a posição: anda até 10; para; anda 0,5 aos 26 s; para; pula para 90 aos 40 s; anda de novo dos 55 aos 60 s; para
            var position = at switch { <= 11 => at - 1, < 26 => 10, < 40 => 10.5, < 55 => 90, < 60 => at + 35, _ => 94.5 };
            Hear(at, core.Player(at, "video-A", "playing", position));
            Hear(at, core.Tick(at));
        }

        // Então o avanço dos 26 s recomeça a conta, o pulo dos 40 s não, e a terceira parada já não tem recarga
        moves.Should().Equal("46 load video-A 90", "79.5 load video-A 94.5", "99.5 failed stalled");

        void Hear(double at, IReadOnlyList<TvCommand> commands)
        {
            foreach (var command in commands.Where(command => command.Do is not "show"))
            {
                if (command.Body is not { } body)
                {
                    moves.Add(FormattableString.Invariant($"{at} {command}"));
                    continue;
                }

                if (body.Is("failed"))
                {
                    moves.Add(FormattableString.Invariant($"{at} {body.State} {body.Failure}"));
                }

                Hear(at, core.Answer(at, TvAnswer.Playing(new TvSong("A"))));
            }
        }
    }

    private static List<string> LoadsOf(TvStage tv) =>
        [.. tv.Moves.Where(move => move.Contains(" load ", StringComparison.Ordinal)).Select(move => move[(move.IndexOf(" load ", StringComparison.Ordinal) + 6)..])];
}
