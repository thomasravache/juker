using Juker.Modules.Sessions.Domain;
using Microsoft.EntityFrameworkCore;

namespace Juker.Modules.Sessions.Infrastructure.Persistence;

internal static class GuestEntryQueries
{
    /// <summary>Encerra as sessões destas entradas, sem apagar as linhas. Devolve quantas estavam abertas.</summary>
    public static Task<int> EndSessionsAsync(this IQueryable<GuestEntry> entries, CancellationToken ct) => entries
        .Where(entry => entry.TokenHash != null)
        .ExecuteUpdateAsync(entry => entry.SetProperty(ended => ended.TokenHash, (byte[]?)null), ct);
}
