using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>Votos que chegam juntos no mesmo pedido. Cada rodada usa um bar novo: uma corrida só poderia dar certo por sorte.</summary>
[Trait("Category", "Integration")]
public sealed class VoteTogetherTests(PostgresFixture db)
{
    private const int Rounds = 5;

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-05")]
    public async Task Dez_votos_contra_ao_mesmo_tempo_tiram_o_pedido_uma_vez_so()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Odiada");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var seven = host.Guest(7, venue);
            var request = await host.RequestAsync(seven, song);

            var results = await host.TogetherAsync<Result>(
                [.. Enumerable.Range(20, 10).Select(comanda => Vote(host.Guest(comanda, venue), request, -1))]);

            results.Count(result => result.IsSuccess).Should().Be(5, "rodada {0}", round);
            results.Where(result => result.IsFailure).Should().HaveCount(5).And.AllSatisfy(result => result.Error.Should().Be(QueueErrors.NotWaiting));
            (await host.GetAsync(venue)).Next.Should().BeEmpty();
            (await host.ListFinishedAsync(seven)).Should().ContainSingle().Which.Reason.Should().Be(FinishReason.VotedOut);
            (await host.ListVotesAgainstAsync(venue)).Should().ContainSingle().Which.Against.Should().HaveCount(5);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-05")]
    public async Task Dez_aparelhos_da_mesma_comanda_valem_um_voto()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Querida");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var request = await host.RequestAsync(host.Guest(8, venue), song);

            var results = await host.TogetherAsync<Result>(
                [.. Enumerable.Range(1, 10).Select(_ => Vote(host.Guest(9, venue), request, 1))]);

            results.Should().AllSatisfy(result => result.Error.Should().BeNull("rodada {0}", round));
            (await host.ScoresAsync(venue)).Should().Be("Querida 1");
            (await host.VoteAsync(host.Guest(3, venue), request, 1)).Error.Should().BeNull();
            (await host.ScoresAsync(venue)).Should().Be("Querida 2");
        }
    }

    private static Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result>> Vote(GuestIdentity guest, QueueItem request, int value) =>
        (queue, _, ct) => queue.VoteAsync(guest, request.RequestId, value, ct);
}
