using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Contracts;

/// <summary>O que o dublê da fila cumpre do contrato; textos e códigos são os da SPEC-0018.</summary>
[Trait("Category", "Integration")]
public sealed class FakeQueueTests(PostgresFixture db)
{
    private static readonly Error NotFound = new("REQUEST_NOT_FOUND", "Esse pedido não existe.", ErrorType.NotFound);
    private static readonly Error NotWaiting = new("NOT_WAITING", "Essa música não está mais esperando.", ErrorType.Conflict);

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pedido_traz_posicao_e_espera_e_repetir_devolve_o_mesmo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado dois pedidos da comanda 12
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var first = await host.RequestAsync(host.Guest(12), songs[0], cancellationToken);
        var second = await host.RequestAsync(host.Guest(12), songs[1], cancellationToken);
        first.Position.Should().Be(1);
        first.WaitAhead.Should().Be(TimeSpan.Zero);
        second.Position.Should().Be(2);
        second.WaitAhead.Should().Be(songs[0].Duration);

        // Quando outro aparelho da mesma comanda repete o segundo, então volta o mesmo pedido, sem entrar outro
        (await host.RequestAsync(host.Guest(12), songs[1], cancellationToken)).Should().Be(second);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().Equal(first, second);

        // E o outro bar tem a própria fila, vazia
        (await host.Queue.GetAsync(host.OtherVenue, cancellationToken)).Next.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Musica_que_nao_existe_ou_nao_toca_e_recusada()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música vetada no bar
        await using var host = new FakesHost(db);
        var banned = host.AddSong("Vetada");
        await host.Catalog.SetBannedAsync(host.Venue, banned.MediaId, banned: true, cancellationToken);

        // Quando ela e uma que não existe são pedidas, então cada uma volta com o próprio motivo e nada entra na fila
        (await host.Queue.AddAsync(host.Guest(12), Guid.NewGuid(), cancellationToken)).Error
            .Should().Be(new Error("MEDIA_NOT_FOUND", "Não achamos essa música.", ErrorType.NotFound));
        (await host.Queue.AddAsync(host.Guest(12), banned.MediaId, cancellationToken)).Error
            .Should().Be(new Error("MEDIA_UNAVAILABLE", "Essa música não está disponível agora.", ErrorType.BusinessRule));
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Cliente_tira_so_o_pedido_deste_aparelho_que_ainda_espera()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado dois pedidos do mesmo aparelho, com o primeiro tocando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var guest = host.Guest(12);
        var playing = await host.RequestAsync(guest, songs[0], cancellationToken);
        var waiting = await host.RequestAsync(guest, songs[1], cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);

        // Quando outro aparelho da comanda tenta tirar, então o pedido não existe para ele
        (await host.Queue.RemoveOwnAsync(host.Guest(12), waiting.RequestId, cancellationToken)).Error.Should().Be(NotFound);

        // Quando o dono tira, então sai o que espera; o que toca e o que já saiu não esperam mais
        (await host.Queue.RemoveOwnAsync(guest, waiting.RequestId, cancellationToken)).IsSuccess.Should().BeTrue();
        (await host.Queue.RemoveOwnAsync(guest, waiting.RequestId, cancellationToken)).Error.Should().Be(NotWaiting);
        (await host.Queue.RemoveOwnAsync(guest, playing.RequestId, cancellationToken)).Error.Should().Be(NotWaiting);
        var snapshot = await host.Queue.GetAsync(host.Venue, cancellationToken);
        snapshot.Now!.RequestId.Should().Be(playing.RequestId);
        snapshot.Next.Should().BeEmpty();

