using Juker.Modules.Catalog.Domain;
using Juker.Modules.Sessions.Contracts;

namespace Juker.Modules.Catalog.Infrastructure.Persistence;

internal static class ExternalSearchQueries
{
    /// <summary>As buscas da comanda nesta noite, por qualquer aparelho dela. O bar é o da requisição.</summary>
    public static IQueryable<ExternalSearch> Of(this IQueryable<ExternalSearch> searches, GuestIdentity guest) =>
        searches.Where(search => search.Night == guest.Night && search.Comanda == guest.Comanda);
}
