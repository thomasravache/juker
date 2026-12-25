using Juker.SharedKernel;

namespace Juker.Modules.Venues.Contracts;

/// <summary>Um bar. As páginas do cliente ficam em /b/{Slug}.</summary>
public sealed record VenueInfo(VenueId Id, string Slug, string Name);
