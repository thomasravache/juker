// @ts-check

/**
 * No primeiro segundo de cada página do painel, nenhum formulário sai (SPEC-0023). O segundo toque de um toque duplo chega
 * quando a página seguinte já abriu, com outra coisa debaixo do dedo: sem isto, ele pularia outra música ou pausaria o bar.
 *
 * O segundo conta de quando a página apareceu na tela. Contado da abertura, que começa já no toque anterior, ele acabaria antes
 * de a página chegar pelo sinal ruim. Contado deste arquivo, que pode chegar tarde, faria esperar quem já vê a página há tempo.
 *
 * A página que volta pelo botão Voltar já apareceu antes, e os formulários dela valem na hora: o dedo estava no Voltar, e não
 * num botão dela.
 */

const HOLD_FOR = 1_000; // milissegundos

/** @param {SubmitEvent} event */
function onSubmit(event) {
  // Navegador que não diz quando a página apareceu: conta da abertura.
  const shownAt = performance.getEntriesByName('first-contentful-paint')[0]?.startTime ?? 0;
  if (performance.now() - shownAt < HOLD_FOR) {
    event.preventDefault();
    event.stopImmediatePropagation(); // O js/page.js desligaria o botão ou abriria a pergunta.
  }
}

// Na window e em captura: antes do js/page.js, que ouve no document, chegue qual dos dois chegar primeiro.
window.addEventListener('submit', onSubmit, { capture: true });
