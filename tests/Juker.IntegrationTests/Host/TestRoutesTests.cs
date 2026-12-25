using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Host;

[Trait("Category", "Integration")]
public sealed class TestRoutesTests
{
    private const string E2EEnvironment = "E2E";
    private const string ClockAdvancePath = "/_test/clock/advance";
    private const string PingPath = "/_test/ping";
    private const string OtherMachine = "203.0.113.7";
    private const string SixtySeconds = """{"seconds":60}""";

    // O relógio do E2E anda junto com o real; a folga cobre só a duração do teste.
    private static readonly TimeSpan RealTimeSlack = TimeSpan.FromSeconds(50);

    [Theory]
    [InlineData("127.0.0.1", null, StatusCodes.Status204NoContent)]
    [InlineData("::1", null, StatusCodes.Status204NoContent)]
    [InlineData("::ffff:127.0.0.1", null, StatusCodes.Status204NoContent)]
    [InlineData(null, null, StatusCodes.Status204NoContent)]
    [InlineData(OtherMachine, null, StatusCodes.Status404NotFound)]
    [InlineData("172.18.0.1", null, StatusCodes.Status404NotFound)]
    [InlineData("127.0.0.1", OtherMachine, StatusCodes.Status404NotFound)]
    [InlineData("127.0.0.1", "127.0.0.1", StatusCodes.Status404NotFound)]
    [InlineData(null, OtherMachine, StatusCodes.Status404NotFound)]
    [InlineData(OtherMachine, "127.0.0.1", StatusCodes.Status404NotFound)]
    [Trait("Spec", "SPEC-0033:IT-08")]
    public async Task So_a_propria_maquina_sem_proxy_adianta_o_relogio(string? remoteAddress, string? forwardedFor, int expectedStatus)
    {
        // Dado o host em E2E
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment);
        var time = factory.Services.GetRequiredService<TimeProvider>();
        var before = time.GetUtcNow();

        // Quando alguém pede para adiantar 60 segundos
        var context = await SendAsync(factory, HttpMethods.Post, ClockAdvancePath, SixtySeconds, remoteAddress, forwardedFor);

