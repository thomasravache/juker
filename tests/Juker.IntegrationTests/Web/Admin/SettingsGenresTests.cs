using System.Net;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Venues.Contracts;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>"Gêneros que o bar toca" e a caixa do YouTube de qualquer gênero, do banco à tela (SPEC-0057, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0057:IT-04")]
public sealed class SettingsGenresTests(PostgresFixture db)
{
    private const string Changed =
        "Outra pessoa mudou os ajustes enquanto você editava. Os campos já mostram o que vale agora: refaça a sua mudança e salve.";

    private const string EmptySearch = "Nenhuma música do catálogo é dos gêneros marcados. A busca do cliente está vazia.";
    private const Genres RockAndBlues = Genres.Rock | Genres.BluesJazz;

    [Fact]
    public async Task Os_generos_marcados_valem_so_neste_bar_e_desmarcar_todos_volta_a_tocar_de_tudo()
    {
        // Dado o Rock e o Samba, que tocam de tudo
        await using var site = await AdminSite.OpenAsync(db);
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        var before = await site.Factory.GetRulesAsync(site.Rock.Id);
        var other = await site.Factory.GetRulesAsync(samba.Id);
        using var ana = await site.EnterAsync();
        var open = await ana.OpenSettingsAsync();
        open.ValuesOf(SettingsSteps.Genre).Should().HaveCount(14);
        open.CheckedIn(SettingsSteps.Genre).Should().BeEmpty();
        open.IsChecked(SettingsSteps.AnyGenre).Should().Be(false);

        // Quando a Ana salva dois gêneros, um que não existe e o outro bar no envio (AB-02), então só o Rock muda, para os dois
        (await ana.SaveFromAsync(
            open, (SettingsSteps.Genre, "rock"), (SettingsSteps.Genre, "blues-jazz"), (SettingsSteps.Genre, "xyz"), ("slug", "samba")))
            .ShouldBeSaved();
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(before with { Genres = RockAndBlues });
        (await site.Factory.GetRulesAsync(samba.Id)).Should().Be(other);

        // Quando ela aceita o YouTube de qualquer gênero, pela página que já vem com os dois, então eles continuam
        var chosen = await ana.OpenSettingsAsync();
        chosen.CheckedIn(SettingsSteps.Genre).Should().Equal("rock", "blues-jazz");
        (await ana.SaveFromAsync(chosen, (SettingsSteps.AnyGenre, 1))).ShouldBeSaved();
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should()
            .Be(before with { Genres = RockAndBlues, ExternalSongsOfAnyGenre = true });

        // Quando ela desmarca tudo, então o bar volta a tocar de tudo
        var accepting = await ana.OpenSettingsAsync();
        accepting.IsChecked(SettingsSteps.AnyGenre).Should().Be(true);
        (await ana.SendAsync(SettingsSteps.Address, SettingsSteps.WithoutGenres(accepting))).ShouldBeSaved();
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(before);
        (await ana.OpenSettingsAsync()).CheckedIn(SettingsSteps.Genre).Should().BeEmpty();
    }

    [Fact]
    public async Task Bar_que_ja_existia_continua_tocando_de_tudo_e_ja_pode_escolher()
    {
        // Dado o Rock, criado antes da migration
        var connectionString = await CreateOldDatabaseAsync();
        await using var site = await AdminSite.OpenAsync(db, factory =>
        {
            factory.UseSetting("ConnectionStrings:juker", connectionString);
            factory.UseSetting("Database:MigrateOnStartup", bool.TrueString);
        });
        var before = await site.Factory.GetRulesAsync(site.Rock.Id);
        (before.Genres, before.ExternalSongsOfAnyGenre, before.HasExternalSongs).Should().Be((Genres.None, false, true));
        using var ana = await site.EnterAsync();

        (await ana.SaveFromAsync(await ana.OpenSettingsAsync(), (SettingsSteps.Genre, "rock"))).ShouldBeSaved();

        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(before with { Genres = Genres.Rock });
    }

    [Theory]
    [InlineData(Genres.None, false)]
    [InlineData(Genres.Rock, true)]
    public async Task Pagina_aberta_antes_da_atualizacao_recebe_o_aviso_e_nao_muda_nada(Genres inForce, bool ofAnyGenre)
    {
        // Dado a página de antes: o resumo só das regras que ela tinha, e nenhuma das caixas novas
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        await site.Factory.SetVenueGenresAsync(site.Rock, inForce, ofAnyGenre);
        var before = await site.Factory.ReadSettingsAsync("rock");
        var seen = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("1\n300\n3\n10\n60\n5\n5\n1\nBar do Rock")));
        var old = SettingsSteps.WithoutGenres(await ana.OpenSettingsAsync(), ("porComanda", 2), (SettingsSteps.Seen, seen));

        var refused = await ana.SendAsync(SettingsSteps.Address, old);

        // Então ela lê o aviso, as caixas mostram o que vale agora, e nada foi gravado
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts().Should().Equal(Changed);
        refused.CheckedIn(SettingsSteps.Genre).Should().Equal(inForce is Genres.None ? [] : ["rock"]);
        refused.IsChecked(SettingsSteps.AnyGenre).Should().Be(ofAnyGenre);
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    [Theory]
    [InlineData(RockAndBlues, false)]
    [InlineData(Genres.Rock, true)]
    public async Task Quem_salva_por_cima_do_que_outra_pessoa_mudou_nos_generos_e_avisado(Genres genres, bool ofAnyGenre)
    {
        // Dado um bar de rock e a Ana com a página aberta
        await using var site = await AdminSite.OpenAsync(db);
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Rock);
        using var ana = await site.EnterAsync();
        var open = await ana.OpenSettingsAsync();

        // Quando outra pessoa muda uma das duas regras, e ela salva outra coisa pela página de antes
        await site.Factory.SetVenueGenresAsync(site.Rock, genres, ofAnyGenre);
        var refused = await ana.SaveFromAsync(open, ("porComanda", 2));

        // Então a página que volta mostra as caixas como valem agora, e elas continuam valendo
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts().Should().Equal(Changed);
        refused.CheckedIn(SettingsSteps.Genre).Should().Equal(GenreList.Write(genres).Split(','));
        refused.IsChecked(SettingsSteps.AnyGenre).Should().Be(ofAnyGenre);
        var now = await site.Factory.ReadSettingsAsync("rock");
        (now.Genres, now.ExternalSongsOfAnyGenre, now.MaxPendingPerComanda).Should().Be((genres, ofAnyGenre, 3));
    }

    [Fact]
    public async Task Com_outro_campo_errado_as_caixas_voltam_como_foram_enviadas_com_os_numeros_e_nada_muda()
    {
        // Dado um bar de samba com uma música de cada um
        await using var site = await AdminSite.OpenAsync(db);
        await site.Factory.ImportAsync(GenreShortcuts.Sheet(Song("Trovoada", 1, "rock"), Song("Batucada", 2, "samba")));
        await site.Factory.SetVenueGenresAsync(site.Rock, Genres.Samba);
        using var ana = await site.EnterAsync();

        var wrong = await ana.SaveFromAsync(
            await ana.OpenSettingsAsync(), ("porComanda", "abc"), (SettingsSteps.Genre, "rock"), (SettingsSteps.AnyGenre, 1));

        wrong.ShouldMark(("porComanda", "Use um número de 1 a 10."));
        wrong.CheckedIn(SettingsSteps.Genre).Should().Equal("rock");
        wrong.IsChecked(SettingsSteps.AnyGenre).Should().Be(true);
        wrong.Text.Should().ContainAll("Rock (1)", "Samba e pagode (1)", "Gospel (0)");
        var now = await site.Factory.ReadSettingsAsync("rock");
        (now.Genres, now.ExternalSongsOfAnyGenre).Should().Be((Genres.Samba, false));
    }

    [Fact]
    public async Task A_pagina_mostra_os_numeros_do_catalogo_e_avisa_que_a_escolha_deixou_a_busca_vazia()
    {
        // Dado um catálogo com dois rocks, um deles também pop, e duas músicas sem gênero
        await using var site = await AdminSite.OpenAsync(db);
        await site.Factory.ImportAsync(
            GenreShortcuts.Sheet(Song("Trovoada", 1, "rock"), Song("Purpurina", 2, "rock,pop"), Song("Mormaço", 3, ""), Song("Neblina", 4, "")));
        using var ana = await site.EnterAsync();

        // Sem nenhum marcado, os números e nenhum aviso
        var open = await ana.OpenSettingsAsync();
        open.Text.Should().ContainAll("Rock (2)", "Pop (1)", "Samba e pagode (0)", "Gospel (0)");
        open.Text.Should().NotContainAny(EmptySearch, "sem gênero");

        // Quando ela marca só Gospel, então a página já avisa, e a busca do cliente está mesmo vazia
        (await ana.SaveFromAsync(open, (SettingsSteps.Genre, "gospel"))).ShouldBeSaved();
        (await ana.GetAsync($"{SettingsSteps.Address}?feito=ajustes")).ShouldBeOk().Text.Should().ContainAll(
            "Ajustes salvos. Já estão valendo.",
            EmptySearch,
            "2 músicas do catálogo estão sem gênero e não aparecem na busca. Avise quem instalou o Juker.");
        (await site.PlayableAsync()).Should().BeEmpty();

        // E, com uma música de Gospel no catálogo, o primeiro aviso some
        await site.Factory.ImportAsync(GenreShortcuts.Sheet(Song("Aleluia", 5, "gospel")));
        (await ana.OpenSettingsAsync()).Text.Should().Contain("Gospel (1)").And.NotContain(EmptySearch).And.Contain("2 músicas do catálogo estão");
        (await site.PlayableAsync()).Should().Equal("Aleluia");
    }

    private static string Song(string title, int number, string genre) =>
        $"{title};{AdminSite.Artist};clipe;ajuste{number:D5};3:00;;{genre}";

    /// <summary>Um banco parado na migration anterior à dos gêneros, com o Bar do Rock dentro.</summary>
    private async Task<string> CreateOldDatabaseAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();
        await using (var venues = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "VenuesDbContext")))
        {
            venues.Database.SetConnectionString(connectionString);
            await venues.Database.MigrateAsync("Karaoke", ct);
        }

        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var command = dataSource.CreateCommand(
            """
            INSERT INTO venues.venues (id, slug, name, rules_comanda_min, rules_comanda_max, rules_max_pending_per_comanda,
                rules_max_video_duration, rules_repeat_window, rules_night_cutoff, rules_time_zone_id)
            VALUES (gen_random_uuid(), 'rock', 'Bar do Rock', 1, 300, 3, '10 minutes', '60 minutes', '06:00', 'America/Sao_Paulo')
            """);
        await command.ExecuteNonQueryAsync(ct);
        return connectionString;
    }
}
