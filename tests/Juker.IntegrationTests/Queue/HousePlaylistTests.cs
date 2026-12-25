using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class HousePlaylistTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task Sem_pedidos_toca_a_da_casa_e_a_que_falhou_vai_para_o_fim()
    {
        // Dado a playlist A, B e C e nenhum pedido
        await using var host = new QueueHost(db);
        var (a, b, c, d) = (host.AddSong("A"), host.AddSong("B"), host.AddSong("C"), host.AddSong("D"));
        host.SetHousePlaylist(host.Rock, a, b, c);

        // Quando A começa, então ela não é de comanda nenhuma
        host.MoveTo("20:00");
        var first = await host.StartAsync(a);
        first.Should().Be(new QueueItem
        {
            RequestId = first.RequestId,
            Media = a,
            Comanda = null,
            DeviceId = null,
            RequestedAt = QueueHost.At(1, "20:00"),
            StartedAt = QueueHost.At(1, "20:00"),
            Position = 0,
            WaitAhead = TimeSpan.Zero,
        });
        (await host.GetAsync()).Now.Should().Be(first);

        // Quando A falha, então a seguinte é B
        await NextAsync(host, b, FinishReason.Failed);

        // Quando a 12 pede D com B tocando, então B continua, e depois vêm D, C e A
        await host.RequestAsync(host.Guest(12), d);
        (await host.StartAsync())!.Media.Should().Be(b);
        await NextAsync(host, d);
        await NextAsync(host, c);
        await NextAsync(host, a);
        await NextAsync(host, b);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task Casa_primeiro_comeca_a_da_casa_e_sem_playlist_comeca_o_pedido()
    {
        await using var host = new QueueHost(db);
        var (house, requested) = (host.AddSong("Da casa"), host.AddSong("Pedida"));
        await host.RequestAsync(host.Guest(12), requested);

        // Com playlist, a da casa vem antes, e o pedido continua esperando
        host.SetHousePlaylist(host.Rock, house);
        await host.StartAsync(house, houseFirst: true);
        (await host.GetAsync()).Next.Should().ContainSingle().Which.Media.Should().Be(requested);
        await host.FinishNowAsync();

        // Sem playlist, vem o pedido
        host.SetHousePlaylist(host.Rock);
        (await host.StartAsync(requested, houseFirst: true)).Comanda.Should().Be(12);
        await host.FinishNowAsync();

        // E, sem nada para tocar, nada começa
        (await host.StartAsync()).Should().BeNull();
        (await host.StartAsync(houseFirst: true)).Should().BeNull();
        (await host.GetAsync()).Now.Should().BeNull();
    }

    [Theory]
    [InlineData(FinishReason.Played)]
    [InlineData(FinishReason.Skipped)]
    [InlineData(FinishReason.Failed)]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task Musica_da_casa_que_uma_comanda_tocou_tambem_vai_para_o_fim(FinishReason reason)
    {
        // Dado a playlist A e B sem nenhum começo
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        host.SetHousePlaylist(host.Rock, a, b);

        // Quando a 12 pede A e ela toca, então a da casa seguinte é B, e depois A
        await host.RequestAsync(host.Guest(12), a);
        await host.StartAsync(a);
        await NextAsync(host, b, reason);
        await NextAsync(host, a);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task Pedido_que_saiu_sem_tocar_nao_conta_como_comeco_da_musica()
    {
        // Dado a playlist A e B, e A pedida e tirada da fila
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        host.SetHousePlaylist(host.Rock, a, b);
        await host.RemoveAsync((await host.RequestAsync(host.Guest(12), a)).RequestId);

        // Então A ainda é a primeira
        host.Advance(minutes: 1);
        await host.StartAsync(a);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task A_vez_na_playlist_continua_na_noite_seguinte()
    {
        // Dado que ontem tocaram A e B
        await using var host = new QueueHost(db);
        var (a, b, c) = (host.AddSong("A"), host.AddSong("B"), host.AddSong("C"));
        host.SetHousePlaylist(host.Rock, a, b, c);
        host.MoveTo("20:00");
        await host.StartAsync(a);
        await NextAsync(host, b);
        await host.FinishNowAsync();

        // Quando a noite vira, então vem C, e depois A, que está há mais tempo sem começar
        host.MoveTo("20:00", day: 2);
        await host.StartAsync(c);
        await NextAsync(host, a);
        await NextAsync(host, b);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-08")]
    public async Task Das_que_comecaram_no_mesmo_instante_volta_antes_a_que_comecou_primeiro()
    {
        // Dado que B e depois A começaram no mesmo instante
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        host.SetHousePlaylist(host.Rock, b, a);
        await host.StartAsync(b);
        await host.FinishNowAsync();
        await host.StartAsync(a);

        // Quando a playlist passa a ter A na frente, então ainda é a vez de B
        host.SetHousePlaylist(host.Rock, a, b);
        await NextAsync(host, b);
    }

    // A que toca acaba e, no mesmo instante, começa a próxima, que tem de ser esta. Cada começo tem a própria hora.
    private static async Task NextAsync(QueueHost host, MediaItem expected, FinishReason reason = FinishReason.Played)
    {
        host.Advance(minutes: 3);
        await host.FinishNowAsync(reason);
        await host.StartAsync(expected);
    }
}
