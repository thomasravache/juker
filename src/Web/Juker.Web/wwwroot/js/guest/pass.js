// @ts-check

/**
 * O passe do QR Code (SPEC-0024): sai do endereço assim que este arquivo chega e vai para o formulário de entrar. As outras
 * telas também o carregam: quem já entrou e lê o QR Code é levado à fila, e o navegador leva o "#k=" junto.
 */

/**
 * O passe de um "#k=…", ou nulo se não está no formato: 22 letras, números, "-" ou "_".
 * @param {string} hash
 */
export function readPass(hash) {
  return /^#k=([\w-]{22})$/.exec(hash)?.[1] ?? null;
}

function takePass() {
  const pass = readPass(location.hash);
  if (pass !== null) {
    history.replaceState(history.state, '', location.pathname + location.search);
    whenParsed(() => use(pass));
  }
}

/**
 * Manda este passe no lugar do código digitado; com texto vazio, volta para o campo.
 * @param {string} pass
 */
function use(pass) {
  const typed = /** @type {HTMLInputElement | null} */ (document.getElementById('codigo'));
  const read = /** @type {HTMLInputElement | null} */ (document.getElementById('passe'));
  if (typed === null || read === null) {
    return; // Não é a tela de entrar.
  }

  const hasPass = pass !== '';
  typed.value = '';
  read.value = pass;
  // Desligado, o campo não vai no envio.
  typed.disabled = hasPass;
  read.disabled = !hasPass;
  /** @type {HTMLElement} */ (document.getElementById('codigo-digitado')).hidden = hasPass;
  /** @type {HTMLElement} */ (document.getElementById('codigo-lido')).hidden = !hasPass;
}

/** @param {() => void} action */
function whenParsed(action) {
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', action, { once: true });
  } else {
    action();
  }
}

if (typeof document !== 'undefined') {
  takePass();
  window.addEventListener('hashchange', takePass); // Ler o QR Code com a página já aberta não a abre de novo.
  whenParsed(() => document.getElementById('digitar-codigo')?.addEventListener('click', event => {
    event.preventDefault();
    use('');
    document.getElementById('codigo')?.focus();
  }));
}
