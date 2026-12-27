namespace Juker.Modules.Catalog.Contracts;

/// <summary>O que uma busca fora do catálogo trouxe para uma comanda.</summary>
/// <param name="SearchId">O código da busca, que é só desta comanda. Zerado quando o texto era curto demais.</param>
/// <param name="Text">O texto como a comanda digitou.</param>
/// <param name="Items">As músicas que tocam neste bar, na ordem em que o fornecedor as devolveu.</param>
/// <param name="SearchesLeft">Quantas buscas a comanda ainda tem nesta noite.</param>
/// <param name="Karaoke">Se a busca foi feita no Modo karaokê.</param>
public sealed record ExternalResults(Guid SearchId, string Text, IReadOnlyList<MediaItem> Items, int SearchesLeft, bool Karaoke);
