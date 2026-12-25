using Microsoft.Extensions.DependencyInjection;

namespace Juker.Fakes;

#pragma warning disable MA0025 // Esqueleto da SPEC-0032: sai junto com os NotImplementedException
/// <summary>Põe os dublês no lugar dos módulos de verdade, como singletons.</summary>
public static class FakesRegistration
{
    /// <summary>Troca os sete contratos pelos dublês: serve para testar telas e o host.</summary>
    public static IServiceCollection AddJukerFakes(this IServiceCollection services) => throw new NotImplementedException();

    /// <summary>Troca um contrato só: serve para testar um módulo de verdade, que não pode ser trocado junto.</summary>
    /// <typeparam name="T">O dublê, por exemplo <see cref="FakeVenues"/>.</typeparam>
    public static IServiceCollection AddJukerFake<T>(this IServiceCollection services)
        where T : class => throw new NotImplementedException();
}
