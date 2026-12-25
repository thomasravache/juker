using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class PauseAndClearTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-10")]
    public async Task Com_os_pedidos_pausados_quem_ja_esperava_toca_na_vez()
    {
        // Dado um pedido esperando
        await using var host = new QueueHost(db);
        var (waiting, wanted) = (host.AddSong("Esperando"), host.AddSong("Nova"));
        var twelve = host.Guest(12);
        await host.RequestAsync(twelve, waiting);

        // Quando o bar para de receber, duas vezes seguidas, então quem esperava continua e toca
        await host.SetAcceptingAsync(false);
        await host.SetAcceptingAsync(false);
        var paused = await host.GetAsync();
        paused.AcceptingRequests.Should().BeFalse();
        paused.Next.Should().ContainSingle();
        await host.ShouldRefuseAsync(twelve, wanted, QueueErrors.RequestsPaused);
        await host.StartAsync(waiting);

        // Quando volta a receber, também duas vezes, então o pedido novo é aceito
        await host.SetAcceptingAsync(true);
        await host.SetAcceptingAsync(true);
        (await host.GetAsync()).AcceptingRequests.Should().BeTrue();
        await host.RequestAsync(twelve, wanted);

        // E dá para pausar de novo na mesma noite
        await host.SetAcceptingAsync(false);
        (await host.GetAsync()).AcceptingRequests.Should().BeFalse();
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-10")]
    public async Task Fila_muito_longa_mostra_duzentos_e_tirar_tudo_esvazia_menos_a_que_toca()
    {
        const int Comandas = 67;
        const int Each = 3;

        // Dado uma música tocando e 201 pedidos, 3 de cada uma de 67 comandas, uma volta de cada vez
        await using var host = new QueueHost(db);
        var playingSong = host.AddSong("Tocando");
        await host.RequestAsync(host.Guest(300), playingSong);
        var playing = await host.StartAsync(playingSong);
        var guests = Enumerable.Range(1, Comandas).Select(comanda => host.Guest(comanda)).ToList();
        var requests = new List<QueueItem>();
        for (var turn = 1; turn <= Each; turn++)
        {
            foreach (var guest in guests)
            {
                requests.Add(await host.RequestAsync(guest, host.AddSong($"{guest.Comanda} volta {turn}")));
            }
        }

        // Então a fila mostra os 200 primeiros, e o último pedido sabe o lugar e a espera dele, mesmo fora da lista
        var queue = await host.GetAsync();
        queue.Next.Should().Equal(requests[..200]);
        queue.Next.Select(item => item.Position).Should().Equal(Enumerable.Range(1, 200));
        requests[200].Position.Should().Be(201);
        requests[200].WaitAhead.Should().Be(TimeSpan.FromMinutes(3 * 200));

        // Quando o gerente tira tudo com uma comanda bloqueada e os pedidos pausados
        await host.BlockAsync(299);
        await host.SetAcceptingAsync(false);
        host.Advance(minutes: 1);
        await host.ClearAsync();

        // Então nada espera, nem o que não aparecia, e o resto não muda
        var cleared = await host.GetAsync();
        cleared.Next.Should().BeEmpty();
        cleared.Now.Should().Be(playing);
        cleared.AcceptingRequests.Should().BeFalse();
        (await host.ListBlockedAsync()).Should().Equal(299);

        // E cada comanda vê os três dela como tirados pelo bar
        foreach (var guest in guests)
        {
            await ShouldSeeRemovedAsync(host, guest, requests.Where(request => request.Comanda == guest.Comanda));
        }

        (await host.FinishAsync(playing.RequestId)).Should().BeTrue();
        (await host.StartAsync()).Should().BeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-10")]
    public async Task Pedidos_tirados_juntos_aparecem_com_o_gravado_por_ultimo_primeiro()
    {
        // Dado dois pedidos da 12
        await using var host = new QueueHost(db);
        var twelve = host.Guest(12);
        var first = await host.RequestAsync(twelve, host.AddSong("Primeira"));
        var last = await host.RequestAsync(twelve, host.AddSong("Última"));

        // Quando o gerente tira tudo, então os dois acabam no mesmo instante, e o último pedido vem primeiro
        host.Advance(minutes: 1);
        await host.ClearAsync();
        var finished = await host.ListFinishedAsync(twelve);
        finished.Select(item => item.RequestId).Should().Equal(last.RequestId, first.RequestId);
        finished.Should().AllSatisfy(item => item.FinishedAt.Should().Be(host.Now));
    }

    private static async Task ShouldSeeRemovedAsync(QueueHost host, GuestIdentity guest, IEnumerable<QueueItem> requests) =>
        (await host.ListFinishedAsync(guest)).Should().BeEquivalentTo(
            requests.Select(request => new FinishedItem(request.RequestId, request.Media, FinishReason.Removed, host.Now)));
}
