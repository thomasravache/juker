// O passe do QR Code, lido do endereço (SPEC-0024). O que mexe na página só roda onde há página: o teste importa este
// módulo sem navegador.

/** O passe de um "#k=…", ou nulo se não está no formato: 22 letras, números, "-" ou "_". */
export function readPass(hash) {
  throw new Error(`Ainda não lê o passe de ${hash.length} letras.`);
}
