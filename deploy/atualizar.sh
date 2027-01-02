#!/usr/bin/env bash
# Põe uma versão do Juker no ar, com uma cópia dos dados antes. Se ela não funcionar, ou se o script for interrompido,
# volta sozinho para a anterior.
#
# Uso: ./atualizar.sh           monta a imagem com o código da pasta acima (ou o da variável JUKER_REPO)
#      ./atualizar.sh <imagem>  usa uma imagem que já está nesta máquina
# Saída: 0 = no ar | 1 = nada mudou | 3 = não ficou pronta, e a anterior voltou | 4 = nenhuma ficou pronta
set -euo pipefail
# shellcheck source=comum.bash
source "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/comum.bash"

# Só existe durante uma atualização, com a versão que estava no ar. Se faltar luz no meio, é por ele que a próxima
# atualização sabe para onde voltar: a imagem que ficou no .env nunca foi aprovada.
registro=.versao-anterior

# Monta a imagem com o código de $1 e a etiqueta $2. O resultado da compilação fica fora da pasta do código e some no fim.
montar() {
  # Em /var/tmp, que fica no disco: em muitas máquinas o /tmp é memória.
  montagem="$(mktemp -d "${TMPDIR:-/var/tmp}/juker-imagem-XXXXXX")" || return 1
  # Sem o descritor 9: um servidor de compilação que continuasse rodando prenderia a pasta do pacote.
  env -C "$1" dotnet publish src/Juker.Host/Juker.Host.csproj -c Release -t:PublishContainer \
    "-p:ContainerImageTag=$2" --artifacts-path "$montagem" 9<&-
}

gravar_imagem() {
  if grep -q '^JUKER_IMAGE=' .env; then
    sed -i "s|^JUKER_IMAGE=.*|JUKER_IMAGE=$1|" .env
  else
    printf '\nJUKER_IMAGE=%s\n' "$1" >> .env
  fi
}

# Sobe o que está no .env. O Caddy é recriado porque não percebe sozinho que o Caddyfile mudou.
subir() {
  compose up -d && compose up -d --no-deps --force-recreate caddy && esperar
}

# Toda saída passa por aqui, inclusive por Ctrl+C ou terminal fechado. Com a troca no meio, a versão anterior volta.
montagem=""
trocando=""
interrompida=sim
ao_sair() {
  proteger
  [[ -z "$montagem" ]] || rm -rf -- "$montagem"
  [[ -n "$trocando" ]] || return 0

  local problema="A imagem $nova não ficou pronta em $espera s"
  if [[ -z "$anterior" ]]; then
    [[ -z "$interrompida" ]] || falhar "A atualização foi interrompida e não há versão anterior. Rode ./atualizar.sh de novo." 4
    falhar "$problema e não há versão anterior. Veja: docker compose logs juker" 4
  fi
  echo "Voltando para $anterior. Espere." >&2 || true
  if gravar_imagem "$anterior"; then
    if subir; then
      rm -f -- "$registro"
      [[ -z "$interrompida" ]] || falhar "A atualização foi interrompida. O Juker voltou para $anterior." 3
      falhar "$problema. O Juker voltou para $anterior." 3
    fi
    rm -f -- "$registro"
  fi
  [[ -z "$interrompida" ]] ||
    falhar "A atualização foi interrompida, e $anterior não ficou pronta em $espera s. Veja: docker compose logs juker" 4
  falhar "$problema, e $anterior também não. Veja: docker compose logs juker" 4
}
trap ao_sair EXIT
trap 'exit 1' INT TERM HUP PIPE

codigo="$(readlink -m "${JUKER_REPO:-$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/..}")"
entrar_na_pasta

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

anterior="$(cat "$registro" 2> /dev/null || true)"
if [[ -z "$anterior" ]]; then
  anterior="$(sed -n 's/^JUKER_IMAGE=//p' .env | tail -n 1 | tr -d "\"' ")"
fi
if [[ -n "$anterior" ]]; then
  { compose up -d --wait --no-recreate postgres && ./copia.sh; } || falhar "A cópia falhou. Nada foi atualizado."
  # O sync garante que, numa queda de energia, o registro chegou ao disco antes do .env novo.
  { echo "$anterior" > "$registro" && sync -- "$registro"; } ||
    falhar "Não consegui gravar em $registro. Nada foi atualizado."
fi

trocando=sim
if ! gravar_imagem "$nova"; then
  trocando=""
  falhar "Não consegui gravar o .env. Nada foi atualizado."
fi
if ! subir; then
  interrompida=""
  docker compose logs --no-log-prefix --tail 30 juker >&2 || true
  exit 1
fi
rm -f -- "$registro"
trocando=""

# Ela já está no ar: não conseguir ler o endereço não é uma falha.
site="$(docker compose exec -T juker printenv Juker__PublicUrl < /dev/null)" || site="(não consegui ler o endereço)"
echo "O Juker está no ar em $site com a imagem $nova."
