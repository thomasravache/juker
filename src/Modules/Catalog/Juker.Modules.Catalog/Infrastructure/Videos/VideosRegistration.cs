using Juker.Modules.Catalog.Infrastructure.YouTube;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Registro do cliente que lê, procura e confere os vídeos e das opções dele, sem dizer ao módulo qual é a fonte (ADR-0007).</summary>
public static class VideosRegistration
{
    private static readonly Uri DefaultBaseUrl = new("https://www.googleapis.com/youtube/v3/");

    public static IServiceCollection AddVideoLists(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<YouTubeOptions>(configuration.GetSection("YouTube"));
        services.PostConfigure<YouTubeOptions>(options =>
        {
            // Só com espaços, a configuração vira um Uri relativo, e não nulo.
            if (string.IsNullOrWhiteSpace(options.BaseUrl?.OriginalString))
            {
                options.BaseUrl = DefaultBaseUrl;
            }
        });

        // Sem os logs do HttpClient, que escrevem o endereço da chamada, com a chave. O tempo limite é o do YouTubeClient.
        services.AddHttpClient<YouTubeClient>(http => http.Timeout = Timeout.InfiniteTimeSpan).RemoveAllLoggers();
        services.AddTransient<IVideoLists, YouTubeVideoLists>();
        services.AddTransient<IVideoSearch, YouTubeVideoSearch>();
        services.AddTransient<IVideoCheck, YouTubeVideoCheck>();
        services.AddTransient<IVideoLookup, YouTubeVideoLookup>();
        return services;
    }
}
