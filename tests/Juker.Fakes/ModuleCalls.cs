using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

/// <summary>Chamadas dos dublês aos outros contratos registrados.</summary>
/// <remarks>
/// O dublê é singleton e o outro contrato pode ser um módulo de verdade, scoped: cada chamada resolve num escopo próprio,
/// na hora do uso.
/// </remarks>
internal static class ModuleCalls
{
    public static async Task<VenueRules> GetRulesAsync(this IServiceScopeFactory scopes, VenueId venue, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IVenuesModule>().GetRulesAsync(venue, cancellationToken);
    }
}
