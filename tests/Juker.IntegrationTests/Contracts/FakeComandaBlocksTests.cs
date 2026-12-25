using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>O bloqueio de comanda nos dublês, junto com a fila; textos e códigos são os da SPEC-0018.</summary>
[Trait("Category", "Integration")]
public sealed class FakeComandaBlocksTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Bloquear_tira_os_pedidos_da_comanda_e_pula_a_musica_dela()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a comanda 12 com uma música tocando e duas esperando, e a 7 com uma esperando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois", "Três", "Quatro");
        var guest = host.Guest(12);
        foreach (var song in songs[..3])
        {
            await host.RequestAsync(guest, song, cancellationToken);
        }

        var other = await host.RequestAsync(host.Guest(7), songs[3], cancellationToken);
        var playing = await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);

        // Quando a 12 é bloqueada
        (await host.Blocks.BlockAsync(host.Venue, 12, cancellationToken)).IsSuccess.Should().BeTrue();

        // Então nada dela toca nem espera, e o pedido da 7 continua
        var snapshot = await host.Queue.GetAsync(host.Venue, cancellationToken);
        snapshot.Now.Should().BeNull();
        snapshot.Next.Should().ContainSingle().Which.RequestId.Should().Be(other.RequestId);

        // E a que tocava acaba como pulada; as outras, como tiradas
        var finished = await host.Queue.ListFinishedAsync(guest, 10, cancellationToken);
        finished.Should().HaveCount(3);
        finished.Where(item => item.Reason == FinishReason.Skipped).Should().ContainSingle()
            .Which.RequestId.Should().Be(playing!.RequestId);
        finished.Count(item => item.Reason == FinishReason.Removed).Should().Be(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Bloqueada_nao_pede_e_desbloqueada_volta_a_pedir_sem_os_pedidos_de_volta()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado a comanda 12 bloqueada com um pedido esperando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        await host.RequestAsync(host.Guest(12), songs[0], cancellationToken);
        await host.Blocks.BlockAsync(host.Venue, 12, cancellationToken);

        // Quando ela pede, então é recusada; a mesma comanda em outro bar não é
        (await host.Queue.AddAsync(host.Guest(12), songs[1].MediaId, cancellationToken)).Error.Should().Be(new Error(
            "COMANDA_BLOCKED",
            "Sua comanda está impedida de pedir músicas nesta noite. Se achar que é um engano, fale com a equipe do bar.",
            ErrorType.Forbidden));
        (await host.Blocks.IsBlockedAsync(host.OtherVenue, 12, cancellationToken)).Should().BeFalse();
        (await host.Queue.AddAsync(host.Guest(12, host.OtherVenue), songs[1].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();

        // Quando é desbloqueada (junto com uma que nunca esteve), então pede de novo e o pedido antigo não volta
        await host.Blocks.UnblockAsync(host.Venue, 12, cancellationToken);
        await host.Blocks.UnblockAsync(host.Venue, 13, cancellationToken);
        (await host.Blocks.ListAsync(host.Venue, cancellationToken)).Should().BeEmpty();
        var request = await host.RequestAsync(host.Guest(12), songs[1], cancellationToken);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().Equal(request);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Comanda_fora_da_faixa_nao_e_bloqueada()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um bar de comandas 1–300, quando a 301 é bloqueada, então é recusada e nada fica bloqueado
        await using var host = new FakesHost(db);
        (await host.Blocks.BlockAsync(host.Venue, 301, cancellationToken)).Error
            .Should().Be(new Error("COMANDA_OUT_OF_RANGE", "Comanda inválida.", ErrorType.Validation));
        (await host.Blocks.ListAsync(host.Venue, cancellationToken)).Should().BeEmpty();
    }
}
