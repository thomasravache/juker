using AwesomeAssertions;
using Juker.Modules.Catalog.Contracts;
using Juker.Modules.Queue.Contracts;
using Juker.Modules.Sessions.Contracts;
using Juker.Modules.Venues.Contracts;
using Juker.SharedKernel;
using Juker.TestKit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Juker.IntegrationTests.Catalog;

/// <summary>O link colado como a tela o usa: um escopo por chamada, sempre em nome de uma comanda (SPEC-0046).</summary>
internal static class LinkShortcuts
{
    /// <summary>Quantos links cada comanda tem por noite.</summary>
    public const int Limit = 10;

    public static readonly Error Invalid = new("LINK_INVALID", "Esse link não é de um vídeo do YouTube.", ErrorType.Validation);

    public static readonly Error LimitReached = new(
        "LINK_LIMIT_REACHED", "Sua comanda já usou os 10 links desta noite.", ErrorType.TooManyRequests);

    public static readonly Error Unavailable = new(
        "EXTERNAL_UNAVAILABLE",
        "Não deu para conferir esse link agora. Procure no catálogo ou tente de novo daqui a pouco.",
        ErrorType.Unavailable);

    public static string LinkTo(string code) => $"https://youtu.be/{code}";

    /// <summary>Vídeos que tocam em qualquer bar, com códigos que começam com estas 7 letras.</summary>
    public static FakeVideo[] Videos(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(number => new FakeVideo($"{prefix}{number:D4}", $"Vídeo {prefix} {number}"))];

    public static async Task<Result<MediaItem>> AddByLinkAsync(
        this JukerApiFactory factory, GuestIdentity guest, string link, CancellationToken? cancellationToken = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IExternalCatalog>()
            .AddByLinkAsync(guest, link, cancellationToken ?? TestContext.Current.CancellationToken);
    }

    /// <summary>O link colado num aparelho novo desta comanda.</summary>
    public static async Task<Result<MediaItem>> AddByLinkAsync(this JukerApiFactory factory, VenueInfo venue, int comanda, string link) =>
        await factory.AddByLinkAsync(await factory.GuestAsync(venue, comanda), link);

    /// <summary>Um link que tem de dar a música.</summary>
    public static async Task<MediaItem> PasteAsync(this JukerApiFactory factory, VenueInfo venue, int comanda, string link)
    {
        var result = await factory.AddByLinkAsync(venue, comanda, link);
        result.Error.Should().BeNull("a comanda {0} tem de conseguir colar {1}", comanda, link);
        return result.Value;
    }

    /// <summary>A comanda cola todos estes vídeos, um depois do outro, e todos têm de dar certo.</summary>
    public static async Task PasteAllAsync(this JukerApiFactory factory, VenueInfo venue, int comanda, IEnumerable<FakeVideo> videos)
    {
        foreach (var video in videos)
        {
            (await factory.PasteAsync(venue, comanda, LinkTo(video.Id))).ExternalId.Should().Be(video.Id);
        }
    }

    /// <summary>Outro processo sobre o mesmo banco, com o relógio dele: o do primeiro continua parado.</summary>
    public static JukerApiFactory OpenOther(this JukerApiFactory factory, PostgresFixture db, ScriptedYouTube youtube)
    {
        var other = new JukerApiFactory(db).UseYouTube(youtube);
        other.UseSetting("ConnectionStrings:juker", factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("juker")!);
        return other;
    }

    /// <summary>A equipe impede a comanda de pedir nesta noite.</summary>
    public static async Task BlockComandaAsync(this JukerApiFactory factory, VenueInfo venue, int comanda)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var blocked = await scope.ServiceProvider.GetRequiredService<IComandaBlocks>()
            .BlockAsync(venue.Id, comanda, TestContext.Current.CancellationToken);
        blocked.Error.Should().BeNull();
    }

    /// <summary>A comanda gastou todos os links: o de um vídeo novo é recusado sem chamada.</summary>
    public static async Task ShouldHaveNoLinksAsync(this JukerApiFactory factory, ScriptedYouTube youtube, VenueInfo venue, int comanda)
    {
        var calls = youtube.Operations.Count;
        (await factory.AddByLinkAsync(venue, comanda, LinkTo("nuncavisto1"))).Error.Should().Be(LimitReached);
        youtube.Operations.Should().HaveCount(calls);
    }
}
