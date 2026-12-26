using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace Juker.Web.UnitTests.Tv;

[Trait("Category", "Unit")]
public sealed class NormalSongTests
{
    private static readonly TvSong A = new("A") { Seconds = 12 };
    private static readonly TvSong B = new("B") { Comanda = 7 };

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    public void Musica_toca_avisa_o_fim_na_hora_e_a_mesma_resposta_traz_a_proxima()
    {
        var core = TvCore.Load();

        // Quando chega o primeiro tick, então a TV pergunta o que tocar
        var first = core.Tick(0);
        BodyIn(first).Should().Be(new TvBody { Playing = null, State = "idle", Position = 0, Played = 0, Failure = null, Problem = null });

        // Quando a resposta traz A, então A carrega do começo
        LoadsIn(core.Answer(0.5, TvAnswer.Playing(A))).Should().Equal("load video-A 0");

        // Quando A toca 12 s, então sai uma batida a cada 2 s, com o ponto e o tempo tocado
        var beats = new List<(double At, TvBody Body)>();
        for (var at = 1.0; at < 13; at += 0.5)
        {
            var commands = core.Player(at, A.VideoId, "playing", at - 1).Concat(core.Tick(at)).ToList();
            LoadsIn(commands).Should().BeEmpty();
            if (commands.Exists(command => command.Body is not null))
            {
                beats.Add((at, BodyIn(commands)));
                LoadsIn(core.Answer(at + 0.25, TvAnswer.Playing(A))).Should().BeEmpty("é a mesma música");
            }
        }

        beats.Should().Equal(Enumerable.Range(1, 6).Select(index => (index * 2.0, Playing((index * 2) - 1))));

        // Quando ela acaba, então o aviso sai no mesmo passo, e a resposta com B carrega B
        var ended = BodyIn(core.Player(13, A.VideoId, "ended", 12));
        (ended.Playing, ended.State, ended.Failure).Should().Be((A.RequestId, "ended", (string?)null));
        LoadsIn(core.Answer(13.5, TvAnswer.Playing(B))).Should().Equal("load video-B 0");

        static TvBody Playing(double seconds) =>
            new() { Playing = A.RequestId, State = "playing", Position = seconds, Played = seconds, Failure = null, Problem = null };
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    public void Fim_com_chamada_em_curso_e_avisado_quando_ela_acaba()
    {
        // Dado A tocando e uma chamada que ainda não voltou
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(A));
        core.Player(1, A.VideoId, "playing", 0);
        core.Tick(2).Should().Contain(command => command.Is("sync"));

        // Quando A acaba e o tempo passa, então nada sai, porque uma resposta fora de ordem trocaria a música errada
        var waiting = core.Player(3, A.VideoId, "ended", 12).Concat(core.Tick(3)).Concat(core.Tick(5)).Concat(core.Tick(6.5));
        waiting.Should().NotContain(command => command.Is("sync"));

        // Quando a chamada acaba, então o aviso sai no mesmo passo, com resposta ou sem
        BodyIn(core.Answer(6.8, TvAnswer.Playing(A))).State.Should().Be("ended");
        BodyIn(core.Silence(11.8).Concat(core.Tick(11.8))).State.Should().Be("ended", "o servidor ainda não sabe");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    public void Sem_nada_para_avisar_a_TV_chama_no_maximo_a_cada_2_segundos_mesmo_com_erro_na_hora()
    {
        // Dado A que acabou, com o Juker recusando cada chamada no mesmo instante
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(A));
        core.Player(1, A.VideoId, "playing", 0);
        var calls = new List<double>();
        Hear(1.5, core.Player(1.5, A.VideoId, "ended", 12));

        // Quando passam 20 s
        for (var at = 2.0; at <= 21.5; at += 0.5)
        {
            Hear(at, core.Tick(at));
        }

        // Então o aviso sai uma vez na hora e depois a TV o repete no passo de sempre
        calls.Should().Equal(Enumerable.Range(0, 11).Select(index => 1.5 + (index * 2)));

        void Hear(double at, IReadOnlyList<TvCommand> commands)
        {
            for (var turns = 0; commands.Any(command => command.Is("sync")); turns++)
            {
                turns.Should().BeLessThan(5, "a TV não pode chamar sem parar");
                calls.Add(at);
                commands = core.Silence(at);
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    [Trait("Spec", "SPEC-0045:UT-02")]
    public void Playlist_da_casa_de_uma_musica_so_a_carrega_de_novo_a_cada_vez()
    {
        // Dado ninguém pedindo e uma da casa de 30 s, que repete o fim logo depois de cada load
        var tv = new TvStage(new TvBar().WithHouse(new TvSong("Casa") { VideoId = "casa", Seconds = 30, RepeatsEnd = true }));
        tv.PlayUntil("1:50");

        // Então ela toca inteira cada vez, e cada vez é um pedido encerrado
        tv.Moves.Should().HaveCount(4).And.OnlyContain(move => move.EndsWith(" load casa 0", StringComparison.Ordinal));
        tv.Bar.Finished.Should().Equal("casa-1 played", "casa-2 played", "casa-3 played");
        PlayedToTheEnd(tv, seconds: 30).Should().Equal("casa-1", "casa-2", "casa-3");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    public void Duas_comandas_com_a_mesma_musica_a_ouvem_duas_vezes()
    {
        var first = new TvSong("A") { Seconds = 30 };
        var second = new TvSong("A de novo") { VideoId = first.VideoId, Seconds = 30, Comanda = 7 };
        var tv = new TvStage(new TvBar(first, second));
        tv.PlayUntil("0:40");
        tv.View!.Song!.Comanda.Should().Be(7);
        tv.PlayUntil("1:10");

        tv.Moves.Should().Equal("0:00.5 load video-A 0", "0:31.5 load video-A 0", "1:02.5 stop");
        tv.Bar.Finished.Should().Equal("pedido-A played", "pedido-A de novo played");
        PlayedToTheEnd(tv, seconds: 30).Should().Equal("pedido-A", "pedido-A de novo");
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    public void Resposta_sem_now_vale_como_nada_para_tocar_e_a_TV_segue_chamando()
    {
        // Dado A tocando, quando a resposta vem sem o campo now, então ela vale como now nulo
        var core = PlayA();
        var commands = core.Answer(2.5, WithoutNow(new TvAnswer()));
        LoadsIn(commands).Should().Equal("stop");
        (commands[^1].View!.Screen, commands[^1].View!.Song).Should().Be(("empty", (TvView.Current?)null));

        // E a chamada acabou: a TV segue chamando a cada 2 s, com outras respostas iguais
        var calls = new List<double>();
        for (var at = 3.0; at <= 12; at += 0.5)
        {
            if (core.Tick(at).Any(command => command.Is("sync")))
            {
                calls.Add(at);
                core.Answer(at + 0.2, WithoutNow(new TvAnswer())).Should().BeEmpty("nada mudou");
            }
        }

        calls.Should().Equal(4, 6, 8, 10, 12);
    }

    [Fact]
    [Trait("Spec", "SPEC-0045:UT-01")]
    [Trait("Spec", "SPEC-0045:UT-09")]
    public void Resposta_sem_now_de_outra_versao_recarrega_a_pagina()
    {
        var core = PlayA();
        var commands = core.Answer(2.5, WithoutNow(new TvAnswer { Version = "ffffffffffffffff" }));
        commands.Select(command => command.ToString()).Should().Equal("reloadPage");
    }

    // A toca, e a chamada dos 2 s ainda não voltou.
    private static TvCore PlayA()
    {
        var core = TvCore.Load();
        core.Tick(0);
        core.Answer(0.5, TvAnswer.Playing(A));
        core.Player(1, A.VideoId, "playing", 0);
        core.Tick(2).Should().Contain(command => command.Is("sync"));
        return core;
    }

    private static string WithoutNow(TvAnswer answer)
    {
        var json = JsonSerializer.SerializeToNode(answer, JsonSerializerOptions.Web)!.AsObject();
        json.Remove("now").Should().BeTrue();
        return json.ToJsonString();
    }

    // Os pedidos avisados como acabados, com o vídeo todo tocado; o último meio segundo chega já como fim.
    private static IEnumerable<string?> PlayedToTheEnd(TvStage tv, double seconds) =>
        tv.Calls.Where(call => call.Body.Is("ended") && call.Body.Played >= seconds - 0.5).Select(call => call.Body.Playing);

    private static TvBody BodyIn(IEnumerable<TvCommand> commands) =>
        commands.Should().ContainSingle(command => command.Is("sync")).Subject.Body!;

    private static IEnumerable<string> LoadsIn(IEnumerable<TvCommand> commands) =>
        commands.Where(command => command.Do is not ("sync" or "show")).Select(command => command.ToString());
}
