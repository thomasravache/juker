using Microsoft.AspNetCore.Diagnostics;

namespace Juker.Host.Errors;

/// <summary>
/// Resposta de tudo o que nenhuma rota de <c>/api/**</c> tratou (SPEC-0033): a mensagem simples para quem pediu e o detalhe
/// só no log. Nos outros endereços quem responde é a página <c>/erro</c> (SPEC-0007).
/// </summary>
internal sealed class UnhandledExceptionHandler(ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Action<ILogger, Exception?> LogUnhandled =
        LoggerMessage.Define(LogLevel.Error, new EventId(1, nameof(LogUnhandled)), "Erro inesperado ao atender uma requisição");

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        // O endereço pedido: a esta altura o Request.Path já é /erro.
        if (!ErrorHandlingExtensions.IsApi(httpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path))
        {
            return false;
        }

        if (exception is BadHttpRequestException { StatusCode: not StatusCodes.Status400BadRequest } rejected)
        {
            // Status que o ASP.NET dá sozinho (413, 415): continua sem corpo, como sem o ThrowOnBadRequest.
            httpContext.Response.StatusCode = rejected.StatusCode;
            return true;
        }

        if (exception is BadHttpRequestException)
        {
            await WriteAsync(httpContext, StatusCodes.Status400BadRequest, "BAD_REQUEST", "Dados inválidos.").ConfigureAwait(false);
            return true;
        }

        // O .NET 10 não registra a exceção que um IExceptionHandler tratou: sem esta linha ela sumiria.
        LogUnhandled(logger, exception);
        await WriteAsync(httpContext, StatusCodes.Status500InternalServerError, "UNEXPECTED", "Algo deu errado. Tente de novo.")
            .ConfigureAwait(false);
        return true;
    }

    // Sem o IProblemDetailsService, que se recusa a escrever quando o Accept não é de JSON.
    private static Task WriteAsync(HttpContext httpContext, int status, string code, string title) =>
        Results.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = code })
            .ExecuteAsync(httpContext);
}
