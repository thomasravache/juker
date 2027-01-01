#!/usr/bin/env bash
# Muda numa pasta deploy/ só o que o teste precisa: os endereços do GitHub e do registro, que passam a ser os deste contêiner; a espera
# por uma versão que não fica pronta; uma pasta com que o teste quebra uma versão; e os pontos em que ele para um script.
# Cada troca confere que achou o lugar dela: uma que não valesse deixaria o teste passar por engano.
#
# Uso: adaptar.sh <pasta>
set -euo pipefail
cd "$1"

trocar() { # arquivo, o que precisa estar nele depois, comando do sed
  sed -i -E "$3" "$1"
  grep -qF -- "$2" "$1" || { echo "O $1 mudou, e o adaptar.sh não achou o lugar de: $2" >&2; exit 1; }
}

# shellcheck disable=SC2016 # é o texto do script, sem nenhum valor
trocar comum.bash '${JUKER_WAIT_SECONDS:-3}' 's/\$\{JUKER_WAIT_SECONDS:-[0-9]+\}/${JUKER_WAIT_SECONDS:-3}/'
trocar comum.bash '    sleep 0.2' 's/^    sleep 2$/    sleep 0.2/'
trocar compose.yaml '/chave:/chave:ro' 's|^    tmpfs: \[/tmp\]$|&\n    volumes: ["/chave:/chave:ro"]|'

# antes: os arquivos novos já estão no lugar, e nada mais mudou. trocando: a imagem nova já subiu. pronta: ela respondeu, e o
# atualizar.sh acabou. copia: a cópia do banco tem a trava da pasta.
trocar atualizar.sh '/teste/parada antes' '0,/^set -euo pipefail$/s||&\n/teste/parada antes|'
trocar comum.bash '/teste/parada trocando' 's|^esperar\(\) \{$|&\n  /teste/parada trocando|'
trocar copia.sh '/teste/parada copia' 's|^entrar_na_pasta$|&\n/teste/parada copia|'
echo '/teste/parada pronta' >> atualizar.sh

# Os endereços fixos dos programas do servidor. Sem o programa, não há o que trocar.
if [[ -f servidor/publicar-app.sh ]]; then
  sed -i -E 's|https://github\.com/|file:///github/|g; s|ghcr\.io/|127.0.0.1:5000/|g; s|(GIT_ALLOW_PROTOCOL=["'\'']?)https\b|\1file|g' servidor/publicar-app.sh
fi
