using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Juker.TestKit.E2E.FakeVideoApi;

/// <summary>
/// A API de vídeos no papel da de verdade, para o host E2E (SPEC-0014): qualquer texto acha os mesmos dois vídeos. Escuta só
/// nesta máquina e vive enquanto o AppHost da execução estiver de pé.
/// </summary>
internal sealed class FakeVideoApiServer : IAsyncDisposable
{
    /// <summary>A chave que o host recebe: inventada, e nada a confere.</summary>
    public const string Key = "chave-de-teste-e2e";

    private static readonly (string Id, string Title, string Duration)[] Videos =
    [
        ("E2Evideo001", "Canção de Fora Um", "PT3M25S"),
        ("E2Evideo002", "Canção de Fora Dois", "PT4M10S"),
    ];

    private readonly WebApplication _app;

    private FakeVideoApiServer(WebApplication app) => _app = app;

    /// <summary>O endereço da API, com a barra no fim.</summary>
    public Uri BaseUrl => new(new Uri(_app.Urls.Single()), "youtube/v3/");

    public static async Task<FakeVideoApiServer> StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        var app = builder.Build();
        app.MapGet("/youtube/v3/search", () => Answer(Videos.Select(video => Found(video.Id))));
        app.MapGet("/youtube/v3/videos", (string id) => Answer(
            Videos.Where(video => id.Split(',').Contains(video.Id, StringComparer.Ordinal)).Select(video => Listed(video.Id, video.Title, video.Duration))));
        await app.StartAsync(cancellationToken);
        return new FakeVideoApiServer(app);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static IResult Answer(IEnumerable<JsonObject> items) =>
        Results.Text(new JsonObject { ["items"] = new JsonArray([.. items]) }.ToJsonString(), "application/json");

    private static JsonObject Found(string id) => new() { ["id"] = new JsonObject { ["videoId"] = id } };

    private static JsonObject Listed(string id, string title, string duration) => new()
    {
        ["id"] = id,
        ["snippet"] = new JsonObject { ["title"] = title, ["channelTitle"] = "Canal de Fora", ["liveBroadcastContent"] = "none" },
        ["contentDetails"] = new JsonObject { ["duration"] = duration, ["contentRating"] = new JsonObject() },
        ["status"] = new JsonObject { ["privacyStatus"] = "public", ["embeddable"] = true, ["madeForKids"] = false },
    };
}
