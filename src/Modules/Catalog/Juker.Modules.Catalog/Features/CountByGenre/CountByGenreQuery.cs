using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.CountByGenre;

/// <summary>Quantas músicas importadas tocam no bar da requisição, por gênero.</summary>
internal sealed record CountByGenreQuery : IQuery<GenreCounts>;
