using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Juker.IntegrationTests.Alerts;

/// <summary>Anota o identificador que o servidor deu a cada requisição.</summary>
internal sealed class RequestIds : IStartupFilter
{
    private readonly ConcurrentQueue<(string Request, string Id)> _all = new();

    /// <summary>Os identificadores desta requisição, como em <c>POST /b/rock</c>, na ordem.</summary>
    public IReadOnlyList<string> Of(string request) =>
        [.. _all.Where(one => string.Equals(one.Request, request, StringComparison.Ordinal)).Select(one => one.Id)];

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((http, following) =>
        {
            _all.Enqueue(($"{http.Request.Method} {http.Request.Path}", http.TraceIdentifier));
            return following(http);
        });
        next(app);
    };
}
