#!/bin/bash
# Tudo o que a chave guardada no GitHub alcança neste servidor: o sshd chama este programa, e só ele, com o pedido na variável
# SSH_ORIGINAL_COMMAND. Três pedidos passam para o publicar-app, e o resto é recusado. O pedido é só texto: nada dele é executado.
# O preparar-servidor.sh o instala em /usr/local/bin/porteiro, e uma publicação nunca o troca.
#
# Uso, na linha da chave: restrict,command="/usr/local/bin/porteiro juker" ssh-ed25519 ...
set -euo pipefail
export LC_ALL=C

pedido="${SSH_ORIGINAL_COMMAND:-}"
numero='(0|[1-9][0-9]{0,8})'
if [[ ! "$pedido" =~ ^(publicar\ v$numero\.$numero\.$numero|voltar|situacao)$ ]]; then
  echo "Pedido recusado."
  exit 1
fi

# O registro do GitHub é público: só a frase sai daqui, e nunca um erro.
read -ra palavras <<< "$pedido"
exec sudo -n /usr/local/sbin/publicar-app "$1" "${palavras[@]}" < /dev/null 2> /dev/null
