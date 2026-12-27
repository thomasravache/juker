using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Playback.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.Fakes;

/// <summary>Põe os dublês no lugar dos módulos de verdade, como singletons.</summary>
public static class FakesRegistration
{
    private static readonly Dictionary<Type, Type> ContractOf = new()
    {
        [typeof(FakeVenues)] = typeof(IVenuesModule),
        [typeof(FakeStaffAccounts)] = typeof(IStaffAccounts),
        [typeof(FakeSessions)] = typeof(ISessionsModule),
        [typeof(FakeCatalog)] = typeof(ICatalogModule),
        [typeof(FakeExternalCatalog)] = typeof(IExternalCatalog),
        [typeof(FakeQueue)] = typeof(IQueueModule),
        [typeof(FakeComandaBlocks)] = typeof(IComandaBlocks),
        [typeof(FakePlayback)] = typeof(IPlaybackModule),
    };

    /// <summary>Troca os oito contratos pelos dublês: serve para testar telas e o host.</summary>
    public static IServiceCollection AddJukerFakes(this IServiceCollection services)
    {
        foreach (var fake in ContractOf.Keys)
        {
            Replace(services, fake);
        }

        return services;
    }

    /// <summary>Troca um contrato só: serve para testar um módulo de verdade, que não pode ser trocado junto.</summary>
    /// <typeparam name="T">O dublê, por exemplo <see cref="FakeVenues"/>.</typeparam>
    public static IServiceCollection AddJukerFake<T>(this IServiceCollection services)
        where T : class
    {
        Replace(services, typeof(T));
        return services;
    }

    private static void Replace(IServiceCollection services, Type fake)
    {
        if (!ContractOf.TryGetValue(fake, out var contract))
        {
            throw new ArgumentException($"{fake.Name} não é um dublê de Juker.Fakes.", nameof(fake));
        }

        services.RemoveAll(contract);
        services.AddSingleton(contract, fake);
    }
}
