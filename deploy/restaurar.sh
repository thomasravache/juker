#!/usr/bin/env bash
# Troca os dados de agora pelos de uma cópia. Os dados entram num banco novo, que só toma o lugar do atual no fim:
# se algo falhar antes, o Juker volta com os de agora.
#
# Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump
set -euo pipefail

falhar() {
  echo "$1" >&2
  exit 1
}

sql() {
  docker compose exec -T -e PGOPTIONS=--client-min-messages=warning postgres \
    psql -X -q -v ON_ERROR_STOP=1 -U juker -d postgres "$@" < /dev/null
}

# O mesmo do atualizar.sh: espera o Juker responder que está pronto, por dentro da rede do pacote.
esperar() {
  local fim=$((SECONDS + espera))
  until docker compose exec -T caddy \
    wget -q -T 5 -O /dev/null http://juker:8080/health/ready < /dev/null > /dev/null 2>&1; do
    ((SECONDS < fim)) || return 1
    sleep 2
  done
}

# Qualquer saída com o Juker parado e os dados ainda não trocados, inclusive por Ctrl+C ou queda da conexão.
restaurando=""
ao_sair() {
  local codigo=$?
  if [[ -n "$restaurando" ]]; then
    trap '' INT TERM HUP
    set +e
    sql -c 'drop database if exists juker_nova with (force)'
    docker compose up -d
    echo "A restauração falhou. Os dados de antes continuam valendo." >&2
    codigo=1
  fi
  exit "$codigo"
}
trap ao_sair EXIT

# O caminho vale a partir da pasta de quem chama.
arquivo="${1:+$(readlink -m -- "$1")}"
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
[[ -f .env ]] || falhar "Falta o .env. Rode ./preparar.sh primeiro."
[[ -n "$arquivo" ]] || falhar "Uso: ./restaurar.sh copias/juker-AAAA-MM-DD-HHMM.dump"
espera="${JUKER_WAIT_SECONDS:-90}"
[[ "$espera" =~ ^[1-9][0-9]*$ ]] || falhar "JUKER_WAIT_SECONDS é um número inteiro de segundos."
# Vale o que está no .env: o Compose daria preferência a uma variável de mesmo nome exportada no terminal de quem chamou.
unset JUKER_DOMAIN JUKER_CONTACT JUKER_DB_PASSWORD JUKER_IMAGE JUKER_PUBLIC_URL YOUTUBE_API_KEY \
  JUKER_HTTP_PORT JUKER_HTTPS_PORT JUKER_SUBNET_V4 JUKER_SUBNET_V6

[[ -f "$arquivo" && -r "$arquivo" ]] || falhar "Esse arquivo não é uma cópia inteira do Juker."
docker compose up -d --wait --no-recreate postgres || falhar "O Postgres não ligou. Nada foi mudado."
docker compose exec -T postgres pg_restore -f /dev/null < "$arquivo" || falhar "Esse arquivo não é uma cópia inteira do Juker."

nome="$(basename -- "$arquivo")"
read -rp "Isto troca os dados de agora pelos de $nome. Digite RESTAURAR para continuar: " resposta || true
[[ "$resposta" == RESTAURAR ]] || falhar "Nada foi mudado."

saida="$(JUKER_PRESERVAR="$arquivo" ./copia.sh)" || falhar "A cópia de antes falhou. Nada foi mudado."
echo "$saida"
desfazer="./restaurar.sh ${saida##*Cópia pronta: }"

restaurando=sim
docker compose stop juker
# Só existem se uma restauração anterior foi interrompida.
sql -c 'drop database if exists juker_nova with (force)' -c 'drop database if exists juker_antiga with (force)'
sql -c 'create database juker_nova template template0'
docker compose exec -T postgres pg_restore --exit-on-error -U juker -d juker_nova < "$arquivo"

# Daqui até o Juker subir, um Ctrl+C deixaria o script dizer que nada mudou, ou o bar sem o Juker.
trap '' INT TERM HUP
sql --single-transaction -c 'alter database juker rename to juker_antiga' -c 'alter database juker_nova rename to juker'
restaurando=""
sql -c 'drop database juker_antiga with (force)' || true
docker compose up -d || true
trap - INT TERM HUP

esperar || falhar "Os dados foram trocados, mas o Juker não ficou pronto em $espera s. Para desfazer: $desfazer"
echo "Os dados de $nome estão no ar. Para desfazer: $desfazer"
echo "As senhas da equipe voltaram a ser as daquele dia. Quem saiu ou trocou a senha depois disso precisa de uma nova:" \
  "docker compose exec -T juker dotnet Juker.Host.dll admin staff --venue <bar> --user <usuário>"
