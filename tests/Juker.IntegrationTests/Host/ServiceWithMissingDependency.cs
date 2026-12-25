namespace Juker.IntegrationTests.Host;

/// <summary>Serviço que só funciona quando o módulo que falta entrar.</summary>
internal sealed class ServiceWithMissingDependency(IUnregisteredDependency dependency)
{
    public IUnregisteredDependency Dependency { get; } = dependency;
}
