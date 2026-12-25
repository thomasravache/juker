#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Registro do cliente que lê os vídeos e das opções dele, sem dizer ao módulo qual é a fonte (ADR-0007).</summary>
public static class VideosRegistration
{
    public static IServiceCollection AddVideoLists(this IServiceCollection services, IConfiguration configuration) =>
        throw new NotImplementedException();
}
