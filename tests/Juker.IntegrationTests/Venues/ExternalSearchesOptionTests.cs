using AwesomeAssertions;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>A opção <c>--external-searches</c> do comando <c>venue</c> (SPEC-0014, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class ExternalSearchesOptionTests(PostgresFixture db)
{
    private const string OutOfRange = "--external-searches vai de 0 a 50.";

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Limite_nasce_5_muda_pelo_comando_e_vale_na_leitura_seguinte()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado um bar criado sem a opção e outro com ela
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        var samba = await factory.RunOkAsync(
            "venue", "--slug", "samba", "--name", "Bar do Samba", "--comandas", "1-300", "--external-searches", "50");
        var before = await factory.GetRulesAsync(rock.Id);
        before.ExternalSearchesPerComanda.Should().Be(5);
        samba.Should().Contain("  Buscas no YouTube por comanda: 50\n");

        // Quando o limite do primeiro muda, então só essa regra muda, e só nele
        foreach (var limit in new[] { 3, 0 })
        {
            var output = await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", $"{limit}");

            output.Should().Contain($"  Virada da noite: 06:00\n  Buscas no YouTube por comanda: {limit}\n");
            (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { ExternalSearchesPerComanda = limit });
        }

        (await factory.GetRulesAsync((await factory.FindVenueAsync("samba"))!.Id)).ExternalSearchesPerComanda.Should().Be(50);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Bar_criado_ja_com_limite_0_fica_com_0()
    {
        await using var factory = new JukerApiFactory(db);

        // 0 é também o valor de quem não disse nada: o padrão 5 não pode tomar o lugar dele
        var output = await factory.RunOkAsync(
            "venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300", "--external-searches", "0");

        output.Should().StartWith("Bar criado:").And.Contain("  Buscas no YouTube por comanda: 0\n");
        var rock = await factory.FindVenueAsync("rock");
        (await factory.GetRulesAsync(rock!.Id)).ExternalSearchesPerComanda.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Bar_que_ja_existia_antes_da_regra_fica_com_5()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();

        // Dado o banco parado na migration anterior, com um bar dentro
        await using (var venues = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "VenuesDbContext")))
        {
            venues.Database.SetConnectionString(connectionString);
            await venues.Database.MigrateAsync("Initial", ct);
        }

        var rock = new VenueId(Guid.NewGuid());
        await using (var dataSource = NpgsqlDataSource.Create(connectionString))
        await using (var command = dataSource.CreateCommand(
            """
            INSERT INTO venues.venues (id, slug, name, rules_comanda_min, rules_comanda_max, rules_max_pending_per_comanda,
                rules_max_video_duration, rules_repeat_window, rules_night_cutoff, rules_time_zone_id)
            VALUES ($1, 'rock', 'Bar do Rock', 1, 300, 3, '10 minutes', '60 minutes', '06:00', 'America/Sao_Paulo')
            """))
        {
            command.Parameters.AddWithValue(rock.Value);
            await command.ExecuteNonQueryAsync(ct);
        }

        // Quando o host novo sobe e atualiza o banco
        await using var factory = new JukerApiFactory(db);
        factory.UseSetting("ConnectionStrings:juker", connectionString);
        factory.UseSetting("Database:MigrateOnStartup", bool.TrueString);

        (await factory.GetRulesAsync(rock)).ExternalSearchesPerComanda.Should().Be(5);
    }

    [Fact]
    [Trait("Spec", "SPEC-0014:IT-07")]
    public async Task Limite_fora_da_faixa_e_recusado_e_continua_igual()
    {
        await using var factory = new JukerApiFactory(db);
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");
        await factory.RunOkAsync("venue", "--slug", "rock", "--external-searches", "3");
        var rules = await factory.GetRulesAsync(rock.Id);

        foreach (var text in new[] { "51", "cinco" })
        {
            (await factory.RunRefusedAsync("venue", "--slug", "rock", "--comandas", "1-400", "--external-searches", text))
                .Should().Be(OutOfRange);
        }

        // E a virada da noite, que vem antes na conferência, é a que aparece quando as duas estão erradas
        (await factory.RunRefusedAsync("venue", "--slug", "rock", "--external-searches", "51", "--night-cutoff", "12:00"))
            .Should().Be("--night-cutoff vai de 00:00 a 11:59, como 06:00.");

        // Então nada mudou, nem a opção que estava certa
        rules.ExternalSearchesPerComanda.Should().Be(3);
        (await factory.GetRulesAsync(rock.Id)).Should().Be(rules);
    }
}
