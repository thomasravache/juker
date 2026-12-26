// @ts-check

/** A conversa da TV com o Juker (SPEC-0021). Nada daqui lança: o que deu errado volta como resposta. */

/**
 * @typedef {import('./core.js').SyncBody} SyncBody
 * @typedef {import('./core.js').Answer} Answer
 */

const LONGEST_WAIT = 5_000; // milissegundos

/**
 * Manda uma batida. `silence`: o Juker não respondeu como devia; `signedOut`: esta TV não vale mais.
 * @param {SyncBody} body
 * @returns {Promise<{ type: 'answer', body: Answer } | { type: 'silence' } | { type: 'signedOut' }>}
 */
export async function sync(body) {
  try {
    const response = await fetch('/api/v1/tv/sync', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
      signal: AbortSignal.timeout(LONGEST_WAIT), // Vale também para a leitura do corpo.
    });
    if (response.status === 401) {
      return { type: 'signedOut' };
    }

    const answer = response.status === 200 ? await response.json() : null;
    return isObject(answer) ? { type: 'answer', body: answer } : { type: 'silence' };
  } catch {
    return { type: 'silence' };
  }
}

/** Se `/tv` abriria agora. */
export async function canOpenTv() {
  try {
    return (await fetch('/tv', { signal: AbortSignal.timeout(LONGEST_WAIT) })).ok;
  } catch {
    return false;
  }
}

/** @param {unknown} value */
function isObject(value) {
  return typeof value === 'object' && value !== null;
}
