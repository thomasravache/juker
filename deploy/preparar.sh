#!/usr/bin/env bash
# Pergunta o endereço e o contato, sorteia a senha do banco e escreve o .env.
set -euo pipefail

falhar() {
  echo "$1" >&2
  exit 1
}

cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
if [[ -e .env || -L .env ]]; then
  falhar "Já existe um .env nesta pasta. Nada foi mudado."
fi

# O read tira os espaços das pontas. Com LC_ALL=C só as letras sem acento viram minúsculas e passam na conferência.
read -rp "Endereço do site (exemplo: juker.meubar.com.br): " site || true
LC_ALL=C
site="${site,,}"
rotulo='[a-z0-9]([a-z0-9-]*[a-z0-9])?'
# A última parte começa com letra: é o que separa um nome de um número de IP.
if [[ "$site" != localhost && ! "$site" =~ ^($rotulo\.)+[a-z]([a-z0-9-]*[a-z0-9])?$ ]]; then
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

# O mktemp já cria o arquivo com permissão 600. Ele só vira .env depois de escrito inteiro.
novo="$(mktemp .env.XXXXXX)"
trap 'rm -f -- "$novo"' EXIT
while IFS= read -r linha; do
  case "$linha" in
    JUKER_DOMAIN=*) linha="JUKER_DOMAIN=$site" ;;
    JUKER_CONTACT=*) linha="JUKER_CONTACT='$contato'" ;;
    JUKER_DB_PASSWORD=*) linha="JUKER_DB_PASSWORD=$senha" ;;
  esac
  printf '%s\n' "$linha"
done < .env.exemplo > "$novo"
mv "$novo" .env

echo "Pronto: .env criado. Agora rode ./atualizar.sh"
