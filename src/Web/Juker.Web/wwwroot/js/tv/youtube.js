// @ts-check

/**
 * O único arquivo das telas que conhece o YouTube (ADR-0024). Traduz o que o player dele diz para os nomes do Juker.
 * Códigos: https://developers.google.com/youtube/iframe_api_reference
 */

/**
 * O que o player conta a quem o abriu.
 * @typedef {object} Listener
 * @property {() => void} onNews o estado mudou: leia de novo
 * @property {(error: { videoId: string, failure: 'unavailable' | 'broken' }) => void} onError
 * @property {(problem: 'playerNotReady' | 'soundBlocked' | null) => void} onProblem
 */

const API = 'https://www.youtube.com/iframe_api';
const OPENS_WITHIN = 15_000; // milissegundos
const OPTIONS = { controls: 0, disablekb: 1, fs: 0, rel: 0, playsinline: 1 };

/** O player da TV: um só, a noite toda, porque um novo perderia a permissão de som. */
export class Player {
  #place;
  #listener;
  /** @type {any} O `YT.Player`, só depois do `onReady`: antes dele os métodos não existem. */
  #player = null;
  #attempt = 0;
  #late = 0;
  /** @type {{ videoId: string, startSeconds: number } | null} O último `load` que o player ainda não recebeu. */
  #waiting = null;

  /**
   * @param {HTMLElement} place onde o iframe entra
   * @param {Listener} listener
   */
  constructor(place, listener) {
    this.#place = place;
    this.#listener = listener;
  }

  get isOpen() {
    return this.#player !== null;
  }

  /** Abre o player. Chamar de novo larga a tentativa anterior. */
  open() {
    const attempt = ++this.#attempt;
    clearTimeout(this.#late);
    this.#late = setTimeout(() => this.#listener.onProblem('playerNotReady'), OPENS_WITHIN);
    loadApi(() => {
      if (attempt === this.#attempt) {
        this.#create(attempt);
      }
    });
  }

  /**
   * @param {string} videoId
   * @param {number} startSeconds
   */
  load(videoId, startSeconds) {
    if (this.#player === null) {
      this.#waiting = { videoId, startSeconds };
    } else {
      this.#player.loadVideoById({ videoId, startSeconds });
    }
  }

  play() {
    this.#player?.playVideo();
  }

  pause() {
    this.#player?.pauseVideo();
  }

  stop() {
    this.#waiting = null;
    this.#player?.stopVideo();
  }

  /** O que o player faz agora, ou nulo se ele ainda não tem vídeo. */
  read() {
    const videoId = this.#videoId();
    if (videoId === null) {
      return null;
    }

    const position = this.#player.getCurrentTime();
    return {
      videoId,
      status: statusOf(this.#player.getPlayerState()),
      position: Number.isFinite(position) ? position : 0, // A batida recusa o que não é número.
    };
  }

  /** @param {number} attempt */
  #create(attempt) {
    // O YT.Player troca este elemento pelo iframe: cada tentativa precisa de um novo.
    const target = document.createElement('div');
    this.#place.replaceChildren(target);
    const { YT } = /** @type {any} */ (window);
    new YT.Player(target, {
      playerVars: { ...OPTIONS, origin: location.origin },
      events: {
        onReady: (/** @type {any} */ event) => this.#onReady(attempt, event.target),
        onStateChange: () => this.#listener.onNews(),
        onError: (/** @type {any} */ event) => this.#onError(event.data),
        onAutoplayBlocked: () => this.#listener.onProblem('soundBlocked'),
      },
    });
  }

  /**
   * @param {number} attempt
   * @param {any} player
   */
  #onReady(attempt, player) {
    if (attempt !== this.#attempt) {
      return;
    }

    clearTimeout(this.#late);
    this.#player = player;
    player.unMute();
    player.setVolume(100);
    if (this.#waiting !== null) {
      player.loadVideoById(this.#waiting);
      this.#waiting = null;
    }

    this.#listener.onProblem(null);
  }

  /** @param {number} code */
  #onError(code) {
    const failure = errorOf(code);
    const videoId = this.#videoId();
    if (failure === 'playerNotReady') {
      this.#listener.onProblem(failure);
    } else if (videoId !== null) {
      this.#listener.onError({ videoId, failure });
    }
  }

  /** De que vídeo é o que o player conta: logo depois de um `load`, ainda é o anterior. */
  #videoId() {
    const url = this.#player?.getVideoUrl() ?? '';
    return /[?&]v=([\w-]+)/.exec(url)?.[1] ?? null;
  }
}

/**
 * Traz o script do YouTube, que chama `onYouTubeIframeAPIReady` quando o `YT.Player` existe.
 * @param {() => void} onLoaded
 */
function loadApi(onLoaded) {
  const page = /** @type {any} */ (window);
  if (page.YT?.Player) {
    onLoaded();
    return;
  }

  // Um script que veio pela metade deixa um YT sem Player, e com ele o script novo não faria nada.
  page.YT = undefined;
  page.onYouTubeIframeAPIReady = () => {
    page.onYouTubeIframeAPIReady = undefined; // Dois scripts atrasados não podem abrir dois players.
    onLoaded();
  };
  const script = document.createElement('script');
  script.src = API;
  document.head.append(script);
}

/**
 * O estado do player. Carregando, na fila e o que não se conhece contam como não começado.
 * @param {number} state
 * @returns {'unstarted' | 'playing' | 'paused' | 'ended'}
 */
export function statusOf(state) {
  switch (state) {
    case 0: return 'ended';
    case 1: return 'playing';
    case 2: return 'paused';
    default: return 'unstarted';
  }
}

/**
 * O erro do player. `playerNotReady` é defeito do endereço ou do navegador, não do vídeo: quem chama o conta como
 * `problem`, e não como `error`, para a fila não perder a música.
 * @param {number} code
 * @returns {'unavailable' | 'broken' | 'playerNotReady'}
 */
export function errorOf(code) {
  switch (code) {
    case 2:
    case 100:
    case 101:
    case 150:
      return 'unavailable';
    case 151:
    case 152:
    case 153:
      return 'playerNotReady';
    default:
      return 'broken';
  }
}
