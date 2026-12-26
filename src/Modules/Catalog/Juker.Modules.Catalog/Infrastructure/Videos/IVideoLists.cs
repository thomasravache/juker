using Juker.Modules.Catalog.Domain;
using Juker.SharedKernel;

namespace Juker.Modules.Catalog.Infrastructure.Videos;

/// <summary>Lê os vídeos de uma playlist ou de um canal na fonte de vídeos (ADR-0007).</summary>
internal interface IVideoLists
{
    /// <summary>Os vídeos, na ordem da lista e sem repetição. É nulo o que a fonte não devolveu.</summary>
    /// <param name="source">O link da playlist, o link do canal ou o <c>@nome</c>, como a pessoa escreveu.</param>
    /// <param name="limit">Quantos itens da lista são lidos, do primeiro em diante.</param>
    Task<Result<IReadOnlyList<ListedVideo?>>> ReadAsync(string source, int limit, CancellationToken ct);
}
