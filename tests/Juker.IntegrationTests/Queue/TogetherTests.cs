using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>
/// Operações que chegam juntas no mesmo bar. Cada rodada usa um bar que nunca gravou nada: uma corrida só poderia dar certo por
/// sorte, e a primeira escrita não tem linha nenhuma para travar.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TogetherTests(PostgresFixture db)
{
    private const int Rounds = 5;

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Quarenta_pedidos_da_mesma_comanda_dao_tres_aceitos()
    {
        await using var host = new QueueHost(db);
        var songs = Enumerable.Range(1, 40).Select(number => host.AddSong($"Música {number}")).ToList();

        for (var round = 1; round <= Rounds; round++)
        {
            // Na segunda vez, o bar já gravou e a fila foi esvaziada
            var venue = host.AddVenue();
            for (var time = 1; time <= 2; time++)
            {
                var results = await host.TogetherAsync<Result<QueueItem>>(
                    [.. songs.Select(song => Add(host.Guest(12, venue), song.MediaId))]);

                var accepted = results.Where(result => result.IsSuccess).Select(result => result.Value).ToList();
                accepted.Select(item => item.Position).Should().BeEquivalentTo([1, 2, 3], "rodada {0}", round);
                results.Where(result => result.IsFailure).Should().HaveCount(37)
                    .And.AllSatisfy(result => result.Error.Should().Be(QueueErrors.ComandaLimit("3 músicas")));
                (await host.GetAsync(venue)).Next.Should().Equal(accepted.OrderBy(item => item.Position));
                await host.ClearAsync(venue);
            }
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Dez_comandas_com_a_mesma_musica_dao_um_aceito()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Disputada");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var results = await host.TogetherAsync<Result<QueueItem>>(
                [.. Enumerable.Range(1, 10).Select(comanda => Add(host.Guest(comanda, venue), song.MediaId))]);

            var accepted = results.Should().ContainSingle(result => result.IsSuccess, "rodada {0}", round).Subject.Value;
            results.Where(result => result.IsFailure).Should().HaveCount(9)
                .And.AllSatisfy(result => result.Error.Should().Be(QueueErrors.RequestedByOther));
            (await host.GetAsync(venue)).Next.Should().Equal(accepted);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task O_mesmo_pedido_repetido_ao_mesmo_tempo_entra_uma_vez_so()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Dois toques");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var guest = host.Guest(12, venue);
            var results = await host.TogetherAsync<Result<QueueItem>>([.. Enumerable.Repeat(Add(guest, song.MediaId), 10)]);

            results.Should().AllSatisfy(result => result.Error.Should().BeNull());
            var request = results.Select(result => result.Value).Distinct().Should().ContainSingle("rodada {0}", round).Subject;
            (await host.GetAsync(venue)).Next.Should().Equal(request);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Dois_comecos_juntos_comecam_uma_musica_so(bool houseFirst)
    {
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));

        for (var round = 1; round <= Rounds; round++)
        {
            // Só com a playlist da casa, começar é a primeira escrita do bar; no outro caso, há dois pedidos
            var venue = host.AddVenue();
            if (houseFirst)
            {
                host.SetHousePlaylist(venue, a, b);
            }
            else
            {
                await host.RequestAsync(host.Guest(12, venue), a);
                await host.RequestAsync(host.Guest(7, venue), b);
            }

            Func<IQueueModule, IComandaBlocks, CancellationToken, Task<QueueItem?>> start = (queue, _, ct) => queue.StartAsync(venue, houseFirst, ct);
            var started = await host.TogetherAsync([start, start]);

            // Então as duas chamadas trazem a mesma, e a outra não começou
            started[0].Should().NotBeNull();
            started[1].Should().Be(started[0], "rodada {0}", round);
            started[0]!.Media.Should().Be(a);
            var queue = await host.GetAsync(venue);
            queue.Now.Should().Be(started[0]);
            queue.Next.Should().HaveCount(houseFirst ? 0 : 1);

            // E dois fins juntos: um encerra e o outro não acha nada
            Func<IQueueModule, IComandaBlocks, CancellationToken, Task<bool>> finish = (queue, _, ct) =>
                queue.FinishAsync(venue, started[0]!.RequestId, FinishReason.Played, ct);
            (await host.TogetherAsync([finish, finish])).Should().BeEquivalentTo([true, false], "rodada {0}", round);
            await host.StartAsync(b, venue: venue);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Bloqueio_junto_com_vinte_pedidos_nao_deixa_nenhum_na_fila()
    {
        await using var host = new QueueHost(db);
        var songs = Enumerable.Range(1, 20).Select(number => host.AddSong($"Música {number}")).ToList();

        for (var round = 1; round <= Rounds; round++)
        {
            // Um bar sem limite: todo pedido que chega antes do bloqueio entra
            var venue = host.AddVenue();
            host.SetRules(venue, QueueHost.Rules with { MaxPendingPerComanda = 20 });
            var results = await host.TogetherAsync<Result>([Block(venue, 8), .. songs.Select(song => AddPlain(host.Guest(8, venue), song.MediaId))]);

            // Então o bloqueio deu certo, quem chegou depois dele foi recusado e quem chegou antes foi tirado
            results[0].Error.Should().BeNull("rodada {0}", round);
            results.Skip(1).Where(result => result.IsFailure).Should().AllSatisfy(result => result.Error.Should().Be(QueueErrors.ComandaBlocked));
            (await host.GetAsync(venue)).Next.Should().BeEmpty("rodada {0}", round);
            (await host.IsBlockedAsync(8, venue)).Should().BeTrue();
            (await host.ListFinishedAsync(host.Guest(8, venue))).Should().HaveCount(results.Skip(1).Count(result => result.IsSuccess))
                .And.AllSatisfy(item => item.Reason.Should().Be(FinishReason.Removed));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Pausas_e_bloqueios_repetidos_ao_mesmo_tempo_nao_falham()
    {
        await using var host = new QueueHost(db);

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result>> pause = async (queue, _, ct) =>
            {
                await queue.SetAcceptingRequestsAsync(venue, accepting: false, ct);
                return Result.Success();
            };
            var results = await host.TogetherAsync([.. Enumerable.Repeat(pause, 5), .. Enumerable.Repeat(Block(venue, 12), 5)]);

            results.Should().AllSatisfy(result => result.Error.Should().BeNull());
            (await host.GetAsync(venue)).AcceptingRequests.Should().BeFalse();
            (await host.ListBlockedAsync(venue)).Should().Equal(12);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Tirar_e_comecar_o_mesmo_pedido_juntos_da_um_dos_dois()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Disputada");

        for (var round = 1; round <= Rounds; round++)
        {
            var venue = host.AddVenue();
            var guest = host.Guest(12, venue);
            var request = await host.RequestAsync(guest, song);
            var results = await host.TogetherAsync<object?>(
            [
                async (queue, _, ct) => await queue.StartAsync(venue, houseFirst: false, ct),
                async (queue, _, ct) => await queue.RemoveOwnAsync(guest, request.RequestId, ct),
            ]);

            // Então ou ela começou e não sai mais, ou saiu e não havia o que começar
            var removed = results[1].Should().BeOfType<Result>().Subject;
            var now = (await host.GetAsync(venue)).Now;
            now.Should().Be((QueueItem?)results[0], "rodada {0}", round);
            if (removed.IsSuccess)
            {
                now.Should().BeNull("rodada {0}", round);
            }
            else
            {
                removed.Error.Should().Be(QueueErrors.NotWaiting);
                now!.RequestId.Should().Be(request.RequestId);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Bloqueio_junto_com_o_comeco_ou_o_fim_da_musica_da_comanda_nao_deixa_nada_dela(bool starting)
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Da 8");

        for (var round = 1; round <= Rounds; round++)
        {
            // Dado a música da 8 esperando ou já tocando
            var venue = host.AddVenue();
            var eight = host.Guest(8, venue);
            var request = await host.RequestAsync(eight, song);
            if (!starting)
            {
                await host.StartAsync(song, venue: venue);
            }

            // Quando ela começa, ou acaba, junto com o bloqueio
            var results = await host.TogetherAsync<object?>(
            [
                async (queue, _, ct) => starting
                    ? await queue.StartAsync(venue, houseFirst: false, ct)
                    : await queue.FinishAsync(venue, request.RequestId, FinishReason.Played, ct),
                async (_, blocks, ct) => await blocks.BlockAsync(venue, 8, ct),
            ]);

            // Então nada dela toca nem espera, e o motivo do fim é o de quem chegou primeiro
            results[1].Should().BeOfType<Result>().Which.IsSuccess.Should().BeTrue();
            var queue = await host.GetAsync(venue);
            queue.Now.Should().BeNull("rodada {0}", round);
            queue.Next.Should().BeEmpty("rodada {0}", round);
            var expected = results[0] switch
            {
                null => FinishReason.Removed,
                true => FinishReason.Played,
                _ => FinishReason.Skipped,
            };
            (await host.ListFinishedAsync(eight)).Should().ContainSingle().Which.Reason.Should().Be(expected, "rodada {0}", round);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task Quem_le_a_fila_enquanto_a_musica_comeca_ve_o_pedido_num_lugar_so()
    {
        const int Readers = 10;
        const int MaxReads = 1_000;
        await using var host = new QueueHost(db);
        var song = host.AddSong("Começando");

        for (var round = 1; round <= 4 * Rounds; round++)
        {
            // Dado um pedido esperando, quando ele começa enquanto dez leitores leem sem parar, até ele não esperar mais
            var venue = host.AddVenue();
            var request = await host.RequestAsync(host.Guest(12, venue), song);
            Func<IQueueModule, IComandaBlocks, CancellationToken, Task<List<QueueSnapshot>>> read = async (_, _, _) =>
            {
                var seen = new List<QueueSnapshot>();
                do
                {
                    seen.Add(await host.GetAsync(venue));
                }
                while (seen[^1].Next.Count > 0 && seen.Count < MaxReads);
                return seen;
            };
            Func<IQueueModule, IComandaBlocks, CancellationToken, Task<List<QueueSnapshot>>> start = async (queue, _, ct) =>
            {
                await queue.StartAsync(venue, houseFirst: false, ct);
                return [];
            };
            var snapshots = (await host.TogetherAsync([.. Enumerable.Repeat(read, Readers), start])).SelectMany(seen => seen);

            // Então cada leitura é de antes ou de depois do começo: o pedido espera ou toca, nunca os dois nem nenhum
            snapshots.Should().AllSatisfy(snapshot =>
                snapshot.Next.Select(item => item.RequestId).Concat(snapshot.Now is { } now ? [now.RequestId] : [])
                    .Should().Equal([request.RequestId], "rodada {0}", round));
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-12")]
    public async Task O_banco_recusa_uma_segunda_musica_tocando_no_mesmo_bar()
    {
        // Dado uma música tocando no Rock e nenhuma no Samba
        await using var host = new QueueHost(db);
        var song = host.AddSong("Tocando");
        await host.RequestAsync(host.Guest(12), song);
        var playing = await host.StartAsync(song);

        // Quando outra linha tocando é gravada direto no banco, então o Rock a recusa e o Samba a aceita
        var second = () => CopyRowAsync(host, playing.RequestId, host.Rock);
        (await second.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        await CopyRowAsync(host, playing.RequestId, host.Samba);
        (await host.GetAsync()).Now.Should().Be(playing);
        (await host.GetAsync(host.Samba)).Now!.Media.Should().Be(song);
    }

    // Grava, sem passar pelo módulo, uma cópia da linha do pedido com outro código, neste bar.
    private static async Task CopyRowAsync(QueueHost host, Guid requestId, VenueId venue)
    {
        await using var source = NpgsqlDataSource.Create(host.ConnectionString);
        await using var insert = source.CreateCommand(
            """
            INSERT INTO queue.requests OVERRIDING SYSTEM VALUE
            SELECT (jsonb_populate_record(request, jsonb_build_object('id', $2, 'venue_id', $3, 'sequence', request.sequence + 1000))).*
            FROM queue.requests AS request WHERE id = $1
            """);
        insert.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = requestId });
        insert.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = Guid.NewGuid() });
        insert.Parameters.Add(new NpgsqlParameter<Guid> { TypedValue = venue.Value });
        (await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken)).Should().Be(1);
    }

    private static Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result<QueueItem>>> Add(
        GuestIdentity guest, Guid mediaId) => (queue, _, ct) => queue.AddAsync(guest, mediaId, ct);

    private static Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result>> AddPlain(
        GuestIdentity guest, Guid mediaId) => async (queue, _, ct) => await queue.AddAsync(guest, mediaId, ct);

    private static Func<IQueueModule, IComandaBlocks, CancellationToken, Task<Result>> Block(VenueId venue, int comanda) =>
        (_, blocks, ct) => blocks.BlockAsync(venue, comanda, ct);
}
