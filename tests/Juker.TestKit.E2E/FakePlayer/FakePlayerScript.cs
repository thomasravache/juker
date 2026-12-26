using System.Text.Json;

namespace Juker.TestKit.E2E;

/// <summary>O JavaScript do player falso, com só o que o <c>youtube.js</c> usa da IFrame Player API.</summary>
/// <remarks>
/// <para>
/// Nomes, números, eventos e erros são os de https://developers.google.com/youtube/iframe_api_reference. Como no player de
/// verdade: os métodos só existem depois do <c>onReady</c>; a ordem e a resposta atravessam o iframe, então logo depois de um
/// <c>loadVideoById</c> o player ainda conta o vídeo anterior; e o <c>v</c> não é o primeiro parâmetro do <c>getVideoUrl</c>.
/// </para>
/// <para>
/// O que a documentação não diz, foi escolhido aqui e se confere na TV de verdade (SPEC-0043): os estados −1, 3 e 1 depois do
/// <c>load</c>; a posição velha no endereço novo no primeiro aviso; o fim repetido vir antes de qualquer outro estado; o
/// estado −1 com o som bloqueado, e o <c>onAutoplayBlocked</c> vir antes do erro de um vídeo recusado; o 5 depois do
/// <c>stopVideo</c>; o 3 no vídeo que trava; e o player nascer mudo.
/// </para>
/// </remarks>
internal static class FakePlayerScript
{
    private const string SetupPlace = "__SETUP__";

