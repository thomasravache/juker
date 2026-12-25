using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class VenueSeparationTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-14")]
    public async Task Gerente_de_um_bar_nao_tira_o_pedido_do_outro()
    {
        // Dado a 12 nos dois bares, do mesmo aparelho e com a mesma música
        await using var host = new QueueHost(db);
        var song = host.AddSong("Dos dois");
        var inRock = host.Guest(12);
        var inSamba = inRock with { Venue = host.Samba };
        var request = await host.RequestAsync(inRock, song);
        var other = await host.RequestAsync(inSamba, song);
        other.RequestId.Should().NotBe(request.RequestId);

        // Quando o código do Bar do Rock é usado no Bar do Samba, então ele não existe lá e o pedido fica
        (await host.RemoveAsync(request.RequestId, host.Samba)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.RemoveOwnAsync(inSamba, request.RequestId)).Error.Should().Be(QueueErrors.RequestNotFound);
        (await host.GetAsync()).Next.Should().Equal(request);
        (await host.GetAsync(host.Samba)).Next.Should().Equal(other);

        // E o gerente do bar certo consegue, sem mexer no outro
        (await host.RemoveAsync(request.RequestId)).IsSuccess.Should().BeTrue();
        (await host.GetAsync()).Next.Should().BeEmpty();
        (await host.GetAsync(host.Samba)).Next.Should().Equal(other);
        (await host.ListFinishedAsync(inSamba)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-14")]
    public async Task Nenhuma_operacao_num_bar_muda_ou_mostra_o_outro()
    {
        // Dado, no Bar do Samba, a 12 com uma tocada, uma tocando e uma esperando, e a 40 bloqueada
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("Tocada", "Tocando", "Esperando");
        var inSamba = host.Guest(12, host.Samba);
        var inRock = inSamba with { Venue = host.Rock };
        await host.RequestAsync(inSamba, songs[0]);
        await host.StartAsync(songs[0], venue: host.Samba);
        await host.FinishNowAsync(venue: host.Samba);
        await host.RequestAsync(inSamba, songs[1]);
        var playing = await host.StartAsync(songs[1], venue: host.Samba);
        await host.RequestAsync(inSamba, songs[2]);
        await host.BlockAsync(40, host.Samba);
        var samba = await host.GetAsync(host.Samba);
        var finished = await host.ListFinishedAsync(inSamba);
        finished.Should().ContainSingle();

        // Então o Bar do Rock está vazio, e nenhuma das três músicas é recusada lá
        var rock = await host.GetAsync();
        rock.Now.Should().BeNull();
        rock.Next.Should().BeEmpty();
        (await host.ListFinishedAsync(inRock)).Should().BeEmpty();
        (await host.ListBlockedAsync()).Should().BeEmpty();
        (await host.IsBlockedAsync(40)).Should().BeFalse();
        foreach (var song in songs)
        {
            await host.RequestAsync(inRock, song);
        }

        // Quando o Bar do Rock usa todas as operações
        (await host.FinishAsync(playing.RequestId)).Should().BeFalse();
        await host.StartAsync(songs[0]);
        await host.UnblockAsync(40);
        await host.SetAcceptingAsync(false);
        await host.ClearAsync();
        (await host.BlockAsync(12)).IsSuccess.Should().BeTrue();

        // Então o Bar do Samba continua igual, e a 12 ainda pede lá
        await host.ShouldBeAsync(samba, host.Samba);
        (await host.ListFinishedAsync(inSamba)).Should().Equal(finished);
        (await host.ListBlockedAsync(host.Samba)).Should().Equal(40);
        await host.RequestAsync(inSamba, host.AddSong("Mais uma"));
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-14")]
    public async Task A_vez_das_comandas_e_da_playlist_da_casa_e_de_cada_bar()
    {
        // Dado que no Bar do Samba a 5 já tocou, e a casa já tocou A
        await using var host = new QueueHost(db);
        var (a, b) = (host.AddSong("A"), host.AddSong("B"));
        host.SetHousePlaylist(host.Rock, a, b);
        host.SetHousePlaylist(host.Samba, a, b);
        await host.StartAsync(a, venue: host.Samba);
        await host.FinishNowAsync(venue: host.Samba);
        var first = host.AddSong("Primeira da 5");
        await host.RequestAsync(host.Guest(5, host.Samba), first);
        await host.StartAsync(first, venue: host.Samba);

        // Então no Bar do Rock a 5, que pede antes da 6, é a primeira, e a casa começa por A
        host.Advance(minutes: 1);
        await host.RequestAsync(host.Guest(5), host.AddSong("Da 5"));
        host.Advance(minutes: 1);
        await host.RequestAsync(host.Guest(6), host.AddSong("Da 6"));
        (await host.GetAsync()).Next.Select(item => item.Comanda).Should().Equal(5, 6);
        await host.StartAsync(a, houseFirst: true);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-14")]
    public async Task Mudar_o_catalogo_nao_muda_quem_ja_esta_na_fila()
    {
        // Dado um pedido esperando
        await using var host = new QueueHost(db);
        var song = host.AddSong("Título antigo");
        var twelve = host.Guest(12);
        var request = await host.RequestAsync(twelve, song);

        // Quando o catálogo troca os dados da música e a marca como não tocável
        host.Catalog.Add(song with
        {
            Title = "Título novo",
            Artist = "Outro artista",
            Duration = TimeSpan.FromMinutes(20),
            Thumbnail = null,
            Playable = false,
        });

        // Então a fila mostra os dados do pedido, e ele ainda começa
        (await host.GetAsync()).Next.Should().Equal(request);
        ShouldShowOld((await host.StartAsync())!.Media);
        await host.FinishNowAsync();
        ShouldShowOld((await host.ListFinishedAsync(twelve)).Should().ContainSingle().Subject.Media);

        void ShouldShowOld(MediaItem shown) =>
            (shown with { Playable = true }).Should().Be(song);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-14")]
    public async Task Reiniciar_o_Juker_nao_muda_a_fila()
    {
        // Dado uma música tocando, uma esperando, uma acabada, a 40 bloqueada e os pedidos pausados
        await using var before = new QueueHost(db);
        var songs = before.AddSongs("Tocada", "Tocando", "Esperando");
        var twelve = before.Guest(12);
        foreach (var song in songs)
        {
            await before.RequestAsync(twelve, song);
        }

        await before.StartAsync(songs[0]);
        await before.FinishNowAsync();
        await before.StartAsync(songs[1]);
        await before.BlockAsync(40);
        await before.SetAcceptingAsync(false);
        var queue = await before.GetAsync();
        var finished = await before.ListFinishedAsync(twelve);

        // Quando outro Juker sobe no mesmo banco, com o catálogo vazio, então tudo continua
        await using var after = new QueueHost(db, before.ConnectionString);
        after.SetRules(before.Rock, QueueHost.Rules);
        await after.ShouldBeAsync(queue, before.Rock);
        (await after.ListFinishedAsync(twelve)).Should().Equal(finished);
        (await after.ListBlockedAsync(before.Rock)).Should().Equal(40);
        (await after.FinishAsync(queue.Now!.RequestId, FinishReason.Played, before.Rock)).Should().BeTrue();
        (await after.StartAsync(venue: before.Rock))!.Media.Should().Be(songs[2]);
    }
}
