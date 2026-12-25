using System.Net;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Juker.IntegrationTests.Testing;
using Juker.SharedKernel;
using Juker.TestKit;
using Juker.TestKit.Access;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Juker.IntegrationTests.Web;

[Trait("Category", "Integration")]
public sealed class ErrorPagesTests(PostgresFixture db)
{
    private const string NotFound = "Página não encontrada.";
    private const string OtherSite = "Não deu para fazer isso a partir de outro site.";
    private const string TooMany = "Muitos toques em pouco tempo. Espere um minuto e tente de novo.";
    private const string Unexpected = "Algo deu errado. Tente de novo.";
    private const string Broken = "/quebra";
    private const string Form = "/formulario";
    private const int PerMinute = 120;

    [Theory]
    [InlineData("GET", "/nada", null, HttpStatusCode.NotFound, NotFound)]
    [InlineData("POST", AccessHost.StaffProbe, "cross-site", HttpStatusCode.Forbidden, OtherSite)]
    [InlineData("GET", "/_prova/sem-declaracao", null, HttpStatusCode.Unauthorized, Unexpected)]
    [InlineData("DELETE", "/", null, HttpStatusCode.MethodNotAllowed, Unexpected)]
    [InlineData("GET", "/erro", null, HttpStatusCode.NotFound, NotFound)]
    [Trait("Spec", "SPEC-0007:IT-02")]
    public async Task Resposta_de_erro_sem_corpo_vira_a_pagina_com_o_mesmo_status(
        string method, string path, string? site, HttpStatusCode status, string text)
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = HostWith(logs);
        using var client = host.Client().FromSite(site, origin: null);

        using var response = await SendAsync(client, method, path);

        await ShouldBeErrorPageAsync(response, status, text);
        logs.Errors.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-02")]
    public async Task Requisicao_que_passa_do_limite_mostra_a_pagina_que_manda_esperar()
    {
        // Dado uma sessão de cliente que já abriu a página 120 vezes no minuto
        using var logs = new RecordingLoggerProvider();
        await using var host = HostWith(logs);
        using var client = host.Client().UseSession(AccessPolicies.Guest, host.OpenGuest());
        for (var i = 1; i <= PerMinute; i++)
        {
            using var accepted = await SendAsync(client, "GET", AccessHost.GuestProbe);
            accepted.StatusCode.Should().Be(HttpStatusCode.OK, "a requisição {0} está no limite", i);
        }

        // Quando abre mais uma
        using var response = await SendAsync(client, "GET", AccessHost.GuestProbe);

        await ShouldBeErrorPageAsync(response, HttpStatusCode.TooManyRequests, TooMany);
        logs.Errors.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-02")]
    public async Task Excecao_vira_a_pagina_simples_e_o_detalhe_fica_so_no_log()
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = HostWith(logs);
        using var client = host.Client();

        using var response = await SendAsync(client, "GET", Broken);

        // Então a página não conta nada, e o log tem um erro só, com a exceção e a pilha
        await ShouldBeErrorPageAsync(response, HttpStatusCode.InternalServerError, Unexpected);
        var exception = logs.Errors.Should().ContainSingle().Which.Exception.Should().BeOfType<InvalidOperationException>().Subject;
        exception.Message.Should().Be("segredo");
        exception.StackTrace.Should().NotBeNullOrEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-02")]
    public async Task Formulario_com_valor_invalido_mostra_a_pagina_em_400_sem_erro_no_log()
    {
        using var logs = new RecordingLoggerProvider();
        await using var host = HostWith(logs);
        using var client = host.Client();

        // Dado que o formulário com um número passa
        using (var accepted = await PostNumberAsync(client, "12"))
        {
            accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // Quando vem texto no lugar do número
        using var refused = await PostNumberAsync(client, "abc");

        await ShouldBeErrorPageAsync(refused, HttpStatusCode.BadRequest, Unexpected);
        logs.Errors.Should().BeEmpty();
    }

    [Fact]
    [Trait("Spec", "SPEC-0007:IT-03")]
    public async Task Em_api_nada_vira_pagina()
    {
        // Dado o mesmo host, em que o erro fora de /api vira página
        using var logs = new RecordingLoggerProvider();
        await using var host = HostWith(logs);
        using var client = host.Client();
        using (var page = await SendAsync(client, "GET", "/nada"))
        {
            await ShouldBeErrorPageAsync(page, HttpStatusCode.NotFound, NotFound);
        }

        // Então em /api o 404 e o 405 continuam sem corpo
        using (var missing = await SendAsync(client, "GET", "/api/nada"))
        {
            await ShouldBeBareApiAsync(missing, HttpStatusCode.NotFound);
        }

        using (var method = await SendAsync(client, "DELETE", AccessHost.TvProbe))
        {
            await ShouldBeBareApiAsync(method, HttpStatusCode.MethodNotAllowed);
        }

        // E o 401 e a exceção, em JSON, com o código de sempre
        using (var anonymous = await SendAsync(client, "GET", AccessHost.TvProbe))
        {
            await anonymous.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED", "Entre de novo para continuar.");
        }

        using var broken = await SendAsync(client, "GET", $"/api/_prova{Broken}");
        await broken.ShouldBeProblemAsync(HttpStatusCode.InternalServerError, "UNEXPECTED", "Algo deu errado. Tente de novo.");
    }

    private AccessHost HostWith(RecordingLoggerProvider logs) => new(db, services => services
        .AddSingleton<ILoggerProvider>(logs)
        .AddProbeRoutes(routes => routes.MapGet(Broken, Throw))
        .AddSingleton<IStartupFilter>(new RoutesFilter(routes =>
        {
            routes.MapGet(Broken, Throw).AllowAnonymous();
            routes.MapPost(Form, ([FromForm] int numero) => TypedResults.Ok(numero)).AllowAnonymous().DisableAntiforgery();
        })));

    private static IResult Throw() => throw new InvalidOperationException("segredo");

    private static async Task ShouldBeErrorPageAsync(HttpResponseMessage response, HttpStatusCode status, string text)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
        var page = await response.ReadPageAsync();
        PageContent.HeadingsOf(page).Should().Equal(text);

        // Mensagem da exceção, nome de classe, pilha e caminho de arquivo
        page.Should().NotContainAny("segredo", "Exception", "Juker.Host", "Microsoft.", "   at ", ".cs\"", ".cs:");
    }

    private static async Task ShouldBeBareApiAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType.Should().BeNull();
        (await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    private static async Task<HttpResponseMessage> PostNumberAsync(HttpClient client, string number)
    {
        using var content = new FormUrlEncodedContent([KeyValuePair.Create("numero", number)]);
        return await client.PostAsync(new Uri(Form, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
