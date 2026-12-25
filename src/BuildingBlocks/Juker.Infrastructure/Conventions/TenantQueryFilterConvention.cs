using System.Linq.Expressions;
using System.Reflection;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Juker.Infrastructure.Conventions;

internal sealed class TenantQueryFilterConvention : IModelFinalizingConvention
{
    private const string FilterName = "Tenant";

    private static readonly MethodInfo ResolveMethod =
        typeof(ModuleDbContext).GetMethod(nameof(ModuleDbContext.ResolveTenantVenueId), BindingFlags.Instance | BindingFlags.NonPublic)!;

    public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> conventionContext)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        foreach (var entity in modelBuilder.Metadata.GetEntityTypes())
        {
            if (typeof(ITenantScoped).IsAssignableFrom(entity.ClrType))
            {
                var filter = BuildTenantFilter(entity.ClrType);
                entity.SetQueryFilter(FilterName, filter);
            }
        }
    }

    private static LambdaExpression BuildTenantFilter(Type entityType)
    {
        var parameter = Expression.Parameter(entityType, "e");
        var property = Expression.Property(parameter, nameof(ITenantScoped.VenueId));

        // O EF troca esta constante, pelo tipo, pelo contexto que está consultando. Fica nula porque o modelo é guardado em
        // cache para o processo todo: nada de um contexto (nem o bar dele) pode ficar preso ali.
        var contextConstant = Expression.Constant(null, typeof(ModuleDbContext));
        var resolveCall = Expression.Call(contextConstant, ResolveMethod);
        var body = Expression.Equal(property, resolveCall);
        return Expression.Lambda(body, parameter);
    }
}
