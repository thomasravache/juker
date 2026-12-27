using System.Reflection;
using FluentValidation;
using Juker.Infrastructure.Cli;
using Juker.Infrastructure.Common;
using Juker.Infrastructure.Jobs;
using Juker.Infrastructure.Outbox;
using Juker.Infrastructure.Pipeline;
using Juker.Infrastructure.Telemetry;
using Juker.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Juker.Infrastructure;

/// <summary>Montagem do kit no DI: infraestrutura comum, <c>DbContext</c> do módulo e handlers do módulo.</summary>
public static class InfrastructureRegistration
{
    /// <summary>
    /// TimeProvider.System (TryAdd), IIdGenerator (Guid v7), TenantScope e ITenantContext (TryAdd),
    /// OutboxOptions (seção <c>Outbox</c>), IOutboxDrainer, OutboxDispatcher (hosted service só com
    /// <c>DispatcherEnabled</c>), os decorators, o executor dos comandos de administração, a atualização do banco, as
    /// tarefas diárias (hosted service, menos com <c>DailyJobs:Enabled</c> falsa) e o log do console no stderr.
    /// </summary>
    public static IServiceCollection AddJukerInfrastructure(this IServiceCollection s, IConfiguration c)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(c);

        s.TryAddSingleton(TimeProvider.System);
        s.TryAddSingleton<IIdGenerator, IdGenerator>();

        // O bar da requisição: os dois nomes são o mesmo objeto, um por escopo.
        s.TryAddScoped<TenantScope>();
        s.TryAddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantScope>());

        s.Configure<OutboxOptions>(c.GetSection("Outbox"));
        var outboxOptions = c.GetSection("Outbox").Get<OutboxOptions>() ?? new OutboxOptions();

        s.TryAddSingleton<OutboxRegistry>();
        s.TryAddSingleton<OutboxProcessor>();
        s.TryAddSingleton<IOutboxDrainer, OutboxDrainer>();

        if (outboxOptions.DispatcherEnabled)
        {
            s.AddHostedService<OutboxDispatcher>();
        }

        // O log do console vai inteiro para o stderr: o stdout fica só com o resultado dos comandos (SPEC-0034).
        s.Configure<ConsoleLoggerOptions>(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

        s.TryAddSingleton<AdminCommandRunner>();
        s.TryAddSingleton<DatabaseUpdater>();
        s.TryAddSingleton<DailyJobAlerts>();
        s.TryAddSingleton<DailyJobRunner>();
        if (c.GetValue("DailyJobs:Enabled", defaultValue: true))
        {
            s.AddHostedService<DailyJobService>();
        }

        return s;
    }

    /// <summary>Registra o contexto do módulo com Npgsql, o interceptor do outbox e o histórico de migrations no schema.</summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection s, string connectionName = "juker")
        where TContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionName);

        var (schema, usesOutbox) = ReadModuleSettings<TContext>();

        s.AddDbContext<TContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var connectionString = config.GetConnectionString(connectionName)
                ?? throw new InvalidOperationException($"Connection string '{connectionName}' não encontrada.");

            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", schema);
            });
            options.AddInterceptors(new OutboxSaveChangesInterceptor());
        });

        // Garante registro no OutboxRegistry
        s.AddSingleton(new ModuleDbContextDescriptor(typeof(TContext), usesOutbox));

        return s;
    }

    /// <summary>Registra os handlers de comando e consulta (com decorators), os validators e os consumidores de eventos.</summary>
    public static IServiceCollection AddModuleHandlers(this IServiceCollection s, Assembly moduleAssembly)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(moduleAssembly);

        foreach (var type in moduleAssembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
        {
            // Validators
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>)))
            {
                s.AddTransient(iface, type);
            }

            // Command handlers
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)))
            {
                var args = iface.GetGenericArguments();
                RegisterCommandHandler(s, type, args[0], args[1]);
            }

            // Query handlers
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))
            {
                var args = iface.GetGenericArguments();
                RegisterQueryHandler(s, type, args[0], args[1]);
            }

            // Event handlers
            foreach (var iface in type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)))
            {
                s.AddScoped(type);
                s.AddScoped(iface, type);
            }
        }

        return s;
    }

    // Cria o contexto uma vez, sem banco, só para ler o que é fixo por classe. Construtor que falha derruba a subida com a
    // exceção dele: engolir o erro aqui faria o módulo gravar no schema errado.
    private static (string Schema, bool UsesOutbox) ReadModuleSettings<TContext>()
        where TContext : ModuleDbContext
    {
        var constructor = typeof(TContext).GetConstructor([typeof(DbContextOptions<TContext>), typeof(ITenantContext)])
            ?? throw new InvalidOperationException(
                $"{typeof(TContext).Name} precisa de um construtor público que receba DbContextOptions<{typeof(TContext).Name}> e ITenantContext.");

        using var context = (TContext)constructor.Invoke(
            BindingFlags.DoNotWrapExceptions,
            binder: null,
            [new DbContextOptionsBuilder<TContext>().Options, new FixedTenantContext(null)],
            culture: null);
        return (context.ModuleSchema, context.OutboxEnabled);
    }

    private static void RegisterCommandHandler(IServiceCollection services, Type handlerType, Type commandType, Type resultType)
    {
        services.AddScoped(handlerType);

        var serviceType = typeof(ICommandHandler<,>).MakeGenericType(commandType, resultType);
        services.AddScoped(serviceType, sp =>
        {
            var innerHandler = sp.GetRequiredService(handlerType);

            var loggingDecoratorType = typeof(LoggingCommandHandlerDecorator<,>).MakeGenericType(commandType, resultType);
            var loggerType = typeof(ILogger<>).MakeGenericType(loggingDecoratorType);
            var logger = sp.GetRequiredService(loggerType);
            var loggingHandler = Activator.CreateInstance(loggingDecoratorType, innerHandler, logger)!;

            var validatorInterfaceType = typeof(IValidator<>).MakeGenericType(commandType);
            var validators = sp.GetServices(validatorInterfaceType);

            var validationDecoratorType = typeof(ValidationCommandHandlerDecorator<,>).MakeGenericType(commandType, resultType);
            return Activator.CreateInstance(validationDecoratorType, loggingHandler, validators)!;
        });
    }

    private static void RegisterQueryHandler(IServiceCollection services, Type handlerType, Type queryType, Type resultType)
    {
        services.AddScoped(handlerType);

        var serviceType = typeof(IQueryHandler<,>).MakeGenericType(queryType, resultType);
        services.AddScoped(serviceType, sp =>
        {
            var innerHandler = sp.GetRequiredService(handlerType);

            var loggingDecoratorType = typeof(LoggingQueryHandlerDecorator<,>).MakeGenericType(queryType, resultType);
            var loggerType = typeof(ILogger<>).MakeGenericType(loggingDecoratorType);
            var logger = sp.GetRequiredService(loggerType);
            var loggingHandler = Activator.CreateInstance(loggingDecoratorType, innerHandler, logger)!;

            var validatorInterfaceType = typeof(IValidator<>).MakeGenericType(queryType);
            var validators = sp.GetServices(validatorInterfaceType);

            var validationDecoratorType = typeof(ValidationQueryHandlerDecorator<,>).MakeGenericType(queryType, resultType);
            return Activator.CreateInstance(validationDecoratorType, loggingHandler, validators)!;
        });
    }
}
