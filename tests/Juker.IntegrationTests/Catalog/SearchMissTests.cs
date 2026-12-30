using System.Globalization;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A conta do que procuraram e não acharam (SPEC-0039, seção 6). O relógio começa na noite de 2030-01-01.</summary>
[Trait("Category", "Integration")]
public sealed class SearchMissTests(PostgresFixture db)
{
    private const int MostTexts = 1_000;
    private const int Everything = 5_000;

    /// <summary>Quem escreve no log quantos textos a limpeza apagou.</summary>
    private const string CleanupCategory = "Juker.Modules.Catalog.Jobs.OldMissedSearchesJob";

    private static readonly DateOnly Night = new(2030, 1, 1);

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task Cada_texto_soma_as_buscas_dele_e_o_bar_guarda_ate_1000_por_noite()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));

        // Quando o bar procura o que tem, o que não tem e o que não é palavra
        (await factory.SearchAsync(rock, "Legião Urbana")).Should().BeEmpty();
        (await factory.SearchAsync(rock, " legiao  URBANA! ")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "z")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "!!")).Should().BeEmpty();
        (await factory.SearchTitlesAsync(rock, "evidencias")).Should().Equal("Evidências");
        (await factory.SearchAsync(rock, "evidencias", karaokeOnly: true)).Should().BeEmpty();
        (await factory.SearchAsync(rock, "legiao karaoke", karaokeOnly: true)).Should().BeEmpty();

        // Então ficam só os que tinham palavra e não acharam nada, sem acento, maiúscula nem pontuação
        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(
            new SearchMiss("legiao urbana", 2), new SearchMiss("evidencias karaoke", 1), new SearchMiss("legiao karaoke", 1));

        // E 40 buscas do mesmo texto no mesmo instante contam 40
        await SearchTogetherAsync(factory, _ => factory.SearchAsync(rock, "zzzz"), times: 40);
        (await factory.ListSearchMissesAsync(rock, Night, limit: 2)).Should()
            .Equal(new SearchMiss("zzzz", 40), new SearchMiss("legiao urbana", 2));

        // Quando a noite chega a 1.001 textos diferentes, com os quatro de antes
        await SearchInventedAsync(factory, rock, count: MostTexts + 1 - 4);
        (await factory.SearchAsync(rock, "zzzz")).Should().BeEmpty();

        // Então ficam 1.000, sem o último, e o que já existia continua contando
        var kept = await factory.ListSearchMissesAsync(rock, Night, Everything);
        kept.Should().HaveCount(MostTexts);
        kept[0].Should().Be(new SearchMiss("zzzz", 41));
        kept.Select(miss => miss.Text).Should().Contain("texto inventado 0996").And.NotContain("texto inventado 0997");

        // E nada disso é de outra noite ou de outro bar
        (await factory.ListSearchMissesAsync(rock, Night.AddDays(-1))).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(rock, Night.AddDays(1))).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(samba, Night)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task O_texto_comprido_fica_com_80_letras_e_ainda_ganha_karaoke()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var kept = new string('x', 80);

        (await factory.SearchAsync(rock, $"{kept}yyyy")).Should().BeEmpty();
        (await factory.SearchAsync(rock, $"{kept}yyyy", karaokeOnly: true)).Should().BeEmpty();

        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(new SearchMiss(kept, 1), new SearchMiss($"{kept} karaoke", 1));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task Textos_novos_ao_mesmo_tempo_nunca_passam_de_1000()
    {
        // Dado uma noite a 5 textos do limite
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await SearchInventedAsync(factory, rock, count: MostTexts - 5);

        // Quando 20 textos novos e 20 buscas de um que já existe chegam no mesmo instante
        await SearchTogetherAsync(
            factory,
            index => factory.SearchAsync(rock, index % 2 == 0 ? InventedText(1) : InventedText(2_000 + index)),
            times: 40);

        // Então só 5 dos novos entraram, e o que já existia contou as 20
        var kept = await factory.ListSearchMissesAsync(rock, Night, Everything);
        kept.Should().HaveCount(MostTexts);
        kept[0].Should().Be(new SearchMiss(InventedText(1), 21));
        kept.Skip(1).Should().OnlyContain(miss => miss.Times == 1);
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task A_busca_curta_demais_para_ter_texto_sai_no_log_e_nao_entra_na_conta()
    {
        using var log = new SearchLog();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando a busca tem dois caracteres e uma letra só, também na de só karaokê
        (await factory.SearchAsync(rock, "a!")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "a!", karaokeOnly: true)).Should().BeEmpty();

        // Então as duas saem no log, e a lista não ganha nem um texto vazio nem um " karaoke" sozinho
        log.Lines.Should().HaveCount(2).And.OnlyContain(line => line.Level == LogLevel.Information && line.Text.EndsWith("a!", StringComparison.Ordinal));
        (await factory.ListSearchMissesAsync(rock, Night)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0054:IT-02")]
    public async Task O_texto_que_ainda_esta_sendo_digitado_nao_sai_no_log_nem_entra_na_conta()
    {
        // Dado um bar com "Evidências" em clipe
        using var log = new SearchLog();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));

        // Quando os textos pela metade são procurados sem contar, também só em karaokê
        (await factory.SearchAsync(rock, "wand", countMiss: false)).Should().BeEmpty();
        (await factory.SearchAsync(rock, "wando", countMiss: false)).Should().BeEmpty();
        (await factory.SearchAsync(rock, "evidencias", karaokeOnly: true, countMiss: false)).Should().BeEmpty();

        // Então a resposta é a de sempre, e nada fica guardado
        (await factory.SearchAsync(rock, "evidencias", countMiss: false)).Should().ContainSingle().Which.Title.Should().Be("Evidências");
        (await factory.ListSearchMissesAsync(rock, Night)).Should().BeEmpty();
        log.Lines.Should().BeEmpty();

        // E o texto enviado conta uma vez
        (await factory.SearchAsync(rock, "wando")).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(new SearchMiss("wando", 1));
        log.Lines.Should().ContainSingle().Which.Text.Should().EndWith("wando");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-04")]
    public async Task A_conta_que_falha_nao_muda_a_resposta_da_busca_e_vai_para_o_log()
    {
        // Dado o bar com "Evidências", um texto já contado e a tabela da conta, achada por ele, fora do ar
        const string Missed = "forro sumido";
        var ct = TestContext.Current.CancellationToken;
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.ImportAsync(CatalogShortcuts.Sheet("Evidências;Chitãozinho & Xororó;clipe;abcDEF123_-;4:38;"));
        (await factory.SearchAsync(rock, Missed)).Should().BeEmpty();
        var table = (await DatabaseRows.ReadAsync(factory)).Should().ContainSingle(row => row.Mentions(Missed)).Subject.Table;
        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;
        await ModuleTables.ExecuteAsync(connectionString, $"ALTER TABLE {table} RENAME TO conta_fora", ct);

        // Quando o bar procura, então a resposta é a de sempre
        (await factory.SearchAsync(rock, Missed)).Should().BeEmpty();
        (await factory.SearchTitlesAsync(rock, "evidencias")).Should().Equal("Evidências");

        // E o Catalog registra um erro só, com o bar e o motivo; o do próprio EF não serve, porque não diz o bar
        var error = logs.Errors.Should()
            .ContainSingle(record => record.Category.StartsWith("Juker.Modules.Catalog", StringComparison.Ordinal)).Subject;
        error.Message.Should().Contain(rock.Id.Value.ToString());
        error.Exception.Should().NotBeNull();
        error.Exception.GetBaseException().Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UndefinedTable);

        // E, com a tabela de volta, a conta continua de onde estava
        await ModuleTables.ExecuteAsync(connectionString, $"ALTER TABLE {table.Split('.')[0]}.conta_fora RENAME TO {table.Split('.')[1]}", ct);
        (await factory.SearchAsync(rock, Missed)).Should().BeEmpty();
        (await factory.ListSearchMissesAsync(rock, Night)).Should().Equal(new SearchMiss(Missed, 2));
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-05")]
    public async Task A_noite_de_30_dias_atras_fica_a_de_31_sai_e_o_log_diz_quantos_textos()
    {
        // Dado três textos na primeira noite, em dois bares, e um na seguinte, a de 30 dias atrás
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        (await factory.SearchAsync(rock, "forro sumido")).Should().BeEmpty();
        (await factory.SearchAsync(rock, "baiao sumido")).Should().BeEmpty();
        (await factory.SearchAsync(samba, "forro sumido")).Should().BeEmpty();
        factory.Time.Advance(TimeSpan.FromDays(1));
        (await factory.SearchAsync(rock, "xote na borda")).Should().BeEmpty();
        factory.Time.Advance(TimeSpan.FromDays(30));

        // Quando a limpeza roda duas vezes
        await factory.RunDailyJobsAsync();
        await factory.RunDailyJobsAsync();

        // Então só a de 31 dias atrás some
        (await CountRowsAsync(factory, "sumido")).Should().Be(0);
        (await CountRowsAsync(factory, "xote na borda")).Should().Be(1);

        // E o log diz que saíram 3 textos e, na segunda vez, nenhum
        logs.Records
            .Where(record => string.Equals(record.Category, CleanupCategory, StringComparison.Ordinal))
            .Where(record => record.Level == LogLevel.Information && record.Message.Contains("texto", StringComparison.OrdinalIgnoreCase))
            .Select(record => Regex.Match(record.Message, @"\d+", RegexOptions.None, TimeSpan.FromSeconds(1)).Value)
            .Should().Equal("3", "0");
    }

    [Fact]
    [Trait("Spec", "SPEC-0039:IT-05")]
    public async Task A_limpeza_diaria_apaga_os_textos_de_31_noites_atras_e_deixa_os_de_29()
    {
        // Dado um texto há 31 noites e outro há 29, nos dois bares
        const string Old = "forro sumido";
        const string Recent = "xote recente";
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.CreateSambaAsync();
        await SearchInBothAsync(Old);
        factory.Time.Advance(TimeSpan.FromDays(2));
        await SearchInBothAsync(Recent);
        factory.Time.Advance(TimeSpan.FromDays(29));
        (await CountRowsAsync(factory, Old)).Should().Be(2, "sem a limpeza, o texto antigo ainda está no banco");

        // Quando a limpeza roda duas vezes, então só os antigos somem do banco
        for (var run = 1; run <= 2; run++)
        {
            await factory.RunDailyJobsAsync();
            (await CountRowsAsync(factory, Old)).Should().Be(0);
            (await CountRowsAsync(factory, Recent)).Should().Be(2);
        }

        (await factory.ListSearchMissesAsync(rock, Night.AddDays(2))).Should().Equal(new SearchMiss(Recent, 1));
        (await factory.ListSearchMissesAsync(samba, Night.AddDays(2))).Should().Equal(new SearchMiss(Recent, 1));

        async Task SearchInBothAsync(string text)
        {
            (await factory.SearchAsync(rock, text)).Should().BeEmpty();
            (await factory.SearchAsync(samba, text)).Should().BeEmpty();
        }
    }

    private static async Task<int> CountRowsAsync(JukerApiFactory factory, string text) =>
        (await DatabaseRows.ReadAsync(factory)).Count(row => row.Mentions(text));

    private static string InventedText(int number) => string.Create(CultureInfo.InvariantCulture, $"texto inventado {number:D4}");

    /// <summary>Procura esta quantidade de textos diferentes, um depois do outro.</summary>
    private static async Task SearchInventedAsync(JukerApiFactory factory, VenueInfo venue, int count)
    {
        for (var number = 1; number <= count; number++)
        {
            (await factory.SearchAsync(venue, InventedText(number))).Should().BeEmpty();
        }
    }

    private static async Task SearchTogetherAsync(JukerApiFactory factory, Func<int, Task<IReadOnlyList<MediaItem>>> search, int times)
    {
        var ct = TestContext.Current.CancellationToken;
        var together = new Rendezvous(times);
        await Task.WhenAll(Enumerable.Range(0, times).Select(index => Task.Run(
            async () =>
            {
                await together.ArriveAsync(ct);
                (await search(index)).Should().BeEmpty();
            },
            ct)));

        // As dezenas de conexões que elas abriram ficariam paradas no Postgres, que é um só para toda a execução
        await using var connection = new NpgsqlConnection(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker"));
        NpgsqlConnection.ClearPool(connection);
    }
}
