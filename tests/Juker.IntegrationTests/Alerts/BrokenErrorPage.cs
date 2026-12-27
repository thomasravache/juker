using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Juker.IntegrationTests.Alerts;

/// <summary>Cria os componentes das telas como sempre, menos a página de erro, que quebra.</summary>
internal sealed class BrokenErrorPage(IServiceProvider services) : IComponentActivator
{
    public const string Reason = "a página de erro quebrou";

    public IComponent CreateInstance(Type componentType) => componentType.Name is "ErrorPage"
        ? throw new InvalidOperationException(Reason)
        : (IComponent)ActivatorUtilities.CreateInstance(services, componentType);
}
