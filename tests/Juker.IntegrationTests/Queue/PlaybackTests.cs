using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class PlaybackTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task Comecar_com_musica_tocando_devolve_a_mesma()
    {
        // Dado dois pedidos esperando e uma playlist da casa
        await using var host = new QueueHost(db);
        var (a, b, house) = (host.AddSong("A"), host.AddSong("B"), host.AddSong("Da casa"));
        host.SetHousePlaylist(host.Rock, house);
        await host.RequestAsync(host.Guest(12), a);
        await host.RequestAsync(host.Guest(7), b);

        // Quando a música começa às 20:00 e alguém manda começar de novo às 20:01, então nada muda
        host.MoveTo("20:00");
        var started = await host.StartAsync(a);
        started.StartedAt.Should().Be(QueueHost.At(1, "20:00"));
        var before = await host.GetAsync();
        host.MoveTo("20:01");
        (await host.StartAsync()).Should().Be(started);
        (await host.StartAsync(houseFirst: true)).Should().Be(started);
        await host.ShouldBeAsync(before);
        before.Now.Should().Be(started);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task So_o_codigo_da_que_toca_encerra_a_musica_e_uma_vez_so()
    {
        // Dado uma música tocando e outra esperando
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        var twelve = host.Guest(12);
        await host.RequestAsync(twelve, a);
        var waiting = await host.RequestAsync(twelve, b);
        (await host.FinishAsync(waiting.RequestId)).Should().BeFalse("nada toca ainda");
        var playing = await host.StartAsync(a);
        var before = await host.GetAsync();

        // Quando o código é outro, então a música continua
        (await host.FinishAsync(Guid.NewGuid())).Should().BeFalse();
        (await host.FinishAsync(waiting.RequestId)).Should().BeFalse();
        await host.ShouldBeAsync(before);

        // E Removed é erro de quem chama, também com o código certo
        var remove = () => host.FinishAsync(playing.RequestId, FinishReason.Removed);
        await remove.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await host.ShouldBeAsync(before);

        // Quando é o dela, então acaba, e a repetição não troca como acabou
        host.Advance(minutes: 3);
        (await host.FinishAsync(playing.RequestId)).Should().BeTrue();
        var end = host.Now;
        host.Advance(minutes: 1);
        (await host.FinishAsync(playing.RequestId, FinishReason.Skipped)).Should().BeFalse();
        (await host.GetAsync()).Now.Should().BeNull("a próxima só começa quando a TV manda");
        (await host.ListFinishedAsync(twelve)).Should().Equal(new FinishedItem(playing.RequestId, a, FinishReason.Played, end));
        await host.StartAsync(b);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task O_que_acabou_vem_do_mais_novo_para_o_mais_antigo_e_so_para_a_propria_comanda()
    {
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("Tocada", "Pulada", "Falhou", "Tirada pelo bar", "Tirada pelo cliente", "Esperando");
        var (phone, otherPhone) = (host.Guest(12), host.Guest(12));

        // Dado a 12 com uma tocada, uma pulada e uma que falhou, de dois aparelhos
        var expected = new List<FinishedItem>
        {
            await PlayAsync(host, phone, songs[0], FinishReason.Played),
            await PlayAsync(host, otherPhone, songs[1], FinishReason.Skipped),
            await PlayAsync(host, phone, songs[2], FinishReason.Failed),
        };

        // E uma tirada pelo gerente, outra tirada por ela mesma e uma que ainda espera
        var removed = await host.RequestAsync(otherPhone, songs[3]);
        host.Advance(minutes: 1);
        await host.RemoveAsync(removed.RequestId);
        expected.Add(new FinishedItem(removed.RequestId, songs[3], FinishReason.Removed, host.Now));
        host.Advance(minutes: 1);
        await host.RemoveOwnAsync(phone, (await host.RequestAsync(phone, songs[4])).RequestId);
        await host.RequestAsync(phone, songs[5]);
        expected.Reverse();

        // Então os dois aparelhos veem as quatro, da mais nova para a mais antiga, e o limite corta as antigas
        (await host.ListFinishedAsync(phone)).Should().Equal(expected);
        (await host.ListFinishedAsync(otherPhone)).Should().Equal(expected);
        (await host.ListFinishedAsync(phone, limit: 2)).Should().Equal(expected[..2]);

        // E a 7 recebe só o que é dela
        var seven = host.Guest(7);
        (await host.ListFinishedAsync(seven)).Should().BeEmpty();
        await host.ClearAsync();
        var own = await PlayAsync(host, seven, host.AddSong("Da 7"), FinishReason.Played);
        (await host.ListFinishedAsync(seven)).Should().Equal(own);
        (await host.ListFinishedAsync(phone)).Should().NotContain(own);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task O_que_acabou_segue_a_hora_do_fim_e_nao_a_do_pedido()
    {
        // Dado a 12 com A tocando e B esperando, pedidas nesta ordem
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        var twelve = host.Guest(12);
        await host.RequestAsync(twelve, a);
        var second = await host.RequestAsync(twelve, b);
        await host.StartAsync(a);

        // Quando o bar tira B e só depois A acaba, então A vem primeiro
        host.Advance(minutes: 1);
        await host.RemoveAsync(second.RequestId);
        host.Advance(minutes: 1);
        await host.FinishNowAsync();
        (await host.ListFinishedAsync(twelve)).Select(item => item.Media.Title).Should().Equal("A", "B");
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task A_hora_do_comeco_e_a_mesma_com_o_relogio_entre_dois_microssegundos()
    {
        // Dado um relógio com 0,7 microssegundo a mais do que o banco sabe guardar
        await using var host = new QueueHost(db);
        var song = host.AddSong("A");
        host.Factory.Time.Advance(TimeSpan.FromTicks(7));
        await host.RequestAsync(host.Guest(12), song);

        // Quando a música começa, então quem a começou e quem lê a fila veem a mesma hora
        var started = await host.StartAsync(song);
        var playing = (await host.GetAsync()).Now;
        playing.Should().NotBeNull();
        playing.StartedAt.Should().Be(started.StartedAt);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task Fim_que_nao_existe_e_erro_de_quem_chama_e_nada_muda()
    {
        // Dado uma música tocando e outra esperando
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        var twelve = host.Guest(12);
        await host.RequestAsync(twelve, a);
        await host.RequestAsync(twelve, b);
        var playing = await host.StartAsync(a);
        var before = await host.GetAsync();

        // Quando o fim é um valor fora do enum, então a chamada falha e a música continua
        var finish = () => host.FinishAsync(playing.RequestId, (FinishReason)99);
        await finish.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await host.ShouldBeAsync(before);
        (await host.ListFinishedAsync(twelve)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-07")]
    public async Task Quem_faz_varias_operacoes_seguidas_ve_o_que_os_outros_mudaram_entre_elas()
    {
        // Dado A e B esperando, e A começada por quem vai continuar no mesmo escopo
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        await host.RequestAsync(host.Guest(12), a);
        var second = await host.RequestAsync(host.Guest(7), b);
        await using var scope = host.Factory.Services.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IQueueModule>();
        var ct = TestContext.Current.CancellationToken;
        (await queue.StartAsync(host.Rock, houseFirst: false, ct))!.Media.Should().Be(a);

        // Quando outros encerram A e começam B, e ele manda começar e depois tirar B
        host.Advance(minutes: 3);
        await host.FinishNowAsync();
        var playing = await host.StartAsync(b);
        host.Advance(minutes: 1);
        var started = await queue.StartAsync(host.Rock, houseFirst: false, ct);
        var removed = await queue.RemoveAsync(host.Rock, second.RequestId, ct);
        var now = (await host.GetAsync()).Now;

        // Então ele recebe B como está no banco, não consegue tirá-la, e ela continua tocando
        using var all = new AssertionScope();
        started.Should().Be(playing);
        removed.Error.Should().Be(QueueErrors.NotWaiting);
        now.Should().Be(playing);
    }

    private static async Task<FinishedItem> PlayAsync(QueueHost host, GuestIdentity guest, MediaItem song, FinishReason reason)
    {
        var request = await host.RequestAsync(guest, song);
        host.Advance(minutes: 1);
        await host.StartAsync(song);
        host.Advance(minutes: 3);
        (await host.FinishAsync(request.RequestId, reason)).Should().BeTrue();
        return new FinishedItem(request.RequestId, song, reason, host.Now);
    }
}
