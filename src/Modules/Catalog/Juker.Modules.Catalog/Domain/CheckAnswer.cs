namespace Juker.Modules.Catalog.Domain;

/// <summary>O que o fornecedor respondeu sobre um grupo de músicas (SPEC-0038, seção 6).</summary>
/// <param name="Videos">Os vídeos que deu para ler, em qualquer ordem.</param>
/// <param name="Unreadable">Os códigos dos que vieram com os dados estragados ou pela metade.</param>
public sealed record CheckAnswer(IReadOnlyList<ListedVideo> Videos, IReadOnlyList<string> Unreadable)
{
    /// <summary>
    /// Falso quando vieram vídeos e nenhum deu para ler: de uma resposta assim não se conclui nem que o que faltou foi removido.
    /// </summary>
    public bool IsUsable => Videos.Count > 0 || Unreadable.Count == 0;
}
