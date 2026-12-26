using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.IntegrationTests.Venues;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O que o painel não pode contar: no HTML e no log, com todos os níveis ligados.</summary>
[Trait("Category", "Integration")]
public sealed class PrivacyTests(PostgresFixture db)
{
    [Fact]
    [Trait("Spec", "SPEC-0023:IT-03")]
    public async Task Aparelho_sessao_senha_e_passe_nao_aparecem_no_HTML_nem_no_log_e_o_codigo_da_TV_so_na_tela()
    {
        // Dado um bar com pedidos de dois aparelhos e o log inteiro guardado
        using var logs = new RecordingLoggerProvider();
        await using var site = await AdminSite.OpenAsync(db, factory => factory.ConfigureServices(services => RecordEverything(services, logs)));
        await site.AddSongsAsync(["Evidências", "Boate Azul", "Tempo Perdido"], house: ["Anna Júlia"]);
        var (one, other) = (Guid.NewGuid(), Guid.NewGuid());
        await site.RequestAsync(12, "Evidências", device: one);
        using var tv = await site.ConnectTvAsync();
        await tv.IdleAsync();
        var waiting = await site.RequestAsync(12, "Boate Azul", device: other);
        await site.RequestAsync(7, "Tempo Perdido", device: other);
        var session = await site.Factory.OpenSessionAsync(AdminSite.UserName, site.Password);
        using var ana = site.Browser();
        List<string> pages = [];
        List<string> codes = [];
        List<string> passes = [];

        // Quando a Ana erra a senha, entra, olha três códigos da TV e usa os botões
        const string Wrong = "senha-errada-da-ana";
        pages.Add((await ana.SendAsync("/admin/entrar", ("usuario", AdminSite.UserName), ("senha", Wrong))).Html);
        (await ana.SendAsync("/admin/entrar", ("usuario", AdminSite.UserName), ("senha", site.Password))).ShouldGoTo("/admin");
        ana.Http.UseSession(AccessPolicies.Staff, session.Token);
        for (var turn = 0; turn < 3; turn++)
        {
            site.Factory.Time.Advance(TimeSpan.FromMinutes(16));
            var pin = await site.PinAsync();
            codes.Add(pin.Code);
            passes.Add(pin.Pass);
            var page = (await ana.OpenAsync()).ShouldBeOk();
            page.Text.Should().Contain($"Código da TV: {pin.Code}");
            pages.Add(page.Html);
            pages.Add((await ana.GetAsync("/admin/trecho")).ShouldBeOk().Html);
            pages.Add((await ana.SendAsync("/admin/bloquear", ("comanda", "abc"))).ShouldRefuse("Comanda inválida.").Html);
        }

        (await ana.SendAsync($"/admin/fila/{waiting.RequestId}/remover")).ShouldGoTo("/admin");
        (await ana.SendAsync("/admin/bloquear", ("comanda", 12))).ShouldGoTo("/admin");
        (await ana.SendAsync("/admin/recomecar")).ShouldGoTo("/admin");
        (await ana.SendAsync("/admin/sair")).ShouldGoTo("/admin/entrar");

        // Então nada disso está nas páginas nem no log
        string[] secrets = [$"{one:D}", $"{other:D}", $"{one:N}", $"{other:N}", session.Token, site.Password, Wrong, .. passes];
        var written = logs.Records.Select(record => record.FullText).ToList();
        written.Should().NotBeEmpty();
        foreach (var secret in secrets)
        {
            pages.Where(page => page.Contains(secret, StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
            written.Where(line => line.Contains(secret, StringComparison.OrdinalIgnoreCase)).Should().BeEmpty();
        }

        // E o código também não. Quatro números soltos podem ser outra coisa, como um tamanho: os três, não.
        codes.Distinct(StringComparer.Ordinal).Count(code => written.Exists(line => HasNumber(line, code)))
            .Should().BeLessThan(2, "o código da TV não vai para o log");
        HasNumber($"Código da TV: {codes[0]}", codes[0]).Should().BeTrue();
    }

    private static bool HasNumber(string text, string code) =>
        Regex.IsMatch(text, $@"(?<![\w.,:-]){code}(?![\w.,-])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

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