        // E o que o próprio cliente tirou não aparece no que já acabou
        (await host.Queue.ListFinishedAsync(guest, 10, cancellationToken)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Gerente_tira_qualquer_pedido_do_bar_que_ainda_espera()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música tocando e outra esperando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var guest = host.Guest(12);
        var playing = await host.RequestAsync(guest, songs[0], cancellationToken);
        var waiting = await host.RequestAsync(guest, songs[1], cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);

        // Quando o pedido é de outro bar, não existe ou já toca, então nada sai
        (await host.Queue.RemoveAsync(host.OtherVenue, waiting.RequestId, cancellationToken)).Error.Should().Be(NotFound);
        (await host.Queue.RemoveAsync(host.Venue, Guid.NewGuid(), cancellationToken)).Error.Should().Be(NotFound);
        (await host.Queue.RemoveAsync(host.Venue, playing.RequestId, cancellationToken)).Error.Should().Be(NotWaiting);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().ContainSingle();

        // Quando ele espera, então sai, e a comanda vê que o bar tirou
        (await host.Queue.RemoveAsync(host.Venue, waiting.RequestId, cancellationToken)).IsSuccess.Should().BeTrue();
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().BeEmpty();
        (await host.Queue.ListFinishedAsync(guest, 10, cancellationToken))
            .Should().Equal(new FinishedItem(waiting.RequestId, songs[1], FinishReason.Removed, host.Time.GetUtcNow()));
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task O_que_acabou_volta_do_mais_novo_para_o_mais_antigo_ate_o_limite()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado três músicas da comanda 12, de aparelhos diferentes, que acabaram com um minuto entre elas, e uma da 7
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois", "Três", "Quatro");
        List<FinishedItem> expected = [];
        foreach (var (song, reason) in songs.Zip([FinishReason.Played, FinishReason.Skipped, FinishReason.Failed]))
        {
            var request = await host.RequestAsync(host.Guest(12), song, cancellationToken);
            await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
            host.Time.Advance(TimeSpan.FromMinutes(1));
            (await host.Queue.FinishAsync(host.Venue, request.RequestId, reason, cancellationToken)).Should().BeTrue();
            expected.Insert(0, new FinishedItem(request.RequestId, song, reason, host.Time.GetUtcNow()));
        }

        var other = await host.RequestAsync(host.Guest(7), songs[3], cancellationToken);
        await host.Queue.RemoveAsync(host.Venue, other.RequestId, cancellationToken);

        // Quando a comanda 12 lista, então vê só as dela, a mais nova primeiro, até o limite
        (await host.Queue.ListFinishedAsync(host.Guest(12), 10, cancellationToken)).Should().Equal(expected);
        (await host.Queue.ListFinishedAsync(host.Guest(12), 2, cancellationToken)).Should().Equal(expected.Take(2));
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Tirar_tudo_deixa_so_a_que_toca()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música tocando e duas esperando, de comandas diferentes
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois", "Três");
        var playing = await host.RequestAsync(host.Guest(12), songs[0], cancellationToken);
        await host.RequestAsync(host.Guest(12), songs[1], cancellationToken);
        await host.RequestAsync(host.Guest(7), songs[2], cancellationToken);
        await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);

        // Quando o gerente limpa a fila
        await host.Queue.ClearAsync(host.Venue, cancellationToken);

        // Então a que toca continua, o bar segue recebendo pedidos e as outras aparecem como tiradas
        var snapshot = await host.Queue.GetAsync(host.Venue, cancellationToken);
        snapshot.Now!.RequestId.Should().Be(playing.RequestId);
        snapshot.Next.Should().BeEmpty();
        snapshot.AcceptingRequests.Should().BeTrue();
        (await host.Queue.ListFinishedAsync(host.Guest(12), 10, cancellationToken)).Should().ContainSingle()
            .Which.Reason.Should().Be(FinishReason.Removed);
        (await host.Queue.ListFinishedAsync(host.Guest(7), 10, cancellationToken)).Should().ContainSingle()
            .Which.Reason.Should().Be(FinishReason.Removed);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Bar_que_parou_de_receber_recusa_pedido_e_toca_quem_ja_esperava()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um pedido esperando
        await using var host = new FakesHost(db);
        var songs = host.AddSongs("Um", "Dois");
        var waiting = await host.RequestAsync(host.Guest(12), songs[0], cancellationToken);

