using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>Os votos somem do banco com o pedido, e a pedido de quem votou (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VoteCleanupTests(PostgresFixture db)
{
    // Números que não aparecem em mais nada: é por eles que se acha a linha do voto.
    private const int Fan = 279;
    private const int Critic = 273;

    private static readonly DateOnly RecentNight = new(2030, 1, 3);

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-06")]
    public async Task Os_votos_saem_na_limpeza_com_o_pedido_e_no_forget_de_quem_votou()
    {
        // Dado um pedido da 7 no dia 1º e outro no dia 3, cada um com um voto a favor e um contra
        await using var host = new QueueHost(db);
        host.MoveTo("20:00");
        var old = await RequestWithVotesAsync(host, "Antiga");
        host.MoveTo("20:00", day: 3);
        var recent = await RequestWithVotesAsync(host, "Recente");
        foreach (var request in new[] { old, recent })
        {
            (await CountVotesAsync(host, request, Fan)).Should().Be(1);
            (await CountVotesAsync(host, request, Critic)).Should().Be(1);
        }

        // Quando a limpeza roda duas vezes, 31 dias depois do primeiro e 29 depois do segundo
        var kept = await RowsOfAsync(host, recent);
        host.Factory.Time.Advance(TimeSpan.FromDays(29));
        await host.Factory.RunDailyJobsAsync();
        await host.Factory.RunDailyJobsAsync();

        // Então do primeiro não sobra nada, e o segundo continua com os votos
        (await RowsOfAsync(host, old)).Should().BeEmpty();
        (await RowsOfAsync(host, recent)).Should().BeEquivalentTo(kept);

        // Quando a comanda que votou a favor pede para apagar, então sai só o voto dela, e o número conta só pedidos
        (await host.ForgetAsync(RecentNight, Fan)).Should().Be(0);
        (await CountVotesAsync(host, recent, Fan)).Should().Be(0);
        (await CountVotesAsync(host, recent, Critic)).Should().Be(1);
        (await RowsOfAsync(host, recent)).Should().BeSubsetOf(kept).And.HaveCount(kept.Count - 1);

        // E, quando é a 7, os votos no pedido dela vão junto
        (await host.ForgetAsync(RecentNight, 7)).Should().Be(1);
        (await RowsOfAsync(host, recent)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-06")]
    public async Task Esquecer_a_comanda_apaga_so_os_votos_daquela_noite_daquele_bar()
    {
        // Dado a mesma comanda votando em duas noites, e no outro bar
        await using var host = new QueueHost(db);
        host.MoveTo("20:00");
        var first = await RequestWithVotesAsync(host, "Primeira noite");
        var elsewhere = await host.RequestAsync(host.Guest(7, host.Samba), host.AddSong("Do samba"));
        (await host.VoteAsync(host.Guest(Fan, host.Samba), elsewhere, 1)).Error.Should().BeNull();
        host.MoveTo("20:00", day: 2);
        var second = await RequestWithVotesAsync(host, "Segunda noite");

        // Quando ela pede para apagar a primeira
        (await host.ForgetAsync(new DateOnly(2030, 1, 1), Fan)).Should().Be(0);

        // Então os outros votos dela ficam
        (await CountVotesAsync(host, first, Fan)).Should().Be(0);
        (await CountVotesAsync(host, second, Fan)).Should().Be(1);
        (await CountVotesAsync(host, elsewhere, Fan)).Should().Be(1);
        (await host.ScoresAsync()).Should().Be("Segunda noite 0");
        (await host.ScoresAsync(host.Samba)).Should().BeEmpty("a noite dele também virou");
    }

    private static async Task<QueueItem> RequestWithVotesAsync(QueueHost host, string title)
    {
        var request = await host.RequestAsync(host.Guest(7), host.AddSong(title));
        await host.VoteAsync(request, 1, Fan);
        await host.VoteAsync(request, -1, Critic);
        return request;
    }

    // As linhas de qualquer tabela que citam este pedido: a dele e as dos votos.
    private static async Task<List<string>> RowsOfAsync(QueueHost host, QueueItem request) =>
    [
        .. (await DatabaseRows.ReadAsync(host.Factory))
            .Select(row => row.Text)
            .Where(row => row.Contains($"{request.RequestId}", StringComparison.OrdinalIgnoreCase)),
    ];

    // O voto cita o pedido e, num campo só dela, o número da comanda.
    private static async Task<int> CountVotesAsync(QueueHost host, QueueItem request, int comanda) =>
        (await RowsOfAsync(host, request)).Count(row => Regex.IsMatch(row, $@"(?<![\w:.-]){comanda}(?![\w:.-])", RegexOptions.None, Regex.InfiniteMatchTimeout));
}
