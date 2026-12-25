using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Juker.IntegrationTests.Security;
using Xunit;

namespace Juker.IntegrationTests.Playback;

/// <summary>Uma TV que fala com o host por HTTP, com o cookie que o teste puser no cliente.</summary>
internal sealed class TvClient(HttpClient http) : IDisposable
{
    public const string SyncPath = "/api/v1/tv/sync";
    public const string QrPath = "/api/v1/tv/qr.svg";

    /// <summary>Uma batida aceita.</summary>
    public async Task<TvReply> SyncAsync(TvMessage message)
    {
        using var response = await PostAsync(message);
        response.StatusCode.Should().Be(HttpStatusCode.OK, "a TV está conectada");
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonSerializer.Deserialize<TvReply>(text, JsonSerializerOptions.Web)! with { Text = text };
    }

    /// <summary>A TV que acabou de abrir: não carregou nada.</summary>
    public Task<TvReply> IdleAsync() => SyncAsync(new TvMessage());

    /// <summary>A TV toca este pedido há estes segundos, desde o começo dele.</summary>
    public Task<TvReply> PlayAsync(Guid? playing, double seconds) => SyncAsync(new TvMessage(playing, "playing", seconds, seconds));

    public Task<TvReply> EndAsync(Guid? playing) => SyncAsync(new TvMessage(playing, "ended"));

    public Task<TvReply> FailAsync(Guid? playing, string failure = "unavailable") =>
        SyncAsync(new TvMessage(playing, "failed", Failure: failure));

    public Task<HttpResponseMessage> PostAsync(TvMessage message) => PostAsync(message, TestContext.Current.CancellationToken);

    /// <summary>Uma batida de que a TV pode desistir.</summary>
    public Task<HttpResponseMessage> PostAsync(TvMessage message, CancellationToken cancellationToken) =>
        http.PostAsJsonAsync(new Uri(SyncPath, UriKind.Relative), message, JsonSerializerOptions.Web, cancellationToken);

    /// <summary>Um corpo escrito à mão.</summary>
    public async Task<HttpResponseMessage> PostAsync(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await http.PostAsync(new Uri(SyncPath, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    public Task<HttpResponseMessage> GetQrAsync(string path = QrPath) =>
        http.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

    /// <summary>As duas rotas respondem 401 a quem não é a TV conectada.</summary>
    public async Task ShouldBeRefusedAsync()
    {
        using var sync = await PostAsync(new TvMessage());
        await sync.ShouldAskToEnterAsync(entry: null);
        using var qr = await GetQrAsync();
        await qr.ShouldAskToEnterAsync(entry: null);
    }

    public void Dispose() => http.Dispose();
}
