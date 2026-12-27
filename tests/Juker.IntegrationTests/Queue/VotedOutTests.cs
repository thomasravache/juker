using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>O pedido que sai pelos votos do salão, no limite de cada bar (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VotedOutTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task O_quinto_voto_contra_tira_o_pedido_e_a_vaga_abre_na_hora()
    {
        // Dado um bar de 2 músicas por comanda, no limite de votos padrão, com A e B da 7 e, mais nova, C da 8
        await using var host = new QueueHost(db);
        host.SetRules(host.Rock, QueueHost.Rules with { MaxPendingPerComanda = 2 });
        var (seven, twelve, b) = (host.Guest(7), host.Guest(12), host.AddSong("B"));
        await host.RequestAsync(seven, host.AddSong("A"));
        host.Advance(minutes: 1);
        var request = await host.RequestAsync(seven, b);
        host.Advance(minutes: 1);
        await host.RequestAsync(host.Guest(8), host.AddSong("C"));

        // Quando quatro votam contra B, então ela espera
        await host.VoteAsync(request, -1, 3, 4, 5, 9);
        (await host.ScoresAsync()).Should().Be("A 0, C 0, B -4");

        // Quando a 12 também vota, então B sai, e a 7 vê por quê
        host.Advance(minutes: 1);
        (await host.VoteAsync(twelve, request, -1)).Error.Should().BeNull();
        (await host.ScoresAsync()).Should().Be("A 0, C 0");
        var finished = (await host.ListFinishedAsync(seven)).Should().ContainSingle().Subject;
        finished.Should().Be(new FinishedItem(request.RequestId, b, FinishReason.VotedOut, host.Now));
        (await host.ListVotesAsync(twelve)).Should().BeEmpty();
        (await host.VoteAsync(twelve, request, 0)).Error.Should().Be(QueueErrors.NotWaiting);

        // E ela pede B de novo, sem os votos de antes
        await host.RequestAsync(seven, b);
        (await host.ScoresAsync()).Should().Be("A 0, C 0, B 0");

        // E o resumo conta a que saiu só nos pedidos
        var summary = await host.SummaryAsync(new DateOnly(2030, 1, 1));
        summary.Requests.Should().Be(4);
        (summary.RemovedByVenue, summary.Skipped, summary.Failed, summary.Played).Should().Be((0, 0, 0, 0));
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task Tirar_o_voto_a_favor_tambem_pode_tirar_o_pedido()
    {
        await using var host = new QueueHost(db);
        host.SetRules(host.Rock, QueueHost.Rules with { VotesToRemove = 2 });
        var first = await host.RequestAsync(host.Guest(7), host.AddSong("Dois contra"));
        host.Advance(minutes: 1);
        var second = await host.RequestAsync(host.Guest(8), host.AddSong("Dois contra e um a favor"));

        // Com limite 2, sai no segundo contra
        await host.VoteAsync(first, -1, 3);
        (await host.ScoresAsync()).Should().Be("Dois contra e um a favor 0, Dois contra -1");
        await host.VoteAsync(first, -1, 4);
        (await host.ScoresAsync()).Should().Be("Dois contra e um a favor 0");

        // E o voto a favor segura a outra, até quem o deu o tirar
        await host.VoteAsync(second, 1, 9);
        await host.VoteAsync(second, -1, 3, 4);
        (await host.ScoresAsync()).Should().Be("Dois contra e um a favor -1");
        await host.VoteAsync(second, 0, 9);
        (await host.GetAsync()).Next.Should().BeEmpty();
        (await host.ListFinishedAsync(host.Guest(8))).Should().ContainSingle().Which.Reason.Should().Be(FinishReason.VotedOut);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task Com_limite_0_ninguem_sai()
    {
        await using var host = new QueueHost(db);
        host.SetRules(host.Rock, QueueHost.Rules with { VotesToRemove = 0 });
        var request = await host.RequestAsync(host.Guest(7), host.AddSong("Odiada"));

        await host.VoteAsync(request, -1, 1, 2, 3, 4, 5, 6, 8);
        (await host.ScoresAsync()).Should().Be("Odiada -7");

        // Nem quando um voto é tirado e o saldo passa por 0 de volta para baixo
        await host.VoteAsync(request, 1, 1, 2, 3, 4, 5, 6, 8);
        await host.VoteAsync(request, 0, 1, 2, 3, 4, 5, 6, 8);
        await host.VoteAsync(request, -1, 1);
        (await host.ScoresAsync()).Should().Be("Odiada -1");
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task Mudar_o_limite_nao_tira_ninguem_ate_um_voto_baixar_o_saldo()
    {
        // Dado um pedido com -4 no limite 5
        await using var host = new QueueHost(db);
        var request = await host.RequestAsync(host.Guest(7), host.AddSong("Por um fio"));
        await host.VoteAsync(request, -1, 3, 4, 5, 9);

        // Quando o limite passa para 3, então o pedido fica: nem repetir um voto contra nem votar a favor o tira
        host.SetRules(host.Rock, QueueHost.Rules with { VotesToRemove = 3 });
        (await host.ScoresAsync()).Should().Be("Por um fio -4");
        await host.VoteAsync(request, -1, 3);
        (await host.ScoresAsync()).Should().Be("Por um fio -4");
        await host.VoteAsync(request, 1, 10);
        (await host.ScoresAsync()).Should().Be("Por um fio -3");

        // E o próximo contra tira
        await host.VoteAsync(request, -1, 11);
        (await host.GetAsync()).Next.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task A_equipe_ve_so_os_cinco_ultimos_que_sairam_depois_dos_que_esperam()
    {
        // Dado um pedido com um voto contra e, com o limite 1, seis que saem, um por minuto
        await using var host = new QueueHost(db);
        var waiting = await host.RequestAsync(host.Guest(7), host.AddSong("Espera"));
        await host.VoteAsync(waiting, -1, 3);
        host.SetRules(host.Rock, QueueHost.Rules with { VotesToRemove = 1 });
        List<VotesAgainst> gone = [];
        foreach (var comanda in Enumerable.Range(20, 6))
        {
            var request = await host.RequestAsync(host.Guest(comanda), host.AddSong($"Da {comanda}"));
            host.Advance(minutes: 1);
            await host.VoteAsync(request, -1, 3);
            gone.Add(new VotesAgainst(request.RequestId, $"Da {comanda}", comanda, VotedOut: true, [3]));
        }

        // Então a lista traz o que espera e, dos que saíram, os cinco últimos, o mais novo primeiro
        VotesAgainst[] expected =
            [new(waiting.RequestId, "Espera", 7, VotedOut: false, [3]), .. gone.Skip(1).Reverse()];
        (await host.ListVotesAgainstAsync()).Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());

        // E, na noite seguinte, nada disso aparece
        host.MoveTo("20:00", day: 2);
        (await host.ListVotesAgainstAsync()).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-03")]
    public async Task Encerrar_a_que_toca_como_saida_pelos_votos_e_erro_de_programacao()
    {
        await using var host = new QueueHost(db);
        await host.RequestAsync(host.Guest(7), host.AddSong("Tocando"));
        var playing = await host.StartAsync();

        var finish = () => host.FinishAsync(playing!.RequestId, FinishReason.VotedOut);

        await finish.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await host.GetAsync()).Now.Should().Be(playing);
    }
}
