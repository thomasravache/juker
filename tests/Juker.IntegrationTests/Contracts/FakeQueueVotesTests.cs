using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>O voto no dublê da fila; textos e códigos são os da SPEC-0019. A ordem dele continua a de chegada.</summary>
[Trait("Category", "Integration")]
public sealed class FakeQueueVotesTests(PostgresFixture db)
{
    private static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-01")]
    public async Task Vale_o_ultimo_voto_da_comanda_e_o_saldo_aparece_no_pedido()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um pedido da 7 e um da 9
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var request = await host.RequestAsync(host.Guest(7), songs[0], cancellationToken);
        await host.RequestAsync(host.Guest(9), songs[1], cancellationToken);

        // Quando a 12 vota a favor, e depois contra por outro aparelho, e a 9 vota a favor
        await VoteAsync(host, request, 1, 12);
        (await ScoresAsync(host)).Should().Equal(1, 0);
        await VoteAsync(host, request, -1, 12, 12);
        (await ScoresAsync(host)).Should().Equal(-1, 0);
        await VoteAsync(host, request, 1, 9);
        (await ScoresAsync(host)).Should().Equal(0, 0);

        // Então cada comanda vê só o voto dela, e tirar duas vezes não deixa nenhum
        (await host.Queue.ListVotesAsync(host.Guest(12), cancellationToken)).Should().Equal(new Dictionary<Guid, int> { [request.RequestId] = -1 });
        await VoteAsync(host, request, 0, 12, 12);
        (await host.Queue.ListVotesAsync(host.Guest(12), cancellationToken)).Should().BeEmpty();
        (await ScoresAsync(host)).Should().Equal(1, 0);
        (await host.Queue.ListVotesAgainstAsync(host.Venue, cancellationToken)).Should().BeEmpty();

