using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Testing;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Playback;

[Trait("Category", "Integration")]
public sealed class SyncTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0020:IT-01")]
    public async Task Pedido_que_chega_com_a_TV_parada_comeca_na_batida_seguinte()
    {
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);

        // Dado o bar sem playlist da casa e com a fila vazia, quando a TV bate, então não há o que tocar nem o que esperar
        var empty = await tv.IdleAsync();
        empty.Now.Should().BeNull();
        empty.RetryIn.Should().BeNull();
        empty.Next.Should().BeEmpty();
        empty.Reserve.Should().BeEmpty();
        (empty.Venue, empty.Paused, empty.Accepting).Should().Be(("Bar do Rock", false, true));

        // Quando a comanda 12 pede e a TV bate de novo, então a música começa, do começo
        var request = (await host.RequestAsync(host.Rock, 12, "Evidências"))[0];
        host.Advance(2);
        var started = await tv.IdleAsync();
        started.Now.Should().Be(new TvReplySong(
            request.RequestId, "youtube", request.Media.ExternalId, "Evidências", "Artista de Evidências", "clip", 12, 0));

        // Quando há mais 5 pedidos e 12 músicas da casa, então a resposta traz as 3 próximas e as 10 primeiras da casa
        await host.RequestAsync(host.Rock, 7, "Um", "Dois");
        await host.RequestAsync(host.Rock, 8, "Três", "Quatro", "Cinco");
        host.SetHousePlaylist(host.Rock, [.. Enumerable.Range(1, 12).Select(number => $"Casa {number}")]);
        host.Advance(2);
        var full = await tv.PlayAsync(request.RequestId, 2);
        full.Next.Select(song => (song.Title, song.Artist, song.Comanda)).Should().Equal(
            ("Um", "Artista de Um", 7), ("Dois", "Artista de Dois", 7), ("Três", "Artista de Três", 8));
        full.Reserve.Select(song => song.Title).Should().Equal(Enumerable.Range(1, 10).Select(number => $"Casa {number}"));

        // E o código é o do bar, e a versão é a mesma em todas
        full.Code.Should().Be((await host.Sessions.GetPinAsync(host.Rock.Id, TestContext.Current.CancellationToken)).Code);
        full.Version.Should().MatchRegex("^[0-9a-f]{16}$");
        new[] { empty.Version, started.Version }.Should().AllBe(full.Version);

        // Quando o bar para de receber pedidos, então a TV fica sabendo
        await host.Queue.SetAcceptingRequestsAsync(host.Rock.Id, accepting: false, TestContext.Current.CancellationToken);
        (await tv.IdleAsync()).Accepting.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-01")]
    public async Task Bar_com_a_fila_vazia_toca_a_playlist_da_casa()
    {
        await using var host = new PlaybackHost(db);
        host.SetHousePlaylist(host.Rock, "Casa 1", "Casa 2");
        using var tv = await host.OpenTvAsync(host.Rock);

        var reply = await tv.IdleAsync();
        reply.Now!.Title.Should().Be("Casa 1");
        reply.Now.Comanda.Should().BeNull();
        (await host.NowAsync(host.Samba)).Should().BeNull("a TV é do rock");
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Avisos_repetidos_encerram_uma_vez_e_o_recusado_sai_do_catalogo_quando_o_seguinte_toca()
    {
        // Dado A tocando há 3 min e B, C e D esperando
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var songs = await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D");
        var (a, b, c) = (songs[0].RequestId, songs[1].RequestId, songs[2].RequestId);
        (await tv.IdleAsync()).Now!.RequestId.Should().Be(a);
        host.Advance(180);

        // Quando a TV avisa duas vezes que A acabou, então as duas respostas trazem B, e A acabou uma vez
        var first = await tv.EndAsync(a);
        first.Now!.RequestId.Should().Be(b);
        (await tv.EndAsync(a)).Text.Should().Be(first.Text);
        host.Queue.Finished.Should().Equal((a, FinishReason.Played));

        // Quando 10 avisos iguais de que B foi recusado chegam ao mesmo tempo, então B acaba uma vez e C começa uma vez
        host.Advance(1);
        await PlaybackHost.TogetherAsync([.. Enumerable.Repeat(
            async () => (await tv.FailAsync(b)).Now!.RequestId.Should().Be(c), 10)]);
        host.Queue.Finished.Should().Equal((a, FinishReason.Played), (b, FinishReason.Failed));
        host.Queue.Started.Should().Equal(a, b, c);
        (await host.StatusAsync(host.Rock)).Problem.Should().BeNull("foi uma falha só");
        (await IsPlayableAsync(host, songs[1])).Should().BeTrue("ainda não há prova contra B");

        // Quando C toca 5 s, então B sai do catálogo, e só ele
        host.Advance(6);
        await tv.PlayAsync(c, 5);
        (await IsPlayableAsync(host, songs[1])).Should().BeFalse();
        (await IsPlayableAsync(host, songs[2])).Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Falhas_ao_mesmo_tempo_nunca_comecam_duas_musicas()
    {
        // Uma corrida só poderia dar certo por sorte; cada rodada usa um bar que nunca gravou nada
        await using var host = new PlaybackHost(db);
        for (var round = 1; round <= 5; round++)
        {
            var venue = host.AddVenue();
            var requests = (await host.RequestAsync(venue, 12, "A", "B", "C")).Select(item => item.RequestId).ToList();
            using var tv = await host.OpenTvAsync(venue);
            var before = host.Queue.Started.Count;

            // Quando as primeiras batidas do bar chegam juntas, então começa uma música só
            await PlaybackHost.TogetherAsync([.. Enumerable.Repeat(async () => { await tv.IdleAsync(); }, 6)]);
            host.Queue.Started.Skip(before).Should().Equal([requests[0]], "rodada {0}", round);

            // E quando as falhas dela chegam juntas, então começa só a seguinte
            await PlaybackHost.TogetherAsync([.. Enumerable.Repeat(async () => { await tv.FailAsync(requests[0]); }, 6)]);
            host.Queue.Started.Skip(before).Should().Equal([requests[0], requests[1]], "rodada {0}", round);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task A_mesma_batida_no_mesmo_instante_tem_a_mesma_resposta_tambem_pela_rota()
    {
        // Dado um relógio com fração de microssegundo, como o de verdade, que o Postgres não guarda
        await using var host = new PlaybackHost(db);
        host.Factory.Time.Advance(TimeSpan.FromTicks(7));
        host.SetHousePlaylist(host.Rock, "Casa 1", "Casa 2");
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D", "E", "F")).Select(item => item.RequestId).ToList();

        // Quando cada batida chega duas vezes, então as duas respostas são a mesma
        await TwiceAsync(new TvMessage());
        await TwiceAsync(new TvMessage(ids[0], "playing", 62.1234567, 4.7654321));
        await TwiceAsync(new TvMessage(ids[0], "playing", 64.1234567, 6.7654321));
        await TwiceAsync(new TvMessage(ids[0], "paused", 64.7654321, 7));
        await TwiceAsync(new TvMessage(ids[0], "ended", 180, 120));
        await TwiceAsync(new TvMessage(ids[1], "failed", Failure: "unavailable"));
        await TwiceAsync(new TvMessage(ids[2], "failed", Failure: "broken"));
        (await TwiceAsync(new TvMessage(ids[3], "failed", Failure: "stalled"))).RetryIn.Should().Be(30);
        host.Queue.Finished.Should().HaveCount(4);
        host.Queue.Started.Should().Equal(ids.Take(4));

        async Task<TvReply> TwiceAsync(TvMessage message)
        {
            host.Advance(6);
            var first = await tv.SyncAsync(message);
            var status = await host.StatusAsync(host.Rock);
            (await tv.SyncAsync(message)).Text.Should().Be(first.Text, "a batida é {0}", message);
            (await host.StatusAsync(host.Rock)).Should().Be(status);
            return first;
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Batida_que_falha_no_meio_e_repetida_sem_dobrar_nada()
    {
        // Dado A tocando há 3 min e B e C esperando
        await using var host = new PlaybackHost(db);
        using var tv = await host.OpenTvAsync(host.Rock);
        var songs = await host.RequestAsync(host.Rock, 12, "A", "B", "C");
        await tv.IdleAsync();
        host.Advance(180);

        // Quando a próxima não consegue começar, então a TV recebe um erro; quando ela repete, B começa e A acabou uma vez
        host.Queue.FailNextStart();
        await ShouldFailAsync(new TvMessage(songs[0].RequestId, "ended"));
        host.Advance(2);
        (await tv.EndAsync(songs[0].RequestId)).Now!.RequestId.Should().Be(songs[1].RequestId);
        host.Queue.Finished.Should().Equal((songs[0].RequestId, FinishReason.Played));

        // Dado B recusado, quando o catálogo falha na hora da prova, então o suspeito não é esquecido, e a batida seguinte o tira
        await tv.FailAsync(songs[1].RequestId);
        host.Advance(6);
        host.Catalog.FailNextMark();
        await ShouldFailAsync(new TvMessage(songs[2].RequestId, "playing", 5, 5));
        (await IsPlayableAsync(host, songs[1])).Should().BeTrue();
        host.Advance(2);
        await tv.PlayAsync(songs[2].RequestId, 7);
        (await IsPlayableAsync(host, songs[1])).Should().BeFalse();

        async Task ShouldFailAsync(TvMessage message)
        {
            using var response = await tv.PostAsync(message);
            await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "UNEXPECTED", "Algo deu errado. Tente de novo.");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0020:IT-02")]
    public async Task Cada_coisa_que_acontece_deixa_uma_linha_no_log_e_a_batida_comum_nenhuma()
    {
        // Dado o log do módulo, no nível que o bar usa
        using var logs = new RecordingLoggerProvider();
        await using var host = new PlaybackHost(db, configure: services => services.AddSingleton<ILoggerProvider>(logs));
        using var tv = await host.OpenTvAsync(host.Rock);
        var ids = (await host.RequestAsync(host.Rock, 12, "A", "B", "C", "D", "E", "F")).Select(item => item.RequestId).ToList();

        // Começou A; fim cedo demais; acabou A e começou B
        await ShouldLogAsync(() => tv.IdleAsync(), [ids[0]]);
        await ShouldLogAsync(() => tv.EndAsync(ids[0]), [ids[0]]);
        await ShouldLogAsync(() => tv.PlayAsync(ids[0], 2), []);
        host.Advance(60);
        await ShouldLogAsync(() => tv.EndAsync(ids[0]), [ids[0], ids[1]]);

        // B recusada e C começou; C tocou, e B saiu do catálogo; batida comum
        await ShouldLogAsync(() => tv.FailAsync(ids[1]), [ids[1], ids[2]]);
        await ShouldLogAsync(() => tv.PlayAsync(ids[2], 5), [ids[2]]);
        await ShouldLogAsync(() => tv.PlayAsync(ids[2], 7), []);

        // Três falhas: a última acaba e liga o freio, em duas linhas; 30 s depois começa F, e aos 5 s o freio solta
        await tv.FailAsync(ids[2]);
        await tv.FailAsync(ids[3]);
        await ShouldLogAsync(() => tv.FailAsync(ids[4]), [ids[4], ids[4]]);
        host.Advance(30);
        await ShouldLogAsync(() => tv.IdleAsync(), [ids[5]]);
        await ShouldLogAsync(() => tv.PlayAsync(ids[5], 5), [ids[5]]);

        // Cada linha diz o bar e um destes pedidos
        async Task ShouldLogAsync(Func<Task<TvReply>> beat, Guid[] requests)
        {
            var before = Lines().Count;
            await beat();
            var lines = Lines().Skip(before).ToList();
            lines.Should().HaveCount(requests.Length).And.AllSatisfy(line =>
                line.Should().Match(text => text.Contains(host.Rock.Slug) || text.Contains(host.Rock.Id.Value.ToString())));
            foreach (var request in requests.Distinct())
            {
                lines.Count(line => line.Contains(request.ToString(), StringComparison.Ordinal))
                    .Should().Be(requests.Count(other => other == request), "são as linhas {0}", string.Join(" | ", lines));
            }
        }

        List<string> Lines() =>
        [
            .. logs.Records
                .Where(record => record.Level >= LogLevel.Information && record.Category.StartsWith("Juker.Modules.Playback", StringComparison.Ordinal))
                .Select(record => record.Message),
        ];
    }

    private static async Task<bool> IsPlayableAsync(PlaybackHost host, QueueItem item) =>
        (await host.Catalog.FindAsync(host.Rock.Id, item.Media.MediaId, TestContext.Current.CancellationToken))!.Playable;
}
