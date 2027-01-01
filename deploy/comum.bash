# O que os scripts do pacote e os do servidor têm em comum. Não se roda sozinho: eles leem este arquivo.
# shellcheck shell=bash

falhar() {
  echo "$1" >&2
  exit 1
}

# Só um entre atualizar.sh, copia.sh e restaurar.sh roda por vez. A reserva é um flock na própria pasta, pelo descritor 9, e
# acaba com o script, até quando ele morre. O copia.sh chamado por outro script recebe o descritor dele e passa.
reservar() {
  flock -n 9 || falhar "Outro comando do Juker está rodando nesta pasta. Espere ele terminar e tente de novo."
}

# Entra na pasta do pacote e a reserva.
entrar_na_pasta() {
  cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" || exit 1
  [[ -f .env ]] || falhar "Falta o .env. Rode ./preparar.sh primeiro."
  [[ /proc/self/fd/9 -ef . ]] || exec 9< .
  reservar

  espera="${JUKER_WAIT_SECONDS:-90}"
  [[ "$espera" =~ ^[1-9][0-9]*$ ]] || falhar "JUKER_WAIT_SECONDS é um número inteiro de segundos."

  # Vale o que está no .env: o Compose daria preferência a uma variável de mesmo nome exportada no terminal de quem chamou.
  unset JUKER_DOMAIN JUKER_CONTACT JUKER_DB_PASSWORD JUKER_IMAGE JUKER_PUBLIC_URL YOUTUBE_API_KEY JUKER_ALERTS_URL \
    JUKER_HTTP_PORT JUKER_HTTPS_PORT JUKER_SUBNET_V4 JUKER_SUBNET_V6 JUKER_ENTRADA_V4 JUKER_ENTRADA_V6 COMPOSE_FILE
}

# docker compose. Com protegido=sim, ele vai até o fim mesmo com Ctrl+C ou terminal fechado: roda em outra sessão, porque
# ouve o Ctrl+C mesmo quando nasce ignorando, e só depois mostra o que disse, porque não sobe nada se a tela sumiu.
protegido=""
compose() {
  if [[ -z "$protegido" ]]; then
    docker compose "$@"
    return
  fi
  local saida codigo=0
  saida="$(
    trap '' INT TERM HUP PIPE
    setsid -w docker compose "$@" < /dev/null 2>&1
  )" || codigo=$?
  [[ -z "$saida" ]] || echo "$saida" >&2 || true
  return "$codigo"
}

# Daqui em diante, nada interrompe o script.
proteger() {
  trap '' INT TERM HUP PIPE
  protegido=sim
}

# Espera o Juker responder que está pronto, por dentro da rede do pacote.
esperar() {
  local fim=$((SECONDS + espera))
  # Num subshell: sem ele, um Ctrl+C aqui faria o script se despedir com a tela ainda desviada para /dev/null.
  until (compose exec -T caddy \
    wget -q -T 5 -O /dev/null http://juker:8080/health/ready < /dev/null) > /dev/null 2>&1; do
    ((SECONDS < fim)) || return 1
    sleep 2
  done
}
