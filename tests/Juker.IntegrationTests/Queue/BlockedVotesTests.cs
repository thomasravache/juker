using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>Quem votou contra, para a equipe, e o que o bloqueio faz com os votos (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class BlockedVotesTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0019:IT-04")]
    public async Task Bloquear_apaga_os_votos_da_comanda_no_que_espera_sem_tirar_ninguem_da_fila()
    {
        // Dado, no limite 5, a da 5 com um voto a favor e cinco contra e a da 7, mais nova, com um a favor e um contra
        await using var host = new QueueHost(db);
        var five = await host.RequestAsync(host.Guest(5), host.AddSong("Da 5"));
        host.Advance(minutes: 1);
        var seven = await host.RequestAsync(host.Guest(7), host.AddSong("Da 7"));
        var nine = host.Guest(9);
        (await host.VoteAsync(nine, five, 1)).Error.Should().BeNull();
        (await host.VoteAsync(nine, seven, 1)).Error.Should().BeNull();
        await host.VoteAsync(five, -1, 11, 3, 10, 4, 8);
        await host.VoteAsync(seven, -1, 3);
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 5 -4");

        // Quando a 9 é bloqueada, então os votos dela somem, e a da 5 fica, mesmo com -5
        (await host.BlockAsync(9)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 7 -1, Da 5 -5");
        (await host.ListVotesAsync(nine)).Should().BeEmpty();

        // E a equipe vê quem votou contra, na ordem da fila
        await ShouldBeAgainstAsync(Against(seven, votedOut: false, 3), Against(five, votedOut: false, 3, 4, 8, 10, 11));

        // Quando ela é desbloqueada, então pode votar, mas os votos não voltam
        await host.UnblockAsync(9);
        (await host.ScoresAsync()).Should().Be("Da 7 -1, Da 5 -5");
        (await host.VoteAsync(nine, seven, 1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 5 -5");

        // Quando a 12 vota contra a da 5, então ela sai com os seis votos
        await host.VoteAsync(five, -1, 12);
        (await host.ScoresAsync()).Should().Be("Da 7 0");
        await ShouldBeAgainstAsync(Against(seven, votedOut: false, 3), Against(five, votedOut: true, 3, 4, 8, 10, 11, 12));

        // E bloquear a 3 apaga só o voto no que ainda espera
        await host.BlockAsync(3);
        (await host.ScoresAsync()).Should().Be("Da 7 1");
        await ShouldBeAgainstAsync(Against(five, votedOut: true, 3, 4, 8, 10, 11, 12));
        (await host.ListVotesAgainstAsync(host.Samba)).Should().BeEmpty();

        async Task ShouldBeAgainstAsync(params VotesAgainst[] expected) =>
            (await host.ListVotesAgainstAsync()).Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-04")]
    public async Task Bloquear_quem_votou_nao_mexe_na_musica_que_ja_toca()
    {
        // Dado a da 7 tocando e a da 5 esperando, as duas com um voto da 9 e um da 3 a favor
        await using var host = new QueueHost(db);
        var song = host.AddSong("Da 7");
        await host.VoteAsync(await host.RequestAsync(host.Guest(7), song), 1, 3, 9);
        await host.VoteAsync(await host.RequestAsync(host.Guest(5), host.AddSong("Da 5")), 1, 3, 9);
        await host.StartAsync(song);
        var playing = (await host.GetAsync()).Now!;
        playing.Score.Should().Be(2);

        // Quando a 9 é bloqueada
        (await host.BlockAsync(9)).Error.Should().BeNull();

        // Então o voto dela some só do pedido que espera
        var after = await host.GetAsync();
        after.Now.Should().Be(playing);
        after.Next.Should().ContainSingle().Which.Score.Should().Be(1);
    }

    private static VotesAgainst Against(QueueItem request, bool votedOut, params int[] comandas) =>
        new(request.RequestId, request.Media.Title, request.Comanda!.Value, votedOut, comandas);
}
