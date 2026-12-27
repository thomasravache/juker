using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Juker.IntegrationTests.Catalog;
using Juker.IntegrationTests.Playback;
using Juker.IntegrationTests.Venues;
using Juker.IntegrationTests.Web.Guest;
using Juker.IntegrationTests.Web.Tv;
using Juker.Modules.Sessions.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Juker.IntegrationTests.Alerts;

/// <summary>O console do bar numa noite: o que ele conta, o que ele cala e o que nem chega a escrever.</summary>
[Trait("Category", "Integration")]
public sealed class ConsolePrivacyTests(PostgresFixture db)
{
    private const string Network = "203.0.113.9";
    private const string WrongPassword = "senha-errada-da-ana";
    private const string Webhook = $"https://avisos.exemplo/{AlertInbox.SecretPart}";

    private static readonly string[] QuietCategories =
        ["Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "System.Net.Http.HttpClient", "Juker.Infrastructure.Pipeline"];

    private static readonly Action<ILogger, string, Exception?> LogLeak =
        LoggerMessage.Define<string>(LogLevel.Warning, new EventId(1, nameof(LogLeak)), "vazou {Valor} aqui");

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Recusa_deixa_uma_linha_com_a_requisicao_e_o_bar_e_nenhuma_linha_tem_segredo()
    {
        // Dado o Bar do Rock com a Ana e a TV, tudo vindo de 203.0.113.9, e uma chave do YouTube que ele recusa
        using var youtube = new FakeHttpServer();
        var requests = new RequestIds();
        await using var host = new AlertsHost(db, Webhook, configure: factory => factory
            .UseYouTube(youtube)
            .ConfigureServices(services => services
                .AddSingleton<IStartupFilter>(new FixedAddress(IPAddress.Parse(Network)))
                .AddSingleton<IStartupFilter>(requests)));
        var rock = await host.AddBarAsync("rock", "Bar do Rock");
        await host.ImportAsync(rock, house: false, "Evidências");
        var password = await host.Factory.CreateStaffAsync("rock", "ana", "Ana");
        var pin = await host.CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.GetPinAsync(rock.Id, ct));
        var wrongCode = pin.Code is "4821" ? "4822" : "4821";

        // Quando a TV conecta e bate
        using var browser = host.Client();
        using var connected = await browser.EnterAsync("ana", password);
        var tvSession = connected.SetCookies().Should().ContainSingle().Subject.Value.ToString();
        using var tv = new BarTv(new TvClient(host.Client().UseSession(AccessPolicies.Tv, tvSession)), host.Clock);
        await tv.PlayAsync();

        // E um cliente erra o código e entra com o certo, e outro entra com o passe
        using var phone = new GuestPhone(host.Client(), host.Clock);
        using var other = new GuestPhone(host.Client(), host.Clock);
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", wrongCode))).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", pin.Code))).ShouldGoTo("/b/rock/buscar");
        (await other.SendAsync("/b/rock", ("comanda", 13), ("codigo", pin.Pass))).ShouldGoTo("/b/rock/buscar");

        // E a Ana erra e acerta a senha, e a planilha do YouTube é recusada
        using var refused = await SignInAsync(browser, WrongPassword);
        refused.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var entered = await SignInAsync(browser, password);
        var staffSession = entered.SetCookies().Should().ContainSingle().Subject.Value.ToString();
        (await host.Factory.RefuseSheetAsync(YouTubeShortcuts.Playlist("PLproibida"))).Should().Be(YouTubeShortcuts.KeyRefused);

        // Então a recusa do código está no console, com a requisição e o bar
        var lines = host.Log.Entries;
        var refusal = lines.Should().ContainSingle(line => string.Equals(line.Data.GetValueOrDefault("ErrorCode"), "PIN_INVALID", StringComparison.Ordinal)).Subject;
        refusal.Level.Should().Be("Warning");
        refusal.RequestId.Should().Be(requests.Of("POST /b/rock")[0]);
        refusal.VenueId.Should().Be($"{rock.Id.Value}");

        // E nenhuma linha tem o endereço de rede, os cookies, a senha, o passe ou a chave, e a busca acharia cada um
        string[] secrets =
        [
            Network, phone.Session!, other.Session!, phone.Cookie(GuestPhone.DeviceCookie)!, other.Cookie(GuestPhone.DeviceCookie)!, tvSession, staffSession,
            password, WrongPassword, pin.Pass, YouTubeShortcuts.Key, AlertInbox.SecretPart,
        ];
        ShouldBeInNoLine(lines, refusal, Has, secrets);

        // E os 4 dígitos do código também não, nem os do errado
        ShouldBeInNoLine(lines, refusal, HasCode, pin.Code, wrongCode);
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Pedir_abrir_a_fila_e_bater_no_meio_de_uma_musica_nao_escrevem_nenhuma_linha()
    {
        // Dado um cliente que já entrou e a TV no meio de uma música
        await using var host = new AlertsHost(db, Webhook);
        var rock = await host.AddBarAsync("rock", "Bar do Rock");
        await host.ImportAsync(rock, house: false, "Evidências");
        var song = await host.Factory.SearchByTitleAsync(rock, "Evidências");
        using var tv = await host.ConnectTvAsync(rock);
        await tv.PlayAsync();
        var pin = await host.CallAsync((ISessionsModule sessions, CancellationToken ct) => sessions.GetPinAsync(rock.Id, ct));
        using var phone = new GuestPhone(host.Client(), host.Clock);
        (await phone.SendAsync("/b/rock", ("comanda", 12), ("codigo", pin.Code))).ShouldGoTo("/b/rock/buscar");

        // E uma recusa, que prova que o console está sendo lido
        (await phone.SendAsync("/b/rock", ("comanda", 999), ("codigo", pin.Code))).Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        var before = host.Log.Entries.Count;
        before.Should().BePositive();

        // Quando ele pede, abre a fila e a TV bate
        (await phone.SendAsync("/b/rock/pedidos", ("mediaId", song.MediaId))).Status.Should().Be(HttpStatusCode.SeeOther);
        (await phone.GetAsync("/b/rock/fila")).ShouldBeOk().Text.Should().Contain("Evidências");
        (await phone.GetAsync("/b/rock/fila/trecho")).ShouldBeOk();
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        await tv.PlayAsync();

        // Então nada disso escreveu
        host.Log.Lines.Skip(before).Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Console_so_mostra_os_detalhes_do_que_nao_e_do_proprio_servidor()
    {
        // Dado uma planilha do YouTube, que faz chamadas de rede e consultas ao banco
        using var youtube = new FakeHttpServer();
        await using var host = new AlertsHost(db, Webhook, configure: factory => factory.UseYouTube(youtube));
        await host.AddBarAsync("rock", "Bar do Rock");
        await host.Factory.WriteSheetAsync(YouTubeShortcuts.Playlist("PLjukerTESTE01"));

        // Quando cada categoria tenta escrever nos dois níveis
        var logger = host.Factory.Services.GetRequiredService<ILoggerFactory>();
        foreach (var category in QuietCategories)
        {
            logger.CreateLogger($"{category}.Teste").IsEnabled(LogLevel.Information).Should().BeFalse("{0} só escreve a partir de Warning", category);
            logger.CreateLogger($"{category}.Teste").IsEnabled(LogLevel.Warning).Should().BeTrue();
        }

        logger.CreateLogger("Juker.Modules.Teste").IsEnabled(LogLevel.Information).Should().BeTrue();
        logger.CreateLogger("Juker.Modules.Teste").IsEnabled(LogLevel.Debug).Should().BeFalse();

        // Então no console estão as linhas do módulo e nenhuma das outras
        host.Log.Entries.Should().Contain(line => line.Category.StartsWith("Juker.Modules.Catalog", StringComparison.Ordinal));
        host.Log.Entries.Where(line => QuietCategories.Any(category => line.Category.StartsWith(category, StringComparison.Ordinal)))
            .Should().OnlyContain(line => !string.Equals(line.Level, "Information", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Redator_do_console_conhece_os_segredos_da_configuracao()
    {
        await using var host = new AlertsHost(db, Webhook, configure: factory => factory.UseSetting("YouTube:ApiKey", YouTubeShortcuts.Key));
        var database = host.Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker");
        var logger = host.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");
        string[] secrets = [Webhook, YouTubeShortcuts.Key, new NpgsqlConnectionStringBuilder(database).Password!, Network];

        // Quando alguém os escreve por engano
        foreach (var secret in secrets)
        {
            LogLeak(logger, secret, new InvalidOperationException($"falhou com {secret}"));
        }

        // Então a linha sai sem eles
        var lines = host.Log.Entries.Where(line => string.Equals(line.Category, "Juker.Teste", StringComparison.Ordinal)).ToList();
        lines.Should().HaveCount(secrets.Length)
            .And.OnlyContain(line => string.Equals(line.Message, "vazou [oculto] aqui", StringComparison.Ordinal));
        lines.Should().AllSatisfy(line =>
        {
            line.Data["Valor"].Should().Be("[oculto]");
            line.Exception.Should().Contain("falhou com [oculto]");
            secrets.Where(secret => Has(line, secret)).Should().BeEmpty();
        });
    }

    [Theory]
    [InlineData("texto-que-nao-e-conexao-9921")]
    [InlineData("Host=postgres;Port=abc;Password=senha-inventada-9921")]
    [Trait("Spec", "SPEC-0008:IT-03")]
    public async Task Conexao_que_o_Npgsql_nao_entende_e_segredo_por_inteiro(string connectionString)
    {
        await using var host = new AlertsHost(
            db, Webhook, configure: factory => factory.UseSetting("ConnectionStrings:juker", connectionString));
        var logger = host.Factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Juker.Teste");

        LogLeak(logger, connectionString, null);

        var line = host.Log.Entries.Should().ContainSingle(line => string.Equals(line.Category, "Juker.Teste", StringComparison.Ordinal)).Subject;
        line.Message.Should().Be("vazou [oculto] aqui");
        line.Data["Valor"].Should().Be("[oculto]");
    }

    private static async Task<HttpResponseMessage> SignInAsync(HttpClient browser, string password)
    {
        using var form = new FormUrlEncodedContent([KeyValuePair.Create("usuario", "ana"), KeyValuePair.Create("senha", password)]);
        return await browser.PostAsync(new Uri("/admin/entrar", UriKind.Relative), form, TestContext.Current.CancellationToken);
    }

    // Com o segredo posto de propósito numa linha de verdade, para a busca que não acha nada não passar por estar quebrada.
    private static void ShouldBeInNoLine(
        IReadOnlyList<ConsoleLine> lines, ConsoleLine sample, Func<ConsoleLine, string, bool> has, params string[] secrets)
    {
        foreach (var secret in secrets)
        {
            lines.Where(line => has(line, secret)).Should().BeEmpty();
            foreach (var field in new[] { "message", "data", "exception" })
            {
                has(sample.Leaking(field, secret), secret).Should().BeTrue("a busca acha {0} em {1}", secret, field);
            }
        }
    }

    private static bool Has(ConsoleLine line, string secret) =>
        line.Texts.Any(text => text.Contains(secret, StringComparison.OrdinalIgnoreCase));

    // O valor inteiro de um campo, ou uma palavra da mensagem ou da exceção.
    private static bool HasCode(ConsoleLine line, string code) =>
        line.Data.Values.Contains(code, StringComparer.Ordinal)
        || new[] { line.Message, line.Exception ?? "" }.Any(text =>
            Regex.IsMatch(text, $@"(?<![\w-]|\d[.,:]){code}(?![\w-]|[.,]\d)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));
}
