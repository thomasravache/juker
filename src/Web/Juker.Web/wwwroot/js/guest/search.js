// @ts-check

/**
 * A lista de Buscar enquanto a pessoa digita (SPEC-0054, ADR-0027): pede o trecho ao servidor quando ela para e troca o
 * SearchFragment.razor. As funções exportadas decidem e não tocam na página, para o Jint testar. Sem este arquivo, o botão
 * "Buscar" abre a página.
 */

// Em milissegundos.
const PAUSE = 400;
const STOPPED_AFTER = 3_000;
const LONGEST_WAIT = 10_000;
const BUSY_CHECK = 100;

const MIN_TEXT = 2; // O mesmo do InsideEndpoints.

/**
 * O que perguntar ao servidor; vazio para as sugestões, nulo para não perguntar.
 * @param {string} shown o texto da lista que está na tela
 * @param {string} typed o que está no campo
 */
export function textToAsk(shown, typed) {
  const text = textOf(typed);
  return text === shown ? null : text;
}

/**
 * O que fazer com o que voltou da pergunta. `swap`: a lista entra; `drop`: nada muda; `hold`: decidir de novo daqui a pouco;
 * `open`: abrir a página; `warn`: mostrar o aviso.
 * @param {string} asked o texto perguntado
 * @param {string} typed o que está no campo agora
 * @param {number | null} status 0 é redirecionamento; nulo é rede fora ou demora
 * @param {boolean} busy se um botão da lista está sendo tocado
 * @returns {'swap' | 'drop' | 'hold' | 'open' | 'warn'}
 */
export function nextStep(asked, typed, status, busy) {
  if (asked !== textOf(typed)) {
    return 'drop';
  }

  switch (status) {
    case 200: return busy ? 'hold' : 'swap';
    case 0:
    case 401: return 'open';
    default: return 'warn';
  }
}

/** @param {string} typed */
function textOf(typed) {
  const text = typed.trim();
  return text.length < MIN_TEXT ? '' : text;
}

