using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Web.Admin;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Venues;

/// <summary>O aceite dos termos de uso no módulo: um por bar, para a versão em vigor (SPEC-0047, seção 6).</summary>
[Trait("Category", "Integration")]
public sealed class VenueTermsTests(PostgresFixture db)
{
    private static readonly VenueTerms NotAccepted = new(VenueTerms.CurrentVersion, AcceptedBy: null, AcceptedAt: null);
    private static readonly Error Outdated = new("TERMS_OUTDATED", "O texto mudou. Leia de novo antes de aceitar.", ErrorType.Conflict);

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Vale_o_primeiro_aceite_da_versao_em_vigor_e_so_para_o_bar_de_quem_aceitou()
    {
        // Dado o Rock, da Ana e do Beto, e o Samba
        await using var factory = new JukerApiFactory(db);
        var (ana, beto) = await CreateRockAsync(factory);
        var samba = await factory.CreateVenueAsync("samba", "Bar do Samba");
        VenueTerms.CurrentVersion.Should().Be(1);
        (await factory.GetTermsAsync(ana.Venue)).Should().Be(NotAccepted);

        // Quando a versão não é a em vigor, então nada é gravado
        foreach (var version in new[] { 0, 2, -1, int.MinValue, int.MaxValue })
        {
            (await factory.AcceptTermsAsync(ana, version)).Error.Should().Be(Outdated);
        }

        (await factory.GetTermsAsync(ana.Venue)).Should().Be(NotAccepted);

        // Quando a Ana aceita, e o Beto depois dela, então vale o dela
        var accepted = NotAccepted with { AcceptedBy = "Ana", AcceptedAt = factory.Time.GetUtcNow() };
        (await factory.AcceptTermsAsync(ana)).Error.Should().BeNull();
        (await factory.GetTermsAsync(ana.Venue)).Should().Be(accepted);
        factory.Time.Advance(TimeSpan.FromHours(3));
        (await factory.AcceptTermsAsync(beto)).Error.Should().BeNull();
        (await factory.GetTermsAsync(ana.Venue)).Should().Be(accepted);

        // E o nome é o de quem aceitou, mesmo que a pessoa o troque depois: é a prova do bar
        await factory.RunOkAsync("staff", "--venue", "rock", "--user", "ana", "--name", "Outra Pessoa");
        (await factory.GetTermsAsync(ana.Venue)).Should().Be(accepted);

        // E o Samba continua sem aceite
        (await factory.GetTermsAsync(samba.Id)).Should().Be(NotAccepted);
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Aceites_ao_mesmo_tempo_dao_certo_e_um_so_fica_guardado_com_uma_linha_de_log()
    {
        const int Each = 4;
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.RecordEverything(logs));
        var (ana, beto) = await CreateRockAsync(factory);
        var start = logs.Records.Count;

        // Quando a Ana e o Beto aceitam no mesmo instante, de vários aparelhos
        var ct = TestContext.Current.CancellationToken;
        var together = new Rendezvous(2 * Each);
        var results = await Task.WhenAll(Enumerable.Range(0, 2 * Each).Select(number => Task.Run(
            async () =>
            {
                await together.ArriveAsync(ct);
                return await factory.AcceptTermsAsync(number % 2 == 0 ? ana : beto);
            },
            ct)));

        // Então todos dão certo, e o guardado é de um deles
        results.Select(result => result.Error).Should().AllSatisfy(error => error.Should().BeNull());
        var terms = await factory.GetTermsAsync(ana.Venue);
        terms.AcceptedBy.Should().BeOneOf("Ana", "Beto");
        terms.AcceptedAt.Should().Be(factory.Time.GetUtcNow());

        // E a única linha de log é a dele
        var winner = terms.AcceptedBy is "Ana" ? ana : beto;
        LinesOf(logs, start, ana, beto).Should().ContainSingle().Which.Message.Should().Contain($"{winner.StaffId}");
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task O_aceite_deixa_uma_linha_de_log_com_o_bar_quem_foi_e_a_versao_sem_o_nome()
    {
        using var logs = new RecordingLoggerProvider();
        await using var factory = new JukerApiFactory(db);
        factory.ConfigureServices(services => services.RecordEverything(logs));

        // Um nome que não aparece por acaso em outra linha
        var (ana, beto) = await CreateRockAsync(factory, name: "Zirigumtum");
        var start = logs.Records.Count;

        // Quando a versão é recusada, então não há linha
        (await factory.AcceptTermsAsync(ana, version: 0)).Error.Should().Be(Outdated);
        LinesOf(logs, start, ana, beto).Should().BeEmpty();

        // Quando ela aceita, e o Beto depois, então a linha é uma só, a do aceite guardado
        (await factory.AcceptTermsAsync(ana)).Error.Should().BeNull();
        (await factory.AcceptTermsAsync(beto)).Error.Should().BeNull();
        var line = LinesOf(logs, start, ana, beto).Should().ContainSingle().Subject;
        line.Level.Should().Be(LogLevel.Information);
        line.Message.Should().ContainAll($"{ana.Venue.Value}", $"{ana.StaffId}");
        line.Message.Replace($"{ana.Venue.Value}", "", StringComparison.Ordinal).Replace($"{ana.StaffId}", "", StringComparison.Ordinal)
            .Should().MatchRegex(@"\b1\b", "a linha diz a versão");

        // E o nome não vai para o log, nem com todos os níveis
        logs.Records.Skip(start).Where(record => record.FullText.Contains("Zirigumtum", StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0047:IT-01")]
    [Trait("Spec", "SPEC-0047:IT-02")]
    public async Task Aceite_de_uma_versao_antiga_nao_abre_o_painel_e_o_bar_aceita_de_novo()
    {
        // Dado que a Ana aceitou a versão de antes da que está em vigor
        await using var before = new JukerApiFactory(db);
        var (ana, beto) = await CreateRockAsync(before);
        var rows = await DatabaseRows.ReadAsync(before);
        (await before.AcceptTermsAsync(ana)).Error.Should().BeNull();
        (await before.GetTermsAsync(ana.Venue)).Accepted.Should().BeTrue();
        await MakeOlderAsync(before, [.. (await DatabaseRows.ReadAsync(before)).Except(rows).Select(row => row.Table).Distinct(StringComparer.Ordinal)]);

        // Quando o Juker sobe com a versão nova
        await using var after = new JukerApiFactory(db);
        after.UseSetting("ConnectionStrings:juker", ConnectionStringOf(before));
        (await after.GetTermsAsync(ana.Venue)).Should().Be(NotAccepted);

        // Então o painel está fechado, e o aceite do Beto o abre
        var password = VenuesShortcuts.ShownPassword(await after.RunOkAsync("staff", "--venue", "rock", "--user", "beto"));
        var session = await after.OpenSessionAsync("beto", password);
        using var panel = new PanelClient(after.CreateClient(new() { AllowAutoRedirect = false, HandleCookies = false }));
        panel.Http.UseSession(AccessPolicies.Staff, session.Token);
        (await panel.OpenAsync()).ShouldGoTo("/admin/termos");
        (await after.AcceptTermsAsync(beto)).Error.Should().BeNull();
        (await after.GetTermsAsync(ana.Venue)).Should().Be(NotAccepted with { AcceptedBy = "Beto", AcceptedAt = after.Time.GetUtcNow() });
        (await panel.OpenAsync()).Status.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<(StaffIdentity Ana, StaffIdentity Beto)> CreateRockAsync(JukerApiFactory factory, string name = "Ana")
    {
        await factory.CreateVenueAsync("rock", "Bar do Rock");
        var ana = await factory.OpenSessionAsync("ana", await factory.CreateStaffAsync("rock", "ana", name));
        var beto = await factory.OpenSessionAsync("beto", await factory.CreateStaffAsync("rock", "beto", "Beto"));
        return (ana.Staff, beto.Staff);
    }

    // As linhas do Juker, a partir desta posição, que dizem uma destas pessoas.
    private static List<LogRecord> LinesOf(RecordingLoggerProvider logs, int start, params StaffIdentity[] people) =>
    [
        .. logs.Records.Skip(start)
            .Where(record => record.Category.StartsWith("Juker.", StringComparison.Ordinal))
            .Where(record => people.Any(person => record.Message.Contains($"{person.StaffId}", StringComparison.OrdinalIgnoreCase))),
    ];

    private static string ConnectionStringOf(JukerApiFactory factory) =>
        factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;

    /// <summary>
    /// Troca por 0 todo número 1 das tabelas em que o aceite apareceu: um deles é a versão. Assim o teste não depende dos nomes que
    /// o módulo escolheu.
    /// </summary>
    private static async Task MakeOlderAsync(JukerApiFactory factory, string[] tables)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var dataSource = NpgsqlDataSource.Create(ConnectionStringOf(factory));
        var updates = new List<string>();
        await using (var command = dataSource.CreateCommand(
            """
            SELECT format('UPDATE %I.%I SET %I = 0 WHERE %I = 1', table_schema, table_name, column_name, column_name)
            FROM information_schema.columns
            WHERE format('%I.%I', table_schema, table_name) = ANY($1) AND data_type IN ('smallint', 'integer', 'bigint')
            """))
        {
            command.Parameters.Add(new() { Value = tables });
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                updates.Add(reader.GetString(0));
            }
        }

        var changed = 0;
        foreach (var update in updates)
        {
            await using var command = dataSource.CreateCommand(update);
            changed += await command.ExecuteNonQueryAsync(ct);
        }

        changed.Should().BePositive("o banco guarda a versão aceita, num número");
    }
}