        // Quando o bar para de receber, então o pedido novo é recusado e o que esperava toca
        await host.Queue.SetAcceptingRequestsAsync(host.Venue, accepting: false, cancellationToken);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).AcceptingRequests.Should().BeFalse();
        (await host.Queue.AddAsync(host.Guest(7), songs[1].MediaId, cancellationToken)).Error
            .Should().Be(new Error("REQUESTS_PAUSED", "O bar pausou os pedidos por enquanto.", ErrorType.Forbidden));
        (await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken))!.RequestId.Should().Be(waiting.RequestId);

        // E quando volta a receber, então o mesmo pedido entra
        await host.Queue.SetAcceptingRequestsAsync(host.Venue, accepting: true, cancellationToken);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).AcceptingRequests.Should().BeTrue();
        (await host.Queue.AddAsync(host.Guest(7), songs[1].MediaId, cancellationToken)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Comecar_e_terminar_so_mexem_na_musica_certa()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um bar sem pedidos e sem playlist, então nada começa
        await using var host = new FakesHost(db);
        (await host.Queue.StartAsync(host.Venue, houseFirst: true, cancellationToken)).Should().BeNull();

        // Quando há dois pedidos e o começo é repetido, então volta a mesma música, com a mesma hora
        var songs = host.AddSongs("Um", "Dois");
        await host.RequestAsync(host.Guest(12), songs[0], cancellationToken);
        await host.RequestAsync(host.Guest(12), songs[1], cancellationToken);
        var playing = await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
        playing!.StartedAt.Should().Be(host.Time.GetUtcNow());
        host.Time.Advance(TimeSpan.FromMinutes(1));
        (await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken)).Should().Be(playing);

        // E terminar outra, ou a mesma pela segunda vez, não muda nada
        (await host.Queue.FinishAsync(host.Venue, Guid.NewGuid(), FinishReason.Played, cancellationToken)).Should().BeFalse();
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Now.Should().Be(playing);
        (await host.Queue.FinishAsync(host.Venue, playing.RequestId, FinishReason.Played, cancellationToken)).Should().BeTrue();
        (await host.Queue.FinishAsync(host.Venue, playing.RequestId, FinishReason.Played, cancellationToken)).Should().BeFalse();
        var snapshot = await host.Queue.GetAsync(host.Venue, cancellationToken);
        snapshot.Now.Should().BeNull();
        snapshot.Next.Should().ContainSingle().Which.Media.Should().Be(songs[1]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Sem_pedidos_toca_a_da_casa_que_esta_ha_mais_tempo_sem_comecar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma playlist da casa com duas músicas e nenhum pedido
        await using var host = new FakesHost(db);
        var house = host.AddSongs("Casa 1", "Casa 2");
        host.Catalog.SetHousePlaylist(host.Venue, house[0].ExternalId, house[1].ExternalId);

        // Quando três começam, uma depois da outra
        List<QueueItem> played = [];
        for (var round = 0; round < 3; round++)
        {
            var playing = await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);
            played.Add(playing!);
            await host.Queue.FinishAsync(host.Venue, playing!.RequestId, FinishReason.Played, cancellationToken);
        }

        // Então elas se alternam, sem comanda nem aparelho
        played.Select(item => item.Media).Should().Equal(house[0], house[1], house[0]);
        played.Should().OnlyContain(item => item.Comanda == null && item.DeviceId == null);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Terminar_como_tirada_e_erro_de_programacao()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado uma música tocando
        await using var host = new FakesHost(db);
        await host.RequestAsync(host.Guest(12), host.AddSong("Um"), cancellationToken);
        var playing = await host.Queue.StartAsync(host.Venue, houseFirst: false, cancellationToken);

        // Quando alguém a termina como Removed, que é só para quem espera, então lança e ela continua tocando
        var finish = () => host.Queue.FinishAsync(host.Venue, playing!.RequestId, FinishReason.Removed, cancellationToken);
        await finish.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Now.Should().Be(playing);
    }

    [Fact]
    [Trait("Spec", "SPEC-0032:IT-01")]
    public async Task Pedido_de_outra_noite_nao_espera_mais()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        // Dado um pedido que esperava quando a noite virou
        await using var host = new FakesHost(db);
        var guest = host.Guest(12);
        var request = await host.RequestAsync(guest, host.AddSong("Um"), cancellationToken);
        host.Time.SetUtcNow(FakesHost.NightEnd);
        (await host.Queue.GetAsync(host.Venue, cancellationToken)).Next.Should().BeEmpty();

        // Quando o dono ou o gerente tenta tirar, então ele não espera mais
        (await host.Queue.RemoveOwnAsync(guest, request.RequestId, cancellationToken)).Error.Should().Be(NotWaiting);
        (await host.Queue.RemoveAsync(host.Venue, request.RequestId, cancellationToken)).Error.Should().Be(NotWaiting);

        // E para outro aparelho, outro bar ou um código inventado, continua não existindo
        (await host.Queue.RemoveOwnAsync(host.Guest(12), request.RequestId, cancellationToken)).Error.Should().Be(NotFound);
        (await host.Queue.RemoveAsync(host.OtherVenue, request.RequestId, cancellationToken)).Error.Should().Be(NotFound);
        (await host.Queue.RemoveAsync(host.Venue, Guid.NewGuid(), cancellationToken)).Error.Should().Be(NotFound);
    }
}
