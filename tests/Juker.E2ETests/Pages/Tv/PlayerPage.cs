using System.Text.Json;
using Juker.TestKit.E2E;
using Microsoft.Playwright;

namespace Juker.E2ETests.Pages.Tv;

/// <summary>Uma página mínima, sem servidor nenhum, que abre um player pela IFrame Player API e anota tudo o que ele diz.</summary>
internal sealed class PlayerPage(IPage page, string? origin) : PageObject(page)
{
    public const string Address = "http://localhost/pagina-do-player";

    private const string Html =
        """
        <!doctype html>
        <html lang="pt-BR"><head><title>Player</title></head><body>
          <div id="player"></div>
          <script>
            window.said = [];
            window.samples = [];
            const videoOf = url => new URL(url).searchParams.get('v');
            const say = name => event => said.push(event.data === undefined ? name : `${name} ${event.data}`);
            const create = origin => {
              window.onYouTubeIframeAPIReady = () => {
                window.player = new YT.Player('player', {
                  playerVars: { origin },
                  events: Object.fromEntries(
                    ['onReady', 'onStateChange', 'onError', 'onAutoplayBlocked'].map(name => [name, say(name)])),
                });
                window.hadMethods = 'loadVideoById' in player || 'getVideoUrl' in player;
              };
              document.head.append(Object.assign(document.createElement('script'), { src: 'https://www.youtube.com/iframe_api' }));
            };
            window.read = () => ({
              state: player.getPlayerState(), position: player.getCurrentTime() ?? null, videoId: videoOf(player.getVideoUrl()),
            });
            setInterval(() => window.player?.getVideoUrl && samples.push(read()), 50);
          </script>
        </body></html>
        """;

    public async Task OpenAsync()
    {
        await Page.RouteAsync(Address, route => route.FulfillAsync(new() { ContentType = "text/html; charset=utf-8", Body = Html }));
        await Page.GotoAsync(Address);
        await Page.EvaluateAsync("origin => create(origin ?? location.origin)", origin);
    }

    public Task<string[]> EventsAsync() => Page.EvaluateAsync<string[]>("() => said");

    /// <summary>Espera este aviso ter chegado tantas vezes.</summary>
    public Task WaitForAsync(string said, int times = 1) => Page.WaitForFunctionAsync(
        "({ said, times }) => window.said.filter(one => one === said).length >= times", new { said, times }, new() { Timeout = 10_000 });

    public Task WaitForFrameAsync() => Assertions.Expect(Page.Locator("iframe#player")).ToBeAttachedAsync();

    public Task LoadAsync(string videoId, double startSeconds = 0) =>
        Page.EvaluateAsync("({ videoId, startSeconds }) => player.loadVideoById({ videoId, startSeconds })", new { videoId, startSeconds });

    public Task RunAsync(string script) => Page.EvaluateAsync($"() => {{ {script} }}");

    public Task<bool> HadMethodsBeforeReadyAsync() => Page.EvaluateAsync<bool>("() => hadMethods");

    public async Task<PlayerReading> ReadAsync() =>
        JsonSerializer.Deserialize<PlayerReading>(await Page.EvaluateAsync<string>("() => JSON.stringify(read())"), JsonSerializerOptions.Web)!;

    /// <summary>As posições que ele contou com este vídeo e neste estado, na ordem.</summary>
    public Task<double[]> SamplesAsync(string videoId, int state) => Page.EvaluateAsync<double[]>(
        "({ videoId, state }) => samples.filter(one => one.videoId === videoId && one.state === state).map(one => one.position)",
        new { videoId, state });

    /// <summary>Aperta a tecla ou, sem ela, clica na página.</summary>
    public Task TouchAsync(string? key) => key is null ? Page.Mouse.ClickAsync(5, 5) : Page.Keyboard.PressAsync(key);

    public Task<string> FetchAsync(string url) => Page.EvaluateAsync<string>(
        "url => fetch(url, { mode: 'no-cors' }).then(() => 'passou', () => 'barrado')", url);
}
