namespace Juker.Web.UnitTests.Tv;

/// <summary>
/// O navegador de mentira em volta do <c>main.js</c>: só o que ele, o <c>api.js</c> e o <c>youtube.js</c> usam. O relógio anda
/// quando o teste manda, de temporizador em temporizador. A tela, as travas de janela e o player de verdade ficam nos E2E.
/// </summary>
internal static class TvBrowserScript
{
    /// <summary>No lugar do <c>screen.js</c>: guarda a última <c>view</c> e o que Enter faz.</summary>
    public const string Screen =
        """
        export class TvScreen {
          constructor(onSound) { page.pressEnter = onSound; }
          show(view) { page.view = view; }
          showOtherWindow() { throw new Error('Não há outra janela aqui.'); }
        }
        """;

    /// <summary>Roda antes dos scripts da página. O <c>outside</c> é o que fica fora dela: o Juker, o YouTube e o caderno do teste.</summary>
    public const string Page =
        """
        const window = globalThis;
        const page = { view: null, isGone: false, pressEnter: null };

        // O relógio
        let now = 0;
        let lastTimer = 0;
        const timers = new Map();
        const start = (action, wait = 0, every = null) => {
          timers.set(++lastTimer, { at: now + wait, action, every });
          return lastTimer;
        };
        const setTimeout = (action, wait) => start(action, wait);
        const setInterval = (action, wait) => start(action, wait, wait);
        const clearTimeout = id => { timers.delete(id); };
        const performance = { now: () => now };
        const queueMicrotask = action => { Promise.resolve().then(action); };

        /** Anda até o próximo temporizador, se ele vence até ali, e o dispara; falso é que não sobrou nenhum. */
        const runNext = until => {
          const [id, timer] = [...timers].filter(([, { at }]) => at <= until).sort(([, a], [, b]) => a.at - b.at)[0] ?? [];
          if (page.isGone || timer === undefined) {
            now = page.isGone ? now : until;
            return false;
          }

          now = timer.at;
          timer.every === null ? timers.delete(id) : timer.at += timer.every;
          timer.action();
          return true;
        };

        // O Juker
        const ANSWER = 100;
        const AbortSignal = { timeout: wait => ({ wait }) };
        const fetch = (url, { body, signal }) => new Promise((resolve, reject) => {
          const text = url === '/tv' ? outside.OpenTv() : outside.Sync(body, now / 1000);
          text === null
            ? setTimeout(() => reject(new Error('o tempo acabou')), signal.wait)
            : setTimeout(() => resolve({ ok: true, status: 200, json: async () => JSON.parse(text) }), ANSWER);
        });

        // A página
        class DOMException extends Error {}
        const console = { error: error => outside.Note(`erro: ${error?.message ?? error}`), warn: () => {} };
        const navigator = { locks: { request: async (name, options, action) => action() }, wakeLock: { request: async () => ({}) } };
        const location = { origin: 'https://juker.exemplo', replace: url => { outside.Note(`abre ${url}`); page.isGone = true; } };
        const document = {
          hidden: false,
          addEventListener: () => {},
          querySelector: selector => selector === '[data-player]'
            ? { dataset: { player: '/js/tv/youtube.js' } }
            : { replaceChildren: () => {} },
          createElement: () => ({}),
          head: {
            append: script => {
              if (outside.LoadYouTube(script.src)) {
                setTimeout(() => {
                  window.YT = { Player: YouTubePlayer };
                  window.onYouTubeIframeAPIReady();
                }, 30);
              }
            },
          },
        };

        // O player: os métodos só existem no onReady, e o que ele conta chega depois da ordem, como o FakePlayer dos E2E
        class YouTubePlayer {
          constructor(target, { events }) {
            let video = null;
            let state = -1;
            let position = 0;
            let turn = 0;
            const later = (wait, action) => {
              const mine = turn;
              setTimeout(() => mine === turn && action(), wait);
            };
            const change = next => { state = next; events.onStateChange({ target: this, data: next }); };
            const begin = () => {
              if (outside.IsSoundBlocked) {
                events.onAutoplayBlocked({ target: this });
              }

              if (outside.IsRefused(video)) {
                later(150, () => events.onError({ target: this, data: 150 }));
              } else if (!outside.IsSoundBlocked) {
                later(400, () => change(1));
              }
            };
            setInterval(() => { position += state === 1 ? 0.25 : 0; }, 250);
            setTimeout(() => {
              Object.assign(this, {
                loadVideoById: ({ videoId, startSeconds }) => {
                  outside.Note(`load ${videoId}`);
                  turn++;
                  later(30, () => { [video, position] = [videoId, startSeconds]; change(-1); begin(); });
                },
                playVideo: () => { outside.Note(`play ${video}`); turn++; later(30, begin); },
                pauseVideo: () => { outside.Note(`pause ${video}`); turn++; later(30, () => change(2)); },
                stopVideo: () => { outside.Note(`stop ${video}`); turn++; later(30, () => change(5)); },
                unMute: () => {},
                setVolume: () => {},
                getPlayerState: () => state,
                getCurrentTime: () => position,
                getVideoUrl: () => `https://www.youtube.com/watch${video === null ? '' : `?t=1&v=${video}`}`,
              });
              events.onReady({ target: this });
            }, 60);
          }
        }
        """;
}
