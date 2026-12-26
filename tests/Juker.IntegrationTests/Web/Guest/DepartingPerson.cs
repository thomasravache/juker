using System.Reflection;
using Juker.IntegrationTests.Web.Admin;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Juker.IntegrationTests.Web.Guest;

/// <summary>Quem fecha a página com a ação no meio: a conexão cai logo depois de um método de módulo, que é o de verdade.</summary>
internal sealed class DepartingPerson : IDisposable
{
    private readonly ConnectionStub _connection = new();

    /// <summary>O método depois do qual a pessoa vai embora, ou nulo enquanto ela fica.</summary>
    public string? LeavesAfter { get; set; }

    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IStartupFilter>(_connection);
        Watch<ISessionsModule>(services);
        Watch<IQueueModule>(services);
        Watch<IComandaBlocks>(services);
    }

    public void Dispose() => _connection.Dispose();

    private void Watch<T>(IServiceCollection services)
        where T : class
    {
        var real = services.Last(service => service.ServiceType == typeof(T));
        services.Replace(new ServiceDescriptor(
            typeof(T),
            provider => WatchedModule<T>.Wrap((T)ActivatorUtilities.CreateInstance(provider, real.ImplementationType!), this),
            real.Lifetime));
    }

    private async Task<TResult> LeaveAfterAsync<TResult>(Task<TResult> done)
    {
        var result = await done;
        await _connection.LeaveAsync();
        return result;
    }

#pragma warning disable CA1852 // O DispatchProxy cria uma subclasse desta ao rodar: ela não pode ser sealed.
    internal class WatchedModule<T> : DispatchProxy
#pragma warning restore CA1852
        where T : class
    {
        private static readonly MethodInfo Leave =
            typeof(DepartingPerson).GetMethod(nameof(LeaveAfterAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

        private T _inner = null!;
        private DepartingPerson _person = null!;

        public static T Wrap(T inner, DepartingPerson person)
        {
            var module = Create<T, WatchedModule<T>>();
            var proxy = (WatchedModule<T>)(object)module;
            (proxy._inner, proxy._person) = (inner, person);
            return module;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var result = targetMethod!.Invoke(_inner, BindingFlags.DoNotWrapExceptions, binder: null, args, culture: null);
            return string.Equals(targetMethod.Name, _person.LeavesAfter, StringComparison.Ordinal)
                ? Leave.MakeGenericMethod(targetMethod.ReturnType.GenericTypeArguments).Invoke(_person, [result])
                : result;
        }
    }
}
