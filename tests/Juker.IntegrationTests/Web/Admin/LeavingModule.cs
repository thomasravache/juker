using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.IntegrationTests.Web.Admin;

/// <summary>O módulo de verdade, com a pessoa indo embora logo depois de um dos métodos dele acabar.</summary>
#pragma warning disable CA1852 // O DispatchProxy cria uma subclasse desta ao rodar: ela não pode ser sealed.
internal class LeavingModule<T> : DispatchProxy
#pragma warning restore CA1852
    where T : class
{
    private T _inner = null!;
    private string _method = "";
    private ConnectionStub _connection = null!;

    /// <summary>Troca o módulo no host e põe nele a conexão que cai depois deste método.</summary>
    public static void Register(IServiceCollection services, string method, ConnectionStub connection)
    {
        typeof(T).GetMethod(method)!.ReturnType.Should().Be<Task>("{0} é um método de {1}", method, typeof(T).Name);
        services.AddSingleton<IStartupFilter>(connection);
        var real = services.Last(service => service.ServiceType == typeof(T));
        services.Replace(new ServiceDescriptor(
            typeof(T),
            provider => Wrap((T)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!), method, connection),
            real.Lifetime));
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var result = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, binder: null, args, culture: null);
        return string.Equals(targetMethod.Name, _method, StringComparison.Ordinal) ? LeaveAfterAsync((Task)result!) : result;
    }

    private static T Wrap(T inner, string method, ConnectionStub connection)
    {
        var module = Create<T, LeavingModule<T>>();
        var proxy = (LeavingModule<T>)(object)module;
        (proxy._inner, proxy._method, proxy._connection) = (inner, method, connection);
        return module;
    }

    private async Task LeaveAfterAsync(Task done)
    {
        await done;
        await _connection.LeaveAsync();
    }
}
