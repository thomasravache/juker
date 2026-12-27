using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.ListSearchMisses;

/// <summary>Os textos que o bar da requisição mais procurou naquela noite sem achar nada.</summary>
internal sealed record ListSearchMissesQuery(DateOnly Night, int Limit) : IQuery<IReadOnlyList<SearchMiss>>;
