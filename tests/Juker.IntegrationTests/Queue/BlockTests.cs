using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class BlockTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-09")]
    public async Task Bloquear_pula_a_que_toca_tira_as_que_esperam_e_recusa_pedido_novo()
    {
        // Dado a 12 com uma tocando e duas esperando, e a 7 com uma esperando
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C", "Da 7", "Nova");
        var (phone, otherPhone, seven) = (host.Guest(12), host.Guest(12), host.Guest(7));
        await host.RequestAsync(phone, songs[0]);
        await host.StartAsync(songs[0]);
        await host.RequestAsync(phone, songs[1]);
        await host.RequestAsync(otherPhone, songs[2]);
        await host.RequestAsync(seven, songs[3]);
        (await host.ListBlockedAsync()).Should().BeEmpty();

        // Quando a 12 é bloqueada
        host.Advance(minutes: 1);
        (await host.BlockAsync(12)).IsSuccess.Should().BeTrue();

        // Então nada toca e só o pedido da 7 espera
        var queue = await host.GetAsync();
        queue.Now.Should().BeNull();
        queue.Next.Should().ContainSingle().Which.Media.Should().Be(songs[3]);
        queue.AcceptingRequests.Should().BeTrue();

        // E a 12 vê uma pulada e duas tiradas, todas agora
        var finished = await host.ListFinishedAsync(phone);
        finished.Select(item => (item.Media.Title, item.Reason)).Should()
            .BeEquivalentTo([("A", FinishReason.Skipped), ("B", FinishReason.Removed), ("C", FinishReason.Removed)]);
        finished.Should().AllSatisfy(item => item.FinishedAt.Should().Be(host.Now));

        // E os dois aparelhos dela são recusados, enquanto a 7 pede; a música pulada conta como tocada há pouco
        (await host.ListBlockedAsync()).Should().Equal(12);
        (await host.IsBlockedAsync(12)).Should().BeTrue();
        (await host.IsBlockedAsync(7)).Should().BeFalse();
        await host.ShouldRefuseAsync(phone, songs[4], QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(otherPhone, songs[4], QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(host.Guest(12), songs[4], QueueErrors.ComandaBlocked);
        await host.ShouldRefuseAsync(seven, songs[0], QueueErrors.RecentlyPlayed);
        await host.RequestAsync(seven, songs[4]);

        // E a próxima começa quando a TV manda
        await host.StartAsync(songs[3]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-09")]
    public async Task Bloquear_nao_mexe_na_musica_de_outra_comanda_nem_na_da_casa()
    {
        await using var host = new QueueHost(db);
        var (requested, house) = (host.AddSong("Da 12"), host.AddSong("Da casa"));
        host.SetHousePlaylist(host.Rock, house);

        await host.RequestAsync(host.Guest(12), requested);
        var playing = await host.StartAsync(requested);
        await host.BlockAsync(7);
        (await host.GetAsync()).Now.Should().Be(playing);

        await host.FinishNowAsync();
        playing = await host.StartAsync(house);
        await host.BlockAsync(12);
        (await host.GetAsync()).Now.Should().Be(playing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-09")]
    public async Task Repetir_o_bloqueio_da_sucesso_e_a_lista_sai_em_ordem_crescente()
    {
        await using var host = new QueueHost(db);
        await host.BlockAsync(12);

        (await host.BlockAsync(12)).IsSuccess.Should().BeTrue();
        (await host.BlockAsync(40)).IsSuccess.Should().BeTrue();
        (await host.BlockAsync(3)).IsSuccess.Should().BeTrue();
        (await host.ListBlockedAsync()).Should().Equal(3, 12, 40);

        // Fora da faixa do bar não há comanda para bloquear; nas pontas, há
        (await host.BlockAsync(301)).Error.Should().Be(QueueErrors.ComandaOutOfRange);
        (await host.BlockAsync(0)).Error.Should().Be(QueueErrors.ComandaOutOfRange);
        (await host.ListBlockedAsync()).Should().Equal(3, 12, 40);
        (await host.BlockAsync(300)).IsSuccess.Should().BeTrue();
        (await host.BlockAsync(1)).IsSuccess.Should().BeTrue();
        (await host.ListBlockedAsync()).Should().Equal(1, 3, 12, 40, 300);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-09")]
    public async Task Desbloquear_devolve_o_direito_de_pedir_mas_nao_os_pedidos()
    {
        // Dado a 12 bloqueada com um pedido que esperava, e a 40 também bloqueada
        await using var host = new QueueHost(db);
        var (old, wanted) = (host.AddSong("Antiga"), host.AddSong("Nova"));
        var twelve = host.Guest(12);
        await host.RequestAsync(twelve, old);
        await host.BlockAsync(12);
        await host.BlockAsync(40);

        // Quando a 12 é desbloqueada, duas vezes, e também a 99, que não estava
        await host.UnblockAsync(12);
        await host.UnblockAsync(12);
        await host.UnblockAsync(99);

        // Então ela pede de novo, os pedidos tirados não voltam e a 40 continua bloqueada
        (await host.IsBlockedAsync(12)).Should().BeFalse();
        (await host.ListBlockedAsync()).Should().Equal(40);
        (await host.GetAsync()).Next.Should().BeEmpty();
        await host.RequestAsync(twelve, wanted);
        (await host.GetAsync()).Next.Should().ContainSingle().Which.Media.Should().Be(wanted);

        // E pode ser bloqueada outra vez na mesma noite
        (await host.BlockAsync(12)).IsSuccess.Should().BeTrue();
        (await host.ListBlockedAsync()).Should().Equal(12, 40);
        (await host.GetAsync()).Next.Should().BeEmpty();
    }
}
