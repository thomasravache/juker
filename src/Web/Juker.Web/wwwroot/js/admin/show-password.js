// @ts-check

/** A caixa "Mostrar senha" das telas de entrar (SPEC-0023) e de ajustes (SPEC-0040): o campo é o de id "senha". */

const password = /** @type {HTMLInputElement} */ (document.getElementById('senha'));
const show = /** @type {HTMLInputElement} */ (document.getElementById('mostrar-senha'));

function update() {
  password.type = show.checked ? 'text' : 'password';
}

show.addEventListener('change', update);
update(); // Ao recarregar, o navegador pode devolver a caixa já marcada.
