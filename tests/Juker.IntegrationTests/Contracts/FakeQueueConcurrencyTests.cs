using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>Chamadas simultâneas na fila de mentira: o resultado é o de alguma sequência delas.</summary>
[Trait("Category", "Integration")]
public sealed class FakeQueueConcurrencyTests(PostgresFixture db)
{
    // Cada rodada usa um bar novo no mesmo host.
    private const int Rounds = 25;
    private const int Calls = 20;

    // Prazo de um impasse, não uma espera: sem impasse, as chamadas terminam em milissegundos.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pedidos_simultaneos_entram_todos_uma_vez_so()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado vinte músicas
        await using var host = new FakesHost(db);
        var songs = host.AddSongs([.. Enumerable.Range(1, Calls).Select(number => $"Música {number}")]);
        for (var round = 0; round < Rounds; round++)
        {
            var venue = host.AddVenue();

            // Quando vinte comandas pedem uma música cada, e a comanda 100 pede a primeira vinte vezes, tudo junto
            var different = songs.Select((song, index) => Together(() => host.RequestAsync(host.Guest(index + 1, venue), song, cancellationToken)));
            var repeated = songs.Select(_ => Together(() => host.RequestAsync(host.Guest(100, venue), songs[0], cancellationToken)));
            var requests = await Task.WhenAll(different.Concat(repeated)).WaitAsync(Deadline, cancellationToken);

            // Então a fila tem os vinte pedidos e um só da 100, em posições seguidas
            var next = (await host.Queue.GetAsync(venue, cancellationToken)).Next;
            next.Select(item => item.Comanda).Should().BeEquivalentTo(Enumerable.Range(1, Calls).Append(100).Select(comanda => (int?)comanda));
            next.Select(item => item.Position).Should().Equal(Enumerable.Range(1, Calls + 1));
            next.Select(item => item.RequestId).Should().BeEquivalentTo(requests.Select(request => request.RequestId).Distinct());
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Comecos_simultaneos_tocam_uma_musica_so_e_so_um_fim_vale()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        for (var round = 0; round < Rounds; round++)
        {
            // Dado dois pedidos esperando
            var venue = host.AddVenue();
            var first = await host.RequestAsync(host.Guest(1, venue), songs[0], cancellationToken);
            var second = await host.RequestAsync(host.Guest(2, venue), songs[1], cancellationToken);

            // Quando vinte começos chegam juntos, então todos devolvem a primeira
            var started = await Task.WhenAll(Enumerable.Range(0, Calls)
                    .Select(_ => Together(() => host.Queue.StartAsync(venue, houseFirst: false, cancellationToken))))
                .WaitAsync(Deadline, cancellationToken);
            started.Should().OnlyContain(item => item!.RequestId == first.RequestId);

            // E de vinte fins juntos só um vale, e a segunda continua esperando
            var finished = await Task.WhenAll(Enumerable.Range(0, Calls)
                    .Select(_ => Together(() => host.Queue.FinishAsync(venue, first.RequestId, FinishReason.Played, cancellationToken))))
                .WaitAsync(Deadline, cancellationToken);
            finished.Count(ended => ended).Should().Be(1);
            var snapshot = await host.Queue.GetAsync(venue, cancellationToken);
            snapshot.Now.Should().BeNull();
            snapshot.Next.Should().ContainSingle().Which.RequestId.Should().Be(second.RequestId);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Bloqueio_no_meio_de_pedidos_comecos_e_pulos_nao_trava_nem_deixa_pedido_da_comanda()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var songs = host.AddSongs([.. Enumerable.Range(1, Calls).Select(number => $"Música {number}")]);
        for (var round = 0; round < Rounds; round++)
        {
            var venue = host.AddVenue();

            // Quando pedidos da comanda 12, começos, pulos e o bloqueio dela chegam juntos
            var requests = songs.Select(song => Together<object?>(async () => await host.Queue.AddAsync(host.Guest(12, venue), song.MediaId, cancellationToken)));
            var starts = songs.Select(_ => Together<object?>(async () => await host.Queue.StartAsync(venue, houseFirst: false, cancellationToken)));
            var skips = songs.Select(_ => Together<object?>(async () =>
            {
                var now = (await host.Queue.GetAsync(venue, cancellationToken)).Now;
                await host.Playback.SkipAsync(venue, now?.RequestId ?? Guid.NewGuid(), cancellationToken);
                return null;
            }));
            var block = Together<object?>(async () => await host.Blocks.BlockAsync(venue, 12, cancellationToken));
            await Task.WhenAll(requests.Concat(starts).Concat(skips).Append(block)).WaitAsync(Deadline, cancellationToken);

            // Então ninguém trava e, no fim, nada da 12 toca nem espera
            var snapshot = await host.Queue.GetAsync(venue, cancellationToken);
            snapshot.Now.Should().BeNull();
            snapshot.Next.Should().BeEmpty();
        }
    }

    // Em outra linha de execução, para as chamadas disputarem de verdade.
    private static Task<T> Together<T>(Func<Task<T>> call) => Task.Run(call);
}
