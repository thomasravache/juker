using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Juker.IntegrationTests.Package;

/// <summary>O SQL das migrations de verdade de todos os módulos, para um banco que o Juker não chegou a abrir.</summary>
internal static class JukerSchema
{
    public static string Script { get; } = string.Join(
        '\n',
        DbContextDiscovery.ContextTypes().Select(type =>
        {
            using var context = DbContextDiscovery.Create(type);
            return context.GetService<IMigrator>().GenerateScript();
        }).Prepend("create extension if not exists pg_trgm; create extension if not exists unaccent;"));
}
