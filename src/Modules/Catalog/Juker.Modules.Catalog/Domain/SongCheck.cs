#pragma warning disable MA0025 // Esqueleto do contrato (SPEC-0038): lança NotImplementedException até a implementação
namespace Juker.Modules.Catalog.Domain;

/// <summary>O que a resposta do fornecedor muda em cada música conferida (SPEC-0038, seção 6).</summary>
public static class SongCheck
{
    /// <summary>As músicas como ficam depois da resposta. Vídeo que ninguém pediu é ignorado, e o que não veio saiu do ar.</summary>
    /// <param name="songs">As músicas pedidas nesta chamada.</param>
    /// <param name="answer">Os vídeos da resposta, em qualquer ordem.</param>
    public static CheckedGroup Apply(IReadOnlyCollection<CheckedSong> songs, IReadOnlyCollection<ListedVideo> answer, DateTimeOffset now) =>
        throw new NotImplementedException();
}
