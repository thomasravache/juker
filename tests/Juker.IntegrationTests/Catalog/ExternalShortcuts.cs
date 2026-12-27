using AwesomeAssertions;
using Juker.IntegrationTests.BuildingBlocks;
using Juker.IntegrationTests.Venues;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>A busca fora do catálogo como as telas a usam: um escopo por chamada, sempre em nome de uma comanda (SPEC-0014).</summary>
internal static class ExternalShortcuts
{
    public static readonly Error Off = new("EXTERNAL_OFF", "O bar não está aceitando músicas do YouTube.", ErrorType.Forbidden);

    public static readonly Error Unavailable = new(
        "EXTERNAL_UNAVAILABLE", "A busca no YouTube está indisponível agora. Procure no catálogo do bar.", ErrorType.Unavailable);

    /// <param name="used">O que a comanda já usou, como o texto escreve: "as 5 buscas" ou "a busca".</param>
    public static Error LimitReached(string used) => new(
        "EXTERNAL_LIMIT_REACHED", $"Sua comanda já usou {used} desta noite. Procure no catálogo do bar.", ErrorType.TooManyRequests);

    public static JukerApiFactory UseYouTube(this JukerApiFactory factory, ScriptedYouTube youtube) => factory.UseYouTube(youtube.BaseUrl);

    /// <summary>Um aparelho novo desta comanda, na noite de agora.</summary>
    public static async Task<GuestIdentity> GuestAsync(this JukerApiFactory factory, VenueInfo venue, int comanda)
    {
        var rules = await factory.GetRulesAsync(venue.Id);
        return new GuestIdentity(venue.Id, rules.NightOf(factory.Time.GetUtcNow()), comanda, Guid.NewGuid());
    }

    public static Task<Result<ExternalResults>> SearchOutsideAsync(
        this JukerApiFactory factory, GuestIdentity guest, string text, CancellationToken? cancellationToken = null, bool karaoke = false) =>
        factory.CallAsync((external, ct) => external.SearchAsync(guest, text, karaoke, cancellationToken ?? ct));

    /// <summary>Uma busca de um aparelho novo desta comanda.</summary>
    public static async Task<Result<ExternalResults>> SearchOutsideAsync(
        this JukerApiFactory factory, VenueInfo venue, int comanda, string text, bool karaoke = false) =>
        await factory.SearchOutsideAsync(await factory.GuestAsync(venue, comanda), text, karaoke: karaoke);

    /// <summary>Uma busca que tem de dar certo.</summary>
    public static async Task<ExternalResults> FindOutsideAsync(
        this JukerApiFactory factory, VenueInfo venue, int comanda, string text, bool karaoke = false)
    {
        var result = await factory.SearchOutsideAsync(venue, comanda, text, karaoke);
        result.Error.Should().BeNull("a comanda {0} tem de conseguir buscar {1}", comanda, text);
        return result.Value;
    }

    public static Task<ExternalResults?> FindSearchAsync(this JukerApiFactory factory, GuestIdentity guest, Guid searchId) =>
        factory.CallAsync((external, ct) => external.FindSearchAsync(guest, searchId, ct));

    /// <summary>A comanda pediu esta música, que uma busca de karaokê trouxe.</summary>
    public static Task MarkKaraokeAsync(this JukerApiFactory factory, GuestIdentity guest, Guid mediaId) =>
        factory.CallAsync(async (external, ct) =>
        {
            await external.MarkKaraokeAsync(guest, mediaId, ct);
            return true;
        });

    public static async Task<int> CountSearchesLeftAsync(this JukerApiFactory factory, VenueInfo venue, int comanda)
    {
        var guest = await factory.GuestAsync(venue, comanda);
        return await factory.CallAsync((external, ct) => external.CountSearchesLeftAsync(guest, ct));
    }

    public static Task<bool> IsExternalEnabledAsync(this JukerApiFactory factory, VenueInfo venue) =>
        factory.CallAsync((external, ct) => external.IsEnabledAsync(venue.Id, ct));

    /// <summary>Liga ou desliga as músicas de fora neste bar, como o painel faz.</summary>
    public static Task SetExternalEnabledAsync(this JukerApiFactory factory, VenueInfo venue, bool enabled) =>
        factory.CallAsync(async (external, ct) =>
        {
            await external.SetEnabledAsync(venue.Id, enabled, ct);
            return true;
        });

    /// <summary>Espera as chamadas chegarem ao YouTube falso; a busca que acaba antes também encerra a espera.</summary>
    public static async Task ArriveAsync(this ScriptedYouTube youtube, int calls, params Task[] searches)
    {
        await Eventually.UntilAsync(
            $"{calls} chamadas chegam ao YouTube",
            () => Task.FromResult(youtube.Operations.Count >= calls || Array.Exists(searches, search => search.IsCompleted)),
            TimeSpan.FromSeconds(30),
            TestContext.Current.CancellationToken);
        if (youtube.Operations.Count < calls)
        {
            // A que acabou antes da hora mostra o motivo dela.
            await Array.Find(searches, search => search.IsCompleted)!;
        }

        youtube.Operations.Should().HaveCount(calls);
    }

    private static async Task<T> CallAsync<T>(this JukerApiFactory factory, Func<IExternalCatalog, CancellationToken, Task<T>> call)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<IExternalCatalog>(), TestContext.Current.CancellationToken);
    }
}
