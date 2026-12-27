using Juker.Modules.Catalog.Infrastructure.Persistence;
using Juker.Modules.Catalog.Infrastructure.Videos;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Catalog.Infrastructure;

/// <summary>
/// Se o bar da requisição aceita músicas de fora do catálogo. As duas interfaces do módulo usam esta conta, porque uma não pode
/// depender da outra (SPEC-0014, seção 4).
/// </summary>
internal sealed class ExternalSwitch(CatalogDbContext db, IVenuesModule venues, IVideoSearch videos)
{
    public bool IsConfigured => videos.IsConfigured;

    public async Task<bool> IsEnabledAsync(VenueId venue, CancellationToken ct) =>
        IsConfigured
        && (await venues.GetRulesAsync(venue, ct).ConfigureAwait(false)).ExternalSearchesPerComanda > 0
        && !await db.ExternalRefusals.AnyAsync(ct).ConfigureAwait(false);
}
