using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Host;

[Trait("Category", "Integration")]
public sealed class ErrorResponsesTests
{
    private const string Json = "application/json";
    private const string ValidBody = """{"reason":"skippedByStaff","position":7}""";

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Production", "text/html")]
    [InlineData("Development", null)]
    [InlineData("Development", "text/html")]
    [Trait("Spec", "SPEC-0033:IT-05")]
    public async Task Excecao_que_ninguem_tratou_vira_a_mensagem_simples_e_um_unico_erro_no_log(string environment, string? accept)
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado uma rota que falha com um segredo na mensagem
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateHost(environment, logs);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/_prova/falha", UriKind.Relative));
        if (accept is not null)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        }

        // Quando ela é chamada
        using var response = await client.SendAsync(request, ct);

        // Então a resposta é a da tabela, sem nenhum detalhe interno
        await ShouldBeProblemAsync(response, HttpStatusCode.InternalServerError, "UNEXPECTED", "Algo deu errado. Tente de novo.", ct);

        // E o log tem um erro só, com a exceção e a pilha
        var exception = logs.Errors.Should().ContainSingle().Which.Exception.Should().BeOfType<InvalidOperationException>().Subject;
        exception.Message.Should().Be("senha=abc123");
        exception.StackTrace.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("Production", "")]
    [InlineData("Production", "{")]
    [InlineData("Production", """{"reason":"nada","position":7}""")]
    [InlineData("Production", """{"reason":1,"position":7}""")]
    [InlineData("Production", """{"reason":"skippedByStaff","position":"x"}""")]
    [InlineData("Development", "")]
    [InlineData("Development", "{")]
    [InlineData("Development", """{"reason":"nada","position":7}""")]
    [InlineData("Development", """{"reason":1,"position":7}""")]
    [InlineData("Development", """{"reason":"skippedByStaff","position":"x"}""")]
    [Trait("Spec", "SPEC-0033:IT-05")]
    public async Task Corpo_invalido_vira_BAD_REQUEST_sem_erro_no_log(string environment, string body)
    {
        var ct = TestContext.Current.CancellationToken;

        // Dado a rota que recebe um enum e um número
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateHost(environment, logs);
        using var client = factory.CreateClient();

        // Quando o corpo não serve
        using var response = await PostAsync(client, body, Json, ct);

        // Então a resposta é a da tabela, sem nenhum detalhe interno, e o log não tem erro
        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "BAD_REQUEST", "Dados inválidos.", ct);
        logs.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [Trait("Spec", "SPEC-0033:IT-05")]
    public async Task Corpo_certo_volta_igual_e_outro_tipo_de_conteudo_continua_415(string environment)
    {
        var ct = TestContext.Current.CancellationToken;
        using var logs = new RecordingLoggerProvider();
        await using var factory = CreateHost(environment, logs);
        using var client = factory.CreateClient();

        // Quando o corpo está certo, então volta igual, com o enum em texto camelCase
        using (var accepted = await PostAsync(client, ValidBody, Json, ct))
        {
            accepted.StatusCode.Should().Be(HttpStatusCode.OK);
            (await accepted.Content.ReadAsStringAsync(ct)).Should().Be(ValidBody);
        }

        // Quando o conteúdo não é JSON, então o status é o que o ASP.NET dá sozinho
        using var unsupported = await PostAsync(client, ValidBody, "text/plain", ct);
        unsupported.StatusCode.Should().Be(HttpStatusCode.UnsupportedMediaType);
        logs.Errors.Should().BeEmpty();
    }

    private static HostEnvironmentFactory CreateHost(string environment, RecordingLoggerProvider logs) =>
        new(HostSettings.UnusedConnectionString, environment, services => services
            .AddSingleton<ILoggerProvider>(logs)
            .AddProbeRoutes(routes =>
            {
                routes.MapGet("/falha", IResult () => throw new InvalidOperationException("senha=abc123"));
                routes.MapPost("/eco", (ProbeRequest request) => TypedResults.Ok(request));
            }));

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string body, string mediaType, CancellationToken ct)
    {
        using var content = new StringContent(body, Encoding.UTF8, mediaType);
        return await client.PostAsync(new Uri("/api/_prova/eco", UriKind.Relative), content, ct);
    }

    private static async Task ShouldBeProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string title,
        CancellationToken ct)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var body = await response.Content.ReadAsStringAsync(ct);
        using var problem = JsonDocument.Parse(body);
        problem.RootElement.GetProperty("status").GetInt32().Should().Be((int)status);
        problem.RootElement.GetProperty("code").GetString().Should().Be(code);
        problem.RootElement.GetProperty("title").GetString().Should().Be(title);

        // Mensagem da exceção, nome de classe, pilha e caminho de arquivo
        body.Should().NotContainAny("abc123", "Exception", nameof(ProbeRequest), nameof(ProbeReason), "Juker", "   at ", ".cs");
    }
}
