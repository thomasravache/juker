using System.Globalization;
using AwesomeAssertions;
using Juker.Modules.Queue.Contracts;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Queue;

[Trait("Category", "Integration")]
public sealed class OrderTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0018:IT-01")]
    public async Task Pedidos_de_duas_comandas_se_alternam_com_a_posicao_e_a_espera_de_cada_um()
    {
        await using var host = new QueueHost(db);

        // Dado um bar novo, então nada toca, nada espera e ele aceita pedidos
        var empty = await host.GetAsync();
        empty.Now.Should().BeNull();
        empty.Next.Should().BeEmpty();
        empty.AcceptingRequests.Should().BeTrue();

        // Quando a 12 pede A, B e C e a 7 pede D
        var (twelve, seven) = (host.Guest(12), host.Guest(7));
        var (a, b, c, d) = (host.AddSong("A", "3:00"), host.AddSong("B", "4:00"), host.AddSong("C", "5:00"), host.AddSong("D", "2:30"));
        host.MoveTo("20:00");
        var first = await host.RequestAsync(twelve, a);
        host.MoveTo("20:01");
        await host.RequestAsync(twelve, b);
        host.MoveTo("20:02");
        await host.RequestAsync(twelve, c);
        host.MoveTo("20:05");
        var fourth = await host.RequestAsync(seven, d);

        // Então cada pedido volta com os dados da música, de quem pediu e o lugar dele
        first.Should().Be(new QueueItem
        {
            RequestId = first.RequestId,
            Media = a,
            Comanda = 12,
            DeviceId = twelve.DeviceId,
            RequestedAt = QueueHost.At(1, "20:00"),
            StartedAt = null,
            Position = 1,
            WaitAhead = TimeSpan.Zero,
        });
        fourth.Position.Should().Be(2);
        fourth.WaitAhead.Should().Be(new TimeSpan(0, 3, 0));

        // E a fila é A, D, B, C
        var waiting = await host.GetAsync();
        waiting.Now.Should().BeNull();
        waiting.Next.Select(Line).Should().Equal("1 A +0:00", "2 D +3:00", "3 B +5:30", "4 C +9:30");
        waiting.Next[0].Should().Be(first);
        waiting.Next[1].Should().Be(fourth);

        // Quando A começa, então ela não conta na espera de ninguém
        host.MoveTo("20:06");
        var started = await host.StartAsync(a);
        started.Should().Be(first with { StartedAt = QueueHost.At(1, "20:06"), Position = 0 });
        var playing = await host.GetAsync();
        playing.Now.Should().Be(started);
        playing.Next.Select(Line).Should().Equal("1 D +0:00", "2 B +2:30", "3 C +6:30");

        static string Line(QueueItem item) =>
            string.Create(CultureInfo.InvariantCulture, $"{item.Position} {item.Media.Title} +{item.WaitAhead:m\\:ss}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-02")]
    public async Task Quem_chega_as_23h_toca_primeiro_e_depois_entra_na_roda()
    {
        await using var host = new QueueHost(db);

        // Dado o exemplo 2: a 3, a 8 e a 12 já começaram uma, nesta ordem
        await AskAsync(host, 3, "22:39");
        await StartAtAsync(host, 3, "22:40");
        await AskAsync(host, 3, "22:41");
        await AskAsync(host, 3, "22:42");
        await AskAsync(host, 8, "22:44");
        await FinishAndStartAtAsync(host, FinishReason.Played, 8, "22:45");
        await AskAsync(host, 8, "22:46");
        await AskAsync(host, 12, "22:49");
        await FinishAndStartAtAsync(host, FinishReason.Played, 12, "22:50");
        await AskAsync(host, 12, "22:51");
        host.MoveTo("22:55");
        await host.FinishNowAsync();

        // Quando a 40 chega às 23:00 e pede três
        await AskAsync(host, 40, "23:00");
        await AskAsync(host, 40, "23:01");
        await AskAsync(host, 40, "23:02");

        // Então a lista e os começos são os da tabela
        await ShouldPlayAsync(host, "40 23:00", "3 22:41", "8 22:46", "12 22:51", "40 23:01", "3 22:42", "40 23:02");
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-02")]
    public async Task Falha_nao_conta_como_comeco_e_pulo_conta()
    {
        await using var host = new QueueHost(db);

        // Dado o exemplo 4: a da 2 tocou, a da 5 foi pulada e a da 9 falhou
        await AskAsync(host, 2, "20:49");
        await StartAtAsync(host, 2, "20:50");
        await AskAsync(host, 5, "20:59");
        await FinishAndStartAtAsync(host, FinishReason.Played, 5, "21:00");
        await AskAsync(host, 9, "21:04");
        await AskAsync(host, 2, "21:05");
        await AskAsync(host, 5, "21:06");
        await AskAsync(host, 9, "21:07");
        await AskAsync(host, 9, "21:08");
        await FinishAndStartAtAsync(host, FinishReason.Skipped, 9, "21:10");

        // Enquanto toca, a da 9 conta: ela vai para o fim da roda
        (await host.GetAsync()).Next.Select(Text).Should().Equal("2 21:05", "5 21:06", "9 21:07", "9 21:08");

        // Quando ela falha, então a 9 volta para a frente, e os começos são os da tabela
        host.MoveTo("21:11");
        await host.FinishNowAsync(FinishReason.Failed);
        await ShouldPlayAsync(host, "9 21:07", "2 21:05", "5 21:06", "9 21:08");
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-02")]
    public async Task Dois_comecos_no_mesmo_instante_valem_na_ordem_em_que_foram_gravados()
    {
        await using var host = new QueueHost(db);

        // Dado a 5, que já tocou, e a 6: cada uma pede duas, com o relógio parado e a 5 primeiro
        await AskAsync(host, 5, "20:57");
        await StartAtAsync(host, 5, "20:58");
        host.MoveTo("21:00");
        await host.FinishNowAsync();
        var (five, six) = (host.Guest(5), host.Guest(6));
        var songs = host.AddSongs("5 a", "6 a", "5 b", "6 b");
        await host.RequestAsync(five, songs[0]);
        await host.RequestAsync(six, songs[1]);
        await host.RequestAsync(five, songs[2]);
        await host.RequestAsync(six, songs[3]);

        // Quando a da 6 e a da 5 começam, uma depois da outra, no mesmo instante
        await host.StartAsync(songs[1]);
        await host.FinishNowAsync();
        await host.StartAsync(songs[0]);
        await host.FinishNowAsync();

        // Então a próxima é da 6, que começou antes, e não da 5, que pediu antes
        (await host.GetAsync()).Next.Select(item => item.Media.Title).Should().Equal("6 b", "5 b");
        await host.StartAsync(songs[3]);
    }

    [Fact]
    [Trait("Spec", "SPEC-0018:IT-02")]
    public async Task Musica_da_casa_e_pedido_tirado_nao_mudam_a_vez_de_ninguem()
    {
        await using var host = new QueueHost(db);
        var house = host.AddSong("Da casa");
        host.SetHousePlaylist(host.Rock, house);

        // Dado que a 5 tocou antes da 6, e as duas esperam de novo
        await AskAsync(host, 5, "20:00");
        await StartAtAsync(host, 5, "20:01");
        await AskAsync(host, 6, "20:02");
        await FinishAndStartAtAsync(host, FinishReason.Played, 6, "20:03");
        await AskAsync(host, 6, "20:04");
        await AskAsync(host, 5, "20:05");

        // Quando a 5 tem dois pedidos tirados, um pelo bar e um por ela, e a casa toca uma
        var guest = host.Guest(5);
        var removed = await host.RequestAsync(guest, host.AddSong("Tirada pelo bar"));
        (await host.RemoveAsync(removed.RequestId)).IsSuccess.Should().BeTrue();
        var left = await host.RequestAsync(guest, host.AddSong("Tirada pelo cliente"));
        (await host.RemoveOwnAsync(guest, left.RequestId)).IsSuccess.Should().BeTrue();
        host.MoveTo("20:06");
        await host.FinishNowAsync();
        await host.StartAsync(house, houseFirst: true);
        host.MoveTo("20:07");
        await host.FinishNowAsync();

        // Então a vez continua da 5
        await ShouldPlayAsync(host, "5 20:05", "6 20:04");
    }

    // Um aparelho novo da comanda pede uma música nova nesta hora.
    private static Task<QueueItem> AskAsync(QueueHost host, int comanda, string hour)
    {
        host.MoveTo(hour);
        return host.RequestAsync(host.Guest(comanda), host.AddSong($"{comanda} {hour}"));
    }

    private static async Task StartAtAsync(QueueHost host, int comanda, string hour)
    {
        host.MoveTo(hour);
        (await host.StartAsync())!.Comanda.Should().Be(comanda);
    }

    private static async Task FinishAndStartAtAsync(QueueHost host, FinishReason reason, int comanda, string hour)
    {
        host.MoveTo(hour);
        await host.FinishNowAsync(reason);
        await StartAtAsync(host, comanda, hour);
    }

    // A lista mostrada e os começos, um depois do outro até a fila acabar.
    private static async Task ShouldPlayAsync(QueueHost host, params string[] expected)
    {
        (await host.GetAsync()).Next.Select(Text).Should().Equal(expected);

        var started = new List<string>();
        for (var turn = 1; turn <= expected.Length; turn++)
        {
            started.Add(Text((await host.StartAsync())!));
            host.Advance(minutes: 1);
            await host.FinishNowAsync();
        }

        started.Should().Equal(expected);
        (await host.GetAsync()).Next.Should().BeEmpty();
    }

    // Como na tabela da spec: comanda e hora do pedido.
    private static string Text(QueueItem item) =>
        string.Create(CultureInfo.InvariantCulture, $"{item.Comanda} {item.RequestedAt.ToOffset(TimeSpan.FromHours(-3)):HH:mm}");
}
