#!/usr/bin/env bash
# Instala uma cópia do publicar com outras constantes, como os testes precisam, e falha se ele não tiver uma delas.
#
# Uso: instalar.sh <publicar.sh> <destino> NOME=valor...
#
# Cada constante está numa linha só dela no começo do programa, com ou sem "readonly". Só o valor muda.
set -euo pipefail

origem="$1" destino="$2"
shift 2
texto="$(cat "$origem" && echo fim)"
for troca in "$@"; do
  nome="${troca%%=*}"
  linhas="$(grep -cE "^(readonly )?$nome=" <<< "$texto" || true)"
  if [[ "$linhas" != 1 ]]; then
    echo "o publicar não tem a constante $nome, sozinha numa linha do começo (achei $linhas)" >&2
    exit 1
  fi
  printf -v valor '%q' "${troca#*=}"
  texto="$(NOME="$nome" VALOR="$valor" perl -pe 's/^(readonly )?\Q$ENV{NOME}\E=.*$/($1 \/\/ "") . "$ENV{NOME}=$ENV{VALOR}"/e' <<< "$texto")"
done
printf '%s' "${texto%fim}" > "$destino"
chmod 755 "$destino"
