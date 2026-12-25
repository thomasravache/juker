using System.Text.Json;
using System.Text.Json.Serialization;

namespace Juker.Host.Errors;

/// <summary>Formato único das respostas de erro e dos enums em JSON (SPEC-0033).</summary>
internal static class ErrorHandlingExtensions
{
    public static IServiceCollection AddJukerErrors(this IServiceCollection services)
    {
        services.AddExceptionHandler<UnhandledExceptionHandler>();

        // Só vem ligado em Development. Ligado sempre, corpo inválido passa pelo mesmo tratamento em todos os ambientes.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));

        return services;
    }

    // O delegate vazio é preciso: sem ele, e sem o IProblemDetailsService, o middleware não aceita só o IExceptionHandler.
    public static WebApplication UseJukerErrors(this WebApplication app)
    {
        app.UseExceptionHandler(_ => { });
        return app;
    }
}
