using System.Text;
using Juker.Infrastructure;
using Juker.SharedKernel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Juker.Host.Testing.Live;

/// <summary>A página de exemplo do trecho ao vivo e dos formulários (SPEC-0048): o molde das telas que os usam.</summary>
internal static class LiveSampleEndpoints
{
    // Como a página de erro do Caddy com o host fora do ar: uma página inteira, que não pode entrar no trecho.
    private const string ProxyErrorHtml =
        """
        <!doctype html>
        <html lang="en">
          <head><title>Bad Gateway</title></head>
          <body><h1>Bad Gateway</h1></body>
        </html>
        """;

    public static void MapLiveSample(this IEndpointRouteBuilder test)
    {
        var live = test.MapGroup("/live").DisableAntiforgery(); // em Juker.Web o grupo já vem pronto

        live.MapGet("", (LiveSample sample) => new RazorComponentResult<LiveSamplePage>(new { sample.Text }));
        live.MapGet("/trecho", ShowFragment);
        live.MapPost("", Send);
        live.MapPost("/estado", SetState);
    }

    private static IResult ShowFragment(HttpContext http, LiveSample sample)
    {
        switch (sample.Status)
        {
            case StatusCodes.Status200OK:
                return new RazorComponentResult<LiveSampleFragment>(new { sample.Text });
            case StatusCodes.Status303SeeOther:
                return SeeOther(http, "/");
            case StatusCodes.Status401Unauthorized:
                return Results.StatusCode(StatusCodes.Status401Unauthorized);
            default:
                return Results.Content(ProxyErrorHtml, "text/html", Encoding.UTF8, sample.Status);
        }
    }

    private static IResult Send(HttpContext http, LiveSample sample, [FromForm] string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            return new RazorComponentResult<LiveSamplePage>(new { sample.Text, Error = "Preencha o nome." })
            {
                StatusCode = StatusCodes.Status422UnprocessableEntity,
            };
        }

        return SeeOther(http, "/_test/live");
    }

    private static IResult SetState(LiveStateRequest request, LiveSample sample)
    {
        if (request is not { Text: { } text, Status: 200 or 303 or 401 or 500 or 502 })
        {
            return Result.Failure(new Error("BAD_REQUEST", "Informe text e status, que pode ser 200, 303, 401, 500 ou 502.", ErrorType.Validation))
                .ToHttpResult();
        }

        sample.Text = text;
        sample.Status = request.Status;
        return TypedResults.NoContent();
    }

    private static IResult SeeOther(HttpContext http, string location)
    {
        http.Response.Headers.Location = location;
        return Results.StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>Corpo de <c>POST /_test/live/estado</c>: <c>{ "text": "B", "status": 200 }</c>.</summary>
    internal sealed record LiveStateRequest(string? Text, int Status);
}
