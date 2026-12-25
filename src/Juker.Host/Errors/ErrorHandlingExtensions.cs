using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;

namespace Juker.Host.Errors;

/// <summary>Formato único das respostas de erro e dos enums em JSON (SPEC-0033).</summary>
internal static class ErrorHandlingExtensions
{
    private const string ErrorPage = "/erro";

    public static IServiceCollection AddJukerErrors(this IServiceCollection services)
    {
        services.AddExceptionHandler<UnhandledExceptionHandler>();

        // Só vem ligado em Development. Ligado sempre, corpo inválido passa pelo mesmo tratamento em todos os ambientes.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));

        return services;
    }

    /// <summary>
    /// Fora de <c>/api/**</c>, exceção e resposta de erro sem corpo viram a página <c>/erro</c>, com o mesmo status
    /// (SPEC-0007). Nenhum dos dois primeiros pode ficar num <c>UseWhen</c>: ali o ASP.NET não procura a rota de novo.
    /// </summary>
    public static WebApplication UseJukerErrors(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandlingPath = ErrorPage,
            CreateScopeForErrors = true,
            StatusCodeSelector = exception => exception is BadHttpRequestException rejected
                ? rejected.StatusCode
                : StatusCodes.Status500InternalServerError,

            // Dado inválido não é defeito, e o que o IExceptionHandler tratou ele mesmo já registrou.
            SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException
                || context.ExceptionHandledBy == ExceptionHandledType.ExceptionHandlerService,
        });
        app.UseStatusCodePagesWithReExecute(ErrorPage, queryFormat: null, createScopeForStatusCodePages: true);
        app.Use((http, next) =>
        {
            if (IsApi(http.Request.Path) && http.Features.Get<IStatusCodePagesFeature>() is { } pages)
            {
                pages.Enabled = false;
            }

            return next(http);
        });

        return app;
    }

    public static bool IsApi(PathString path) => path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
}
