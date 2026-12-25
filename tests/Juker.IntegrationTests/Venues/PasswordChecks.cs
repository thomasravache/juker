using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Venues;

/// <summary>As conferências de senha que o módulo pediu, com o hash de cada uma.</summary>
internal sealed class PasswordChecks
{
    private readonly ConcurrentQueue<string> _hashes = new();

    public IReadOnlyList<string> Hashes => [.. _hashes];

    /// <summary>Roda dentro de cada conferência, já com o hash lido do banco e antes da resposta.</summary>
    public Action OnCheck { get; set; } = () => { };

    public void Add(string hash)
    {
        _hashes.Enqueue(hash);
        OnCheck();
    }

    /// <summary>
    /// Troca o conferidor de senha do módulo pelo que conta. Tira o registro que existe porque o de um tipo fechado valeria
    /// mais que este, aberto: assim o teste não precisa saber de que classe do módulo é a senha.
    /// </summary>
    public void Register(IServiceCollection services)
    {
        var registered = services
            .Where(service => service.ServiceType.IsGenericType && service.ServiceType.GetGenericTypeDefinition() == typeof(IPasswordHasher<>))
            .ToList();
        foreach (var service in registered)
        {
            services.Remove(service);
        }

        services.AddSingleton(this);
        services.AddSingleton(typeof(IPasswordHasher<>), typeof(CountingPasswordHasher<>));
    }
}