        // Então só a própria máquina consegue; para os outros a rota não existe e o relógio não anda
        context.Response.StatusCode.Should().Be(expectedStatus);
        var advanced = time.GetUtcNow() - before;
        if (expectedStatus == StatusCodes.Status204NoContent)
        {
            advanced.Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(60));
        }
        else
        {
            advanced.Should().BeLessThan(RealTimeSlack);
        }
    }

    [Theory]
    [InlineData("GET", PingPath, null)]
    [InlineData("GET", "/_TEST/ping", null)]
    [InlineData("POST", ClockAdvancePath, "{")]
    [InlineData("PUT", ClockAdvancePath, SixtySeconds)]
    [InlineData("GET", "/_test", null)]
    [InlineData("GET", "/_test/nada", null)]
    [Trait("Spec", "SPEC-0033:IT-08")]
    public async Task De_outra_maquina_todo_metodo_corpo_e_endereco_da_404(string method, string path, string? body)
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment);

        // A página de teste existe para a própria máquina: o 404 de fora não é porque ela falta
        var own = await SendAsync(factory, HttpMethods.Get, PingPath, body: null, "127.0.0.1", forwardedFor: null);
        own.Response.StatusCode.Should().Be(StatusCodes.Status200OK);

        var other = await SendAsync(factory, method, path, body, OtherMachine, forwardedFor: null);
        other.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-08")]
    public async Task Com_o_ASPNET_trocando_o_endereco_pelo_do_cabecalho_quem_vem_de_fora_nao_passa_por_maquina_local()
    {
        // Dado o host em E2E com a opção do ASP.NET que troca o endereço da conexão pelo do X-Forwarded-For
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment, forwardedHeaders: true);
        var time = factory.Services.GetRequiredService<TimeProvider>();
        var before = time.GetUtcNow();

        // Quando outra máquina diz que é a local
        var context = await SendAsync(factory, HttpMethods.Post, ClockAdvancePath, SixtySeconds, OtherMachine, forwardedFor: "127.0.0.1");

        // Então o ASP.NET trocou mesmo o endereço (apagou o cabeçalho e guardou o original), e ainda assim a rota não existe
        context.Request.Headers.Should().NotContainKey("X-Forwarded-For");
        context.Request.Headers["X-Original-For"].ToString().Should().StartWith(OtherMachine);
        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        (time.GetUtcNow() - before).Should().BeLessThan(RealTimeSlack);
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-08")]
    public async Task Com_a_mesma_opcao_ligada_a_propria_maquina_continua_adiantando_o_relogio()
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment, forwardedHeaders: true);
        var time = factory.Services.GetRequiredService<TimeProvider>();
        var before = time.GetUtcNow();

        // Quando a própria máquina, sem cabeçalho, adianta 60 segundos
        var context = await SendAsync(factory, HttpMethods.Post, ClockAdvancePath, SixtySeconds, "127.0.0.1", forwardedFor: null);

        // Então consegue
        context.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
        (time.GetUtcNow() - before).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(60));
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-09")]
    public async Task Ambiente_E2E_com_endereco_publico_nao_sobe()
    {
        // Dado o ambiente E2E com Juker:PublicUrl preenchida
        await using var factory = new HostEnvironmentFactory(
            HostSettings.UnusedConnectionString, E2EEnvironment, publicUrl: "https://juker.test");

        // Quando o host sobe
        var start = () =>
        {
            using var client = factory.CreateClient();
        };

        // Então a subida falha dizendo por quê
        start.Should().ThrowExactly<InvalidOperationException>()
            .WithMessage("O ambiente E2E não pode ter Juker:PublicUrl: ele abre rotas de teste sem senha.");
    }

    [Fact]
    [Trait("Spec", "SPEC-0033:IT-09")]
    public async Task Ambiente_E2E_sem_endereco_publico_sobe()
    {
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1.5")]
    [InlineData("31536000")]
    [Trait("Spec", "SPEC-0033:IT-10")]
    public async Task Relogio_anda_de_1_segundo_a_um_ano(string seconds)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment);
        using var client = factory.CreateClient();
        var time = factory.Services.GetRequiredService<TimeProvider>();
        var before = time.GetUtcNow();

        // Quando o relógio é adiantado dentro do limite
        using var response = await AdvanceAsync(client, seconds, ct);

        // Então ele anda isso
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var expected = TimeSpan.FromSeconds(double.Parse(seconds, CultureInfo.InvariantCulture));
        (time.GetUtcNow() - before).Should().BeGreaterThanOrEqualTo(expected).And.BeLessThan(expected + RealTimeSlack);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.5")]
    [InlineData("-1")]
    [InlineData("31536001")]
    [InlineData("1e300")]
    [Trait("Spec", "SPEC-0033:IT-10")]
    public async Task Fora_do_limite_o_relogio_nao_anda_e_a_resposta_diz_o_limite(string seconds)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new HostEnvironmentFactory(HostSettings.UnusedConnectionString, E2EEnvironment);
        using var client = factory.CreateClient();
        var time = factory.Services.GetRequiredService<TimeProvider>();
        var before = time.GetUtcNow();

        // Quando o pedido passa do limite, para menos ou para mais
        using var response = await AdvanceAsync(client, seconds, ct);

        // Então a resposta é o erro de dados, com o limite no campo
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        problem.GetProperty("code").GetString().Should().Be("BAD_REQUEST");
        problem.GetProperty("errors").GetProperty("seconds").EnumerateArray().Select(message => message.GetString())
            .Should().Equal("Informe de 1 a 31.536.000 segundos.");

        // E o relógio não anda
        var elapsed = time.GetUtcNow() - before;
        elapsed.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero).And.BeLessThan(RealTimeSlack);
    }

    private static async Task<HttpResponseMessage> AdvanceAsync(HttpClient client, string seconds, CancellationToken ct)
    {
        using var content = new StringContent($$"""{"seconds":{{seconds}}}""", Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri(ClockAdvancePath, UriKind.Relative), content, ct);
    }

    // Pelo servidor de teste, e não pelo HttpClient: só assim o teste escolhe o endereço de quem conecta.
    private static async Task<HttpContext> SendAsync(
        HostEnvironmentFactory factory,
        string method,
        string path,
        string? body,
        string? remoteAddress,
        string? forwardedFor)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(body ?? string.Empty));
        return await factory.Server.SendAsync(
            http =>
            {
                http.Request.Method = method;
                http.Request.Path = path;
                if (body is not null)
                {
                    http.Request.ContentType = "application/json";
                    http.Request.ContentLength = content.Length;
                    http.Request.Body = content;
                    http.Features.Set<IHttpRequestBodyDetectionFeature>(new RequestWithBody());
                }

                if (forwardedFor is not null)
                {
                    http.Request.Headers["X-Forwarded-For"] = forwardedFor;
                }

                http.Connection.RemoteIpAddress = remoteAddress is null ? null : IPAddress.Parse(remoteAddress);
            },
            TestContext.Current.CancellationToken);
    }
}
