using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class RepeatTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-04")]
    public async Task Repetir_o_pedido_da_comanda_devolve_o_mesmo_sem_gastar_vaga()
    {
        // Dado a 12 com A, B e C, pedidas no mesmo instante pelo primeiro aparelho
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C", "D");
        var (phone, otherPhone) = (host.Guest(12), host.Guest(12));
        var requests = new List<QueueItem>();
        foreach (var song in songs[..3])
        {
            requests.Add(await host.RequestAsync(phone, song));
        }

        requests.Select(request => request.Position).Should().Equal(1, 2, 3);

        // Quando o segundo aparelho pede B, então volta o pedido do primeiro, e a fila continua A, B e C
        (await host.RequestAsync(otherPhone, songs[1])).Should().Be(requests[1]);
        (await host.GetAsync()).Next.Should().Equal(requests);

        // E, quando A começa, a vaga abre
        await host.ShouldRefuseAsync(otherPhone, songs[3], QueueErrors.ComandaLimit("3 músicas"));
        await host.StartAsync(songs[0]);
        (await host.RequestAsync(otherPhone, songs[3])).Position.Should().Be(3);
        (await host.GetAsync()).Next.Select(item => item.Media.Title).Should().Equal("B", "C", "D");
    }

    [Theory]
    [InlineData(FinishReason.Played)]
    [InlineData(FinishReason.Skipped)]
    [Trait("Spec", "SPEC-0018:IT-05")]
    public async Task Musica_que_uma_comanda_ouviu_so_volta_uma_hora_depois_do_fim(FinishReason reason)
    {
        // Dado uma música da 12 que começou às 20:55 e acabou às 21:00
        await using var host = new QueueHost(db);
        var song = host.AddSong("Ouvida");
        await PlayAsync(host, song, "20:55", "21:00", reason);

        // Então às 21:59:59 ela é recusada, também para a própria 12, e às 22:00:00 é aceita
        await host.ShouldRefuseAsync(host.Guest(7), song, QueueErrors.RecentlyPlayed);
        host.MoveTo("21:59:59");
        await host.ShouldRefuseAsync(host.Guest(7), song, QueueErrors.RecentlyPlayed);
        await host.ShouldRefuseAsync(host.Guest(12), song, QueueErrors.RecentlyPlayed);
        host.MoveTo("22:00:00");
        await host.RequestAsync(host.Guest(7), song);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-05")]
    public async Task Musica_que_falhou_ou_saiu_sem_tocar_pode_ser_pedida_na_hora()
    {
        await using var host = new QueueHost(db);
        var (failed, left, removed) = (host.AddSong("Falhou"), host.AddSong("Saiu"), host.AddSong("Tirada"));
        await PlayAsync(host, failed, "20:55", "21:00", FinishReason.Failed);
        var twelve = host.Guest(12);
        (await host.RemoveOwnAsync(twelve, (await host.RequestAsync(twelve, left)).RequestId)).IsSuccess.Should().BeTrue();
        (await host.RemoveAsync((await host.RequestAsync(twelve, removed)).RequestId)).IsSuccess.Should().BeTrue();

        // Então a 7 pede as três no mesmo instante
        var seven = host.Guest(7);
        foreach (var song in new[] { failed, left, removed })
        {
            await host.RequestAsync(seven, song);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-05")]
    public async Task Musica_que_so_a_casa_tocou_nao_conta_nem_renova_a_janela()
    {
        // Dado uma música que só a casa tocou, então ela é aceita na hora
        await using var host = new QueueHost(db);
        var (house, both) = (host.AddSong("Só da casa"), host.AddSong("Dos dois"));
        foreach (var reason in new[] { FinishReason.Played, FinishReason.Skipped })
        {
            host.SetHousePlaylist(host.Rock, house);
            await host.StartAsync(house);
            await host.FinishNowAsync(reason);
        }

        var seven = host.Guest(7);
        (await host.RemoveOwnAsync(seven, (await host.RequestAsync(seven, house)).RequestId)).IsSuccess.Should().BeTrue();

        // Dado outra que a 12 ouviu até 21:00 e a casa tocou de novo até 21:35
        await PlayAsync(host, both, "20:55", "21:00", FinishReason.Played);
        host.SetHousePlaylist(host.Rock, both);
        host.MoveTo("21:30");
        await host.StartAsync(both);
        host.MoveTo("21:35");
        await host.FinishNowAsync();

        // Então a hora conta do fim da 12
        host.MoveTo("21:59");
        await host.ShouldRefuseAsync(seven, both, QueueErrors.RecentlyPlayed);
        host.MoveTo("22:00");
        await host.RequestAsync(seven, both);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-05")]
    public async Task Sem_janela_a_musica_volta_na_hora_e_a_janela_do_bar_e_a_que_vale()
    {
        await using var host = new QueueHost(db);
        var song = host.AddSong("Ouvida");
        await PlayAsync(host, song, "20:55", "21:00", FinishReason.Played);

        // Quando a janela é de 30 minutos, então às 21:29 ela é recusada
        host.SetRules(host.Rock, QueueHost.Rules with { RepeatWindow = TimeSpan.FromMinutes(30) });
        host.MoveTo("21:29");
        await host.ShouldRefuseAsync(host.Guest(7), song, QueueErrors.RecentlyPlayed);

        // E, com a janela em zero, ela volta no mesmo instante em que acaba
        host.SetRules(host.Rock, QueueHost.Rules with { RepeatWindow = TimeSpan.Zero });
        await PlayAsync(host, song, "21:40", "21:44", FinishReason.Played);
        await host.RequestAsync(host.Guest(7), song);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-05")]
    public async Task A_janela_de_repeticao_atravessa_a_virada_da_noite()
    {
        // Dado uma música que acabou às 05:30
        await using var host = new QueueHost(db);
        var song = host.AddSong("Ouvida");
        await PlayAsync(host, song, "05:25", "05:30", FinishReason.Played, day: 2);

        // Então às 06:15, já em outra noite, ela é recusada, e às 06:30 é aceita
        host.MoveTo("06:15", day: 2);
        await host.ShouldRefuseAsync(host.Guest(7), song, QueueErrors.RecentlyPlayed);
        host.MoveTo("06:30", day: 2);
        await host.RequestAsync(host.Guest(7), song);
    }

    // A comanda 12 pede a música, que começa e acaba nestas horas.
    private static async Task PlayAsync(
        QueueHost host, MediaItem song, string start, string end, FinishReason reason, int day = 1)
    {
        host.MoveTo(start, day);
        await host.RequestAsync(host.Guest(12), song);
        await host.StartAsync(song);
        host.MoveTo(end, day);
        await host.FinishNowAsync(reason);
    }
}
