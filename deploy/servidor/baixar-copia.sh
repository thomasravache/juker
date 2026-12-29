#!/usr/bin/env bash
# Roda nesta máquina: traz do servidor a cópia mais nova do banco e apaga daqui as que têm mais de 21 dias.
#
# Uso: ./servidor/baixar-copia.sh juker@juker.meubar.com.br          guarda em ~/juker-copias
#      ./servidor/baixar-copia.sh juker@juker.meubar.com.br <pasta>  guarda em outra pasta
set -euo pipefail

falhar() {
  echo "$1" >&2
  exit 1
}

destino="${1:-}"
# O destino nunca começa com "-": o ssh o leria como opção.
[[ "$destino" =~ ^[A-Za-z0-9_][A-Za-z0-9_.-]*@[A-Za-z0-9][A-Za-z0-9.:-]*$ ]] ||
  falhar "Uso: ./servidor/baixar-copia.sh juker@juker.meubar.com.br [pasta]"
pasta="$(realpath -ms -- "${2:-$HOME/juker-copias}")"

no_servidor() {
  ssh -o ConnectTimeout=15 -o ServerAliveInterval=15 -- "$destino" "$1" < /dev/null
}

# A soma e o nome da mais nova, pela data do arquivo. Sem cópia, nada.
mais_nova="$(no_servidor 'cd /opt/juker/deploy/copias 2> /dev/null || exit 0
  find . -maxdepth 1 -type f -name "juker-*.dump" -printf "%T@ %f\n" | LC_ALL=C sort -rn | head -n 1 |
    cut -d " " -f 2- | xargs -r -d "\n" sha256sum --')" || falhar "Não consegui falar com $destino."
[[ -n "$mais_nova" ]] || falhar "O servidor ainda não tem cópia."
# O nome vira um caminho daqui e entra no próximo comando: só passa letra, número, ponto e traço.
[[ "$mais_nova" =~ ^([0-9a-f]{64})\ \ (juker-[A-Za-z0-9._-]+\.dump)$ ]] ||
  falhar "Não entendi a resposta de $destino. Nada foi baixado."
soma="${BASH_REMATCH[1]}"
nome="${BASH_REMATCH[2]}"

{ mkdir -p -- "$pasta" && chmod 700 -- "$pasta"; } || falhar "Não consegui gravar em $pasta."
chegando=""
trap '[[ -z "$chegando" ]] || rm -f -- "$chegando"' EXIT
# O mktemp já cria o arquivo com permissão 600.
chegando="$(mktemp -- "$pasta/.incompleta-XXXXXX")" || falhar "Não consegui gravar em $pasta."
{ no_servidor "cat '/opt/juker/deploy/copias/$nome'" > "$chegando" &&
  [[ "$(sha256sum < "$chegando")" == "$soma  -" ]] &&
  sync -- "$chegando" &&
  mv -fT -- "$chegando" "$pasta/$nome"; } ||
  falhar "A cópia não chegou inteira. As antigas continuam em $pasta."

# Pela data do nome. A que acabou de chegar fica, mesmo que seja velha.
limite="$(TZ=America/Sao_Paulo date -d '21 days ago' +%Y%m%d)"
for arquivo in "$pasta"/juker-*.dump; do
  if [[ "${arquivo##*/}" =~ ^juker-([0-9]{4})-([0-9]{2})-([0-9]{2})(-.*)?\.dump$ && "${arquivo##*/}" != "$nome" ]] &&
    ((10#${BASH_REMATCH[1]}${BASH_REMATCH[2]}${BASH_REMATCH[3]} < limite)); then
    rm -f -- "$arquivo" || true
  fi
done

echo "Cópia guardada em $pasta/$nome"
