using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>O voto de uma comanda: o que muda na fila e o que é recusado (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VoteTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0019:IT-01")]
    public async Task Vale_o_ultimo_voto_da_comanda_e_a_fila_a_previsao_e_o_comeco_seguem_o_saldo()
    {
        // Dado a 12 tocando, e esperando, nesta ordem, uma da 7, uma da 9 e uma da 12
        await using var host = new QueueHost(db);
        var (phone, otherPhone) = (host.Guest(12), host.Guest(12));
        await host.RequestAsync(phone, host.AddSong("Tocando"));
        await host.StartAsync();
        await host.RequestAsync(host.Guest(7), host.AddSong("Da 7", "4:00"));
        host.Advance(minutes: 1);
        var nine = await host.RequestAsync(host.Guest(9), host.AddSong("Da 9", "2:30"));
        host.Advance(minutes: 1);
        await host.RequestAsync(phone, host.AddSong("Da 12", "3:15"));
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 9 0, Da 12 0");

        // Quando a 12 vota a favor da música da 9, então ela passa a da 7, e a previsão acompanha
        (await host.VoteAsync(phone, nine, 1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 9 1, Da 7 0, Da 12 0");
        var queue = await host.GetAsync();
        queue.Next.Select(item => item.Position).Should().Equal(1, 2, 3);
        queue.Next.Select(item => item.WaitAhead).Should().Equal(TimeSpan.Zero, new TimeSpan(0, 2, 30), new TimeSpan(0, 6, 30));

        // Quando o outro aparelho da 12 vota contra, então vale só esse voto, e os dois aparelhos o veem
        (await host.VoteAsync(otherPhone, nine, -1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 9 -1, Da 12 0");
        await ShouldHaveVotedAsync((nine, -1));

        // E repetir o voto não muda nada
        (await host.VoteAsync(phone, nine, -1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 9 -1, Da 12 0");
        await ShouldHaveVotedAsync((nine, -1));

        // Quando ela tira o voto, duas vezes, então não sobra voto nenhum
        (await host.VoteAsync(phone, nine, 0)).Error.Should().BeNull();
        (await host.VoteAsync(otherPhone, nine, 0)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 7 0, Da 9 0, Da 12 0");
        await ShouldHaveVotedAsync();

        // E, com os pedidos pausados, ainda se vota, e é a mais votada que começa
        await host.SetAcceptingAsync(false);
        (await host.VoteAsync(phone, nine, 1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 9 1, Da 7 0, Da 12 0");
        await host.FinishNowAsync();
        (await host.StartAsync())!.RequestId.Should().Be(nine.RequestId);
        await ShouldHaveVotedAsync();

        async Task ShouldHaveVotedAsync(params (QueueItem Request, int Value)[] expected)
        {
            foreach (var guest in new[] { phone, otherPhone })
            {
                (await host.ListVotesAsync(guest)).Should().BeEquivalentTo(expected.ToDictionary(vote => vote.Request.RequestId, vote => vote.Value));
            }

            (await host.ListVotesAsync(host.Guest(7))).Should().BeEmpty("a 7 não votou");
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-01")]
    public async Task A_musica_que_toca_continua_com_o_saldo_que_tinha_ao_comecar()
    {
        // Dado a da 7 com três votos a favor e um contra, e a da 8 com um contra
        await using var host = new QueueHost(db);
        var loved = host.AddSong("Da 7");
        var request = await host.RequestAsync(host.Guest(7), loved);
        await host.VoteAsync(request, 1, 3, 4, 5);
        await host.VoteAsync(request, -1, 6);
        await host.VoteAsync(await host.RequestAsync(host.Guest(8), host.AddSong("Da 8")), -1, 3);

        // Quando a da 7 começa, então quem a começou, quem pede de novo e quem lê a fila veem +2
        (await host.StartAsync(loved)).Score.Should().Be(2);
        (await host.StartAsync(loved)).Score.Should().Be(2, "ela já estava tocando");
        (await host.GetAsync()).Now!.Score.Should().Be(2);
        (await host.ScoresAsync()).Should().Be("Da 8 -1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-01")]
    public async Task O_voto_na_segunda_musica_da_comanda_so_vale_na_ordem_quando_ela_vira_a_primeira()
    {
        // Dado duas da 7, duas da 9 e uma da 8, nesta ordem, com votos a favor só da segunda da 9
        await using var host = new QueueHost(db);
        QueueItem? second = null;
        foreach (var (comanda, title) in new[] { (7, "Primeira da 7"), (7, "Segunda da 7"), (9, "Primeira da 9"), (9, "Segunda da 9"), (8, "Da 8") })
        {
            var request = await host.RequestAsync(host.Guest(comanda), host.AddSong(title));
            second = string.Equals(title, "Segunda da 9", StringComparison.Ordinal) ? request : second;
            host.Advance(minutes: 1);
        }

        await host.VoteAsync(second!, 1, 12, 13);

        // Então ela não puxa a primeira nem passa na frente de quem ainda não tocou, e é a mais votada da volta seguinte
        (await host.ScoresAsync()).Should().Be("Primeira da 7 0, Primeira da 9 0, Da 8 0, Segunda da 9 2, Segunda da 7 0");
        var expected = (await host.GetAsync()).Next.Select(item => item.RequestId).ToList();
        List<Guid> started = [];
        while (await host.StartAsync() is { } now)
        {
            started.Add(now.RequestId);
            await host.FinishNowAsync();
        }

        started.Should().Equal(expected);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-02")]
    public async Task Voto_de_outro_valor_da_comanda_bloqueada_ou_na_propria_musica_e_recusado()
    {
        // Dado um pedido da 12 que espera
        await using var host = new QueueHost(db);
        var (three, nine) = (host.Guest(3), host.Guest(9));
        var request = await host.RequestAsync(host.Guest(12), host.AddSong("Da 12"));

        // Então só valem 1, -1 e 0, e a comanda não vota na própria música, de aparelho nenhum
        (await host.VoteAsync(nine, request, 2)).Error.Should().Be(QueueErrors.VoteValueInvalid);
        (await host.VoteAsync(nine, request, -100)).Error.Should().Be(QueueErrors.VoteValueInvalid);
        (await host.VoteAsync(host.Guest(12), request, 1)).Error.Should().Be(QueueErrors.VoteOwn);

        // E a bloqueada não vota, nem tira o voto
        await host.BlockAsync(9);
        (await host.VoteAsync(nine, request, 1)).Error.Should().Be(QueueErrors.ComandaBlocked);
        (await host.VoteAsync(nine, request, 0)).Error.Should().Be(QueueErrors.ComandaBlocked);

        // E, com mais de um motivo, aparece o que vem antes na lista
        (await host.VoteAsync(nine, request, 2)).Error.Should().Be(QueueErrors.VoteValueInvalid);
        (await host.VoteAsync(nine, request with { RequestId = Guid.NewGuid() }, 1)).Error.Should().Be(QueueErrors.ComandaBlocked);

        // E nada disso contou
        (await host.ScoresAsync()).Should().Be("Da 12 0");
        (await host.ListVotesAsync(nine)).Should().BeEmpty();
        (await host.VoteAsync(three, request, 1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("Da 12 1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-02")]
    public async Task So_se_vota_em_pedido_de_comanda_que_espera_nesta_noite_neste_bar()
    {
        // Dado um pedido que esperava ontem e, hoje, uma da casa que acabou, uma da 7 que acabou e outra da 7 que toca
        await using var host = new QueueHost(db);
        var (three, seven) = (host.Guest(3), host.Guest(7));
        host.MoveTo("20:00");
        var yesterday = await host.RequestAsync(seven, host.AddSong("De ontem"));
        host.MoveTo("20:00", day: 2);
        var house = host.AddSong("Da casa");
        host.SetHousePlaylist(host.Rock, house);
        var houseSong = await host.StartAsync(house, houseFirst: true);
        (await host.VoteAsync(three, houseSong, 1)).Error.Should().Be(QueueErrors.NotWaiting, "a da casa está tocando");
        await host.FinishNowAsync();
        var finished = await host.RequestAsync(seven, host.AddSong("Acabou"));
        await host.StartAsync();
        await host.FinishNowAsync();
        var playing = await host.RequestAsync(seven, host.AddSong("Tocando"));
        await host.StartAsync();

        // E um pedido que espera em outro bar
        var elsewhere = await host.RequestAsync(host.Guest(7, host.Samba), host.AddSong("Do samba"));

        // Então a 3 é recusada em todos, e a 7, nos dela, pelo motivo que vem antes
        foreach (var request in new[] { yesterday, houseSong, finished, playing })
        {
            (await host.VoteAsync(three, request, 1)).Error.Should().Be(QueueErrors.NotWaiting, "{0} não espera", request.Media.Title);
        }

        (await host.VoteAsync(seven, playing, 1)).Error.Should().Be(QueueErrors.VoteOwn);
        (await host.VoteAsync(three, elsewhere, 1)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.VoteAsync(three, playing with { RequestId = Guid.NewGuid() }, 1)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.ScoresAsync(host.Samba)).Should().Be("Do samba 0");
        (await host.ListVotesAsync(three)).Should().BeEmpty();

        // E a 3 do outro bar vota no dele, sem aparecer neste
        var neighbor = host.Guest(3, host.Samba);
        (await host.VoteAsync(neighbor, elsewhere, 1)).Error.Should().BeNull();
        (await host.ScoresAsync(host.Samba)).Should().Be("Do samba 1");
        (await host.ListVotesAsync(neighbor)).Should().Equal(new Dictionary<Guid, int> { [elsewhere.RequestId] = 1 });
        (await host.ListVotesAsync(three)).Should().BeEmpty();
    }
}
