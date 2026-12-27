using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using Juker.TestKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.WebUtilities;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Settings;
using WireMock.Types;
using WireMock.Util;

namespace Juker.IntegrationTests.Catalog;

/// <summary>
/// O YouTube falso das buscas (SPEC-0014, seção 7): o teste diz que vídeos cada texto acha e que falhas vêm antes, conta as
/// chamadas e segura as respostas. Texto que o teste não programou acha um vídeo só dele.
/// </summary>
internal sealed class ScriptedYouTube : IDisposable
{
    private const string SearchOperation = "search";
    private const string VideosOperation = "videos";

    private readonly WireMockServer _server;
    private readonly ConcurrentQueue<Uri> _requests = new();
    private readonly ConcurrentDictionary<string, FakeVideo[]> _found = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, FakeVideo> _videos = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ConcurrentQueue<(HttpStatusCode Status, string Body)>> _failures = new(StringComparer.Ordinal);
    private volatile TaskCompletionSource? _gate;
    private int _lastVideo;

    public ScriptedYouTube()
    {
        KeepConsole();
        _server = WireMockServer.Start(new WireMockServerSettings { PreWireMockMiddlewareInit = RecordRequests });
        _server.Given(Request.Create().WithPath("/youtube/v3/*").UsingGet()).RespondWith(Response.Create().WithCallback(Answer));
    }

    public Uri BaseUrl => new(new Uri(_server.Url!, UriKind.Absolute), "youtube/v3/");

    /// <summary>As operações pedidas, na ordem de chegada. Cada uma entra antes de a resposta sair.</summary>
    public IReadOnlyList<string> Operations => [.. _requests.Select(OperationOf)];

    /// <summary>Os parâmetros de cada <c>search.list</c>, na ordem de chegada.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> Searches => ParametersOf(SearchOperation);

    /// <summary>Os parâmetros de cada <c>videos.list</c>, na ordem de chegada.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> VideoLists => ParametersOf(VideosOperation);

    /// <summary>Os vídeos que este texto acha daqui em diante, nesta ordem; sem nenhum, a busca vem vazia.</summary>
    public ScriptedYouTube Finds(string text, params FakeVideo[] videos)
    {
        _found[text] = videos;
        return Knows(videos);
    }

    /// <summary>Vídeos que existem sem que nenhuma busca os ache: a música importada, que a conferência diária também pergunta.</summary>
    public ScriptedYouTube Knows(params FakeVideo[] videos)
    {
        foreach (var video in videos)
        {
            _videos[video.Id] = video;
        }

        return this;
    }

    /// <summary>A próxima resposta de <c>search</c> é esta falha. Várias saem na ordem, e depois delas tudo dá certo.</summary>
    public ScriptedYouTube FailsSearch(HttpStatusCode status, string body = "") => Fails(SearchOperation, status, body);

    /// <summary>A próxima resposta de <c>search</c> dá certo, com este corpo.</summary>
    public ScriptedYouTube AnswersSearch(string body) => Fails(SearchOperation, HttpStatusCode.OK, body);

    /// <summary>A próxima resposta de <c>videos</c> é esta falha.</summary>
    public ScriptedYouTube FailsVideos(HttpStatusCode status, string body = "") => Fails(VideosOperation, status, body);

    /// <summary>A próxima resposta de <c>videos</c> dá certo, com este corpo.</summary>
    public ScriptedYouTube AnswersVideos(string body) => Fails(VideosOperation, HttpStatusCode.OK, body);

    /// <summary>O corpo do erro 403 com este motivo.</summary>
    public static string ErrorBody(string reason) => $$"""{ "error": { "code": 403, "errors": [{ "reason": "{{reason}}" }] } }""";

    /// <summary>Daqui em diante, nenhuma resposta sai até o <see cref="Release"/>.</summary>
    public void Hold() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Solta as respostas presas, e as próximas saem na hora.</summary>
    public void Release() => Open(next: null);

    /// <summary>Solta as respostas presas, e as próximas ficam presas.</summary>
    public void ReleaseAndHold() => Open(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

    public void Dispose() => _server.Dispose();

    // O mesmo cuidado do FakeHttpServer: ao subir, o WireMock troca a codificação do Console e pode parar junto com um host
    // que escreve no log. Escritor definido por SetOut e SetError fica de fora disso.
    private static void KeepConsole()
    {
#pragma warning disable RS0030 // Só o próprio Console impede a troca; nada é escrito nele
        Console.SetOut(Console.Out);
        Console.SetError(Console.Error);
#pragma warning restore RS0030
    }

    private static string OperationOf(Uri request) => request.Segments[^1];

    private static ResponseMessage Json(HttpStatusCode status, string body) => new()
    {
        StatusCode = (int)status,
        Headers = new Dictionary<string, WireMockList<string>>(StringComparer.Ordinal) { ["Content-Type"] = new("application/json; charset=utf-8") },
        BodyData = new BodyData { DetectedBodyType = BodyType.String, BodyAsString = body },
    };

    private static ResponseMessage Items(string kind, IEnumerable<JsonObject> items) => Json(
        HttpStatusCode.OK,
        new JsonObject { ["kind"] = kind, ["nextPageToken"] = "CBQQAA", ["items"] = new JsonArray([.. items]) }.ToJsonString());

    // A trava nova entra antes de a velha abrir: a chamada que vem logo depois da solta já pega a certa.
    private void Open(TaskCompletionSource? next)
    {
        var held = _gate;
        _gate = next;
        held?.TrySetResult();
    }

    private ScriptedYouTube Fails(string operation, HttpStatusCode status, string body)
    {
        _failures.GetOrAdd(operation, _ => new()).Enqueue((status, body));
        return this;
    }

    private ResponseMessage Answer(IRequestMessage request)
    {
        var address = new Uri(request.Url);
        var operation = OperationOf(address);
        if (_failures.TryGetValue(operation, out var failures) && failures.TryDequeue(out var failure))
        {
            return Json(failure.Status, failure.Body);
        }

        var parameters = Parameters(address);
        return operation switch
        {
            SearchOperation => Items("youtube#searchListResponse", VideosOf(parameters.GetValueOrDefault("q", "")).Select(video => video.ToFound())),
            VideosOperation => Items(
                "youtube#videoListResponse",
                parameters.GetValueOrDefault("id", "").Split(',').Where(_videos.ContainsKey).Select(id => _videos[id].ToListed())),
            _ => Json(HttpStatusCode.NotFound, ""),
        };
    }

    private FakeVideo[] VideosOf(string text) => _found.GetOrAdd(text, _ =>
    {
        var video = new FakeVideo($"fora{Interlocked.Increment(ref _lastVideo):D7}", $"Vídeo de {text}");
        _videos[video.Id] = video;
        return [video];
    });

    private IReadOnlyList<IReadOnlyDictionary<string, string>> ParametersOf(string operation) =>
        [.. _requests.Where(request => string.Equals(OperationOf(request), operation, StringComparison.Ordinal)).Select(Parameters)];

    private static Dictionary<string, string> Parameters(Uri request) =>
        QueryHelpers.ParseQuery(request.Query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);

    // O registro do próprio WireMock só ganha a chamada depois da resposta: não serve para a que fica presa.
    private void RecordRequests(object app) => ((IApplicationBuilder)app).Use(async (context, next) =>
    {
        _requests.Enqueue(new Uri(context.Request.GetEncodedUrl()));
        if (_gate is { } gate)
        {
            await gate.Task.WaitAsync(context.RequestAborted);
        }

        await next(context);
    });
}
