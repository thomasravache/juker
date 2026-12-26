// @ts-check

/**
 * A página da TV (SPEC-0021). Conta ao core.js o que o player, a rede e o relógio fizeram e executa o que ele manda; o que
 * tocar e o que mostrar é decisão dele. A TV passa a noite sozinha: um defeito em qualquer passo vai para o console, e o
 * passo seguinte acontece do mesmo jeito.
 */

import { canOpenTv, sync } from './api.js';
import { TvCore } from './core.js';
import { TvScreen } from './screen.js';

/**
 * @typedef {import('./core.js').Command} Command
 * @typedef {import('./core.js').Problem} Problem
 * @typedef {import('./core.js').SyncBody} SyncBody
 */

// Em milissegundos.
const BEAT_EVERY = 500;
const PLAYER_ARRIVES_WITHIN = 15_000;
const HOLD_BEFORE_OPENING = 5_000;
const RETRY_EVERY = 1_000;

const WINDOW_LOCK = 'juker-tv';

class TvPage {
  #core = new TvCore();
  #screen = new TvScreen(() => attempt(() => this.#turnSoundOn()));
  #isOn = true;

  /** O arquivo do player vem do endereço escrito na página: só ele conhece o fornecedor (ADR-0024). */
  #playerUrl = /** @type {HTMLElement} */ (document.querySelector('[data-player]')).dataset.player ?? '';
  /** @type {any} O `Player` desse arquivo. */
  #player = null;
  #hasVideo = false;

  start() {
    setInterval(() => this.#beat(), BEAT_EVERY);
    document.addEventListener('visibilitychange', () => {
      if (!document.hidden) {
        this.#beat();
        keepScreenOn();
      }
    });
    keepScreenOn();
    this.#playWhileNewest();
    this.#openPlayer();
    this.#beat();
  }

  #beat() {
    attempt(() => {
      const report = this.#player?.read() ?? null;
      if (report !== null) {
        this.#tell({ type: 'player', ...report });
      }
    });
    this.#tell({ type: 'tick' });
  }

  /** @param {{ type: string, [detail: string]: unknown }} event um evento do core.js, sem a hora */
  #tell(event) {
    if (!this.#isOn) {
      return;
    }

    attempt(() => {
      const at = performance.now() / 1000;
      const commands = this.#core.step(/** @type {import('./core.js').TvEvent} */ ({ ...event, at }));
      commands.forEach(command => attempt(() => this.#run(command)));
    });
  }

  /** @param {Command} command */
  #run(command) {
    switch (command.do) {
      case 'load':
        this.#hasVideo = true;
        this.#player?.load(command.videoId, command.startAt);
        break;
      case 'stop':
        this.#hasVideo = false;
        this.#player?.stop();
        break;
      case 'play': this.#player?.play(); break;
      case 'pause': this.#player?.pause(); break;
      case 'sync': this.#sync(command.body); break;
      case 'show': this.#screen.show(command.view); break;
      case 'retryPlayer': this.#retryPlayer(); break;
      case 'reloadPage': openTvAgain(() => this.#isOn); break;
    }
  }

  /** @param {SyncBody} body */
  async #sync(body) {
    const reply = await sync(body);
    if (reply.type === 'signedOut') {
      openTvAgain(() => this.#isOn);
    } else {
      this.#tell(reply);
    }
  }

  // --- O player ---

  async #openPlayer() {
    // O player conta o próprio prazo, mas só depois que o arquivo dele chega.
    const late = setTimeout(() => this.#tellProblem('playerNotReady'), PLAYER_ARRIVES_WITHIN);
    try {
      const { Player } = await import(this.#playerUrl);
      this.#player = new Player(document.querySelector('[data-part="video"]'), {
        onNews: () => this.#beat(),
        onError: (/** @type {object} */ error) => this.#tell({ type: 'error', ...error }),
        onProblem: (/** @type {Problem | null} */ problem) => this.#tellProblem(problem),
      });
      this.#player.open();
    } catch (error) {
      console.error(error);
      this.#tellProblem('playerNotReady');
    } finally {
      clearTimeout(late);
    }
  }

  #retryPlayer() {
    if (this.#player === null) {
      this.#openPlayer();
    } else if (this.#player.isOpen) {
      // Depois dos outros comandos desta vez: o que sai daqui é mais novo do que eles.
      queueMicrotask(() => attempt(() => this.#turnSoundOn()));
    } else {
      this.#player.open();
    }
  }

  /**
   * Toca o que está carregado. Sem vídeo não há o que tocar, e com um problema o Juker não começa música: o problema sai, a
   * próxima carrega e, se o navegador a bloquear também, o aviso volta.
   */
  #turnSoundOn() {
    if (this.#hasVideo) {
      this.#player?.play();
    } else {
      this.#tellProblem(null);
    }
  }

  /** @param {Problem | null} problem */
  #tellProblem(problem) {
    this.#tell({ type: 'problem', problem });
  }

  // --- As janelas ---

  /** Uma janela toca por vez, e é a mais nova: ela toma a trava, e a promessa da antiga é rejeitada. */
  async #playWhileNewest() {
    try {
      await navigator.locks.request(WINDOW_LOCK, { steal: true }, () => forever);
    } catch (error) {
      if (!isStolen(error)) {
        console.error(error); // Navegador sem trava: a TV toca do mesmo jeito.
        return;
      }
    }

    this.#isOn = false;
    attempt(() => this.#player?.stop());
    attempt(() => this.#screen.showOtherWindow());
    while (true) {
      await openTvOnMyTurn();
      await wait(RETRY_EVERY);
    }
  }
}

/**
 * Espera a janela que toca soltar a trava. Se outra a tomar em seguida, foi só uma recarga, e esta volta a esperar; senão,
 * abre `/tv` de novo e fica com a trava até a página nova tomá-la.
 */
async function openTvOnMyTurn() {
  let isMine = true;
  try {
    await navigator.locks.request(WINDOW_LOCK, async () => {
      await wait(HOLD_BEFORE_OPENING);
      await openTvAgain(() => isMine);
      await forever;
    });
  } catch (error) {
    if (!isStolen(error)) {
      console.error(error);
    }
  }

  isMine = false; // Tomar a trava não para a função de cima: é isto que para.
}

/**
 * Abre `/tv` assim que o Juker responde. Com ele fora, ficaria na TV a página de erro do navegador, que não sai sozinha.
 * @param {() => boolean} isStillWanted
 */
async function openTvAgain(isStillWanted) {
  while (isStillWanted()) {
    if (await canOpenTv() && isStillWanted()) {
      location.replace('/tv');
      return;
    }

    await wait(RETRY_EVERY);
  }
}

/** O navegador solta a tela sozinho quando a aba some, e por isso ela é pedida de novo na volta. */
async function keepScreenOn() {
  try {
    await navigator.wakeLock?.request('screen');
  } catch (error) {
    console.warn(error); // Sem ela a TV toca; a tela só pode apagar pela configuração do computador.
  }
}

/** @param {() => void} action */
function attempt(action) {
  try {
    action();
  } catch (error) {
    console.error(error);
  }
}

/** @param {number} milliseconds */
function wait(milliseconds) {
  return new Promise(resolve => { setTimeout(resolve, milliseconds); });
}

/** @type {Promise<void>} */
const forever = new Promise(() => {});

/** @param {unknown} error */
function isStolen(error) {
  return error instanceof DOMException && error.name === 'AbortError';
}

new TvPage().start();
