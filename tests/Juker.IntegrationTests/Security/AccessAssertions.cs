using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Web;
using Juker.Modules.Venues.Contracts;
using Xunit;

namespace Juker.IntegrationTests.Security;

/// <summary>Respostas do contrato da SPEC-0009 (seção 6), conferidas do mesmo jeito em todos os testes.</summary>
internal static class AccessAssertions
{
    /// <summary>200 com o bar da identidade.</summary>
    public static async Task ShouldBeVenueAsync(this HttpResponseMessage response, VenueInfo venue)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, "{0} tem acesso", Describe(response));
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        body.GetProperty("venue").GetGuid().Should().Be(venue.Id.Value);
    }

    /// <summary>A resposta de quem não entrou: 401 na área da TV e, nas outras, 303 para a entrada, sem corpo.</summary>
    public static async Task ShouldAskToEnterAsync(this HttpResponseMessage response, string? entry)
    {
        if (entry is null)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED", "Entre de novo para continuar.");
            response.Headers.Location.Should().BeNull();
            return;
        }

        response.StatusCode.Should().Be(HttpStatusCode.SeeOther, "{0} não tem acesso", Describe(response));
        response.Headers.GetValues("Location").Should().Equal(entry);
        await response.ShouldBeEmptyAsync();
    }

    /// <summary>Recusa em <c>/api/**</c>: problem+json com o código e o texto da tabela.</summary>
    public static async Task ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string code, string title)
    {
        response.StatusCode.Should().Be(status, "é a recusa de {0}", Describe(response));
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        problem.GetProperty("status").GetInt32().Should().Be((int)status);
        problem.GetProperty("code").GetString().Should().Be(code);
        problem.GetProperty("title").GetString().Should().Be(title);
    }

    /// <summary>
    /// Recusa sem código em JSON: só o status em <c>/api/**</c> e, nas outras rotas, a página de erro com o texto da
    /// SPEC-0007 para aquele status.
    /// </summary>
    public static async Task ShouldBeBareAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status, "é a recusa de {0}", Describe(response));
        if (response.RequestMessage?.RequestUri?.AbsolutePath.StartsWith("/api/", StringComparison.Ordinal) == true)
        {
            await response.ShouldBeEmptyAsync();
            return;
        }

        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html", "{0} mostra a página de erro", Describe(response));
        PageContent.HeadingsOf(await response.ReadPageAsync()).Should().Equal(ErrorTextOf(status));
    }

    private static string ErrorTextOf(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound => "Página não encontrada.",
        HttpStatusCode.Forbidden => "Não deu para fazer isso a partir de outro site.",
        HttpStatusCode.TooManyRequests => "Muitos toques em pouco tempo. Espere um minuto e tente de novo.",
        _ => "Algo deu errado. Tente de novo.",
    };

    private static async Task ShouldBeEmptyAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().BeEmpty();

    private static string Describe(HttpResponseMessage response) => $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}";
}
