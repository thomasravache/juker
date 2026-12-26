// @ts-check

/**
 * O trecho ao vivo (SPEC-0048): pergunta ao servidor de tempos em tempos e troca o pedaço da página que mudou. O HTML de
 * partida é o do LiveRegion.razor. As funções exportadas decidem e não tocam na página, para o Jint testar.
 */

const LONGEST_WAIT = 10_000; // milissegundos
const FAILURES_TO_WARN = 2;

/**
 * Diz se a resposta entra.
 * @param {string | null} last o último texto que entrou; nulo antes do primeiro
 * @param {string} text
 * @param {boolean} busy se a pessoa está mexendo
 */
export function shouldSwap(last, text, busy) {
  return !busy && text !== last;
}

/**
 * O que fazer com o que voltou da pergunta. `text`: o texto pode entrar; `open`: abrir a página de novo; `wait`: nada ainda;
 * `warn`: mostrar o aviso.
 * @param {number} failures as falhas seguidas até aqui
 * @param {number | null} status 0 é redirecionamento; nulo é rede fora ou demora
 * @returns {{ step: 'text' | 'open' | 'wait' | 'warn', failures: number }}
 */
export function nextStep(failures, status) {
  switch (status) {
    case 200: return { step: 'text', failures: 0 };
    case 0:
    case 401: return { step: 'open', failures: 0 };
    default: return { step: failures + 1 < FAILURES_TO_WARN ? 'wait' : 'warn', failures: failures + 1 };
  }
}

class LiveRegion {
  #url;
  #every;
  #content;
  #offline;
  /** @type {string | null} */
  #last = null;
  #failures = 0;
  #isAsking = false;
  #timer = 0;

  /** @param {HTMLElement} root */
  constructor(root) {
    this.#url = root.dataset.live ?? '';
    this.#every = Number(root.dataset.every) * 1000;
    this.#content = /** @type {HTMLElement} */ (root.querySelector('.live-content'));
    this.#offline = /** @type {HTMLElement} */ (root.querySelector('.live-offline'));
    // O Safari do iPhone só aplica :active com ouvinte de toque (Safari Web Content Guide, da Apple).
    this.#content.addEventListener('touchstart', () => {}, { passive: true });
    document.addEventListener('visibilitychange', () => this.#ask());
    this.#askLater();
  }

  #askLater() {
    this.#timer = setTimeout(() => this.#ask(), this.#every);
  }

  async #ask() {
    clearTimeout(this.#timer);
    if (this.#isAsking || document.hidden) {
      return; // Quem pergunta depois é a pergunta que está a caminho ou a volta da aba.
    }

    this.#isAsking = true;
    const { status, text } = await download(this.#url);
    this.#isAsking = false;

    const { step, failures } = nextStep(this.#failures, status);
    this.#failures = failures;
    if (step === 'open') {
      // Sem marcar outra pergunta: ela faria uma página que demora a abrir começar de novo.
      location.assign(this.#url.replace(/\/trecho(?=\?|$)/, ''));
      return;
    }

    this.#offline.hidden = step !== 'warn';
    if (step === 'text' && shouldSwap(this.#last, text, this.#isBusy())) {
      this.#last = text;
      this.#swap(text);
    }

    this.#askLater();
  }

  #isBusy() {
    const inUse = 'input:focus, select:focus, textarea:focus, button:active, a:active, button[data-once]:disabled';
    return document.querySelector('dialog[open]') !== null || this.#content.querySelector(inUse) !== null;
  }

  /** @param {string} text */
  #swap(text) {
    const focused = this.#content.querySelector(':focus');
    this.#content.innerHTML = text;
    document.getElementById(focused?.id ?? '')?.focus({ preventScroll: true });
  }
}

/** @param {string} url */
async function download(url) {
  const giveUp = new AbortController();
  const timer = setTimeout(() => giveUp.abort(), LONGEST_WAIT);
  try {
    const response = await fetch(url, { redirect: 'manual', signal: giveUp.signal });
    return { status: response.status, text: await response.text() };
  } catch {
    return { status: null, text: '' };
  } finally {
    clearTimeout(timer);
  }
}

if (typeof document !== 'undefined') {
  document.querySelectorAll('[data-live]').forEach(root => new LiveRegion(/** @type {HTMLElement} */ (root)));
}
