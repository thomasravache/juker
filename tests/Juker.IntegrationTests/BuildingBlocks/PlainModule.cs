using Juker.Infrastructure;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TestModules.Outbox.Plain;

namespace Juker.IntegrationTests.BuildingBlocks;

/// <summary>O módulo de teste sem outbox (<c>plain_test</c>) com dois bares, cada um com um item que vale e um removido.</summary>
internal static class PlainModule
{
    public static async Task MigrateAsync(string connectionString, CancellationToken ct)
    {
        await using var context = PlainTestDbContextFactory.Create(connectionString, venue: null);
        await context.Database.MigrateAsync(ct);
    }

    /// <summary>Aplica a migration no banco da factory e grava, em cada bar, <c>&lt;nome&gt; vale</c> e <c>&lt;nome&gt; removido</c>.</summary>
    public static async Task SeedAsync(JukerApiFactory factory, CancellationToken ct, params (VenueId Venue, string Name)[] venues)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(venues);

        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!;
        await MigrateAsync(connectionString, ct);

        foreach (var (venue, name) in venues)
        {
            await using var context = PlainTestDbContextFactory.Create(connectionString, venue);
            context.Items.AddRange(new PlainItem(venue, $"{name} vale"), new PlainItem(venue, $"{name} removido", removed: true));
            await context.SaveChangesAsync(ct);
        }
    }
}
