using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class RemovalTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-06")]
    public async Task So_o_aparelho_que_pediu_tira_o_proprio_pedido()
    {
        // Dado a 12 com três esperando, pedidas pelo mesmo aparelho
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C", "D");
        var owner = host.Guest(12);
        var request = await host.RequestAsync(owner, songs[0]);
        await host.RequestAsync(owner, songs[1]);
        await host.RequestAsync(owner, songs[2]);
        var before = await host.GetAsync();

        // Quando a 7, outro aparelho da 12 e o próprio dono com um código inexistente tentam, então nada sai
        (await host.RemoveOwnAsync(host.Guest(7), request.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.RemoveOwnAsync(owner with { Comanda = 7 }, request.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.RemoveOwnAsync(host.Guest(12), request.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.RemoveOwnAsync(owner, Guid.NewGuid())).Error.Should().Be(QueueErrors.RequestNotFound);
        await host.ShouldBeAsync(before);

        // Quando o aparelho que pediu tenta, então só o pedido dele sai, e a vaga abre
        (await host.RemoveOwnAsync(owner, request.RequestId)).IsSuccess.Should().BeTrue();
        (await host.GetAsync()).Next.Select(item => item.Media.Title).Should().Equal("B", "C");
        await host.RequestAsync(owner, songs[3]);

        // E ele não aparece no que acabou, mas continua guardado: tirar de novo não é "não existe"
        (await host.ListFinishedAsync(owner)).Should().BeEmpty();
        (await host.RemoveOwnAsync(owner, request.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveAsync(request.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveOwnAsync(host.Guest(12), request.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-06")]
    public async Task Cliente_nao_tira_o_que_toca_o_que_acabou_nem_o_de_ontem()
    {
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B");
        var owner = host.Guest(12);
        var playing = await host.RequestAsync(owner, songs[0]);
        var waiting = await host.RequestAsync(owner, songs[1]);

        // Dado a primeira tocando, então ela não sai; para outra comanda, ela nem existe
        await host.StartAsync(songs[0]);
        var before = await host.GetAsync();
        (await host.RemoveOwnAsync(owner, playing.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveOwnAsync(host.Guest(7), playing.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        await host.ShouldBeAsync(before);

        // E depois que acabou, também não
        await host.FinishNowAsync();
        (await host.RemoveOwnAsync(owner, playing.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.ListFinishedAsync(owner)).Should().ContainSingle().Which.Reason.Should().Be(FinishReason.Played);

        // Quando a noite vira com a segunda esperando, então ela não espera mais
        host.MoveTo("20:00", day: 2);
        (await host.RemoveOwnAsync(owner, waiting.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveAsync(waiting.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveOwnAsync(host.Guest(12), waiting.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-06")]
    public async Task Gerente_tira_qualquer_pedido_que_espera()
    {
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("Tocando", "A", "B", "C", "D");
        var twelve = host.Guest(12);
        var playing = await host.RequestAsync(twelve, songs[0]);
        await host.StartAsync(songs[0]);
        var request = await host.RequestAsync(twelve, songs[1]);
        await host.RequestAsync(twelve, songs[2]);
        await host.RequestAsync(twelve, songs[3]);

        // Quando ele tenta tirar a que toca ou um código inexistente, então nada muda
        var before = await host.GetAsync();
        (await host.RemoveAsync(playing.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveAsync(Guid.NewGuid())).Error.Should().Be(QueueErrors.RequestNotFound);
        await host.ShouldBeAsync(before);

        // Quando tira um que espera, então ele acaba como tirado pelo bar, e a vaga abre
        host.Advance(minutes: 5);
        (await host.RemoveAsync(request.RequestId)).IsSuccess.Should().BeTrue();
        (await host.GetAsync()).Next.Select(item => item.Media.Title).Should().Equal("B", "C");
        (await host.ListFinishedAsync(twelve)).Should()
            .Equal(new FinishedItem(request.RequestId, songs[1], FinishReason.Removed, host.Now));
        await host.RequestAsync(twelve, songs[4]);

        // E tirar de novo não é erro novo nem muda o que ficou guardado
        (await host.RemoveAsync(request.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.RemoveOwnAsync(twelve, request.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.ListFinishedAsync(twelve)).Should().ContainSingle();
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-06")]
    public async Task Musica_da_casa_que_toca_nao_e_pedido_de_ninguem()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Da casa");
        host.SetHousePlaylist(host.Rock, song);
        var playing = await host.StartAsync(song);

        (await host.RemoveOwnAsync(host.Guest(12), playing.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.RemoveAsync(playing.RequestId)).Error.Should().Be(QueueErrors.NotWaiting);
        (await host.GetAsync()).Now.Should().Be(playing);
    }
}
