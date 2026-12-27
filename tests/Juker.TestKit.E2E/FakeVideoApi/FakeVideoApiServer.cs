using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Juker.TestKit.E2E.FakeVideoApi;

/// <summary>
/// A API de vídeos no papel da de verdade, para o host E2E (SPEC-0014): qualquer texto acha os mesmos dois vídeos, e a
/// consulta pelo código conhece mais dois: o da conferência do catálogo (SPEC-0038) e o do link colado (SPEC-0046). Escuta só nesta máquina e vive enquanto o AppHost da execução estiver de pé.
/// </summary>
internal sealed class FakeVideoApiServer : IAsyncDisposable
{
    /// <summary>A chave que o host recebe: inventada, e nada a confere.</summary>
    public const string Key = "chave-de-teste-e2e";

    private const string QuotaOver = """{ "error": { "code": 403, "errors": [{ "domain": "youtube.quota", "reason": "quotaExceeded" }] } }""";

    // Os que a busca acha.
    private static readonly (string Id, string Title, string Duration)[] Found =
    [
        ("E2Evideo001", "Canção de Fora Um", "PT3M25S"),
        ("E2Evideo002", "Canção de Fora Dois", "PT4M10S"),
    ];

    private static readonly (string Id, string Title, string Duration)[] Known = [.. Found, ("E2Efica0001", "Continua no Ar", "PT3M10S"), ("E2Evideo003", "Canção de Fora Três", "PT4M39S")];

    private readonly WebApplication _app;
    private volatile bool _isQuotaOver;

    private FakeVideoApiServer(WebApplication app) => _app = app;

    /// <summary>Se a cota do dia acabou: toda resposta é 403 <c>quotaExceeded</c> (SPEC-0038).</summary>
    public bool IsQuotaOver
    {
        get => _isQuotaOver;
        set => _isQuotaOver = value;
    }

    /// <summary>O endereço da API, com a barra no fim.</summary>
    public Uri BaseUrl => new(new Uri(_app.Urls.Single()), "youtube/v3/");

    public static async Task<FakeVideoApiServer> StartAsync(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        var app = builder.Build();
        var server = new FakeVideoApiServer(app);
        app.MapGet("/youtube/v3/search", () => server.Answer("youtube#searchListResponse", Found.Select(video => Result(video.Id))));
        app.MapGet("/youtube/v3/videos", (string id) => server.Answer(
            "youtube#videoListResponse",
            Known.Where(video => id.Split(',').Contains(video.Id, StringComparer.Ordinal)).Select(video => Listed(video.Id, video.Title, video.Duration))));
        await app.StartAsync(cancellationToken);
        return server;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static JsonObject Result(string id) => new() { ["id"] = new JsonObject { ["videoId"] = id } };

    private static JsonObject Listed(string id, string title, string duration) => new()
    {
        ["id"] = id,
        ["snippet"] = new JsonObject { ["title"] = title, ["channelTitle"] = "Canal de Fora", ["liveBroadcastContent"] = "none" },
        ["contentDetails"] = new JsonObject { ["duration"] = duration, ["contentRating"] = new JsonObject() },
        ["status"] = new JsonObject { ["privacyStatus"] = "public", ["embeddable"] = true, ["madeForKids"] = false },
    };

    private IResult Answer(string kind, IEnumerable<JsonObject> items) => IsQuotaOver
        ? Results.Text(QuotaOver, "application/json", statusCode: StatusCodes.Status403Forbidden)
        : Results.Text(new JsonObject { ["kind"] = kind, ["items"] = new JsonArray([.. items]) }.ToJsonString(), "application/json");
}
