using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.Infrastructure.Cli;
using Juker.IntegrationTests.Host;
using Juker.IntegrationTests.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Cli;

[Trait("Category", "Integration")]
public sealed class CommandRouteTests
{
    private const string E2EEnvironment = "E2E";
    private const string ThisMachine = "127.0.0.1";
    private const string OtherMachine = "203.0.113.7";
    private const string DoubleOfFour = """{"args":["dobro","--n","4"],"input":""}""";

    [Theory]
    [InlineData(DoubleOfFour, 0, "8", "")]
    [InlineData("""{"args":["dobro","--n","4"]}""", 0, "8", "")]
    [InlineData("""{"args":["dobro","--n","11"]}""", 1, "", "--n vai de 1 a 10.")]
    [InlineData("""{"args":["eco"],"input":"linha 1"}""", 0, "linha 1", "")]
    [Trait("Spec", "SPEC-0034:IT-07")]
    public async Task Rota_roda_o_comando_e_responde_200_tambem_quando_a_saida_e_1(string body, int exitCode, string output, string error)
    {
        await using var factory = CreateFactory(E2EEnvironment, new ExecutedCommands());

        var context = await PostAsync(factory, body, ThisMachine, forwardedFor: null);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        using var result = await ReadJsonAsync(context);
        result.RootElement.GetProperty("exitCode").GetInt32().Should().Be(exitCode);
        result.RootElement.GetProperty("output").GetString()!.Trim().Should().Be(output);
        result.RootElement.GetProperty("error").GetString()!.Trim().Should().Be(error);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"input":"linha 1"}""")]
    [InlineData("""{"args":null}""")]
    [Trait("Spec", "SPEC-0034:IT-07")]
    public async Task Corpo_sem_args_da_400_e_nada_roda(string body)
    {
        var executed = new ExecutedCommands();
        await using var factory = CreateFactory(E2EEnvironment, executed);

        var context = await PostAsync(factory, body, ThisMachine, forwardedFor: null);

        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        using var problem = await ReadJsonAsync(context);
        problem.RootElement.GetProperty("code").GetString().Should().Be("BAD_REQUEST");
        executed.Count.Should().Be(0);
    }

    [Theory]
    [InlineData("Staging", ThisMachine, null)]
    [InlineData("Production", ThisMachine, null)]
    [InlineData("Production", OtherMachine, null)]
    [InlineData(E2EEnvironment, OtherMachine, null)]
    [InlineData(E2EEnvironment, ThisMachine, OtherMachine)]
    [Trait("Spec", "SPEC-0034:IT-07")]
    public async Task Fora_do_E2E_ou_de_outra_maquina_da_404_e_o_comando_nao_roda(string environment, string remoteAddress, string? forwardedFor)
    {
        // Dado que, em E2E e da própria máquina, o mesmo pedido roda o comando
        var ownExecuted = new ExecutedCommands();
        await using (var own = CreateFactory(E2EEnvironment, ownExecuted))
        {
            var allowed = await PostAsync(own, DoubleOfFour, ThisMachine, forwardedFor: null);
            allowed.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
            ownExecuted.Count.Should().Be(1);
        }

        // Quando ele chega em outro ambiente, de outra máquina ou passando por um proxy
        var executed = new ExecutedCommands();
        await using var factory = CreateFactory(environment, executed);
        var context = await PostAsync(factory, DoubleOfFour, remoteAddress, forwardedFor);

        // Então a rota não existe e nada roda
        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        executed.Count.Should().Be(0);
    }

    private static HostEnvironmentFactory CreateFactory(string environment, ExecutedCommands executed) =>
        new(HostSettings.UnusedConnectionString, environment, services => services
            .AddSingleton(executed)
            .AddAdminCommand<DoubleCommand>()
            .AddAdminCommand<EchoCommand>());

    // Pelo servidor de teste, e não pelo HttpClient: só assim o teste escolhe o endereço de quem conecta.
    private static async Task<HttpContext> PostAsync(HostEnvironmentFactory factory, string body, string remoteAddress, string? forwardedFor)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return await factory.Server.SendAsync(
            http =>
            {
                http.Request.Method = HttpMethods.Post;
                http.Request.Path = "/_test/cli";
                http.Request.ContentType = "application/json";
                http.Request.ContentLength = content.Length;
                http.Request.Body = content;
                http.Features.Set<IHttpRequestBodyDetectionFeature>(new RequestWithBody());
                if (forwardedFor is not null)
                {
                    http.Request.Headers["X-Forwarded-For"] = forwardedFor;
                }

                http.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
            },
            TestContext.Current.CancellationToken);
    }

    private static Task<JsonDocument> ReadJsonAsync(HttpContext context) =>
        JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
}
