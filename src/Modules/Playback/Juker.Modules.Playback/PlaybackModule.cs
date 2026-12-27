using Juker.Infrastructure;
using Juker.Infrastructure.Telemetry;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Playback.Infrastructure;
using Juker.Modules.Playback.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Playback;

/// <summary>Ponto de registro do módulo Playback no host (chamado pelo ModuleCatalog do Juker.Host).</summary>
public static class PlaybackModule
{
    /// <summary>Registra o banco, os casos de uso e a interface do <c>.Contracts</c> do módulo.</summary>
    public static IServiceCollection AddPlaybackModule(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.AddModuleDbContext<PlaybackDbContext>();
        s.AddModuleHandlers(typeof(PlaybackModule).Assembly);
        s.AddScoped<PlayerTurn>();
        s.AddScoped<SongChanges>();
        s.AddScoped<IPlaybackModule, PlaybackFacade>();
        s.AddScoped<IConnectedVenues, ConnectedVenues>();
        return s;
    }

    /// <summary>Mapeia as rotas da TV: a batida e o QR.</summary>
    public static IEndpointRouteBuilder MapPlaybackEndpoints(this IEndpointRouteBuilder e)
    {
        ArgumentNullException.ThrowIfNull(e);

        e.MapTvEndpoints();
        return e;
    }
}
