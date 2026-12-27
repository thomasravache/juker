using System.Globalization;
using AwesomeAssertions;
using Juker.IntegrationTests.Web.Guest;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

/// <summary>O que se pediu e o que tocou numa noite (SPEC-0039, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class NightSummaryTests(PostgresFixture db)
{
    private static readonly DateOnly FirstNight = new(2030, 1, 1);
    private static readonly DateOnly SecondNight = new(2030, 1, 2);

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-01")]
    public async Task A_noite_de_exemplo_da_todos_os_numeros_do_exemplo()
    {
        await using var site = await GuestSite.OpenAsync(db);
        var night = await ExampleNight.PlayAsync(site);

        // Às 20:17:00, "Pense em Mim" toca: ainda não está em Tocadas, e o silêncio antes dela já conta
        var playing = await night.SummaryAsync(night: null);
        playing.Played.Should().Be(1);
        playing.Requests.Should().Be(6);
        playing.LongestSilence.Should().Be(new TimeSpan(0, 2, 40));
        playing.TotalSilence.Should().Be(new TimeSpan(0, 2, 55));

        // Às 20:20:00, com ela no fim, os três módulos dão o exemplo inteiro
        await night.FinishAsync();
        var expected = new NightSummary
        {
            Night = ExampleNight.Night,
            FirstNight = new DateOnly(2029, 12, 3),
            LastNight = ExampleNight.Night,
            ComandasRequesting = 2,
            Requests = 6,
            Played = 2,
            Skipped = 1,
            RemovedByVenue = 1,
            Failed = 1,
            HouseSongs = 2,
            LongestSilence = new TimeSpan(0, 2, 40),
            TotalSilence = new TimeSpan(0, 2, 55),
            StalledTime = TimeSpan.Zero,
            TopSongs =
            [
                new RequestedSong("Evidências", "Chitãozinho & Xororó", 2),
                new RequestedSong("Boate Azul", "Bruno & Marrone", 1),
                new RequestedSong("Fio de Cabelo", "Chitãozinho & Xororó", 1),
                new RequestedSong("Telefone Mudo", "Trio Parada Dura", 1),
                new RequestedSong("Pense em Mim", "Leandro & Leonardo", 1),
            ],
        };
        (await night.SummaryAsync(night: null)).Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
        (await night.SummaryAsync(ExampleNight.Night)).Should().BeEquivalentTo(expected, options => options.WithStrictOrdering());
        (await night.CountComandasAsync()).Should().Be(3);
        (await night.MissesAsync()).Should().Equal(new SearchMiss("legiao urbana", 2), new SearchMiss("raca negra karaoke", 1));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task Cada_musica_fica_na_noite_em_que_comecou()
    {
        // Dado uma da casa que atravessa a virada, outra na noite nova e uma de 4 min que só acaba 42 min depois
        await using var host = new QueueHost(db);
        var (crossing, second, stalled) = (host.AddSong("Atravessa", "4:00"), host.AddSong("Segunda", "3:00"), host.AddSong("Parada", "4:00"));
        host.SetHousePlaylist(host.Rock, crossing, second, stalled);
        await PlayAsync(host, crossing, "05:58", "06:02");
        await PlayAsync(host, second, "06:05", "06:08");
        await PlayAsync(host, stalled, "06:08", "06:50");

        // Então a primeira noite tem uma música, e a segunda tem duas e 38 min parados
        var before = await host.SummaryAsync(FirstNight);
        before.HouseSongs.Should().Be(1);
        before.StalledTime.Should().Be(TimeSpan.Zero);
        var after = await host.SummaryAsync(SecondNight);
        after.HouseSongs.Should().Be(2);
        after.StalledTime.Should().Be(TimeSpan.FromMinutes(38));

        // E nenhuma tem silêncio, nem pedido, porque a casa não pede
        foreach (var summary in new[] { before, after })
        {
            summary.LongestSilence.Should().Be(TimeSpan.Zero);
            summary.TotalSilence.Should().Be(TimeSpan.Zero);
            summary.Requests.Should().Be(0);
            summary.Played.Should().Be(0);
            summary.TopSongs.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task Das_11_musicas_pedidas_uma_vez_vem_as_10_primeiras_e_a_virada_nao_apaga_nada()
    {
        // Dado 11 músicas pedidas por quatro comandas na segunda noite, uma por minuto, e nenhuma tocada
        await using var host = new QueueHost(db);
        host.MoveTo("20:00", day: 2);
        MediaItem[] songs = [.. Enumerable.Range(1, 11).Select(number => host.AddSong(string.Create(CultureInfo.InvariantCulture, $"Canção {number:D2}")))];
        for (var index = 0; index < songs.Length; index++)
        {
            // Da última para a primeira, para a ordem alfabética não servir
            await host.RequestAsync(host.Guest(comanda: 1 + (index % 4)), songs[^(index + 1)]);
            host.Advance(1);
        }

        // Então vêm as 10 pedidas primeiro, nessa ordem
        var summary = await host.SummaryAsync(SecondNight);
        summary.TopSongs.Should().Equal(songs.Reverse().Take(10).Select(song => new RequestedSong(song.Title, song.Artist, 1)));
        summary.Requests.Should().Be(11);
        summary.ComandasRequesting.Should().Be(4);

        // E na noite seguinte, quando eles já saíram da fila, a conta é a mesma, só neste bar e só naquela noite
        host.MoveTo("20:00", day: 3);
        (await host.GetAsync()).Next.Should().BeEmpty();
        var later = await host.SummaryAsync(SecondNight);
        later.Requests.Should().Be(11);
        later.TopSongs.Should().Equal(summary.TopSongs);
        (await host.SummaryAsync(night: null)).Requests.Should().Be(0);
        (await host.SummaryAsync(SecondNight, host.Samba)).Requests.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task A_musica_que_mudou_de_titulo_e_uma_so_com_o_titulo_do_pedido_mais_novo()
    {
        await using var host = new QueueHost(db);
        var old = host.AddSong("Evidências");
        var other = host.AddSong("Boate Azul");
        await RequestAndRemoveAsync(old);
        await RequestAndRemoveAsync(other);
        host.Catalog.Add(old with { Title = "Evidências (Ao Vivo)", Artist = "Dupla ao vivo" });
        await RequestAndRemoveAsync(old);

        (await host.SummaryAsync(FirstNight)).TopSongs.Should()
            .Equal(new RequestedSong("Evidências (Ao Vivo)", "Dupla ao vivo", 2), new RequestedSong(other.Title, other.Artist, 1));

        async Task RequestAndRemoveAsync(MediaItem song)
        {
            var guest = host.Guest(comanda: 12);
            (await host.RemoveOwnAsync(guest, (await host.RequestAsync(guest, song)).RequestId)).Error.Should().BeNull();
            host.Advance(1);
        }
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task A_noite_fora_da_faixa_vem_zerada_mesmo_antes_da_limpeza()
    {
        await using var host = new QueueHost(db);
        host.MoveTo("20:00", day: 1);
        await host.RequestAsync(host.Guest(comanda: 12), host.AddSong("Evidências"));

        // Com 29 noites, ainda dá para ver
        host.MoveTo("20:00", day: 30);
        (await host.SummaryAsync(FirstNight)).Requests.Should().Be(1);

        // Com 30, não, e a que ainda não chegou também vem zerada
        host.MoveTo("19:00", day: 31);
        (await host.SummaryAsync(FirstNight)).Requests.Should().Be(0);
        (await host.SummaryAsync(new DateOnly(2030, 2, 1))).Requests.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task A_da_casa_so_conta_em_Da_casa_e_nem_a_que_falhou_nem_a_que_toca_agora()
    {
        // Dado quatro da casa: uma que falhou, uma pulada, uma que foi até o fim e uma que toca agora
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("Falhou", "Pulada", "Inteira", "Tocando");
        host.SetHousePlaylist(host.Rock, songs);
        FinishReason[] endings = [FinishReason.Failed, FinishReason.Skipped, FinishReason.Played];
        foreach (var (song, ending) in songs.Zip(endings))
        {
            await host.StartAsync(song);
            host.Advance(1);
            await host.FinishNowAsync(ending);
        }

        await host.StartAsync(songs[^1]);
        host.Advance(1);

        // Então só a pulada e a inteira contam, e nenhuma aparece nas linhas dos pedidos
        var summary = await host.SummaryAsync(FirstNight);
        summary.HouseSongs.Should().Be(2);
        summary.Played.Should().Be(0);
        summary.Skipped.Should().Be(0);
        summary.Failed.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-02")]
    public async Task O_silencio_segue_a_ordem_em_que_as_musicas_comecaram_e_nao_a_dos_pedidos()
    {
        // Dado a 7, que pede a A e a B, e a 12, que pede a C depois
        await using var host = new QueueHost(db);
        var songs = host.AddSongs("A", "B", "C");
        var seven = host.Guest(comanda: 7);
        await host.RequestAsync(seven, songs[0]);
        await host.RequestAsync(seven, songs[1]);
        await host.RequestAsync(host.Guest(comanda: 12), songs[2]);

        // Quando a fila justa toca A, C e B, com 1 min de silêncio depois da primeira e 2 min depois da segunda
        await PlayForThreeMinutesAsync(songs[0]);
        host.Advance(1);
        await PlayForThreeMinutesAsync(songs[2]);
        host.Advance(2);
        await PlayForThreeMinutesAsync(songs[1]);

        // Então são esses dois os silêncios
        var summary = await host.SummaryAsync(FirstNight);
        summary.LongestSilence.Should().Be(TimeSpan.FromMinutes(2));
        summary.TotalSilence.Should().Be(TimeSpan.FromMinutes(3));

        async Task PlayForThreeMinutesAsync(MediaItem song)
        {
            await host.StartAsync(song);
            host.Advance(3);
            await host.FinishNowAsync();
        }
    }

    /// <summary>A da casa começa e acaba nestas horas de 2 de janeiro.</summary>
    private static async Task PlayAsync(QueueHost host, MediaItem song, string start, string end)
    {
        host.MoveTo(start, day: 2);
        await host.StartAsync(song);
        host.MoveTo(end, day: 2);
        await host.FinishNowAsync();
    }
}
