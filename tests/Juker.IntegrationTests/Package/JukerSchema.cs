using System.Reflection;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Juker.IntegrationTests.Package;

/// <summary>
/// O SQL das migrations de verdade de todos os módulos, para um banco que o Juker não chegou a abrir. Os módulos são os que o
/// <c>Juker.Host</c> usa, e não os que estão no processo: outro teste pode ter carregado à parte um assembly cujas dependências não
/// estão aqui.
/// </summary>
internal static class JukerSchema
{
    public static string Script { get; } = string.Join(
        '\n',
        ContextTypes().Select(type =>
        {
            using var context = DbContextDiscovery.Create(type);
            return context.GetService<IMigrator>().GenerateScript();
        }).Prepend("create extension if not exists pg_trgm; create extension if not exists unaccent;"));

    private static IEnumerable<Type> ContextTypes() =>
        typeof(Juker.Host.ModuleCatalog).Assembly.GetReferencedAssemblies()
            .Where(reference => reference.Name!.StartsWith("Juker.", StringComparison.Ordinal))
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsAbstract: false, ContainsGenericParameters: false } && type.IsSubclassOf(typeof(DbContext)))
            .OrderBy(type => type.FullName, StringComparer.Ordinal);
}
