using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Modules.Catalog.Cli;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Catalog;

/// <summary>Ponto de registro do módulo Catalog no host (chamado pelo ModuleCatalog do Juker.Host).</summary>
public static class CatalogModule
{
    /// <summary>Registra o banco, os casos de uso, a interface do <c>.Contracts</c>, a fonte dos vídeos e os comandos do módulo.</summary>
    public static IServiceCollection AddCatalogModule(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.AddModuleDbContext<CatalogDbContext>();
        s.AddModuleHandlers(typeof(CatalogModule).Assembly);
        s.AddScoped<ICatalogModule, CatalogFacade>();
        s.AddScoped<IExternalCatalog, ExternalCatalog>();
        s.AddVideoLists(c);
        s.AddAdminCommand<ImportCatalogCommand>();
        s.AddAdminCommand<WriteSheetCommand>();
        return s;
    }

    /// <summary>Mapeia os endpoints do módulo: nenhum, porque as telas ficam no Juker.Web.</summary>
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e;
    }
}
