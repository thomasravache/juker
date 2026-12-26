// @ts-check

/** O número digitado em "Bloquear comanda nº", na pergunta que o formulário abre (SPEC-0023). Quem a abre é o js/page.js. */

const form = /** @type {HTMLFormElement} */ (document.getElementById('bloquear-comanda'));
const field = /** @type {HTMLInputElement} */ (form.elements.namedItem('comanda'));
const question = /** @type {HTMLElement} */ (document.getElementById('bloquear-pergunta-titulo'));

function writeNumber() {
  question.textContent = (form.dataset.question ?? '').split('{comanda}').join(field.value);
}

form.addEventListener('input', writeNumber);
// O navegador devolve o número ao recarregar sem avisar: aqui a pergunta ainda não abriu.
form.addEventListener('submit', writeNumber);
