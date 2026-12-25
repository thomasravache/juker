using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Uma operação por bar de cada vez, inteira, mesmo que quem a pediu desista.</summary>
[Trait("Category", "Integration")]
public sealed class TurnTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Terceira_falha_repetida_enquanto_a_primeira_grava_nao_fura_o_freio()
    {
        // Dado que A e B falharam e C toca, com D esperando
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await tv.FailAsync(ids[0]);
        await tv.FailAsync(ids[1]);

        // Quando a falha de C chega de novo, com a primeira parada entre encerrar C e gravar o estado do bar
        var pause = host.Queue.PauseAfterNextFinish();
        var first = tv.FailAsync(ids[2]);
        await pause.ArrivedAsync();
        var second = tv.FailAsync(ids[2]);
        await host.WaitForTurnAsync(second);
        pause.Open();

        // Então as duas respostas são a espera do freio, e D continua esperando
        foreach (var reply in await Task.WhenAll(first, second))
        {
            (reply.Now?.Title, reply.RetryIn).Should().Be((null, 30));
            reply.Next.Select(song => song.Title).Should().Equal("D");
        }

        host.Queue.Started.Should().Equal(ids.Take(3));
        host.Queue.Finished.Should().HaveCount(3);
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Com_uma_batida_no_meio_pular_espera_a_vez_e_ler_a_situacao_nao_espera()
    {
        // Dado a falha de A parada no meio
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        var pause = host.Queue.PauseAfterNextFinish();
        var beat = tv.FailAsync(ids[0]);
        await pause.ArrivedAsync();

        // Quando o gerente pula A, então o pulo espera, e a situação é lida enquanto isso
        var skip = host.SkipAsync(host.Rock, ids[0]);
        await host.WaitForTurnAsync(skip);
        skip.IsCompleted.Should().BeFalse("a batida ainda tem a vez");
        (await host.StatusAsync(host.Rock).WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken))
            .Online.Should().BeTrue();
        beat.IsCompleted.Should().BeFalse("a leitura não esperou a batida");

        // E quando a batida acaba, então B toca e o pulo de A não muda nada
        pause.Open();
        (await beat).Now!.RequestId.Should().Be(ids[1]);
        await skip;
        host.Queue.Finished.Should().Equal((ids[0], FinishReason.Failed));
        host.Queue.Started.Should().Equal(ids.Take(2));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Falha_de_que_a_TV_desistiu_no_meio_conta_uma_vez()
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var songs = await FailAndGiveUpAsync(host, tv);

        // Quando B falha, então é a segunda, e C começa; quando C falha, é a terceira, e o freio liga
        (await tv.FailAsync(songs[1].RequestId)).Now!.RequestId.Should().Be(songs[2].RequestId);
        var braked = await tv.FailAsync(songs[2].RequestId);
        (braked.Now?.Title, braked.RetryIn).Should().Be((null, 30));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Recusado_de_que_a_TV_desistiu_no_meio_continua_suspeito()
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var songs = await FailAndGiveUpAsync(host, tv);

        // Quando B toca 5 s, então A sai do catálogo
        await tv.PlayAsync(songs[1].RequestId, 5);
        (await host.Catalog.FindAsync(host.Rock.Id, songs[0].Media.MediaId, TestContext.Current.CancellationToken))!.Playable.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Pulo_cancelado_no_meio_vai_ate_o_fim()
    {
        // Dado A tocando, com o bar em pausa e B esperando
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        await host.SetPausedAsync(host.Rock, paused: true);

        // Quando quem pulou desiste logo depois de a fila encerrar A
        using var giveUp = new CancellationTokenSource();
        var pause = host.Queue.PauseAfterNextFinish();
        var skip = SkipAsync(host, ids[0], giveUp.Token);
        await pause.ArrivedAsync();
        await giveUp.CancelAsync();
        pause.Open();

        // Então o pulo termina, com ou sem aviso a quem desistiu: B toca e a pausa acaba
        await Record.ExceptionAsync(() => skip);
        host.Queue.Finished.Should().Equal((ids[0], FinishReason.Skipped));
        ((await host.NowAsync(host.Rock))?.Media.Title, (await host.StatusAsync(host.Rock)).Paused).Should().Be(("B", false));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-03")]
    public async Task Cancelar_antes_de_ter_a_vez_nao_muda_nada()
    {
        // Dado a falha de A parada no meio, e a pausa e o pulo de B esperando a vez
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
        await tv.IdleAsync();
        var pause = host.Queue.PauseAfterNextFinish();
        var beat = tv.FailAsync(ids[0]);
        await pause.ArrivedAsync();
        using var giveUp = new CancellationTokenSource();
        Task[] waiting =
        [
            host.CallAsync(async (playback, _) =>
            {
                await playback.SetPausedAsync(host.Rock.Id, paused: true, giveUp.Token);
                return true;
            }),
            SkipAsync(host, ids[1], giveUp.Token),
        ];
        await host.WaitForTurnAsync(waiting);

        // Quando quem pediu os dois desiste, então eles são cancelados na hora
        await giveUp.CancelAsync();
        foreach (var call in waiting)
        {
            Func<Task> wait = () => call.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
            await wait.Should().ThrowAsync<OperationCanceledException>();
        }

        // E a batida termina como se eles não existissem: B toca, sem pausa
        pause.Open();
        var reply = await beat;
        (reply.Now!.RequestId, reply.Paused).Should().Be((ids[1], false));
        host.Queue.Finished.Should().Equal((ids[0], FinishReason.Failed));
    }

    // A TV avisa que A foi recusada, desiste logo depois de a fila encerrar A e avisa de novo; B toca.
    private static async Task<IReadOnlyList<QueueItem>> FailAndGiveUpAsync(PlaybackHost host, TvClient tv)
    {
        var songs = await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D");
        await tv.IdleAsync();
        using var giveUp = new CancellationTokenSource();
        var pause = host.Queue.PauseAfterNextFinish();
        var abandoned = tv.PostAsync(new TvMessage(songs[0].RequestId, "failed", Failure: "unavailable"), giveUp.Token);
        await pause.ArrivedAsync();
        await giveUp.CancelAsync();

        // A repetição já espera a vez quando a primeira volta a andar. O TestServer só solta a chamada abandonada no fim dela.
        var repeated = tv.FailAsync(songs[0].RequestId);
        await host.WaitForTurnAsync(repeated);
        pause.Open();
        await FluentActions.Awaiting(() => abandoned).Should().ThrowAsync<OperationCanceledException>("a TV desistiu");
        (await repeated).Now!.RequestId.Should().Be(songs[1].RequestId);
        host.Queue.Finished.Should().Equal((songs[0].RequestId, FinishReason.Failed));
        return songs;
    }

    private static Task<bool> SkipAsync(PlaybackHost host, Guid requestId, CancellationToken cancellationToken) =>
        host.CallAsync(async (playback, _) =>
        {
            await playback.SkipAsync(host.Rock.Id, requestId, cancellationToken);
            return true;
        });
}