class TypedSearch {
  #field = /** @type {HTMLInputElement} */ (document.getElementById('q'));
  #address = /** @type {HTMLFormElement} */ (this.#field.form).action;
  /** O texto que o "Modo karaokê" leva. O bar sem karaokê não tem o botão (SPEC-0055): fica um campo solto, que ninguém envia. */
  #karaokeText = /** @type {HTMLInputElement} */ (
    /** @type {HTMLButtonElement | null} */ (document.getElementById('modo-karaoke'))?.form?.elements.namedItem('q')
      ?? document.createElement('input'));
  #summary = /** @type {HTMLElement} */ (document.getElementById('resumo'));
  #offline = /** @type {HTMLElement} */ (document.getElementById('sem-conexao'));
  #results = /** @type {HTMLElement} */ (document.querySelector('[data-resumo]'));
  #shown = this.#field.defaultValue;
  /** Os textos que não vão mais ser contados: o vazio, das sugestões, e o da página, que o servidor contou ao abrir. */
  #counted = new Set(['', this.#shown]);
  /** @type {AbortController | null} */
  #asking = null;
  #timer = 0;

  constructor() {
    this.#field.addEventListener('input', () => this.#waitPause());
    this.#field.form?.addEventListener('submit', () => this.#stop());
    // Quem toca em "Modo karaokê" antes de a lista chegar leva o que digitou. O navegador só lê os campos depois deste evento.
    this.#karaokeText.form?.addEventListener('submit', () => { this.#karaokeText.value = textOf(this.#field.value); });
    // Também o que foi digitado antes de este arquivo chegar, e o que ficou no campo de quem volta pelo histórico.
    window.addEventListener('pageshow', () => this.#waitPause());
    // O Safari do iPhone só aplica :active com ouvinte de toque (Safari Web Content Guide, da Apple).
    this.#results.addEventListener('touchstart', () => {}, { passive: true });
  }

  #waitPause() {
    clearTimeout(this.#timer);
    this.#timer = setTimeout(() => this.#onPause(), PAUSE);
  }

  #onPause() {
    const text = textToAsk(this.#shown, this.#field.value);
    if (text === null) {
      this.#waitToCount();
    } else {
      this.#ask(text, '');
    }
  }

  /** A lista sem música é perguntada de novo se o texto fica parado: só assim ele conta como busca sem resultado. */
  #waitToCount() {
    clearTimeout(this.#timer);
    const text = this.#shown;
    if (!this.#counted.has(text) && this.#results.querySelector('.songs') === null) {
      this.#timer = setTimeout(() => {
        this.#counted.add(text);
        this.#ask(text, '&parou=1');
      }, STOPPED_AFTER);
    }
  }

  /** Esquece a pergunta que ia sair e a que está a caminho. */
  #stop() {
    clearTimeout(this.#timer);
    this.#asking?.abort();
    this.#asking = null;
  }

  /**
   * @param {string} text
   * @param {string} stopped
   */
  async #ask(text, stopped) {
    this.#stop();
    const asking = this.#asking = new AbortController();
    const { status, results } = await download(`${this.#address}/trecho?q=${encodeURIComponent(text)}${stopped}`, asking);
    this.#onAnswer(asking, text, status, results);
  }

  /**
   * @param {AbortController} asking
   * @param {string} text
   * @param {number | null} status
   * @param {HTMLElement | null} results
   */
  #onAnswer(asking, text, status, results) {
    if (asking !== this.#asking) {
      return; // Outra pergunta tomou o lugar desta.
    }

    switch (nextStep(text, this.#field.value, status, this.#isBusy())) {
      case 'swap':
        this.#offline.hidden = true;
        // A pergunta que só conta o texto parado traz a lista que já está na tela.
        if (text !== this.#shown) {
          this.#swap(text, /** @type {HTMLElement} */ (results));
        }

        break;
      case 'hold':
        // Não troca no evento que solta o botão: ele vem antes do clique, que se perderia.
        setTimeout(() => this.#onAnswer(asking, text, status, results), BUSY_CHECK);
        break;
      case 'open':
        location.assign(this.#pageOf(text));
        break;
      case 'warn':
        this.#offline.hidden = false;
        break;
    }
  }

  #isBusy() {
    return this.#results.querySelector('button:active, button[data-once]:disabled') !== null;
  }

  /**
   * @param {string} text
   * @param {HTMLElement} results
   */
  #swap(text, results) {
    const focused = this.#results.querySelector(':focus');
    this.#results.replaceChildren(...results.childNodes);
    document.getElementById(focused?.id ?? '')?.focus({ preventScroll: true });
    this.#summary.textContent = results.dataset.resumo ?? '';
    this.#karaokeText.value = text;
    history.replaceState(history.state, '', this.#pageOf(text));
    this.#shown = text;
    this.#waitToCount();
  }

  /** @param {string} text */
  #pageOf(text) {
    return `${this.#address}?q=${encodeURIComponent(text)}`;
  }
}

/**
 * O trecho que voltou. A página de login de um Wi-Fi também responde 200, sem o trecho: vale como rede fora.
 * @param {string} url
 * @param {AbortController} giveUp
 * @returns {Promise<{ status: number | null, results: HTMLElement | null }>}
 */
async function download(url, giveUp) {
  const timer = setTimeout(() => giveUp.abort(), LONGEST_WAIT);
  try {
    const response = await fetch(url, { redirect: 'manual', signal: giveUp.signal });
    const page = new DOMParser().parseFromString(await response.text(), 'text/html');
    const results = /** @type {HTMLElement | null} */ (page.querySelector('[data-resumo]'));
    return { status: response.status === 200 && results === null ? null : response.status, results };
  } catch {
    return { status: null, results: null };
  } finally {
    clearTimeout(timer);
  }
}

if (typeof document !== 'undefined') {
  new TypedSearch();
}
