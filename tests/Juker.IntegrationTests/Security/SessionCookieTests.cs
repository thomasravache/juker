using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Juker.IntegrationTests.Security;

[Trait("Category", "Integration")]
public sealed class SessionCookieTests(PostgresFixture db)
{
    private const string PlainHttp = "http://juker.test";

    private static readonly DateTimeOffset OneOClock = new(2030, 1, 1, 13, 0, 0, TimeSpan.Zero);

    // Política, endereço, nome do cookie, rota de prova e para onde ela manda quem não entrou.
    public static TheoryData<string, string, string, string, string?> Cookies => new()
    {
        { AccessPolicies.Guest, AccessHost.Site, "__Host-juker-cliente", AccessHost.GuestProbe, "/b/rock" },
        { AccessPolicies.Guest, AccessHost.Localhost, "juker-cliente", AccessHost.GuestProbe, "/b/rock" },
        { AccessPolicies.Staff, AccessHost.Site, "__Host-juker-equipe", AccessHost.StaffProbe, "/admin/entrar" },
        { AccessPolicies.Staff, AccessHost.Localhost, "juker-equipe", AccessHost.StaffProbe, "/admin/entrar" },
        { AccessPolicies.Tv, AccessHost.Site, "__Host-juker-tv", AccessHost.TvProbe, null },
        { AccessPolicies.Tv, AccessHost.Localhost, "juker-tv", AccessHost.TvProbe, null },
    };

    [Theory]
    [MemberData(nameof(Cookies))]
    [Trait("Spec", "SPEC-0009:IT-06")]
    public async Task Entrar_grava_o_cookie_da_tabela_e_sair_o_apaga(string policy, string address, string name, string probe, string? entry)
    {
        await using var host = new AccessHost(db);
        var token = await host.OpenAsync(policy);
        using var client = host.Client(address);

        // Quando o acesso entra por 1 hora, às 12:00
        using var entered = await PostAsync(client, "/_prova/entrar", policy, token);

        // Então o cookie tem o nome e os atributos da tabela e vence às 13:00
        entered.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var cookie = SingleCookie(entered);
        ShouldHaveTheAttributes(cookie, name, secure: address.StartsWith("https:", StringComparison.Ordinal));
        cookie.Value.ToString().Should().Be(token);
        cookie.Expires.Should().Be(OneOClock);

        // E, mandado de volta, abre a rota
        using (var opened = await GetAsync(client, probe, $"{cookie.Name}={cookie.Value}"))
        {
            await opened.ShouldBeVenueAsync(host.Rock);
        }

        // Quando sai, então o cookie volta vazio e vencido, com os mesmos atributos, para o navegador o apagar
        using var left = await PostAsync(client, "/_prova/sair", policy, token);
        left.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var expired = SingleCookie(left);
        ShouldHaveTheAttributes(expired, name, secure: address.StartsWith("https:", StringComparison.Ordinal));
        expired.Value.ToString().Should().BeEmpty();
        expired.Expires.Should().BeBefore(host.Time.GetUtcNow());

        // E sem ele a rota manda entrar
        using var closed = await GetAsync(client, probe, cookies: null);
        await closed.ShouldAskToEnterAsync(entry);
    }

    [Fact]
    [Trait("Spec", "SPEC-0009:IT-06")]
    public async Task Cada_endereco_so_le_o_cookie_com_o_nome_dele()
    {
        // Dado uma sessão da equipe que vale
        await using var host = new AccessHost(db);
        var token = await host.OpenAsync(AccessPolicies.Staff);

        foreach (var (address, right, wrong) in new[]
        {
            (AccessHost.Site, "__Host-juker-equipe", "juker-equipe"),
            (AccessHost.Localhost, "juker-equipe", "__Host-juker-equipe"),
        })
        {
            using var client = host.Client(address);

            // Quando o código vem no nome do outro endereço, então não vale; no nome certo, vale
            using var refused = await GetAsync(client, AccessHost.StaffProbe, $"{wrong}={token}");
            await refused.ShouldAskToEnterAsync("/admin/entrar");
            using var opened = await GetAsync(client, AccessHost.StaffProbe, $"{right}={token}");
            await opened.ShouldBeVenueAsync(host.Rock);
        }
    }

    [Theory]
    [InlineData(AccessPolicies.Guest, "juker-cliente", AccessHost.GuestProbe, "/b/rock")]
    [InlineData(AccessPolicies.Staff, "juker-equipe", AccessHost.StaffProbe, "/admin/entrar")]
    [InlineData(AccessPolicies.Tv, "juker-tv", AccessHost.TvProbe, null)]
    [Trait("Spec", "SPEC-0009:IT-06")]
    public async Task Em_HTTP_fora_de_localhost_nada_e_gravado_nem_lido_e_o_log_avisa(string policy, string name, string probe, string? entry)
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = new AccessHost(db, services => services.AddSingleton<ILoggerProvider>(logs));
        var token = await host.OpenAsync(policy);

        // Dado que em HTTPS o cookie é gravado, sem aviso
        using (var secure = host.Client())
        using (var entered = await PostAsync(secure, "/_prova/entrar", policy, token))
        {
            SingleCookie(entered).Value.ToString().Should().Be(token);
            Warnings(logs).Should().BeEmpty();
        }

        // Quando alguém entra e sai em http://juker.test, então nenhum cookie é gravado
        using var client = host.Client(PlainHttp);
        using (var entered = await PostAsync(client, "/_prova/entrar", policy, token))
        {
            entered.StatusCode.Should().Be(HttpStatusCode.NoContent);
            entered.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        }

        // E o log avisa, sem mostrar o código
        Warnings(logs).Should().NotBeEmpty().And.AllSatisfy(warning => warning.FullText.Should().NotContain(token));

        using (var left = await PostAsync(client, "/_prova/sair", policy, token))
        {
            left.StatusCode.Should().Be(HttpStatusCode.NoContent);
            left.Headers.Contains(HeaderNames.SetCookie).Should().BeFalse();
        }

        // E o cookie que o navegador mandar, com qualquer um dos nomes, é ignorado
        using var response = await GetAsync(client, probe, $"{name}={token}; __Host-{name}={token}");
        await response.ShouldAskToEnterAsync(entry);
    }

    private static void ShouldHaveTheAttributes(SetCookieHeaderValue cookie, string name, bool secure)
    {
        cookie.Name.ToString().Should().Be(name);
        cookie.HttpOnly.Should().BeTrue();
        cookie.SameSite.Should().Be(SameSiteMode.Lax);
        cookie.Path.ToString().Should().Be("/");
        cookie.Domain.HasValue.Should().BeFalse("o cookie é só deste endereço");
        cookie.Secure.Should().Be(secure);
    }

    // Só os do Juker: o ASP.NET tem avisos próprios.
    private static List<LogRecord> Warnings(RecordingLoggerProvider logs) =>
        [.. logs.Records.Where(record => record.Level == LogLevel.Warning && record.Category.StartsWith("Juker.", StringComparison.Ordinal))];

    private static SetCookieHeaderValue SingleCookie(HttpResponseMessage response)
    {
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var values).Should().BeTrue("a resposta grava o cookie");
        return SetCookieHeaderValue.Parse(values.Should().ContainSingle().Subject);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string policy, string token) =>
        client.PostAsJsonAsync(new Uri(path, UriKind.Relative), new { policy, token }, TestContext.Current.CancellationToken);

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? cookies)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (cookies is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, cookies);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
