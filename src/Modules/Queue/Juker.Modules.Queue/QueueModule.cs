using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Jobs;
using Juker.Modules.Queue.Cli;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Queue.Infrastructure;
using Juker.Modules.Queue.Infrastructure.Persistence;
using Juker.Modules.Queue.Jobs;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Queue;

/// <summary>Ponto de registro do módulo Queue no host (chamado pelo ModuleCatalog do Juker.Host).</summary>
public static class QueueModule
{
    /// <summary>Registra o banco, os casos de uso, as interfaces do <c>.Contracts</c>, o comando e a tarefa diária do módulo.</summary>
    public static IServiceCollection AddQueueModule(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.AddModuleDbContext<QueueDbContext>();
        s.AddModuleHandlers(typeof(QueueModule).Assembly);
        s.AddScoped<VenueNight>();
        s.AddScoped<IQueueModule, QueueFacade>();
        s.AddScoped<IComandaBlocks, ComandaBlocks>();
        s.AddAdminCommand<ForgetCommand>();
        s.AddDailyJob<OldRequestsJob>();
        return s;
    }

    /// <summary>Mapeia os endpoints do módulo: nenhum, porque as telas ficam no Juker.Web.</summary>
    public static IEndpointRouteBuilder MapQueueEndpoints(this IEndpointRouteBuilder e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e;
    }
}
