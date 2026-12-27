using AwesomeAssertions;
using Juker.IntegrationTests.Queue;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A limpeza diária do que veio por link (SPEC-0046, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class LinkCleanupTests(PostgresFixture db)
{
    // Um número que não aparece por acaso em outra coluna: nem duração, nem posição, nem hora.
    private const int Comanda = 287;

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-04")]
    public async Task Some_a_comanda_em_1_dia_e_os_dados_do_video_em_31_e_o_veto_continua()
    {
        // Dado 10 links da comanda, o primeiro de um vídeo vetado no bar
        var videos = LinkShortcuts.Videos("limpeza", 10);
        var later = new FakeVideo("nodiaseguin", "No dia seguinte");
        using var youtube = new ScriptedYouTube().Knows([.. videos, later]);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        var start = factory.Time.GetUtcNow();
        List<Guid> songs = [];
        foreach (var video in videos)
        {
            songs.Add((await factory.PasteAsync(rock, Comanda, LinkShortcuts.LinkTo(video.Id))).MediaId);
        }

        await factory.SetBannedAsync(rock, songs[0], banned: true);
        (await CatalogRowsAsync(factory)).Should().Contain(row => HasComanda(row, Comanda), "os links estão ligados à comanda nesta noite");

        // A limpeza da mesma noite não devolve nada
        await factory.RunDailyJobsAsync();
        await factory.ShouldHaveNoLinksAsync(youtube, rock, Comanda);

        // Quando ela roda 1 dia depois, então some quem colou, e os vídeos continuam conhecidos
        await CleanAsync(factory, start.AddDays(1));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Comanda));
        var calls = youtube.VideoLists.Count;
        (await factory.PasteAsync(rock, Comanda, LinkShortcuts.LinkTo(videos[1].Id))).MediaId.Should().Be(songs[1]);
        youtube.VideoLists.Should().HaveCount(calls);
        await factory.PasteAsync(rock, Comanda, LinkShortcuts.LinkTo(later.Id));

        // 31 dias depois, somem os dados dos 10
        await CleanAsync(factory, start.AddDays(31));
        foreach (var song in songs)
        {
            (await factory.FindSongAsync(rock, song)).Should().BeNull();
        }

        var rows = await CatalogRowsAsync(factory);
        rows.Should().NotContain(row => HasComanda(row, Comanda)).And.NotContain(row => HasText(row, "Vídeo limpeza"));

        // E, colado de novo, o vetado é consultado e continua vetado, só neste bar
        calls = youtube.VideoLists.Count;
        (await factory.AddByLinkAsync(rock, Comanda, LinkShortcuts.LinkTo(videos[0].Id))).Error.Should().Be(QueueErrors.MediaUnavailable);
        youtube.VideoLists.Should().HaveCount(calls + 1);
        (await factory.PasteAsync(samba, Comanda, LinkShortcuts.LinkTo(videos[0].Id))).Title.Should().Be(videos[0].Title);
        (await factory.PasteAsync(rock, Comanda, LinkShortcuts.LinkTo(videos[1].Id))).Title.Should().Be(videos[1].Title);
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-04")]
    public async Task Cada_bar_perde_os_links_na_virada_dele()
    {
        const int Other = 288;
        var videos = LinkShortcuts.Videos("viradas", 2);
        using var youtube = new ScriptedYouTube().Knows(videos);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var early = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var late = await factory.CreateSambaAsync();
        await factory.RunOkAsync("venue", "--slug", "rock", "--night-cutoff", "05:00");
        await factory.RunOkAsync("venue", "--slug", "samba", "--night-cutoff", "11:00");

        // Dado um link em cada bar às 13:00, já na mesma noite dos dois, e nenhuma busca
        factory.Time.Advance(TimeSpan.FromHours(4));
        await factory.PasteAsync(early, Comanda, LinkShortcuts.LinkTo(videos[0].Id));
        await factory.PasteAsync(late, Other, LinkShortcuts.LinkTo(videos[1].Id));

        // Quando a limpeza roda às 05:15, então some só o do bar que virou às 05:00
        var fiveFifteen = new DateTimeOffset(2030, 1, 2, 8, 15, 0, TimeSpan.Zero);
        await CleanAsync(factory, fiveFifteen);
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Comanda)).And.Contain(row => HasComanda(row, Other));

        // E o do outro some na limpeza do dia seguinte
        await CleanAsync(factory, fiveFifteen.AddDays(1));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Other));
    }

    [Fact]
    [Trait("Spec", "SPEC-0046:IT-04")]
    public async Task Limpeza_com_a_consulta_no_ar_nao_estraga_o_pedido()
    {
        // Dado um link da comanda com a resposta presa
        var video = new FakeVideo("noarlimpeza", "No ar na limpeza");
        using var youtube = new ScriptedYouTube().Knows(video);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var start = factory.Time.GetUtcNow();
        youtube.Hold();
        var pasting = factory.AddByLinkAsync(rock, Comanda, LinkShortcuts.LinkTo(video.Id));
        await youtube.ArriveAsync(1, pasting);
        (await CatalogRowsAsync(factory)).Should().Contain(row => HasComanda(row, Comanda));

        // Quando a noite acaba e a limpeza apaga a vaga, noutro processo, para o relógio deste não largar a consulta
        await using var other = factory.OpenOther(db, youtube);
        await CleanAsync(other, start.AddDays(1));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Comanda));
        youtube.Release();

        // Então a resposta ainda vira música, e a comanda não volta para o banco
        var song = await pasting;
        song.Error.Should().BeNull();
        song.Value.Title.Should().Be(video.Title);
        (await factory.FindSongAsync(rock, song.Value.MediaId)).Should().Be(song.Value);
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Comanda));
    }

    // Duas vezes: a tarefa diária pode repetir sem efeito dobrado.
    private static async Task CleanAsync(JukerApiFactory factory, DateTimeOffset at)
    {
        factory.Time.SetUtcNow(at);
        await factory.RunDailyJobsAsync();
        await factory.RunDailyJobsAsync();
    }

    private static async Task<IReadOnlyList<DatabaseRow>> CatalogRowsAsync(JukerApiFactory factory) =>
        [.. (await DatabaseRows.ReadAsync(factory)).Where(row => row.Table.StartsWith("catalog.", StringComparison.Ordinal))];

    // Um valor inteiro da linha, que o Postgres escreve entre parênteses e com vírgulas.
    private static bool HasComanda(DatabaseRow row, int comanda) =>
        row.Text.Trim('(', ')').Split(',').Contains($"{comanda}", StringComparer.Ordinal);

    private static bool HasText(DatabaseRow row, string text) => row.Text.Contains(text, StringComparison.OrdinalIgnoreCase);
}
