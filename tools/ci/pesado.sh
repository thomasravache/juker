#!/usr/bin/env bash
# Roda um comando pesado (build, testes, gate) por vez nesta máquina, mesmo com duas worktrees trabalhando, e com
# teto de memória quando o systemd do usuário existe. No CI só repassa o comando.
#
# Uso: bash tools/ci/pesado.sh <comando> [argumentos]
#      JUKER_MEMORIA=4G bash tools/ci/pesado.sh dotnet test --solution Juker.slnx -c Release
set -euo pipefail

if [[ $# -eq 0 ]]; then
  echo "uso: bash tools/ci/pesado.sh <comando> [argumentos]" >&2
  exit 2
fi

# Chamada dentro de outra (o gate chama uma suíte que também usa este script): a trava já é nossa.
if [[ -n "${CI:-}" || -n "${JUKER_PESADO:-}" ]]; then
  exec "$@"
fi
export JUKER_PESADO=1

# Sem servidores de compilação que continuam na memória depois do comando.
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

teto=()
if command -v systemd-run > /dev/null 2>&1 && systemd-run --user --scope -q true > /dev/null 2>&1; then
  teto=(systemd-run --user --scope -q -p "MemoryMax=${JUKER_MEMORIA:-6G}" -p MemorySwapMax=0)
fi

# -o: o comando não herda a trava. Sem isso, um processo esquecido em segundo plano seguraria a fila para sempre.
exec flock -o "${JUKER_TRAVA:-/tmp/juker-pesado.lock}" "${teto[@]}" "$@"
