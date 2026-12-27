using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A limpeza diária do que veio de fora (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalCleanupTests(PostgresFixture db)
{
    // Um número que não aparece por acaso em outra coluna: nem duração, nem posição, nem hora.
    private const int Comanda = 287;
    private const string Text = "Zabumba Perdida";

    // O número da trava que importação, resposta de busca, veto e limpeza dividem no banco (CatalogDbContext).
    private const long SharedLock = 150_015;

    private static readonly FakeVideo Banned = new("vetado00001", "Forró Vetado") { Channel = "Canal do Triângulo" };
    private static readonly FakeVideo Broken = new("quebrado002", "Forró Quebrado");
    private static readonly FakeVideo Good = new("tocabem0003", "Forró Bom");

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-08")]
    public async Task Somem_a_comanda_em_1_dia_o_texto_em_8_e_os_dados_do_video_em_31()
    {
        // Dado uma busca com um vídeo vetado no bar e outro que falhou na TV, e uma música importada
        using var youtube = new ScriptedYouTube()
            .Finds(Text, Banned, Broken, Good)
            .Knows(new FakeVideo("catalogo001", "Evidências") { Channel = "Banda", Duration = "PT4M38S" });
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;sim"), "rock");
        var imported = await factory.SearchByTitleAsync(rock, "Evidências");
        var found = await factory.FindOutsideAsync(rock, Comanda, Text);
        found.Items.Should().HaveCount(3);
        await factory.SetBannedAsync(rock, found.Items[0].MediaId, banned: true);
        await factory.MarkUnplayableAsync(found.Items[1].MediaId);
        var start = factory.Time.GetUtcNow();
        (await CatalogRowsAsync(factory)).Should().Contain(row => HasComanda(row, Comanda), "a busca está ligada à comanda nesta noite");

        // A limpeza da mesma noite não tira nada
        await factory.RunDailyJobsAsync();
        (await factory.CountSearchesLeftAsync(rock, Comanda)).Should().Be(4);

        // Quando ela roda 1 dia depois, então some quem buscou, e o resultado continua servindo
        await CleanAsync(factory, start.AddDays(1));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Comanda));
        (await factory.FindOutsideAsync(rock, 7, Text)).Items.Select(item => item.ExternalId).Should().Equal(Good.Id);
        youtube.Searches.Should().ContainSingle();

        // 8 dias depois, some o texto, e o vídeo ainda existe
        await CleanAsync(factory, start.AddDays(8));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasText(row, "zabumba"));
        (await factory.FindSongAsync(rock, found.Items[2].MediaId)).Should().Be(found.Items[2]);

        // 31 dias depois, somem os dados dos vídeos, e a importada fica
        await CleanAsync(factory, start.AddDays(31));
        foreach (var item in found.Items)
        {
            (await factory.FindSongAsync(rock, item.MediaId)).Should().BeNull();
        }

        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasText(row, "Forró") || HasText(row, "Triângulo"));
        (await factory.FindSongAsync(rock, imported.MediaId)).Should().Be(imported);
        (await factory.PlaylistTitlesAsync(rock)).Should().Equal("Evidências");

        // E, buscado de novo, o vetado e o que falhou ficam fora do resultado
        var again = await factory.FindOutsideAsync(rock, Comanda, Text);
        again.Items.Select(item => item.ExternalId).Should().Equal(Good.Id);
        youtube.Searches.Should().HaveCount(2);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-08")]
    public async Task Video_que_volta_numa_busca_ou_e_importado_nao_perde_os_dados()
    {
        // Dado três vídeos de fora
        using var youtube = new ScriptedYouTube().Finds(Text, Banned, Broken, Good).Finds("Forró de novo", Broken);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var found = await factory.FindOutsideAsync(rock, Comanda, Text);
        var start = factory.Time.GetUtcNow();

        // Quando um volta numa busca de 20 dias depois e outro é importado
        factory.Time.SetUtcNow(start.AddDays(20));
        await factory.FindOutsideAsync(rock, Comanda, "Forró de novo");
        await factory.ImportAsync(CatalogShortcuts.Sheet($"Forró Bom;Banda;clipe;{Good.Id};3:25;"));

        // Então, 31 dias depois da primeira, só o outro some
        await CleanAsync(factory, start.AddDays(31));
        (await factory.FindSongAsync(rock, found.Items[0].MediaId)).Should().BeNull();
        (await factory.FindSongAsync(rock, found.Items[1].MediaId)).Should().NotBeNull();
        (await factory.FindSongAsync(rock, found.Items[2].MediaId)).Should().NotBeNull();
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-08")]
    public async Task Video_sem_veto_nem_falha_some_inteiro_e_o_marcado_guarda_so_a_marca()
    {
        // Dado uma busca no Bar do Rock, com um vídeo que só o Bar do Samba vetou e outro que falhou na TV
        using var youtube = new ScriptedYouTube().Finds(Text, Banned, Broken, Good);
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        var found = await factory.FindOutsideAsync(rock, Comanda, Text);
        await factory.SetBannedAsync(samba, found.Items[0].MediaId, banned: true);
        await factory.MarkUnplayableAsync(found.Items[1].MediaId);

        // Quando a limpeza roda 31 dias depois
        await CleanAsync(factory, factory.Time.GetUtcNow().AddDays(31));

        // Então os marcados ficam sem título, canal e duração, e o outro não deixa nem o código
        var rows = await CatalogRowsAsync(factory);
        foreach (var marked in new[] { Banned, Broken })
        {
            var row = rows.Should().ContainSingle(row => HasText(row, marked.Id)).Subject;
            HasText(row, "Forró").Should().BeFalse();
            HasText(row, "Canal").Should().BeFalse();
            HasText(row, "00:03:25").Should().BeFalse();
        }

        rows.Should().NotContain(row => HasText(row, Good.Id));

        // E as marcas valem quando os três voltam por outra busca: o veto só no bar que vetou, a falha nos dois
        (await factory.FindOutsideAsync(rock, Comanda, Text)).Items.Select(item => item.ExternalId).Should().Equal(Banned.Id, Good.Id);
        (await factory.FindOutsideAsync(samba, Comanda, Text)).Items.Select(item => item.ExternalId).Should().Equal(Good.Id);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-08")]
    public async Task Cada_bar_perde_as_buscas_na_virada_dele()
    {
        const int Other = 288;
        using var youtube = new ScriptedYouTube();
        await using var factory = new JukerApiFactory(db).UseYouTube(youtube);
        var early = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var late = await factory.CreateVenueAsync("samba", "Bar do Samba");
        await factory.RunOkAsync("venue", "--slug", "rock", "--night-cutoff", "05:00");
        await factory.RunOkAsync("venue", "--slug", "samba", "--night-cutoff", "11:00");

        // Dado uma busca em cada bar às 13:00, já na mesma noite dos dois
        factory.Time.Advance(TimeSpan.FromHours(4));
        await factory.FindOutsideAsync(early, Comanda, Text);
        await factory.FindOutsideAsync(late, Other, Text);

        // Quando a limpeza roda às 05:15, então some só a do bar que virou às 05:00
        var fiveFifteen = new DateTimeOffset(2030, 1, 2, 8, 15, 0, TimeSpan.Zero);
        await CleanAsync(factory, fiveFifteen);
        (await CatalogRowsAsync(factory)).Should()
            .NotContain(row => HasComanda(row, Comanda)).And.Contain(row => HasComanda(row, Other));

        // E a do outro some na limpeza do dia seguinte
        await CleanAsync(factory, fiveFifteen.AddDays(1));
        (await CatalogRowsAsync(factory)).Should().NotContain(row => HasComanda(row, Other));
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-08")]
    public async Task Veto_espera_a_vez_da_limpeza_e_depois_e_gravado()
    {
        // Dado uma música que toca no bar, e a trava das músicas na mão de outra conexão, como a da limpeza
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Banda;clipe;catalogo001;4:38;sim"), "rock");
        var song = await factory.SearchByTitleAsync(rock, "Evidências");
        await using var other = NpgsqlDataSource.Create(
            factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);
        await using var cleanup = await other.OpenConnectionAsync(ct);
        await using var transaction = await cleanup.BeginTransactionAsync(ct);
        await using (var take = new NpgsqlCommand($"SELECT pg_advisory_xact_lock({SharedLock})", cleanup, transaction))
        {
            await take.ExecuteNonQueryAsync(ct);
        }

        // Quando a equipe veta, então o veto fica na espera, sem mudar nada
        var ban = factory.SetBannedAsync(rock, song.MediaId, banned: true);
        await Eventually.UntilAsync(
            "o veto espera a trava ou acaba",
            async () => ban.IsCompleted || await IsAnyoneWaitingAsync(other, ct),
            TimeSpan.FromSeconds(30),
            ct);
        ban.IsCompleted.Should().BeFalse("o veto espera quem está com a trava");
        (await factory.FindSongAsync(rock, song.MediaId))!.Playable.Should().BeTrue();

        // E, quando a outra conexão acaba, ele é gravado
        await transaction.CommitAsync(ct);
        await ban;
        (await factory.FindSongAsync(rock, song.MediaId))!.Playable.Should().BeFalse();
        (await factory.PlaylistTitlesAsync(rock)).Should().BeEmpty();
    }

    // Alguém, neste banco, na fila da trava.
    private static async Task<bool> IsAnyoneWaitingAsync(NpgsqlDataSource database, CancellationToken ct)
    {
        await using var command = database.CreateCommand(
            """
            SELECT EXISTS (
                SELECT 1 FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted
                    AND database = (SELECT oid FROM pg_database WHERE datname = current_database()))
            """);
        return (bool)(await command.ExecuteScalarAsync(ct))!;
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
