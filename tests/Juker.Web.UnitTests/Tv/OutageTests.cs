using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class OutageTests
{
    private static readonly TvSong[] House =
    [
        new("Casa 1") { VideoId = "casa-1", Seconds = 120 },
        new("Casa 2") { VideoId = "casa-2", NeverStarts = true },
        new("Casa 3") { VideoId = "casa-3", Error = "broken" },
    ];

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    [Trait("Spec", "SPEC-0045:UT-10")]
    public void Juker_fora_por_5_minutos_na_linha_do_tempo_da_spec()
    {
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 80 }, new TvSong("B")).WithHouse(House));
        tv.PlayUntil("0:10");
        tv.Bar.Down = true;

        // Uma chamada sem resposta ainda não é queda; duas são
        tv.PlayUntil("0:19.5");
        tv.View!.Notice.Should().BeNull();
        tv.PlayUntil("0:20.5");
        tv.View.Notice.Should().Be("offline");

        // A acaba à 1:21 e continua na tela até a da casa entrar, sem tipo nem comanda
        tv.PlayUntil("1:31");
        (tv.View.Screen, tv.View.Song!.Title, tv.View.Song.Comanda).Should().Be(("song", "A", (int?)12));
        tv.PlayUntil("1:32");
        (tv.View.Screen, tv.View.Notice).Should().Be(("song", "offline"));
        tv.View.Song.Should().Be(new TvView.Current { Title = "Casa 1", Artist = "Artista de Casa 1", Kind = null, Comanda = null });

        // O Juker volta às 5:10
        tv.PlayUntil("5:10");
        tv.Bar.Down = false;
        tv.PlayUntil("5:20.5");

        // A primeira toca inteira; a que não começa sai em 60 s; a que dá erro, 10 s depois; e o rodízio recomeça
        tv.Moves.SkipLast(1).Should().Equal(
            "0:00.5 load video-A 0",
            "1:31 load casa-1 0",
            "3:31.5 load casa-2 0",
            "4:31.5 load casa-3 0",
            "4:42 load casa-1 0");

        // Toda batida desde o fim de A diz que ela acabou, e a primeira que chega traz B no lugar da música da casa
        tv.Calls.Where(call => call.StartedAt is >= 81 and < 310)
            .Should().HaveCountGreaterThan(20)
            .And.AllSatisfy(call => (call.Body.Playing, call.Body.State, call.Body.Failure).Should().Be(("pedido-A", "ended", (string?)null)));
        var back = tv.Calls.First(call => call.Answer is not null && call.StartedAt > 10);
        (back.Body.Playing, back.Body.State).Should().Be(("pedido-A", "ended"));
        tv.Moves.Last().Should().Be($"{TvStage.Clock(back.EndedAt)} load video-B 0");
        tv.Bar.Finished.Should().Equal("pedido-A played");
        tv.View.Choice.Should().Be("song - open");
        (tv.View.Song!.Title, tv.View.Song.Comanda).Should().Be(("B", 12));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Segunda_queda_da_noite_segue_o_rodizio_de_onde_parou()
    {
        // Dado uma queda de 0:10 a 1:00, que tocou a primeira da casa, e outra a partir de 1:10
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 30 }, new TvSong("B") { Seconds = 30 }).WithHouse(House));
        tv.PlayUntil("0:10");
        tv.Bar.Down = true;
        tv.PlayUntil("1:00");
        tv.Bar.Down = false;
        tv.PlayUntil("1:10");
        tv.Bar.Down = true;
        tv.PlayUntil("1:45");

        // Então a segunda queda toca a segunda da casa, 10 s depois de B acabar
        tv.Moves.Should().Equal(
            "0:00.5 load video-A 0", "0:41 load casa-1 0", "1:00.5 load video-B 0", "1:41 load casa-2 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Resposta_que_ainda_traz_a_mesma_musica_a_carrega_no_lugar_da_reserva()
    {
        // Dado A que acabou e a da casa que entrou com o Juker fora
        var answer = TvAnswer.Playing(new TvSong("A")) with { Reserve = [new("youtube", "casa-1", "Casa 1", "Artista")] };
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, answer);
        core.Player(1, "video-A", "playing", 0);
        core.Player(1.5, "video-A", "ended", 180);
        core.Silence(2.5);
        List<TvCommand> commands = [];
        for (var at = 4; at <= 14; at += 2)
        {
            commands.AddRange(core.Tick(at));
            commands.AddRange(core.Silence(at + 0.5));
        }

        commands.Should().ContainSingle(command => command.Is("load")).Which.VideoId.Should().Be("casa-1");

        // Quando o Juker volta e, para ele, A ainda é a atual, então A carrega de novo, no ponto da resposta
        core.Tick(16);
        var back = core.Answer(16.5, answer with { Now = answer.Now! with { StartAt = 62 } });
        back.Should().ContainSingle(command => command.Is("load")).Which.ToString().Should().Be("load video-A 62");
        back[^1].View!.Song!.Title.Should().Be("A");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Chamadas_perdidas_que_nao_sao_seguidas_nao_sao_queda()
    {
        // Dado A de 30 s, B e uma rede que perde uma chamada sim, outra não, por 2 min
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 30 }, new TvSong("B")).WithHouse(House));
        for (var at = 0.5; at <= 120; at += 0.5)
        {
            tv.PlayUntil(at);
            tv.Bar.Down = tv.Calls.Count % 2 != 0;
            tv.View!.Notice.Should().BeNull("às {0} não houve duas seguidas", TvStage.Clock(at));
        }

        tv.Calls.Count(call => call.Answer is null).Should().BeGreaterThan(10, "a rede tem de ter falhado de verdade");
        tv.Moves.Should().HaveCount(2).And.NotContain(move => move.Contains("casa-", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Depois_do_stop_a_reserva_espera_10_segundos_desde_ele()
    {
        // Dado A tocando há 20 s e uma resposta sem nada para tocar, aos 20,5 s
        var answer = TvAnswer.Playing(new TvSong("A")) with { Reserve = [new("youtube", "casa-1", "Casa 1", "Artista")] };
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, answer);
        core.Player(1, "video-A", "playing", 0);
        core.Tick(20);
        core.Answer(20.5, answer with { Now = null }).Should().Contain(command => command.Is("stop"));

        // Quando o Juker cai logo depois, então a da casa entra aos 30,5 s, e não assim que a queda é notada
        var loads = new List<string>();
        for (var at = 21.0; at <= 32; at += 0.5)
        {
            var commands = core.Tick(at);
            commands = commands.Any(command => command.Is("sync")) ? [.. commands, .. core.Silence(at)] : commands;
            loads.AddRange(commands.Where(command => command.Is("load")).Select(command => $"{TvStage.Clock(at)} {command}"));
        }

        loads.Should().Equal("0:30.5 load casa-1 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Pausa_do_controle_remoto_na_musica_da_casa_tambem_e_desfeita()
    {
        var tv = new TvStage(new TvBar(new TvSong("A") { Seconds = 30 }).WithHouse(House));
        tv.PlayUntil("0:10");
        tv.Bar.Down = true;
        tv.PlayUntil("0:51");
        tv.Player.Pause();
        tv.PlayUntil("1:10");
        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:41 load casa-1 0", "0:55 play");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Com_o_bar_em_pausa_a_reserva_nao_entra(bool paused, bool plays)
    {
        // Dado nada tocando e uma playlist da casa, quando o Juker cai, então ela só entra sem a pausa do bar
        var answer = new TvAnswer { Paused = paused, Reserve = [new("youtube", "casa-1", "Casa 1", "Artista")] };
        string[] expected = plays ? ["load casa-1 0"] : [];
        LoadsWithoutJuker(answer).Should().Equal(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    [Trait("Spec", "SPEC-0045:UT-08")]
    public void Com_o_som_bloqueado_a_reserva_nao_entra()
    {
        // Dado o freio esperando, quando o som é bloqueado e o Juker cai, então nada carrega até alguém resolver
        var refused = new TvSong("X") { Error = "unavailable" };
        var tv = new TvStage(new TvBar(refused, refused with { Title = "Y", VideoId = "video-Y" }, refused with { Title = "Z", VideoId = "video-Z" })
            .WithHouse(House));
        tv.PlayUntil("0:04");
        tv.Report("soundBlocked");
        tv.Bar.Down = true;
        var before = tv.Moves.Count();
        tv.PlayUntil("0:45");
        tv.Moves.Should().HaveCount(before);
        tv.Report(null);
        tv.PlayUntil("0:46");
        tv.Moves.Skip(before).Should().ContainSingle().Which.Should().EndWith("load casa-1 0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-07")]
    public void Sem_playlist_da_casa_nada_e_carregado() => LoadsWithoutJuker(new TvAnswer()).Should().BeEmpty();

    // Uma resposta e depois 60 s sem nenhuma, com nada tocando.
    private static List<string> LoadsWithoutJuker(TvAnswer answer)
    {
        var core = TvCore.Load();
        core.Tick(0);
        List<TvCommand> commands = [.. core.Answer(0.5, answer)];
        for (var at = 2.0; at <= 60; at += 2)
        {
            commands.AddRange(core.Tick(at));
            commands.AddRange(core.Silence(at + 0.5));
        }

        return [.. commands.Where(command => command.Is("load")).Select(command => command.ToString())];
    }
}
