using Microsoft.AspNetCore.Diagnostics;

namespace Juker.Host.Security;

/// <summary>Como a segurança recusa uma requisição (SPEC-0009, seção 6).</summary>
internal static class Refusal
{
    /// <summary>Em <c>/api/**</c>, <c>ProblemDetails</c> com o código e o texto; nas outras rotas, só o status.</summary>
    public static Task WriteAsync(HttpContext http, int status, string code, string title)
    {
        if (IsApi(http))
        {
            return Results.Problem(
                statusCode: status,
                title: title,
                extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = code })
                .ExecuteAsync(http);
        }

        http.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    public static bool IsApi(HttpContext http) => http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);

    /// <summary>Se é a segunda passada de uma requisição que já teve resposta de erro, só para desenhar a página dela.</summary>
    public static bool IsReExecuted(HttpContext http) =>
        http.Features.Get<IStatusCodeReExecuteFeature>() is not null || http.Features.Get<IExceptionHandlerFeature>() is not null;
}
