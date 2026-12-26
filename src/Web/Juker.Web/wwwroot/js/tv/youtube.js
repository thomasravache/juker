// @ts-check

/**
 * O único arquivo das telas que conhece o YouTube (ADR-0024). Traduz o que o player dele diz para os nomes do Juker.
 * Códigos: https://developers.google.com/youtube/iframe_api_reference
 */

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
