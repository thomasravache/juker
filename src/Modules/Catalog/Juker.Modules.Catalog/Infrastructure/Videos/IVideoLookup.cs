using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Acha na fonte de vídeos o de um link (ADR-0007).</summary>
internal interface IVideoLookup
{
    /// <summary>O código do vídeo do link, ou nulo se ele não serve. O endereço é só lido, nunca aberto.</summary>
    string? ReadId(string link);

    /// <summary>O vídeo, ou nulo se a fonte não o tem, em no máximo 5 s. Falha se ela não respondeu nada que servisse.</summary>
    Task<Result<ListedVideo?>> FindAsync(string code, CancellationToken ct);
}
