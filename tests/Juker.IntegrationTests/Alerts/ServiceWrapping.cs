using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.IntegrationTests.Alerts;

internal static class ServiceWrapping
{
    /// <summary>Põe uma casca do teste em volta do serviço de verdade, com o mesmo tempo de vida.</summary>
    public static void Wrap<T>(this IServiceCollection services, Func<T, IServiceProvider, T> wrap)
        where T : class
    {
        var real = services.Last(service => service.ServiceType == typeof(T));
        services.Replace(new ServiceDescriptor(typeof(T), provider => wrap(Create(provider), provider), real.Lifetime));

        T Create(IServiceProvider provider) => (T)(real.ImplementationInstance
            ?? real.ImplementationFactory?.Invoke(provider)
            ?? ActivatorUtilities.CreateInstance(provider, real.ImplementationType!));
    }
}
