// @ts-check

/** A caixa "Mostrar senha" da tela de entrar (SPEC-0023). */

const password = /** @type {HTMLInputElement} */ (document.getElementById('senha'));
const show = /** @type {HTMLInputElement} */ (document.getElementById('mostrar-senha'));

function update() {
  password.type = show.checked ? 'text' : 'password';
}

show.addEventListener('change', update);
update(); // Ao recarregar, o navegador pode devolver a caixa já marcada.
