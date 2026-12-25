using AwesomeAssertions;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>A virada da noite nos dublês: o que vale "até a virada" some quando o relógio chega às 06:00.</summary>
[Trait("Category", "Integration")]
public sealed class FakesNightTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Fila_bloqueio_e_parada_dos_pedidos_acabam_na_virada_e_a_que_toca_continua()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música tocando, uma esperando, uma já tirada, a comanda 9 bloqueada e o bar sem receber pedidos
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois", "Três");
        var guest = host.Guest(12);
        var playing = await host.RequestAsync(guest, songs[0], cancellationToken);
        await host.RequestAsync(guest, songs[1], cancellationToken);
        var removed = await host.RequestAsync(guest, songs[2], cancellationToken);
        await host.Queue.RemoveAsync(host.Venue, removed.RequestId, cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
        await host.Blocks.BlockAsync(host.Venue, 9, cancellationToken);
        await host.Queue.SetAcceptingRequestsAsync(host.Venue, accepting: false, cancellationToken);

        // Quando falta um segundo para a virada, então tudo ainda vale
        host.Time.SetUtcNow(FakesHost.NightEnd - TimeSpan.FromSeconds(1));
        var before = await host.Queue.GetAsync(host.Venue, cancellationToken);
        before.Next.Should().ContainSingle();
        before.AcceptingRequests.Should().BeFalse();
        (await host.Queue.ListFinishedAsync(guest, 10, cancellationToken)).Should().ContainSingle();
        (await host.Blocks.ListAsync(host.Venue, cancellationToken)).Should().Equal(9);

        // E na virada, só a que toca continua
        host.Time.SetUtcNow(FakesHost.NightEnd);
        var after = await host.Queue.GetAsync(host.Venue, cancellationToken);
        after.Now!.RequestId.Should().Be(playing.RequestId);
        after.Next.Should().BeEmpty();
        after.AcceptingRequests.Should().BeTrue();
        (await host.Queue.ListFinishedAsync(guest, 10, cancellationToken)).Should().BeEmpty();
        (await host.Blocks.IsBlockedAsync(host.Venue, 9, cancellationToken)).Should().BeFalse();
        (await host.Queue.AddAsync(host.Guest(9), songs[1].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Entrada_do_cliente_e_pausa_acabam_na_virada()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um cliente dentro e a TV em pausa
        await using var host = new FakesHost(db);
        var guest = host.Guest(12);
        var token = host.Sessions.Open(guest);
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);

        // Quando falta um segundo para a virada, então as duas ainda valem
        host.Time.SetUtcNow(FakesHost.NightEnd - TimeSpan.FromSeconds(1));
        (await host.Sessions.FindSessionAsync(token, cancellationToken)).Should().Be(guest);
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).Paused.Should().BeTrue();

        // E na virada, nenhuma
        host.Time.SetUtcNow(FakesHost.NightEnd);
        (await host.Sessions.FindSessionAsync(token, cancellationToken)).Should().BeNull();
        var status = await host.Playback.GetStatusAsync(host.Venue, cancellationToken);
        status.Paused.Should().BeFalse();
        status.PausedAt.Should().BeNull();

        // E uma pausa nova é desta noite, com a hora dela
        await host.Playback.SetPausedAsync(host.Venue, paused: true, cancellationToken);
        (await host.Playback.GetStatusAsync(host.Venue, cancellationToken)).PausedAt.Should().Be(FakesHost.NightEnd);
    }
}
