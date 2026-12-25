#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0016): lança NotImplementedException até a implementação
using Juker.Modules.Catalog.Domain;

namespace Juker.Modules.Catalog.Infrastructure.YouTube;

/// <summary>A resposta do <c>videos.list</c> (SPEC-0016, seção 6).</summary>
public static class YouTubeVideos
{
    /// <summary>Os vídeos da resposta, na ordem dela, ou nulo se o texto não é o JSON esperado.</summary>
    public static IReadOnlyList<ListedVideo>? Read(string json) => throw new NotImplementedException();
}
