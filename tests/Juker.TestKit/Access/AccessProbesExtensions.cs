using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.TestKit.Access;

/// <summary>Registro das rotas de prova da segurança (SPEC-0009, seção 6).</summary>
public static class AccessProbesExtensions
{
    /// <summary>
    /// Acrescenta as rotas <c>/_prova</c>, que passam por todos os middlewares do host e respondem quem entrou. Só para
    /// teste, com os módulos ou os dublês registrados.
    /// </summary>
    public static IServiceCollection AddAccessProbes(this IServiceCollection services) =>
        services.AddSingleton<IStartupFilter, AccessProbesFilter>();
}
