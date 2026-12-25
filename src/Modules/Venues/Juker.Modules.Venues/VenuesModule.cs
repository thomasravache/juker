using Juker.Infrastructure;
using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Jobs;
using Juker.Modules.Venues.Cli;
using Juker.Modules.Venues.Contracts;
using Juker.Modules.Venues.Domain;
using Juker.Modules.Venues.Features.SignIn;
using Juker.Modules.Venues.Infrastructure.Persistence;
using Juker.Modules.Venues.Jobs;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Venues;

/// <summary>Ponto de registro do módulo Venues no host (chamado pelo ModuleCatalog do Juker.Host).</summary>
public static class VenuesModule
{
    /// <summary>Registra o banco, os casos de uso, as interfaces do <c>.Contracts</c>, os comandos e a tarefa diária do módulo.</summary>
    public static IServiceCollection AddVenuesModule(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.AddModuleDbContext<VenuesDbContext>();
        s.AddModuleHandlers(typeof(VenuesModule).Assembly);
        s.AddScoped<IVenuesModule, VenuesFacade>();
        s.AddScoped<IStaffAccounts, StaffAccounts>();
        s.AddSingleton<IPasswordHasher<StaffMember>, PasswordHasher<StaffMember>>();
        s.AddSingleton<UnknownStaff>();
        s.AddAdminCommand<VenueCommand>();
        s.AddAdminCommand<StaffCommand>();
        s.AddDailyJob<ExpiredSessionsJob>();
        return s;
    }

    /// <summary>Mapeia os endpoints do módulo: nenhum, porque as telas ficam no Juker.Web.</summary>
    public static IEndpointRouteBuilder MapVenuesEndpoints(this IEndpointRouteBuilder e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e;
    }
}
