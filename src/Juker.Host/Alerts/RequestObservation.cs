using Juker.Infrastructure;
using Juker.Infrastructure.Telemetry;

namespace Juker.Host.Alerts;

/// <summary>O passo que põe a requisição no log e conta as respostas 500 (SPEC-0008).</summary>
internal static class RequestObservation
{
    /// <summary>Vem antes do <c>UseExceptionHandler</c>, para ver o status que ele dá a uma exceção.</summary>
    public static WebApplication UseRequestObservation(this WebApplication app)
    {
        var errors = app.Services.GetRequiredService<ServerErrorAlerts>();
        var time = app.Services.GetRequiredService<TimeProvider>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RequestObservation).FullName!);
        app.Use(async (http, next) =>
        {
            // O bar é o do escopo de agora: a página de erro usa um escopo novo, que não sabe qual é.
            var scope = new RequestLogScope(http.TraceIdentifier, http.RequestServices.GetRequiredService<TenantScope>());
            using (logger.BeginScope(scope))
            {
                try
                {
                    await next(http).ConfigureAwait(false);
                }
                catch (Exception) when (!http.Response.HasStarted)
                {
                    // Nem a página de erro deu certo: quem responde 500 é o servidor.
                    errors.Add(time.GetUtcNow());
                    throw;
                }

                if (http.Response.StatusCode == StatusCodes.Status500InternalServerError)
                {
                    errors.Add(time.GetUtcNow());
                }
            }
        });
        return app;
    }
}
