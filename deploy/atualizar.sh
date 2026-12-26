#!/usr/bin/env bash
# Põe uma versão do Juker no ar, com uma cópia dos dados antes. Se ela não funcionar, volta sozinho para a anterior.
#
# Uso: ./atualizar.sh           monta a imagem com o código da pasta acima (ou o da variável JUKER_REPO)
#      ./atualizar.sh <imagem>  usa uma imagem que já está nesta máquina
set -euo pipefail

falhar() {
  echo "$1" >&2
  exit 1
}

# Monta a imagem com o código de $1 e a etiqueta $2. O resultado da compilação fica fora da pasta do código e some no fim.
montar() {
  local saida resultado=0
  # Em /var/tmp, que fica no disco: em muitas máquinas o /tmp é memória.
  saida="$(mktemp -d "${TMPDIR:-/var/tmp}/juker-imagem-XXXXXX")" || return 1
  (
    cd "$1" &&
      dotnet publish src/Juker.Host/Juker.Host.csproj -c Release -t:PublishContainer \
        "-p:ContainerImageTag=$2" --artifacts-path "$saida"
  ) || resultado=1
  rm -rf -- "$saida"
  return "$resultado"
}

gravar_imagem() {
  if grep -q '^JUKER_IMAGE=' .env; then
    sed -i "s|^JUKER_IMAGE=.*|JUKER_IMAGE=$1|" .env
  else
    printf '\nJUKER_IMAGE=%s\n' "$1" >> .env
  fi
}

# Espera o Juker responder que está pronto, por dentro da rede do pacote.
esperar() {
  local fim=$((SECONDS + espera))
  until docker compose exec -T caddy \
    wget -q -T 5 -O /dev/null http://juker:8080/health/ready < /dev/null > /dev/null 2>&1; do
    ((SECONDS < fim)) || return 1
    sleep 2
  done
}

# Sobe o que está no .env. O Caddy é recriado porque não percebe sozinho que o Caddyfile mudou.
subir() {
  docker compose up -d && docker compose up -d --no-deps --force-recreate caddy && esperar
}

pasta="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
codigo="$(readlink -m "${JUKER_REPO:-$pasta/..}")"
cd "$pasta"
[[ -f .env ]] || falhar "Falta o .env. Rode ./preparar.sh primeiro."
espera="${JUKER_WAIT_SECONDS:-90}"
[[ "$espera" =~ ^[1-9][0-9]*$ ]] || falhar "JUKER_WAIT_SECONDS é um número inteiro de segundos."
# Vale o que está no .env: o Compose daria preferência a uma variável de mesmo nome exportada no terminal de quem chamou.
unset JUKER_DOMAIN JUKER_CONTACT JUKER_DB_PASSWORD JUKER_IMAGE JUKER_PUBLIC_URL YOUTUBE_API_KEY \
  JUKER_HTTP_PORT JUKER_HTTPS_PORT JUKER_SUBNET_V4 JUKER_SUBNET_V6

if [[ $# -gt 0 ]]; then
  nova="$1"
  docker image inspect "$nova" > /dev/null 2>&1 || falhar "A imagem $nova não está nesta máquina."
else
  [[ -f "$codigo/src/Juker.Host/Juker.Host.csproj" ]] ||
    falhar "Não achei o código do Juker. Informe uma imagem pronta: ./atualizar.sh juker:AAAAMMDD-HHMMSS"
  etiqueta="$(TZ=America/Sao_Paulo date +%Y%m%d-%H%M%S)"
  nova="juker:$etiqueta"
  montar "$codigo" "$etiqueta" || falhar "A imagem não foi montada. Nada foi atualizado."
fi

anterior="$(sed -n 's/^JUKER_IMAGE=//p' .env | tail -n 1 | tr -d "\"' ")"
if [[ -n "$anterior" ]]; then
  { docker compose up -d --wait --no-recreate postgres && ./copia.sh; } || falhar "A cópia falhou. Nada foi atualizado."
fi

gravar_imagem "$nova" || falhar "Não consegui gravar o .env. Nada foi atualizado."
if ! subir; then
  docker compose logs --no-log-prefix --tail 30 juker >&2 || true
  problema="A imagem $nova não ficou pronta em $espera s"
  if [[ -z "$anterior" ]]; then
    falhar "$problema e não há versão anterior. Veja: docker compose logs juker"
  fi
  if gravar_imagem "$anterior" && subir; then
    falhar "$problema. O Juker voltou para $anterior."
  fi
  falhar "$problema, e $anterior também não. Veja: docker compose logs juker"
fi

site="$(docker compose exec -T juker printenv Juker__PublicUrl < /dev/null)"
echo "O Juker está no ar em $site com a imagem $nova."
