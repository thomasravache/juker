using System.Net;
using System.Net.Http.Json;

namespace Juker.TestKit.E2E;

/// <summary>Uma TV conectada que fala com o Juker por HTTP, sem página nem player (SPEC-0020).</summary>
/// <remarks>O servidor ignora fim antes de 5 s: avance o relógio com <c>AdvanceClockAsync</c> antes de mandar <c>ended</c>.</remarks>
public sealed class TestTv
{
    private const string SyncPath = "/api/v1/tv/sync";

    // O nome do cookie em HTTP; em HTTPS ele ganha o __Host-.
    private const string CookieName = "juker-tv";

    private readonly HttpClient _http;
    private readonly string _token;

    internal TestTv(HttpClient http, string token)
    {
        _http = http;
        _token = token;
    }

    /// <summary>Manda uma batida. Status diferente de 200 vira <see cref="HttpRequestException"/> com ele.</summary>
    public async Task<TvAnswer> SyncAsync(TvBeat beat, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(SyncPath, UriKind.Relative));
        request.Headers.Add("Cookie", $"{CookieName}={_token}");
        request.Content = JsonContent.Create(beat);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException($"A batida da TV respondeu {(int)response.StatusCode}.", inner: null, response.StatusCode);
        }

        return (await response.Content.ReadFromJsonAsync<TvAnswer>(cancellationToken))!;
    }
}
