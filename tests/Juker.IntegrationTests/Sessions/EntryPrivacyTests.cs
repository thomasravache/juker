using System.Buffers.Text;
using System.Text;
using AwesomeAssertions;
using Juker.IntegrationTests.Cli;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Sessions.Contracts;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Sessions;

[Trait("Category", "Integration")]
public sealed class EntryPrivacyTests(PostgresFixture db)
{
    private const string Network = "rede-do-teste-4471";

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Trace, new EventId(1, nameof(LogLeak)), "vazou {Secret}");

    [Fact]
    [Trait("Spec", "SPEC-0013:IT-02")]
    public async Task Codigo_e_passe_abrem_sessoes_da_mesma_comanda_e_nenhum_segredo_fica_no_banco_nem_no_log()
    {
        // Dado dois aparelhos e um log que guarda tudo, em todos os níveis
        using var logs = new RecordingLoggerProvider();
        await using var host = await SessionsHost.StartAsync(db, services => RecordEverything(services, logs));
        var pin = await host.PinAsync();
        var (one, other) = (Guid.NewGuid(), Guid.NewGuid());

        // Quando os dois entram com a comanda 12, um com o código e o outro com o passe
        var byCode = await host.OpenAsync(one, 12, pin.Code, Network);
        var byPass = await host.OpenAsync(other, 12, pin.Pass, Network);

        // Então cada um tem a própria sessão, da comanda 12, nesta noite, até as 06:00 do dia seguinte em São Paulo
        byPass.Token.Should().NotBe(byCode.Token);
        foreach (var (session, device) in new[] { (byCode, one), (byPass, other) })
        {
            session.Guest.Should().Be(new GuestIdentity(SessionsHost.Rock.Id, new DateOnly(2030, 1, 1), 12, device));
            session.ExpiresAt.Should().BeExactly(new DateTimeOffset(2030, 1, 2, 9, 0, 0, TimeSpan.Zero));
            (await host.FindAsync(session)).Should().Be(session.Guest);
        }

        // E os códigos de sessão, o passe e a rede não ficam em lugar nenhum
        string[] secrets = [byCode.Token, byPass.Token, pin.Pass, Network];
        await AssertNotInDatabaseAsync(host, secrets, byCode.Token, byPass.Token);
        AssertNotInLog(host, logs, secrets);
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

    private static async Task AssertNotInDatabaseAsync(SessionsHost host, string[] secrets, params string[] tokens)
    {
        var rows = await DatabaseRows.ReadAsync(host.Factory);
        rows.Where(row => HasAny(row.Text, secrets)).Should().BeEmpty();
        foreach (var token in tokens)
        {
            rows.Should().ContainSingle(row => row.Mentions(DatabaseRows.HashText(token)), "do código de sessão fica o hash");
        }

        // A mesma busca acha cada segredo quando ele está lá, como texto e como bytes.
        var values = string.Join(", ", secrets.Select(secret => $"('{secret}')"));
        await ModuleTables.ExecuteAsync(
            host.ConnectionString,
            $"""
            CREATE TABLE public.vazamento_texto AS SELECT secret FROM (VALUES {values}) AS leak (secret);
            CREATE TABLE public.vazamento_bytes AS SELECT convert_to(secret, 'UTF8') AS secret FROM public.vazamento_texto;
            """,
            TestContext.Current.CancellationToken);
        var leaked = await DatabaseRows.ReadAsync(host.Factory);
        foreach (var secret in secrets)
        {
            leaked.Where(row => HasAny(row.Text, secret)).Should().HaveCount(2);
        }
    }

    private static void AssertNotInLog(SessionsHost host, RecordingLoggerProvider logs, string[] secrets)
    {
        // Nem com o SQL dos comandos no log, que só sai no nível Debug.
        logs.EntityFramework.Should().Contain(
            record => record.Level == LogLevel.Debug && record.Message.Contains("INSERT", StringComparison.Ordinal));
        logs.Records.Where(record => HasAny(record.FullText, secrets)).Should().BeEmpty();

        // A mesma busca acha cada segredo quando ele está lá.
        var logger = host.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");
        foreach (var secret in secrets)
        {
            LogLeak(logger, secret, null);
            logs.Records.Should().ContainSingle(record => HasAny(record.FullText, secret));
        }
    }

    // Como texto, em hexadecimal (que é como o Postgres mostra uma coluna de bytes) e em base64; do código de sessão e do
    // passe, também os bytes que o base64url deles representa.
    private static bool HasAny(string text, params string[] secrets) => secrets.Any(secret =>
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        return text.Contains(secret, StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToHexString(bytes), StringComparison.OrdinalIgnoreCase)
            || text.Contains(Convert.ToBase64String(bytes), StringComparison.Ordinal)
            || (!string.Equals(secret, Network, StringComparison.Ordinal) && text.Contains(Convert.ToHexString(Base64Url.DecodeFromChars(secret)), StringComparison.OrdinalIgnoreCase));
    });
}
