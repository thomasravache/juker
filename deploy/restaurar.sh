#!/usr/bin/env bash
# Troca os dados de agora pelos de uma cópia. Os dados entram num banco novo, que só toma o lugar do atual no fim:
# se algo falhar antes, o Juker volta com os de agora.
#
# Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump
set -euo pipefail

# shellcheck source=comum.bash
source "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/comum.bash"

sql() {
  compose exec -T -e PGOPTIONS=--client-min-messages=warning postgres \
    psql -X -q -v ON_ERROR_STOP=1 -U juker -d postgres "$@" < /dev/null
}

# Só o pg_restore sabe se a cópia está inteira, e ele roda no Postgres.
conferir_arquivo() {
  local recusa="Esse arquivo não é uma cópia inteira do Juker."
  [[ -f "$arquivo" && -r "$arquivo" ]] || falhar "$recusa"
  compose up -d --wait --no-recreate postgres || falhar "O Postgres não ligou. Nada foi mudado."
  compose exec -T postgres pg_restore -f /dev/null < "$arquivo" || falhar "$recusa"
}

# Qualquer saída com o Juker parado e os dados ainda não trocados, inclusive por Ctrl+C ou terminal fechado.
restaurando=""
ao_sair() {
  [[ -n "$restaurando" ]] || return 0
  proteger
  sql -c 'drop database if exists juker_nova with (force)' || true
  local parado=""
  compose up -d || parado=sim
  echo "A restauração falhou. Os dados de antes continuam valendo." >&2 || true
  [[ -z "$parado" ]] || echo "O Juker ficou parado. Rode: docker compose up -d" >&2 || true
  exit 1
}
trap ao_sair EXIT
trap 'exit 1' INT TERM HUP PIPE

# O caminho vale a partir da pasta de quem chama.
arquivo="${1:+$(readlink -m -- "$1")}"
entrar_na_pasta
[[ -n "$arquivo" ]] || falhar "Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump"
conferir_arquivo

# A pasta fica livre durante a pergunta: um terminal esquecido aqui não pode impedir a cópia da madrugada.
flock -u 9
nome="$(basename -- "$arquivo")"
read -rp "Isto troca os dados de agora pelos de $nome. Digite RESTAURAR para continuar: " resposta || true
[[ "$resposta" == RESTAURAR ]] || falhar "Nada foi mudado."
reservar
# De novo, porque uma cópia feita nesse meio-tempo pode ter apagado o arquivo, se ele era a mais antiga das 14.
conferir_arquivo

saida="$(JUKER_PRESERVAR="$arquivo" ./copia.sh)" || falhar "A cópia de antes falhou. Nada foi mudado."
echo "$saida"
desfazer="./restaurar.sh ${saida##*Cópia pronta: }"

# Só a restauração em si para com um Ctrl+C. Os outros passos vão até o fim: um "create database" cortado do lado de cá
# continuaria no Postgres e deixaria uma sobra.
protegido=sim
restaurando=sim
compose stop juker
# Só existem se uma restauração anterior foi interrompida.
sql -c 'drop database if exists juker_nova with (force)' -c 'drop database if exists juker_antiga with (force)'
sql -c 'create database juker_nova template template0'
docker compose exec -T postgres pg_restore --exit-on-error -U juker -d juker_nova < "$arquivo"

# Daqui em diante os dados já são outros: parar no meio deixaria o bar sem o Juker e sem saber como desfazer.
proteger
sql --single-transaction -c 'alter database juker rename to juker_antiga' -c 'alter database juker_nova rename to juker'
restaurando=""
sql -c 'drop database juker_antiga with (force)' || true
compose up -d || true

esperar || falhar "Os dados foram trocados, mas o Juker não ficou pronto em $espera s. Para desfazer: $desfazer"
echo "Os dados de $nome estão no ar. Para desfazer: $desfazer"
echo "As senhas da equipe voltaram a ser as daquele dia. Quem saiu ou trocou a senha depois disso precisa de uma nova:" \
  "docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue <bar> --user <usuário>"