    private const string Text =
        """
        (() => {
          // Como o de verdade: pedir o script outra vez na mesma página não faz nada, nem chama o onYouTubeIframeAPIReady.
          if (window.YT) {
            return;
          }

          const { neverOpens, loads, ...setup } = __SETUP__;
          let isBlocked = setup.isBlocked;
          let current = null;

          const MESSAGE = 30;
          const BUFFERING = 150;
          const STARTING = 400;
          const REPEATED_END = 1000;
          const BEAT = 250;

          const unlock = () => {
            if (isBlocked) {
              isBlocked = false;
              window.fakePlayerUnlocked();
            }
          };
          for (const gesture of ['pointerdown', 'keydown']) {
            window.addEventListener(gesture, event => event.isTrusted && unlock(), { capture: true });
          }

          const read = id => {
            const [, kind = 'nor', seconds = '180'] = /^(nor|blq|trv|rep)(\d{3})-/.exec(id) ?? [];
            return { id, kind, seconds: Number(seconds), stallsAt: null };
          };

          class Player {
            #iframe = document.createElement('iframe');
            #events;
            #video = null;
            #state = -1;
            #position = 0;
            #muted = true;
            #volume = 20;
            #timers = [];
            #beatAt = 0;

            // O que já chegou à página: é isto que os métodos get respondem.
            #told = { url: 'https://www.youtube.com/watch', state: -1, position: undefined };

            constructor(target, { videoId, width = 640, height = 390, playerVars = {}, events = {} } = {}) {
              const element = typeof target === 'string' ? document.getElementById(target) : target;
              this.#events = events;
              this.#iframe.id = element.id;
              this.#iframe.width = width;
              this.#iframe.height = height;
              this.#iframe.title = 'YouTube video player';
              this.#iframe.allow = 'autoplay; encrypted-media';
              this.#iframe.src = `https://www.youtube.com/embed/${videoId ?? ''}?${new URLSearchParams({ ...playerVars, enablejsapi: 1 })}`;
              this.#iframe.addEventListener('load', () => this.#open(videoId, playerVars.origin), { once: true });
              element.replaceWith(this.#iframe);
            }

            #open(videoId, origin = location.origin) {
              // Origem errada: o iframe responde para outro endereço, e a página nunca ouve.
              if (neverOpens || origin !== location.origin) {
                return;
              }

              current = { state: () => this.#read(), end: () => this.#end(), fail: code => this.#fail(code) };
              const send = action => (...args) => void setTimeout(() => action(...args), MESSAGE);
              Object.assign(this, {
                loadVideoById: (video, startSeconds) => {
                  const { videoId: id, startSeconds: start = 0 } = typeof video === 'object' ? video : { videoId: video, startSeconds };
                  loads.push(id);
                  window.fakePlayerLoaded(id);
                  send(() => this.#load(id, start))();
                },
                playVideo: send(() => this.#play()),
                pauseVideo: send(() => this.#pause()),
                stopVideo: send(() => this.#stop()),
                unMute: send(() => { this.#muted = false; }),
                setVolume: send(volume => { this.#volume = volume; }),
                getPlayerState: () => this.#told.state,
                getCurrentTime: () => this.#told.position,
                getVideoUrl: () => this.#told.url,
              });
              setInterval(() => this.#beat(), BEAT);
              this.#tell('onReady');
              if (videoId) {
                this.#load(videoId, 0);
              }
            }

            #load(id, start) {
              this.#cancel();
              if (!/^[\w-]{11}$/.test(id)) {
                this.#tell('onError', 2);
                return;
              }

              const video = read(id);
              if (video.kind === 'trv' && loads.filter(loaded => loaded === id).length < 2) {
                video.stallsAt = video.seconds / 2;
              }

              this.#video = video;
              if (video.kind === 'rep') {
                // É um aviso novo mesmo com o anterior já acabado.
                this.#state = -1;
                this.#change(0);
                this.#later(REPEATED_END, () => this.#start(start));
              } else {
                this.#change(-1);
                this.#start(start);
              }
            }

            #start(start) {
              if (isBlocked) {
                this.#position = start;
                this.#change(-1);
                this.#tell('onAutoplayBlocked');
              }

              if (this.#video.kind === 'blq') {
                this.#later(BUFFERING, () => this.#tell('onError', 150));
                return;
              }

              if (!isBlocked) {
                this.#later(BUFFERING, () => this.#change(3));
                // No ponto-chave mais perto, e não no segundo exato.
                this.#later(STARTING, () => {
                  this.#position = Math.floor(start);
                  this.#advance();
                });
              }
            }

            #advance() {
              this.#beatAt = Date.now();
              this.#change(1);
            }

            #play() {
              if (this.#video === null || this.#state === 1 || this.#video.kind === 'blq') {
                return;
              }

              this.#cancel();
              if (this.#state === 0 || this.#state === 5) {
                this.#start(0);
              } else if (isBlocked) {
                this.#tell('onAutoplayBlocked');
              } else {
                this.#change(3);
                this.#later(BUFFERING, () => this.#advance());
              }
            }

            #pause() {
              if (this.#video !== null && this.#state !== 0 && this.#state !== 5) {
                this.#cancel();
                this.#change(2);
              }
            }

            #stop() {
              if (this.#video !== null) {
                this.#cancel();
                this.#change(5);
              }
            }

            #beat() {
              // Sem o iframe na página não há mais player.
              if (!this.#iframe.isConnected) {
                return;
              }

              if (this.#state !== 1) {
                this.#inform();
                return;
              }

              const now = Date.now();
              this.#position += (now - this.#beatAt) / 1000;
              this.#beatAt = now;
              const { seconds, stallsAt } = this.#video;
              if (stallsAt !== null && this.#position >= stallsAt) {
                this.#position = stallsAt;
                this.#change(3);
              } else if (this.#position >= seconds) {
                this.#end();
              } else {
                this.#inform();
              }
            }

            #inform() {
              if (this.#video !== null) {
                const { id } = this.#video;
                const url = `https://www.youtube.com/watch?t=${Math.floor(this.#position)}&v=${id}`;
                this.#told = { url, state: this.#state, position: this.#position };
              }
            }

            #change(state) {
              const isNews = state !== this.#state;
              this.#state = state;
              this.#inform();
              if (isNews) {
                this.#tell('onStateChange', state);
              }
            }

            #tell(name, data) {
              // O onReady e o onAutoplayBlocked não têm data.
              this.#events[name]?.(data === undefined ? { target: this } : { target: this, data });
            }

            #later(wait, action) {
              this.#timers.push(setTimeout(action, wait));
            }

            #cancel() {
              this.#timers.forEach(clearTimeout);
              this.#timers = [];
            }

            #end() {
              this.#cancel();
              this.#position = this.#video.seconds;
              this.#change(0);
            }

            #fail(code) {
              this.#cancel();
              this.#change(-1);
              this.#tell('onError', code);
            }

            #read() {
              return {
                videoId: this.#video?.id ?? null, state: this.#state, position: this.#position, muted: this.#muted, volume: this.#volume,
              };
            }
          }

          window.fakePlayer = {
            state: () => current?.state() ?? null,
            end: () => {
              if (current?.state().state !== 1) {
                throw new Error('Nenhum vídeo toca no player falso.');
              }

              current.end();
            },
            fail: code => current.fail(code),
          };

          window.YT = { Player };
          setTimeout(() => window.onYouTubeIframeAPIReady?.(), MESSAGE);
        })();
        """;

    /// <param name="neverOpens">Se o <c>onReady</c> nunca vem.</param>
    /// <param name="isBlocked">Se o navegador ainda não deixa tocar.</param>
    /// <param name="loads">O que esta página já carregou, antes de recarregar.</param>
    public static string Create(bool neverOpens, bool isBlocked, IReadOnlyList<string> loads) =>
        Text.Replace(SetupPlace, JsonSerializer.Serialize(new { neverOpens, isBlocked, loads }), StringComparison.Ordinal);
}
