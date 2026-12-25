using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>O servidor reinicia e a TV desliga, e a música continua de onde estava.</summary>
[Trait("Category", "Integration")]
public sealed class RestartTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0020:IT-07")]
    public async Task Outro_processo_no_mesmo_banco_segue_na_mesma_musica_no_mesmo_ponto_e_na_mesma_espera()
    {
        // Dado A na posição 62,4 no rock e, no samba, três falhas seguidas há 10 s
        await using var host = new PlaybackHost(db);
        host.MoveTo("01:49:00", day: 2);
        host.SetHousePlaylist(host.Samba, "Da casa");
        var (rockToken, sambaToken) = (await host.ConnectAsync(host.Rock), await host.ConnectAsync(host.Samba));
        var a = (await host.RequestAsync(host.Rock, 12, "A"))[0].RequestId;
        var failing = await host.RequestAsync(host.Samba, 7, "F1", "F2", "F3", "F4");
        using (var rock = host.Tv(rockToken))
        using (var samba = host.Tv(sambaToken))
        {
            await rock.IdleAsync();
            await rock.SyncAsync(new TvMessage(a, "playing", 62.4, 62.4));
            await samba.IdleAsync();
            foreach (var request in failing.Take(3))
            {
                await samba.FailAsync(request.RequestId);
            }
        }

        host.Advance(10);

        // Quando um segundo host sobe no mesmo banco, então as mesmas TVs continuam de onde estavam
        await using var restarted = new PlaybackHost(db, host);
        using var rockTv = restarted.Tv(rockToken);
        using var sambaTv = restarted.Tv(sambaToken);
        var playing = await rockTv.IdleAsync();
        (playing.Now!.RequestId, playing.Now.StartAt).Should().Be((a, 62.4));
        var waiting = await sambaTv.IdleAsync();
        (waiting.Now, waiting.RetryIn).Should().Be((null, 20));

        // E o freio continua ligado: a tentativa é com a da casa
        restarted.Advance(20);
        (await sambaTv.IdleAsync()).Now!.Title.Should().Be("Da casa");

        // Dado a TV do rock calada desde as 01:50, quando ela volta às 18:00, então A foi pulada e a próxima começa
        restarted.MoveTo("01:50:00", day: 2);
        await rockTv.PlayAsync(a, 113);
        restarted.MoveTo("18:00:00", day: 2);
        var b = (await restarted.RequestAsync(restarted.Rock, 12, "B"))[0].RequestId;
        var reply = await rockTv.IdleAsync();
        (reply.Now!.RequestId, reply.Now.StartAt).Should().Be((b, 0));
        restarted.Queue.Finished[^1].Should().Be((a, FinishReason.Skipped));
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-07")]
    public async Task O_suspeito_continua_suspeito_depois_de_reiniciar()
    {
        // Dado A recusada e B tocando
        await using var host = new PlaybackHost(db);
        var token = await host.ConnectAsync(host.Rock);
        var songs = await host.RequestAsync(host.Rock, 12, "A", "B");
        using (var tv = host.Tv(token))
        {
            await tv.IdleAsync();
            await tv.FailAsync(songs[0].RequestId);
        }

        // Quando o servidor reinicia e B toca 5 s, então A sai do catálogo
        await using var restarted = new PlaybackHost(db, host);
        using var same = restarted.Tv(token);
        restarted.Advance(6);
        await same.PlayAsync(songs[1].RequestId, 5);
        (await host.Catalog.FindAsync(host.Rock.Id, songs[0].Media.MediaId, TestContext.Current.CancellationToken))!.Playable.Should().BeFalse();
    }
}
