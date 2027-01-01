using System.Net;
using System.Security.Cryptography;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Venues;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>A caixa "Modo karaokê" dos Ajustes, do banco à tela (SPEC-0055, seção 6).</summary>
[Trait("Category", "Integration")]
[Trait("Spec", "SPEC-0055:IT-01")]
public sealed class SettingsKaraokeTests(PostgresFixture db)
{
    private const string Changed =
        "Outra pessoa mudou os ajustes enquanto você editava. Os campos já mostram o que vale agora: refaça a sua mudança e salve.";

    [Fact]
    public async Task Bar_que_ja_existia_tem_a_caixa_marcada_e_desmarcar_desliga_so_o_dele()
    {
        // Dado o rock, criado antes da migration, e o samba
        var connectionString = await CreateOldDatabaseAsync();
        await using var site = await AdminSite.OpenAsync(db, factory =>
        {
            factory.UseSetting("ConnectionStrings:juker", connectionString);
            factory.UseSetting("Database:MigrateOnStartup", bool.TrueString);
        });
        var samba = await site.Factory.CreateVenueAsync("samba", "Bar do Samba");
        var before = await site.Factory.GetRulesAsync(site.Rock.Id);
        before.Karaoke.Should().BeTrue();
        using var ana = await site.EnterAsync();

        // Quando a Ana abre Ajustes, então a caixa está marcada
        var open = await ana.OpenSettingsAsync();
        open.IsChecked(SettingsSteps.Karaoke).Should().Be(true);

        // Quando ela salva com a caixa desmarcada e o outro bar no envio (AB-02), então só o rock fica sem karaokê
        (await ana.SendAsync(SettingsSteps.Address, SettingsSteps.WithoutKaraoke(open, ("slug", "samba")))).ShouldBeSaved();
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(before with { Karaoke = false });
        (await site.Factory.GetRulesAsync(samba.Id)).Karaoke.Should().BeTrue();

        // E, com a caixa marcada, ele volta
        var off = await ana.OpenSettingsAsync();
        off.IsChecked(SettingsSteps.Karaoke).Should().Be(false);
        (await ana.SaveFromAsync(off, (SettingsSteps.Karaoke, 1))).ShouldBeSaved();
        (await site.Factory.GetRulesAsync(site.Rock.Id)).Should().Be(before);
        (await ana.OpenSettingsAsync()).IsChecked(SettingsSteps.Karaoke).Should().Be(true);
    }

    [Fact]
    public async Task Pagina_aberta_antes_da_atualizacao_recebe_o_aviso_e_nao_desliga_nada()
    {
        // Dado a página de antes: o resumo só das regras que ela tinha, e nenhuma caixa
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var before = await site.Factory.ReadSettingsAsync("rock");
        var seen = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("1\n300\n3\n10\n60\n5\n5\nBar do Rock")));
        var old = SettingsSteps.WithoutKaraoke(await ana.OpenSettingsAsync(), ("porComanda", 2), (SettingsSteps.Seen, seen));

        var refused = await ana.SendAsync(SettingsSteps.Address, old);

        // Então ela lê o aviso, vê a caixa marcada, e nada foi gravado
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts().Should().Equal(Changed);
        refused.IsChecked(SettingsSteps.Karaoke).Should().Be(true);
        (await site.Factory.ReadSettingsAsync("rock")).Should().Be(before);
    }

    [Fact]
    public async Task Quem_salva_por_cima_do_karaoke_que_outra_pessoa_desligou_e_avisado()
    {
        // Dado a Ana com a página aberta, com a caixa marcada
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();
        var open = await ana.OpenSettingsAsync();

        // Quando o karaokê é desligado e ela salva outra coisa pela página de antes
        await site.Factory.SetVenueKaraokeAsync(site.Rock, karaoke: false);
        var refused = await ana.SaveFromAsync(open, ("porComanda", 2));

        // Então a página que volta mostra a caixa como vale agora, e ele continua desligado
        refused.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        refused.Alerts().Should().Equal(Changed);
        refused.IsChecked(SettingsSteps.Karaoke).Should().Be(false);
        var now = await site.Factory.ReadSettingsAsync("rock");
        (now.Karaoke, now.MaxPendingPerComanda).Should().Be((false, 3));
    }

    [Fact]
    public async Task Com_outro_campo_errado_a_caixa_volta_como_foi_enviada()
    {
        await using var site = await AdminSite.OpenAsync(db);
        using var ana = await site.EnterAsync();

        var wrong = await ana.SendAsync(
            SettingsSteps.Address, SettingsSteps.WithoutKaraoke(await ana.OpenSettingsAsync(), ("porComanda", "abc")));

        wrong.ShouldMark(("porComanda", "Use um número de 1 a 10."));
        wrong.IsChecked(SettingsSteps.Karaoke).Should().Be(false);
        (await site.Factory.ReadSettingsAsync("rock")).Karaoke.Should().BeTrue();
    }

    /// <summary>Um banco parado na migration anterior à do karaokê, com o Bar do Rock dentro.</summary>
    private async Task<string> CreateOldDatabaseAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();
        await using (var venues = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "VenuesDbContext")))
        {
            venues.Database.SetConnectionString(connectionString);
            await venues.Database.MigrateAsync("TermsOfUse", ct);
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
