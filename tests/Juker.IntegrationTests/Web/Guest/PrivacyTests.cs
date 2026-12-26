using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>O que as telas do cliente não podem contar: no HTML, no endereço e no log, com todos os níveis ligados.</summary>
[Trait("Category", "Integration")]
public sealed class PrivacyTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0024:IT-01")]
    public async Task Passe_sessao_aparelho_e_rede_nao_aparecem_no_HTML_nem_no_endereco_nem_no_log()
    {
        // Dado o log do host inteiro guardado
        using var logs = new RecordingLoggerProvider();
        await using var site = await GuestSite.OpenAsync(db, factory => factory.ConfigureServices(services => RecordEverything(services, logs)));
        await site.AddSongsAsync(["Evidências", "Boate Azul"], house: ["Tempo Perdido"]);
        using var phone = site.Phone();
        using var other = site.Phone();
        var pass = (await site.PinAsync()).Pass;
        var wrong = new string('w', 22);
        List<GuestPage> pages = [];
        List<string> sessions = [];

        // Quando dois celulares usam todas as telas: entram com erro e com acerto, buscam, pedem, tiram, trocam de comanda e saem
        pages.Add(await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", wrong)));
        pages.Add(await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", pass)));
        pages.Add(await other.SendAsync("/b/rock", ("comanda", 12), ("codigo", pass)));
        sessions.AddRange([phone.Session!, other.Session!]);
        await site.RequestAsync(12, "Boate Azul", other.Device);
        pages.Add(await phone.GetAsync("/b/rock/buscar"));
        var asked = await phone.SendAsync("/b/rock/pedidos", ("mediaId", (await site.SongAsync("Evidências")).MediaId), ("q", "evidencias"));
        pages.Add(asked);
        pages.Add(await phone.GetAsync(asked.Location!));
        pages.Add(await phone.GetAsync("/b/rock/fila/trecho"));
        pages.Add(await phone.SendAsync("/b/rock/pedidos", ("mediaId", "abc")));
        pages.Add(await phone.SendAsync("/b/rock", ("comanda", 13), ("codigo", pass)));
        sessions.Add(phone.Session!);
        pages.Add(await phone.SendAsync("/b/rock/sair"));
        pages.Select(page => page.Status).Distinct()
            .Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.SeeOther, HttpStatusCode.UnprocessableEntity]);
        sessions.Should().HaveCount(3).And.OnlyHaveUniqueItems();

        // Então nada disso está nas páginas, no endereço a que elas levam nem no log
        string[] secrets =
        [
            pass, wrong, .. sessions, GuestSite.Network,
            $"{phone.Device:D}", $"{phone.Device:N}", $"{other.Device:D}", $"{other.Device:N}",
        ];
        var written = logs.Records.Select(record => record.FullText).ToList();
        written.Should().Contain(line => line.Contains("/b/rock/fila/trecho", StringComparison.Ordinal), "o log guarda tudo");
        foreach (var secret in secrets)
        {
            pages.Where(page => page.Html.Contains(secret, StringComparison.OrdinalIgnoreCase)
                || page.Location?.Contains(secret, StringComparison.OrdinalIgnoreCase) == true).Should().BeEmpty();
            written.Where(line => line.Contains(secret, StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
        }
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
}
