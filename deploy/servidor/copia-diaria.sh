#!/usr/bin/env bash
# Roda no servidor toda madrugada, pelo juker-copia.timer: faz a cópia do banco e, se ela falhar, avisa no endereço de
# JUKER_ALERTS_URL.
set -euo pipefail

cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/.."

codigo=0
./copia.sh || codigo=$?
[[ "$codigo" -ne 0 ]] || exit 0

endereco="$(sed -n 's/^JUKER_ALERTS_URL=//p' .env | tail -n 1 | tr -d "\"' \r")" || true
if [[ -n "$endereco" ]]; then
  # O endereço é segredo: vai pela entrada, porque a lista de processos mostra os argumentos, e o erro do curl, que o
  # repetiria, não é mostrado.
  printf 'url = "%s"\n' "${endereco//\\/\\\\}" |
    curl --config - --silent --fail --globoff --max-time 10 --output /dev/null \
      --header 'Content-Type: application/json' \
      --data '{ "text": "A cópia de segurança do Juker falhou." }' 2> /dev/null ||
    echo "O aviso da falha não chegou ao destino." >&2
fi
exit "$codigo"