        // E a que começa leva o saldo
        (await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken))!.Score.Should().Be(1);
        (await host.Queue.ListVotesAsync(host.Guest(9), cancellationToken)).Should().BeEmpty("ela não espera mais");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-02")]
    public async Task Voto_que_o_contrato_recusa_nao_conta()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma da 7 que toca, outra dela que espera, uma no outro bar e a 9 bloqueada
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois", "Três");
        var playing = await host.RequestAsync(host.Guest(7), songs[0], cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
        var waiting = await host.RequestAsync(host.Guest(7), songs[1], cancellationToken);
        var elsewhere = await host.RequestAsync(host.Guest(7, host.OtherVenue), songs[2], cancellationToken);
        await host.Blocks.BlockAsync(host.Venue, 9, cancellationToken);

        // Então cada recusa tem o código e o texto do contrato
        await ShouldRefuseAsync(12, waiting, 2, new Error("VOTE_VALUE_INVALID", "Voto inválido.", ErrorType.Validation));
        await ShouldRefuseAsync(12, waiting, -100, new Error("VOTE_VALUE_INVALID", "Voto inválido.", ErrorType.Validation));
        await ShouldRefuseAsync(9, waiting, 1, new Error(
            "COMANDA_BLOCKED",
            "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
            ErrorType.Forbidden));
        await ShouldRefuseAsync(12, elsewhere, 1, new Error("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound));
        await ShouldRefuseAsync(7, waiting, 1, new Error("VOTE_OWN", "Não dá para votar na música da sua comanda.", ErrorType.Forbidden));
        await ShouldRefuseAsync(12, playing, 1, NotWaiting);
        (await ScoresAsync(host)).Should().Equal(0);

        // E, na noite seguinte, a que esperava não espera mais
        host.Time.SetUtcNow(FakesHost.NightEnd);
        await ShouldRefuseAsync(12, waiting, 1, NotWaiting);

        async Task ShouldRefuseAsync(int comanda, QueueItem request, int value, Error expected) =>
            (await host.Queue.VoteAsync(host.Guest(comanda), request.RequestId, value, cancellationToken)).Error.Should().Be(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task O_voto_que_baixa_o_saldo_ate_o_limite_do_bar_tira_o_pedido()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um pedido com -4 no limite 5
        await using var host = new FakesHost(db);
        var (seven, song) = (host.Guest(7), host.AddSong("Um"));
        var request = await host.RequestAsync(seven, song, cancellationToken);
        await VoteAsync(host, request, 1, 9);
        await VoteAsync(host, request, -1, 1, 2, 3, 4, 5);
        (await ScoresAsync(host)).Should().Equal(-4);

        // Quando o limite baixa para 3, então ele fica, até um voto baixar o saldo: aqui, o a favor que é tirado
        await SetLimitAsync(3);
        await VoteAsync(host, request, -1, 5);
        await VoteAsync(host, request, 1, 10);
        (await ScoresAsync(host)).Should().Equal(-3);
        await VoteAsync(host, request, 0, 9);
        (await ScoresAsync(host)).Should().BeEmpty();
        (await host.Queue.ListFinishedAsync(seven, 5, cancellationToken)).Should()
            .Equal(new FinishedItem(request.RequestId, song, FinishReason.VotedOut, host.Time.GetUtcNow()));

        // E com 0 ninguém sai
        await SetLimitAsync(0);
        var again = await host.RequestAsync(seven, song, cancellationToken);
        await VoteAsync(host, again, -1, 1, 2, 3, 4, 5, 6);
        (await ScoresAsync(host)).Should().Equal(-6);

        // E ninguém encerra assim a que toca
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
        var finish = () => host.Queue.FinishAsync(host.Venue, again.RequestId, FinishReason.VotedOut, cancellationToken);
        await finish.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Now!.RequestId.Should().Be(again.RequestId);

        async Task SetLimitAsync(int limit)
        {
            var rules = await host.Venues.GetRulesAsync(host.Venue, cancellationToken);
            host.Venues.Add((await host.Venues.FindAsync(host.Venue, cancellationToken))!, rules with { VotesToRemove = limit });
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-04")]
    public async Task Bloquear_apaga_os_votos_no_que_espera_e_a_equipe_ve_quem_votou_contra()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado, com o limite 2, um pedido que saiu com os votos da 3 e da 4, e um que espera com o da 3
        await using var host = new FakesHost(db);
        host.Venues.Add(
            (await host.Venues.FindAsync(host.Venue, cancellationToken))!,
            new VenueRules { ComandaMin = 1, ComandaMax = 300, VotesToRemove = 2 });
        var songs = host.AddSongs("Saiu", "Espera");
        var gone = await host.RequestAsync(host.Guest(7), songs[0], cancellationToken);
        var waiting = await host.RequestAsync(host.Guest(8), songs[1], cancellationToken);
        await VoteAsync(host, gone, -1, 4, 3);
        await VoteAsync(host, waiting, -1, 3);
        await ShouldBeAsync(new(waiting.RequestId, "Espera", 8, VotedOut: false, [3]), new(gone.RequestId, "Saiu", 7, VotedOut: true, [3, 4]));

        // Quando a 3 é bloqueada e desbloqueada, então só o voto no que espera some, e não volta
        await host.Blocks.BlockAsync(host.Venue, 3, cancellationToken);
        await host.Blocks.UnblockAsync(host.Venue, 3, cancellationToken);
        await ShouldBeAsync(new VotesAgainst(gone.RequestId, "Saiu", 7, VotedOut: true, [3, 4]));
        (await ScoresAsync(host)).Should().Equal(0);

        async Task ShouldBeAsync(params VotesAgainst[] expected) =>
            (await host.Queue.ListVotesAgainstAsync(host.Venue, cancellationToken)).Should()
                .BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-06")]
    public async Task Esquecer_a_comanda_apaga_os_votos_dela_sem_contar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = new FakesHost(db);
        var request = await host.RequestAsync(host.Guest(7), host.AddSong("Um"), cancellationToken);
        await VoteAsync(host, request, 1, 9, 10);

        (await host.Queue.ForgetAsync(host.Venue, FakesHost.Night, 9, cancellationToken)).Should().Be(0);

        (await ScoresAsync(host)).Should().Equal(1);
        (await host.Queue.ListVotesAsync(host.Guest(9), cancellationToken)).Should().BeEmpty();
    }

    // Cada comanda vota por um aparelho novo, e todas têm de conseguir.
    private static async Task VoteAsync(FakesHost host, QueueItem request, int value, params int[] comandas)
    {
        foreach (var comanda in comandas)
        {
            var result = await host.Queue.VoteAsync(host.Guest(comanda), request.RequestId, value, TestContext.Current.CancellationToken);
            result.Error.Should().BeNull("a comanda {0} tem de conseguir votar", comanda);
        }
    }

    private static async Task<IEnumerable<int>> ScoresAsync(FakesHost host) =>
        (await host.Queue.GetAsync(host.Venue, TestContext.Current.CancellationToken)).Next.Select(item => item.Score);
}
