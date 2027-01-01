using AwesomeAssertions;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>A opção <c>--votes-to-remove</c> do comando <c>venue</c> (SPEC-0019, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VotesToRemoveOptionTests(PostgresFixture db)
{
    private const string OutOfRange = "--votes-to-remove vai de 0 a 50.";
    private const string Line = "  Votos contra que tiram a música da fila: ";

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-07")]
    public async Task Limite_nasce_5_muda_pelo_comando_e_o_errado_nao_muda_nada()
    {
        await using var factory = new JukerApiFactory(db);

        // Dado um bar criado sem a opção
        var created = await factory.RunOkAsync("venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300");
        VotesRuleOf(created).Should().Be($"{Line}5");
        var rock = (await factory.FindVenueAsync("rock"))!;
        var before = await factory.GetRulesAsync(rock.Id);
        before.VotesToRemove.Should().Be(5);

        // Quando o limite muda, então só essa regra muda, na resposta e na leitura seguinte
        foreach (var (limit, shown) in new[] { (0, "0 (desligado)"), (50, "50") })
        {
            var output = await factory.RunOkAsync("venue", "--slug", "rock", "--votes-to-remove", $"{limit}");

            VotesRuleOf(output).Should().Be($"{Line}{shown}");
            (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { VotesToRemove = limit });
        }

        // E o que está fora da faixa, ou não é número, é recusado inteiro
        foreach (var text in new[] { "51", "dez" })
        {
            (await factory.RunRefusedAsync("venue", "--slug", "rock", "--comandas", "1-400", "--votes-to-remove", text)).Should().Be(OutOfRange);
        }

        // E as buscas, que vêm antes na conferência, são as que aparecem quando as duas estão erradas
        (await factory.RunRefusedAsync("venue", "--slug", "rock", "--votes-to-remove", "51", "--external-searches", "51"))
            .Should().Be("--external-searches vai de 0 a 50.");
        (await factory.GetRulesAsync(rock.Id)).Should().Be(before with { VotesToRemove = 50 });
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-07")]
    public async Task Bar_criado_ja_com_limite_0_fica_com_0()
    {
        await using var factory = new JukerApiFactory(db);

        // 0 é também o valor de quem não disse nada: o padrão 5 não pode tomar o lugar dele
        var output = await factory.RunOkAsync(
            "venue", "--slug", "rock", "--name", "Bar do Rock", "--comandas", "1-300", "--votes-to-remove", "0");

        VotesRuleOf(output).Should().Be($"{Line}0 (desligado)");
        (await factory.GetRulesAsync((await factory.FindVenueAsync("rock"))!.Id)).VotesToRemove.Should().Be(0);
    }

    [Fact]
    [Trait("Spec", "SPEC-0019:IT-07")]
    public async Task Bar_que_ja_existia_antes_da_regra_fica_com_5()
    {
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await db.CreateDatabaseAsync();

        // Dado o banco parado na migration anterior, com um bar dentro
        await using (var venues = DbContextDiscovery.Create(DbContextDiscovery.ContextTypes().Single(type => type.Name is "VenuesDbContext")))
        {
            venues.Database.SetConnectionString(connectionString);
            await venues.Database.MigrateAsync("ExternalSearches", ct);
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

        // Então o limite é 5, e dá para trocar
        (await factory.GetRulesAsync(rock)).VotesToRemove.Should().Be(5);
        await factory.RunOkAsync("venue", "--slug", "rock", "--votes-to-remove", "8");
        (await factory.GetRulesAsync(rock)).VotesToRemove.Should().Be(8);
    }

    // A linha desta regra, entre as da noite: depois delas vem uma linha em branco, ou o fim.
    private static string VotesRuleOf(string output)
    {
        var lines = output.Split('\n');
        var start = Array.FindIndex(lines, line => line is "Regras da noite" or "Regras da noite:");
        start.Should().BeGreaterThanOrEqualTo(0, "a saída tem as regras da noite: {0}", output);
        return lines.Skip(start + 1).TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal))
            .Should().ContainSingle(line => line.StartsWith(Line, StringComparison.Ordinal)).Subject;
    }
}
