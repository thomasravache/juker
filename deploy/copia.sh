#!/usr/bin/env bash
# Guarda uma cópia do banco em copias/ e deixa só as 14 mais novas.
#
# O restaurar.sh põe em JUKER_PRESERVAR o arquivo que vai restaurar: ele não entra na conta das 14 nem é apagado.
set -euo pipefail

# shellcheck source=comum.bash
source "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/comum.bash"
entrar_na_pasta

# A cópia nasce com outro nome e só ganha o final depois de conferida: o que se chama juker-*.dump está inteiro.
nova=""
trap '[[ -z "$nova" ]] || rm -f -- "$nova"' EXIT
copiar() {
  mkdir -p copias && chmod 700 copias || return 1
  # As que uma queda de energia deixou. Nenhuma é de outra cópia em andamento: só uma roda por vez.
  rm -f -- copias/.incompleta-*
  nova="$(mktemp copias/.incompleta-XXXXXX)" || return 1
  docker compose exec -T postgres pg_dump -U juker -Fc juker < /dev/null > "$nova" || return 1
  # O pg_restore --list lê só o começo e aceitaria um arquivo cortado.
  docker compose exec -T postgres pg_restore -f /dev/null < "$nova" || return 1
  sync -- "$nova" || return 1

  local base sufixo="" numero=1
  base="copias/juker-$(TZ=America/Sao_Paulo date +%Y-%m-%d-%H%M)"
  while [[ -e "$base$sufixo.dump" ]]; do
    numero=$((numero + 1))
    sufixo="-$numero"
  done
  copia="$base$sufixo.dump"
  mv -- "$nova" "$copia"
}
copiar || falhar "A cópia falhou. As cópias antigas continuam em copias/."

# Da mais nova para a mais antiga, pela data do arquivo. A de agora é sempre a primeira das 14, mesmo com o relógio errado.
guardadas=1
while IFS= read -r -d '' arquivo; do
  if [[ "$arquivo" -ef "$copia" || "$arquivo" -ef "${JUKER_PRESERVAR:-}" ]]; then
    continue
  fi
  guardadas=$((guardadas + 1))
  if ((guardadas > 14)); then
    rm -f -- "$arquivo" || true
  fi
done < <(find copias -maxdepth 1 -type f -name 'juker-*.dump' -printf '%T@ %p\0' | LC_ALL=C sort -zrn | cut -zd ' ' -f 2-)

echo "Cópia pronta: $copia"
