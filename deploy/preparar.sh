#!/usr/bin/env bash
# Pergunta o endereço e o contato, sorteia a senha do banco e escreve o .env.
#
# Uso: ./preparar.sh                nesta máquina: o Caddy do pacote atende o site
#      sudo ./preparar.sh servidor  no servidor, depois do preparar-servidor.sh: quem atende o site é a entrada
set -euo pipefail

falhar() {
  echo "$1" >&2
  exit 1
}

cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
modo="${1:-}"
[[ $# -eq 0 || ($# -eq 1 && "$modo" == servidor) ]] || falhar "Uso: ./preparar.sh ou, no servidor, sudo ./preparar.sh servidor"
if [[ -e .env || -L .env ]]; then
  falhar "Já existe um .env nesta pasta. Nada foi mudado."
fi

# No servidor, o que o preparar-servidor.sh deixou: a pasta da entrada e a rede entre ela e o Juker.
entrada="$PWD/../entrada"
if [[ -n "$modo" ]]; then
  falta="Falta preparar o servidor. Rode antes: sudo ./servidor/preparar-servidor.sh"
  [[ -f "$entrada/compose.yaml" && -d "$entrada/sites" ]] || falhar "$falta"
  redes="$(docker network inspect --format '{{range .IPAM.Config}}{{println .Subnet}}{{end}}' entrada-juker)" || falhar "$falta"
  rede_v4="$(sed -nE '/^[0-9.]+\/[0-9]+$/{p;q}' <<< "$redes")"
  rede_v6="$(sed -nE '/^[0-9a-f:]+\/[0-9]+$/{p;q}' <<< "$redes")"
  [[ -n "$rede_v4" && -n "$rede_v6" ]] || falhar "A rede entrada-juker precisa ter IPv4 e IPv6. Nada foi mudado."
fi

# O read tira os espaços das pontas. Com LC_ALL=C só as letras sem acento viram minúsculas e passam na conferência.
read -rp "Endereço do site (exemplo: juker.meubar.com.br): " site || true
LC_ALL=C
site="${site,,}"
rotulo='[a-z0-9]([a-z0-9-]*[a-z0-9])?'
# A última parte começa com letra: é o que separa um nome de um número de IP. O localhost só serve fora do servidor.
if [[ ! ("$site" == localhost && -z "$modo") && ! "$site" =~ ^($rotulo\.)+[a-z]([a-z0-9-]*[a-z0-9])?$ ]]; then
  falhar "Digite só o nome do site, como juker.meubar.com.br. Número de IP não serve: o YouTube recusa vídeos."
fi

# Letra com acento conta como uma, mesmo num servidor sem idioma configurado.
LC_ALL=C.UTF-8
read -rp "Contato que aparece no aviso de privacidade (e-mail ou telefone): " contato || true
if [[ -z "$contato" || ${#contato} -gt 120 || "$contato" == *[\'\\]* ]]; then
  falhar "Digite um e-mail ou telefone de até 120 letras, sem aspas nem barra invertida."
fi

senha="$(head -c 32 /dev/urandom | od -An -v -tx1 | tr -d ' \n')"
[[ ${#senha} -eq 64 ]] || falhar "Não consegui sortear a senha. Nada foi mudado."

# No servidor, o Caddy do pacote só atende o próprio servidor, e o nome do site fica na entrada.
dominio="$site" publico="" porta_http="" porta_https=""
if [[ -n "$modo" ]]; then
  dominio=localhost
  publico="https://$site"
  porta_http=127.0.0.1:18080
  porta_https=127.0.0.1:18443
fi

# O mktemp já cria o arquivo com permissão 600. Ele só vira .env depois de escrito inteiro.
novo="$(mktemp .env.XXXXXX)"
trap 'rm -f -- "$novo"' EXIT
{
  while IFS= read -r linha; do
    case "$linha" in
      JUKER_DOMAIN=*) linha="JUKER_DOMAIN=$dominio" ;;
      JUKER_CONTACT=*) linha="JUKER_CONTACT='$contato'" ;;
      JUKER_DB_PASSWORD=*) linha="JUKER_DB_PASSWORD=$senha" ;;
      JUKER_PUBLIC_URL=*) linha="JUKER_PUBLIC_URL=$publico" ;;
      JUKER_HTTP_PORT=*) linha="JUKER_HTTP_PORT=$porta_http" ;;
      JUKER_HTTPS_PORT=*) linha="JUKER_HTTPS_PORT=$porta_https" ;;
    esac
    printf '%s\n' "$linha"
  done < .env.exemplo
  if [[ -n "$modo" ]]; then
    printf '\n# Só no servidor, do preparar.sh: os arquivos que o Compose lê e a rede entre o Juker e a entrada, em IPv4 e em IPv6.\n'
    printf '%s\n' "COMPOSE_FILE=compose.yaml:compose.servidor.yaml" "JUKER_ENTRADA_V4=$rede_v4" "JUKER_ENTRADA_V6=$rede_v6"
  fi
} > "$novo"

if [[ -z "$modo" ]]; then
  mv "$novo" .env
  echo "Pronto: .env criado. Agora rode ./atualizar.sh"
  exit 0
fi

# Qualquer saída antes do fim deixa a entrada como estava.
arquivo="$entrada/sites/juker.caddy"
de_antes="$(cat "$arquivo" 2> /dev/null || true)"
pronto=""
ao_sair() {
  rm -f -- "$novo" "$arquivo.novo"
  [[ -z "$pronto" ]] || return 0
  if [[ -n "$de_antes" ]]; then
    printf '%s\n' "$de_antes" > "$arquivo"
  else
    rm -f -- "$arquivo" "$entrada/sites/juker/site.caddy"
    rmdir -- "$entrada/sites/juker" 2> /dev/null || true
  fi
}
trap ao_sair EXIT
trap 'exit 1' INT TERM HUP

mkdir -p "$entrada/sites/juker"
install -m 644 site.caddy "$entrada/sites/juker/site.caddy"
printf '%s\n' "# O site do Juker. Para trocar o nome, mude aqui e no JUKER_PUBLIC_URL do .env dele." \
  "$site {" $'\timport juker/site.caddy' "}" > "$arquivo.novo"
chmod 644 "$arquivo.novo"
mv -f -- "$arquivo.novo" "$arquivo"
(
  cd "$entrada"
  unset COMPOSE_FILE COMPOSE_PROJECT_NAME
  docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile < /dev/null
) || falhar "A entrada não aceitou o site. Nada foi mudado. Veja, na pasta dela: sudo docker compose logs --tail 30 caddy"
mv "$novo" .env
pronto=sim

echo "Pronto: .env criado, e $site está na entrada. O site abre depois da primeira publicação."
