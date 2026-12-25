using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Venues;

[Trait("Category", "Integration")]
public sealed class StaffPrivacyTests(PostgresFixture db)
{
    private const string Network = "rede-do-teste-4471";

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "vazou {Secret}");

    [Fact]
    [Trait("Spec", "SPEC-0011:IT-04")]
    public async Task Senha_mostrada_entra_escrita_de_outro_jeito_e_nenhum_segredo_fica_no_banco_nem_no_log()
    {
        // Dado o Bar do Rock e um log que guarda tudo, em todos os níveis
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => RecordEverything(services, logs));
        var rock = await factory.CreateVenueAsync("rock", "Bar do Rock");

        // Quando a Ana é cadastrada
        var output = await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana", "--name", "Ana");
        var shown = VenuesShortcuts.ShownPassword(output);
        output.Should().Be(
            $"""
            Usuário criado: ana (Ana)
            Bar: Bar do Rock (rock)
            Senha: {shown}
            Painel: /admin/entrar

            Guarde a senha agora: ela não aparece de novo.
            """);

        // E entra digitando em maiúsculas, com espaços no lugar dos hífens e em volta do usuário
        var typed = shown.ToUpperInvariant().Replace('-', ' ');
        var session = await factory.OpenSessionAsync(" ANA ", typed, Network);

        // Então a sessão é dela, no bar dela, por 30 dias
        session.Staff.Name.Should().Be("Ana");
        session.Staff.Venue.Should().Be(rock.Id);
        session.ExpiresAt.Should().BeExactly(new DateTimeOffset(2030, 1, 31, 12, 0, 0, TimeSpan.Zero));
        (await factory.FindSessionAsync(session.Token)).Should().Be(session.Staff);

        // E a senha, o código da sessão e a rede não ficam em lugar nenhum
        string[] secrets = [shown, shown.Replace("-", string.Empty, StringComparison.Ordinal), typed, session.Token, Network];
        await AssertNotInDatabaseAsync(factory, secrets, session.Token);
        AssertNotInLog(factory, logs, secrets);
    }

    private static void RecordEverything(IServiceCollection services, RecordingLoggerProvider logs)
    {
        services.RemoveAll<ILoggerProvider>();
        services.AddSingleton<ILoggerProvider>(logs);
        services.PostConfigure<LoggerFilterOptions>(options =>
        {
            options.Rules.Clear();
            options.MinLevel = LogLevel.Trace;
        });
    }

    private static async Task AssertNotInDatabaseAsync(JukerApiFactory factory, string[] secrets, string token)
    {
        var rows = await DatabaseRows.ReadAsync(factory);
        rows.Where(row => HasAny(row.Text, secrets)).Should().BeEmpty();

        // A mesma busca acha o que está lá: a pessoa e o hash do código.
        rows.Should().Contain(row => HasAny(row.Text, "ana"));
        rows.Should().ContainSingle(row => HasAny(row.Text, DatabaseRows.HashText(token)));
    }

    private static void AssertNotInLog(JukerApiFactory factory, RecordingLoggerProvider logs, string[] secrets)
    {
        // Nem com o SQL dos comandos no log, que só sai no nível Debug.
        logs.EntityFramework.Should().Contain(
            record => record.Level == LogLevel.Debug && record.Message.Contains("INSERT", StringComparison.Ordinal));
        logs.Records.Where(record => HasAny(record.FullText, secrets)).Should().BeEmpty();

        // A mesma busca acha cada segredo quando ele está lá.
        var logger = factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");
        foreach (var secret in secrets)
        {
            LogLeak(logger, secret, null);
        }

        logs.Records.Where(record => HasAny(record.FullText, secrets)).Should().HaveCount(secrets.Length);
    }

    // Como texto, como o Postgres mostra uma coluna de bytes e em base64.
    private static bool HasAny(string text, params string[] secrets) => secrets.Any(secret =>
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        return text.Contains(secret, StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToHexString(bytes), StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToBase64String(bytes), StringComparison.Ordinal);
    });
}
