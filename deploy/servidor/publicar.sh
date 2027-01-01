#!/usr/bin/env bash
# Roda nesta máquina: leva para o servidor os arquivos do pacote e a imagem que já funcionou aqui, e a põe no ar lá.
#
# Uso: ./servidor/publicar.sh juker@juker.meubar.com.br           a imagem do .env desta máquina
#      ./servidor/publicar.sh juker@juker.meubar.com.br <imagem>  outra imagem que está nesta máquina
set -euo pipefail

# shellcheck source=../comum.bash
source "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/../comum.bash"
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/.."

destino="${1:-}"
imagem="${2:-}"
# O destino nunca começa com "-": o ssh o leria como opção.
[[ "$destino" =~ ^[A-Za-z0-9_][A-Za-z0-9_.-]*@[A-Za-z0-9][A-Za-z0-9.:-]*$ ]] ||
  falhar "Uso: ./servidor/publicar.sh juker@juker.meubar.com.br [imagem]"

if [[ -z "$imagem" ]]; then
  # No meio de uma atualização, ou depois de uma que a falta de luz cortou, a imagem do .env ainda não foi aprovada.
  exec 9< .
  reservar
  if [[ ! -e .versao-anterior ]]; then
    imagem="$(sed -n 's/^JUKER_IMAGE=//p' .env 2> /dev/null | tail -n 1 | tr -d "\"' ")" || true
  fi
  exec 9<&-
  [[ -n "$imagem" ]] ||
    falhar "Rode ./atualizar.sh antes: a imagem que vai para o servidor é a que já funcionou nesta máquina."
fi
# O nome entra num comando do servidor: só passa o que um nome de imagem pode ter.
{ [[ "$imagem" =~ ^[A-Za-z0-9][A-Za-z0-9_./:@-]*$ ]] && docker image inspect "$imagem" > /dev/null 2>&1; } ||
  falhar "A imagem $imagem não está nesta máquina."

read -rp "Isto põe $imagem no ar em $destino. Faça só com o bar fechado. Digite PUBLICAR para continuar: " resposta || true
[[ "$resposta" == PUBLICAR ]] || falhar "Nada foi publicado."

no_servidor() {
  ssh -o ConnectTimeout=15 -o ServerAliveInterval=15 -- "$destino" "$1"
}

# Só o que está nesta lista sai daqui. No servidor, os arquivos só são trocados depois que o pacote chegou inteiro.
codigo=0
tar -czf - compose.yaml compose.servidor.yaml Caddyfile site.caddy geral.caddy .env.exemplo comum.bash ./*.sh \
  entrada/compose.yaml entrada/Caddyfile servidor/cloud-init.yaml servidor/*.sh |
  no_servidor 'cd /srv/apps/juker || exit 1
    trap "rm -f .chegando.tgz" EXIT
    cat > .chegando.tgz && tar -tzf .chegando.tgz > /dev/null && tar -xzf .chegando.tgz || exit 1
    [ -f .env ] || exit 3' || codigo=$?
case "$codigo" in
  0) ;;
  3)
    falhar "Os arquivos chegaram, mas falta o .env no servidor. Entre nele, rode sudo /srv/apps/juker/preparar.sh servidor e publique de novo."
    ;;
  *) falhar "Não consegui falar com $destino. Nada foi publicado." ;;
esac

echo "Mandando a imagem $imagem. Pode levar alguns minutos."
docker save "$imagem" | gzip | no_servidor "docker load" ||
  falhar "A imagem não chegou inteira. Nada foi trocado no servidor."

no_servidor "/srv/apps/juker/atualizar.sh '$imagem'" < /dev/null || exit 1
