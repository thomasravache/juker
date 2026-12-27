namespace Juker.Modules.Catalog.Domain;

/// <summary>O que o fornecedor respondeu sobre um grupo de músicas (SPEC-0038, seção 6).</summary>
/// <param name="Videos">Os vídeos que deu para ler, em qualquer ordem.</param>
/// <param name="Unreadable">Os códigos dos que vieram e não servem: com os dados estragados ou pela metade.</param>
public sealed record CheckAnswer(IReadOnlyList<ListedVideo> Videos, IReadOnlyList<string> Unreadable)
{
    /// <summary>
    /// Falso quando veio alguma coisa e nada dela serve: de uma resposta assim não se conclui nem que o que faltou foi removido.
    /// </summary>
    public bool IsUsable => Videos.Count > 0 || Unreadable.Count == 0;

    /// <summary>A mesma resposta para quem pediu estes códigos: o vídeo que ninguém pediu veio, mas não serve.</summary>
    public CheckAnswer For(IEnumerable<string> codes)
    {
        var useful = codes.Except(Unreadable, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        return new CheckAnswer(
            [.. Videos.Where(video => useful.Contains(video.Id))],
            [.. Unreadable.Union(Videos.Select(video => video.Id).Where(id => !useful.Contains(id)), StringComparer.Ordinal)]);
    }
}
