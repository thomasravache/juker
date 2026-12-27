using Juker.Infrastructure;
using Juker.Modules.Catalog.Contracts;

namespace Juker.Modules.Catalog.Features.GetHealth;

/// <summary>A situação das músicas importadas, vista pelo bar da requisição.</summary>
internal sealed record GetHealthQuery : IQuery<CatalogHealth>;
