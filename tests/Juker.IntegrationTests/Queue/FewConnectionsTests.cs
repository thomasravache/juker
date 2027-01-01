using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>
/// O Juker inteiro com menos conexões que pedidos ao mesmo tempo. Só com módulos de verdade: um dublê não usa conexão nenhuma.
/// </summary>
[Trait("Category", "Integration")]
public sealed class FewConnectionsTests(PostgresFixture db)
{
    private const int Connections = 3;
    private const int Comandas = 20;

    // Quem não consegue uma conexão desiste depois disto, em segundos.
    private const int ConnectionTimeout = 5;

    [Fact]
    [Trait("Spec", "SPEC-0058:CH-01")]
    public async Task Vinte_comandas_pedem_juntas_com_so_3_conexoes_e_os_20_pedidos_entram_na_fila()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = new NpgsqlConnectionStringBuilder(await db.CreateDatabaseAsync())
        {
            MaxPoolSize = Connections,
            Timeout = ConnectionTimeout,
        }.ConnectionString;
        try
        {
            // Dado o Juker com 3 conexões, e 20 comandas que já escolheram músicas diferentes
            await using var site = await GuestSite.OpenAsync(db, factory => factory.UseSetting("ConnectionStrings:juker", connectionString));
            string[] titles = [.. Enumerable.Range(1, Comandas).Select(number => string.Create(CultureInfo.InvariantCulture, $"Música {number:D2}"))];
            await site.AddSongsAsync(titles);
            var requests = new List<(GuestIdentity Guest, Guid MediaId)>();
            foreach (var title in titles)
            {
                requests.Add((await site.GuestAsync(requests.Count + 1, Guid.NewGuid()), (await site.SongAsync(title)).MediaId));
            }

            // Quando as 20 pedem no mesmo instante
            var together = new Rendezvous(Comandas);
            var results = await Task.WhenAll(requests.Select(request => Task.Run(
                () => site.CallAsync(async (IQueueModule queue, CancellationToken token) =>
                {
                    await together.ArriveAsync(token);
                    return await queue.AddAsync(request.Guest, request.MediaId, token);
                }),
                ct)));

            // Então as 20 são aceitas e esperam na fila
            results.Should().AllSatisfy(result => result.Error.Should().BeNull());
            (await site.WaitingAsync()).Should().Equal(titles);
        }
        finally
        {
            await PostgresFixture.DropDatabaseAsync(connectionString);
        }
    }
}
