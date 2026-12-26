using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Juker.IntegrationTests.Web.Tv;

/// <summary>Diz quando o servidor terminou um <c>POST /tv/entrar</c>: quem desistiu do pedido não vê a resposta dele.</summary>
internal sealed class RequestEnd : IStartupFilter
{
    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>O fim do primeiro.</summary>
    public Task First => _ended.Task;

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (http, following) =>
        {
            try
            {
                await following(http);
            }
            finally
            {
                if (http.Request.Path.Equals("/tv/entrar", StringComparison.Ordinal))
                {
                    _ended.TrySetResult();
                }
            }
        });
        next(app);
    };
}
