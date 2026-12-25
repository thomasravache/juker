using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Juker.IntegrationTests.Security;

/// <summary>
/// Reexecuta a recusa sem corpo em <c>/_prova/conexao</c>, como a SPEC-0007 fará com a página de erro. A rota não mexe
/// no status e escreve um corpo.
/// </summary>
internal sealed class ReExecuteFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseStatusCodePagesWithReExecute("/_prova/conexao");
        next(app);
    };
}
