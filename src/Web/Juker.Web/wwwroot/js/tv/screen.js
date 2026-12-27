// @ts-check

/**
 * Escreve a `view` do core.js na página (SPEC-0021). Todo texto fixo está no TvScreenPage.razor: aqui se mostra ou esconde
 * cada `data-part` e se preenche cada `data-text`. Título e artista vêm de fora e entram só por `textContent`.
 */

/**
 * @typedef {import('./core.js').View} View
 * @typedef {import('./core.js').ViewSong} ViewSong
 * @typedef {import('./core.js').NextSong} NextSong
 */

const QR_CODE_RETRY = 5_000; // milissegundos

export class TvScreen {
  #root = part(document, 'screen');
  #song = part(document, 'song');
  #qrCode = /** @type {HTMLImageElement} */ (part(document, 'qrCode'));
  #sound = part(document, 'sound');

  /** @param {() => void} onSound a pessoa quer ligar o som */
  constructor(onSound) {
    this.#sound.addEventListener('click', onSound);
    // Um desenho que não veio ficaria quebrado até o código do bar trocar, talvez a noite inteira.
    this.#qrCode.addEventListener('error', () => setTimeout(() => { this.#qrCode.src = this.#qrCode.src; }, QR_CODE_RETRY));
  }

  /** @param {View} view */
  show(view) {
    const isEmpty = view.screen === 'empty';
    this.#root.dataset.screen = view.screen;
    write(this.#root, 'venue', view.venue);
    toggle(this.#root, 'empty', isEmpty);
    this.#showSong(view.screen === 'song' ? view.song : null);
    this.#showNext(isEmpty ? [] : view.next);
    this.#showInvite(view, isEmpty);
    this.#showNotice(view);
  }

  /** Outra janela toca: esta não mostra mais nada além do aviso. */
  showOtherWindow() {
    this.#root.hidden = true;
    toggle(document, 'otherWindow', true);
  }

  /** @param {ViewSong | null} song */
  #showSong(song) {
    this.#song.hidden = song === null;
    if (song === null) {
      return;
    }

    writeSong(this.#song, song);
    toggle(this.#song, 'house', song.comanda === null);
    all(this.#song, '[data-kind]').forEach(badge => { badge.hidden = badge.dataset.kind !== song.kind; });
  }

  /** @param {NextSong[]} next */
  #showNext(next) {
    toggle(this.#root, 'next', next.length > 0);
    all(this.#root, '[data-part="nextSong"]').forEach((row, place) => {
      const song = next[place];
      row.hidden = song === undefined;
      if (song !== undefined) {
        writeSong(row, song);
        write(row, 'score', song.score > 0 ? `+${song.score}` : `−${-song.score}`);
        toggle(row, 'votes', song.score !== 0);
      }
    });
  }

  /**
   * @param {View} view
   * @param {boolean} isEmpty
   */
  #showInvite({ invite, code, address, qrUrl }, isEmpty) {
    const isOpen = invite === 'open';
    const isStaff = invite === 'askStaff';
    toggle(this.#root, 'inviteSong', !isEmpty && (isOpen || isStaff));
    toggle(this.#root, 'inviteEmpty', isEmpty && isOpen);
    toggle(this.#root, 'closed', !isEmpty && invite === 'closed');
    toggle(this.#root, 'askStaff', isStaff);
    toggle(this.#root, 'address', isOpen || isStaff);
    toggle(this.#root, 'code', isOpen);
    write(this.#root, 'code', code);
    write(this.#root, 'address', address);

    this.#qrCode.hidden = !isOpen || qrUrl === null;
    if (qrUrl !== null && this.#qrCode.getAttribute('src') !== qrUrl) {
      this.#qrCode.src = qrUrl;
    }
  }

  /** @param {View} view */
  #showNotice({ notice, retryIn }) {
    write(this.#root, 'retryIn', retryIn);
    all(this.#root, '[data-notice]').forEach(one => { one.hidden = one.dataset.notice !== notice; });
    if (notice === 'soundBlocked') {
      this.#sound.focus();
    }
  }
}

/**
 * @param {ParentNode} root
 * @param {string} selector
 * @returns {HTMLElement[]}
 */
function all(root, selector) {
  return [...root.querySelectorAll(selector)].map(element => /** @type {HTMLElement} */ (element));
}

/**
 * @param {ParentNode} root
 * @param {string} name
 */
function part(root, name) {
  return /** @type {HTMLElement} */ (root.querySelector(`[data-part="${name}"]`));
}

/**
 * @param {ParentNode} root
 * @param {string} name
 * @param {boolean} isVisible
 */
function toggle(root, name, isVisible) {
  part(root, name).hidden = !isVisible;
}

/**
 * @param {ParentNode} root
 * @param {string} name
 * @param {string | number | null} value
 */
function write(root, name, value) {
  const place = /** @type {HTMLElement} */ (root.querySelector(`[data-text="${name}"]`));
  place.textContent = value === null ? '' : String(value);
}

/**
 * @param {HTMLElement} root
 * @param {ViewSong | NextSong} song
 */
function writeSong(root, { title, artist, comanda }) {
  write(root, 'title', title);
  write(root, 'artist', artist);
  write(root, 'comanda', comanda);
  toggle(root, 'comanda', comanda !== null);
}
