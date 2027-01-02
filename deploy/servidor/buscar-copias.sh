#!/usr/bin/env bash
# Roda no computador de quem cuida do Juker: liga as cópias de fora, traz do Backblaze B2 as que faltam, todo dia, e abre uma delas
# (ADR-0028). Aqui elas ficam cifradas, e só abrem com a senha da pessoa.
#
# Uso: ./servidor/buscar-copias.sh instalar [segunda via]           liga as cópias; num computador novo, com a segunda via do cofre
#      ./servidor/buscar-copias.sh buscar                           traz as que faltam; é o que o relógio do computador chama
#      ./servidor/buscar-copias.sh abrir <cópia> <arquivo.dump>     decifra uma cópia, para usar no restaurar.sh
# shellcheck disable=SC2016 # os comandos do com_senha vão entre aspas simples: quem troca os nomes pelos caminhos é o bash de lá
set -euo pipefail

# O que é fixo. Nenhuma variável, opção ou arquivo muda isto; os testes instalam uma cópia com outros valores.
B2=https://api.backblazeb2.com
# Em segundos: a espera por uma resposta do B2, e o tempo que um download pode passar sem chegar nenhum byte. Um download longo que
# anda não tem limite.
ESPERA_RESPOSTA=60
ESPERA_PARADA=60
readonly B2 ESPERA_RESPOSTA ESPERA_PARADA

# Ao ligar ou acordar, o relógio toca antes de o Wi-Fi voltar.
readonly VEZES_SEM_REDE=4
readonly ESPERA_DA_REDE=10

readonly HORARIO="*-*-* 08:00:00"
readonly DIA=86400
readonly PRAZO=$((21 * DIA))
readonly NOVA_O_BASTANTE=$((2 * DIA))

# Os intervalos como [a-z] valem só para as letras sem acento, e a ordem dos nomes é a das datas.
export LC_ALL=C
umask 077
# Os segredos moram nestas variáveis. Uma de mesmo nome, exportada por quem chama, os levaria ao ambiente dos outros programas.
unset resposta senha mestra passe grava le chave_do_b2 campo sinal sinal_copia sinal_busca

falhar() {
  echo "$1" >&2
  exit 1
}

# O que some em qualquer saída: um arquivo pela metade e a tela sem mostrar o que se digita.
pela_metade="" tela=""
# shellcheck disable=SC2329 # quem a chama é o trap
arrumar() {
  [[ -z "$pela_metade" ]] || rm -f -- "$pela_metade"
  [[ -z "$tela" ]] || stty "$tela" 2> /dev/null || true
}
trap arrumar EXIT
trap 'exit 1' INT TERM HUP

precisar_de() { # programas
  local programa
  for programa in "$@"; do
    type -P "$programa" > /dev/null || falhar "Falta o programa $programa. Instale com: sudo apt install age curl jq"
  done
}

# ---- a pessoa e a senha

perguntar() { # pergunta; a resposta fica em $resposta
  read -rp "$1" resposta || falhar $'\nParei: ninguém respondeu.'
}

# Nada aparece enquanto a pessoa digita. Os espaços da ponta contam: numa senha, eles são dela.
perguntar_segredo() { # pergunta; a resposta fica em $resposta
  tela="$(stty -g 2> /dev/null)" || true
  IFS= read -rsp "$1" resposta || falhar $'\nParei: ninguém respondeu.'
  tela=""
  echo >&2
}

# Roda um comando em que o age pede a senha. Ele só a lê de um terminal e, se ela vier vazia, inventa uma e a mostra. Por isso quem
# pergunta é este programa, e o script faz o papel do terminal. A senha vai pela entrada, e os caminhos, pelo ambiente. O que o
# comando mostra se perde, porque a senha pode estar no meio.
com_senha() { # comando, a senha uma vez para cada pergunta do age
  printf '%s\n' "${@:2}" | SHELL="$BASH" script -qec "set -o pipefail; $1" /dev/null > /dev/null 2>&1
}

# A linha pública da chave deste arquivo. Só sai com a senha certa: é a prova de que o arquivo abre.
ler_publica() { # arquivo; a linha fica em $publica
  publica="$(CHAVE="$1" com_senha 'age -d "$CHAVE" | age-keygen -y >&3' "$senha" 3>&1)" &&
    [[ "$publica" =~ ^age1[0-9a-z]{58}$ ]]
}

# ---- o B2

# Por que a conversa com o B2 não deu certo: "fora" passa sozinho, e amanhã se tenta de novo; "busca" precisa da pessoa.
erro=""
desistir() { # fora ou busca, e o que houve
  erro="$1"
  echo "$2" >&2
  return 1
}

# Uma conversa com o B2. O segredo vai pela entrada do curl, porque a lista de processos mostra os argumentos.
conversar() { # a linha secreta, argumentos do curl; o que não vai para um arquivo fica em $resposta
  local codigo vez situacao motivo
  for ((vez = 1; vez <= VEZES_SEM_REDE; vez++)); do
    codigo=0
    resposta="$(printf '%s\n' "$1" | curl -q --config - --silent --globoff --connect-timeout "$ESPERA_RESPOSTA" \
      --write-out '\n%{http_code}' "${@:2}")" || codigo=$?
    # 6 é o nome que não se acha: o computador está sem rede.
    if ((codigo != 6 || vez == VEZES_SEM_REDE)); then break; fi
    sleep "$ESPERA_DA_REDE"
  done
  situacao="${resposta##*$'\n'}"
  resposta="${resposta%$'\n'*}"

  # 23 é o curl sem conseguir gravar.
  if ((codigo == 23)); then
    desistir busca "Não consegui gravar em $pasta. Há espaço no disco?"
  elif ((codigo != 0)); then
    desistir fora "Não consegui falar com o B2, ou a conversa parou no meio (curl $codigo)."
  elif [[ "$situacao" == @(408|429|5??) ]]; then
    desistir fora "O B2 não está atendendo agora (resposta $situacao)."
  elif [[ "$situacao" != 200 ]]; then
    # Num download, a recusa foi para o arquivo.
    [[ -n "$resposta" || ! -s "$pela_metade" ]] || resposta="$(head -c 2000 -- "$pela_metade" | tr -d '\0')"
    motivo="$(printf '%s' "$resposta" | jq -r '.code | strings' 2> /dev/null)" || true
    [[ "$motivo" =~ ^[a-z0-9_]+$ ]] || motivo="sem motivo"
    desistir busca "O B2 recusou a chave ou o pedido (resposta $situacao, $motivo)."
  fi
}

# Um pedido à API, já com a autorização. O corpo não tem segredo.
pedir() { # operação, corpo
  conversar "header = \"Authorization: $passe\"" --max-time "$ESPERA_RESPOSTA" --data "$2" "$api/b2api/v4/$1"
}

# Um campo da resposta, inteiro no formato esperado. Ele fica em $campo.
ler_campo() { # filtro do jq, formato
  campo="$(printf '%s' "$resposta" | jq -er "$1" 2> /dev/null)" && [[ "$campo" =~ ^($2)$ ]] ||
    desistir busca "Não entendi a resposta do B2."
}

# Um endereço, no mesmo protocolo do B2: de verdade, só https.
readonly ENDERECO="${B2%%:*}://[A-Za-z0-9.-]+(:[0-9]+)?(/[A-Za-z0-9._~/-]*)?"

entrar_no_b2() { # código da chave, chave
  conversar "user = \"$1:$2\"" --max-time "$ESPERA_RESPOSTA" "$B2/b2api/v4/b2_authorize_account" || return
  ler_campo .accountId '[A-Za-z0-9]+' || return
  conta="$campo"
  ler_campo .apiInfo.storageApi.apiUrl "$ENDERECO" || return
  api="$campo"
  ler_campo .apiInfo.storageApi.downloadUrl "$ENDERECO" || return
  entrega="$campo"
  ler_campo .authorizationToken '[A-Za-z0-9_=+/.-]+' || return
  passe="$campo"
}

# ---- instalar

instalar() { # segunda via, ou nada
  local segunda_via="$1" mestra_id mestra sinal_busca sinal_copia
  if [[ -e "$configuracao" ]]; then
    echo "As cópias já estão ligadas neste computador. Não mudei nada."
    return
  fi
  systemctl --user show-environment > /dev/null 2>&1 ||
    falhar "O relógio deste computador não respondeu. Rode este comando na sua conta, sem sudo e sem trocar de usuário. Nada mudou."
  [[ -z "$segunda_via" || (-f "$segunda_via" && -r "$segunda_via") ]] || falhar "Não consegui ler $segunda_via. Nada mudou."
  [[ -z "$segunda_via" || ! -e "$chave" ]] || cmp -s -- "$segunda_via" "$chave" ||
    falhar "Já existe outra chave em $chave. Não mexi em nada."

  echo "No site do B2, abra Application Keys e crie a chave mestra (Master Application Key). Ela não fica guardada aqui."
  perguntar "keyID: "
  mestra_id="$resposta"
  perguntar_segredo "applicationKey da chave mestra (não aparece): "
  mestra="${resposta//[[:space:]]/}"
  [[ "$mestra_id" =~ ^[A-Za-z0-9]+$ && "$mestra" =~ ^[A-Za-z0-9/+=_-]+$ ]] || falhar "Isso não é a chave mestra do B2. Nada mudou."
  entrar_no_b2 "$mestra_id" "$mestra" || falhar "Não entrei no B2 com essa chave mestra. Nada mudou."
  unset mestra

  echo "No Healthchecks.io, copie o endereço de cada verificação. Nenhum dos dois aparece aqui."
  perguntar_segredo "Endereço do sinal da cópia, que vai para o servidor: "
  sinal_copia="${resposta//[[:space:]]/}"
  perguntar_segredo "Endereço do sinal da busca, que fica neste computador: "
  sinal_busca="${resposta//[[:space:]]/}"
  sinal_copia="${sinal_copia%/}" sinal_busca="${sinal_busca%/}"
  [[ "$sinal_copia" =~ ^$ENDERECO$ && "$sinal_busca" =~ ^$ENDERECO$ && "$sinal_copia" != "$sinal_busca" ]] ||
    falhar "São dois endereços diferentes, e cada um começa com ${B2%%:*}://. Nada mudou."

  preparar_chave "$segunda_via"
  criar_no_b2 "$segunda_via"
  guardar "$sinal_copia" "$sinal_busca"
  echo
  echo "Pronto: as cópias estão ligadas neste computador. A busca roda todo dia às 8 horas ou, se ele estiver desligado, quando ligar."
  echo
  echo "Falta você fazer três coisas:"
  echo "1. Guardar no cofre de senhas a segunda via: a senha e, como anexo, este arquivo:"
  echo "   $chave"
  echo "2. Levar para o .env do servidor as cinco linhas deste arquivo e, depois, apagar o arquivo:"
  echo "   $para_o_servidor"
  echo "3. Trocar a chave mestra por outra, no site do B2: a que você digitou aqui deixa de valer."
}

# Põe no lugar a chave que abre as cópias e lê a linha pública dela. No disco, ela só existe cifrada com a senha.
preparar_chave() { # segunda via, ou nada
  local origem="$1"
  [[ -n "$origem" || ! -e "$chave" ]] || origem="$chave"
  pela_metade="$(mktemp "$guardados/.chave-XXXXXX")"
  if [[ -n "$origem" ]]; then
    [[ "$origem" != "$chave" ]] || echo "A chave que abre as cópias já está em $chave. Vou usar essa mesma."
    cat -- "$origem" > "$pela_metade"
    perguntar_segredo "Senha desta chave: "
    senha="$resposta"
    ler_publica "$pela_metade" || falhar "Não abri essa chave: a senha está errada, ou o arquivo não é ela. Nada mudou no B2."
  else
    echo "Crie uma senha só para as cópias, com 4 palavras ou mais. Sem ela, ninguém abre uma cópia, nem você."
    perguntar_segredo "Senha nova: "
    senha="$resposta"
    [[ "$senha" == *[![:space:]]* ]] || falhar "A senha não pode ficar vazia. Nada mudou."
    perguntar_segredo "A mesma senha, de novo: "
    [[ "$resposta" == "$senha" ]] || falhar "As duas senhas não são iguais. Nada mudou."
    { CHAVE="$pela_metade" com_senha 'age-keygen | age -p -a > "$CHAVE"' "$senha" "$senha" && ler_publica "$pela_metade"; } ||
      falhar "A chave não foi criada. Nada mudou."
  fi
  unset senha resposta
  sync -- "$pela_metade"
  mv -fT -- "$pela_metade" "$chave"
  pela_metade=""
}

# O balde com a trava e a limpeza, e uma chave nova para cada lado. Rodar de novo, depois de uma falha no meio, acha o mesmo balde:
# o nome dele sai da linha pública.
criar_no_b2() { # segunda via, ou nada
  local regras
  echo "Preparando o B2."
  balde_nome="$(printf '%s' "$publica" | sha256sum)"
  balde_nome="juker-copias-${balde_nome:0:24}"
  pedir b2_list_buckets "$(jq -nc --arg conta "$conta" --arg nome "$balde_nome" '{accountId: $conta, bucketName: $nome}')" || parar_no_b2
  if printf '%s' "$resposta" | jq -e '.buckets == []' > /dev/null 2>&1; then
    [[ -z "$1" ]] || falhar "Esta conta do B2 não tem o balde das cópias desta chave. A chave mestra é da conta certa? Nada mudou no B2."
    pedir b2_create_bucket "$(jq -nc --arg conta "$conta" --arg nome "$balde_nome" \
      '{accountId: $conta, bucketName: $nome, bucketType: "allPrivate", fileLockEnabled: true}')" || parar_no_b2
    ler_campo .bucketId '[A-Za-z0-9]+' || parar_no_b2
  else
    ler_campo '.buckets[0].bucketId' '[A-Za-z0-9]+' || parar_no_b2
  fi
  balde="$campo"

  # A limpeza esconde com 21 dias e apaga 1 dia depois. A trava é a que ninguém encurta: só fechar a conta acaba com ela.
  regras='{bucketType: "allPrivate", defaultRetention: {mode: "compliance", period: {duration: 14, unit: "days"}},
    lifecycleRules: [{fileNamePrefix: "", daysFromUploadingToHiding: 21, daysFromHidingToDeleting: 1}]}'
  pedir b2_update_bucket "$(jq -nc --arg conta "$conta" --arg balde "$balde" \
    "{accountId: \$conta, bucketId: \$balde} + $regras")" || parar_no_b2
  printf '%s' "$resposta" | jq -e "$regras as \$certo | .bucketType == \$certo.bucketType and .fileLockConfiguration.value.isFileLockEnabled
    and .fileLockConfiguration.value.defaultRetention == \$certo.defaultRetention and (.lifecycleRules | length) == 1
    and (.lifecycleRules[0] | .fileNamePrefix == \"\" and .daysFromUploadingToHiding == 21 and .daysFromHidingToDeleting == 1)" \
    > /dev/null 2>&1 || falhar "O B2 não guardou a trava e a limpeza do balde. Rode de novo."

  criar_chave_do_b2 juker-copias-grava '["writeFiles"]'
  grava_id="$chave_id" grava="$chave_do_b2"
  criar_chave_do_b2 juker-copias-le '["listFiles", "readFiles"]'
  le_id="$chave_id" le="$chave_do_b2"
}

criar_chave_do_b2() { # nome, poderes; o resultado fica em $chave_id e $chave_do_b2
  pedir b2_create_key "$(jq -nc --arg conta "$conta" --arg nome "$1" --argjson poderes "$2" --arg balde "$balde" \
    '{accountId: $conta, keyName: $nome, capabilities: $poderes, bucketIds: [$balde]}')" || parar_no_b2
  ler_campo .applicationKeyId '[A-Za-z0-9]+' || parar_no_b2
  chave_id="$campo"
  ler_campo .applicationKey '[A-Za-z0-9/+=_-]+' || parar_no_b2
  chave_do_b2="$campo"
}

parar_no_b2() {
  falhar "Parei no meio. Espere um pouco e rode o instalar de novo: ele continua daqui."
}

# Toda outra chave que só alcança este balde: as do computador de antes e as de uma instalação que parou no meio.
apagar_chaves_antigas() {
  local antigas id
  # 10.000 é o máximo de uma resposta, e uma conta destas tem meia dúzia.
  pedir b2_list_keys "$(jq -nc --arg conta "$conta" '{accountId: $conta, maxKeyCount: 10000}')" || parar_no_b2
  antigas="$(printf '%s' "$resposta" | jq -r --arg balde "$balde" --arg grava "$grava_id" --arg le "$le_id" \
    '.keys[] | select(.bucketIds == [$balde]) | .applicationKeyId | select(. != $grava and . != $le)')" || parar_no_b2
  while read -r id; do
    [[ -z "$id" ]] || pedir b2_delete_key "$(jq -nc --arg id "$id" '{applicationKeyId: $id}')" || parar_no_b2
  done <<< "$antigas"
}

# A configuração entra por último, porque é ela que diz que a instalação terminou.
guardar() { # sinal da cópia, sinal da busca
  local programa relogios="$HOME/.config/systemd/user"
  {
    printf 'COPIA_CHAVE_PUBLICA=%s\n' "$publica"
    printf 'COPIA_B2_BALDE=%s\n' "$balde_nome"
    printf 'COPIA_B2_CHAVE_ID=%s\n' "$grava_id"
    printf 'COPIA_B2_CHAVE=%s\n' "$grava"
    printf 'COPIA_SINAL_URL=%s\n' "$1"
  } > "$para_o_servidor"
  apagar_chaves_antigas

  # O caminho vai entre aspas, e o systemd lê de outro jeito estes quatro caracteres. Quem o recebe é o bash: no lugar do programa, o
  # systemd recusaria uma pasta com apóstrofo no nome.
  programa="$(readlink -f -- "${BASH_SOURCE[0]}")"
  programa="${programa//\\/\\\\}"
  programa="${programa//\"/\\\"}"
  programa="${programa//%/%%}"
  programa="${programa//\$/\$\$}"
  mkdir -p -- "$relogios"
  printf '%s\n' "[Unit]" "Description=Busca das cópias do Juker" "" "[Service]" "Type=oneshot" "ExecStart=/bin/bash \"$programa\" buscar" \
    > "$relogios/juker-copias.service"
  printf '%s\n' "[Unit]" "Description=Busca das cópias do Juker, todo dia" "" "[Timer]" "OnCalendar=$HORARIO" "Persistent=true" "" \
    "[Install]" "WantedBy=timers.target" > "$relogios/juker-copias.timer"
  # O "enable --now" diz que deu certo mesmo quando o relógio não liga.
  { systemctl --user daemon-reload && systemctl --user enable --quiet juker-copias.timer && systemctl --user start juker-copias.timer; } ||
    falhar "O relógio da busca não ligou. Rode o instalar de novo."

  pela_metade="$(mktemp "$guardados/.configuracao-XXXXXX")"
  printf 'balde=%s\nchave_id=%s\nchave=%s\nsinal=%s\n' "$balde" "$le_id" "$le" "$2" > "$pela_metade"
  sync -- "$pela_metade"
  mv -fT -- "$pela_metade" "$configuracao"
  pela_metade=""
}

# ---- buscar

# A hora em que a cópia foi feita, pelo nome, que o servidor escreve na hora de São Paulo. Recusa todo nome fora do formato inteiro
# ou com data impossível: só o que passa daqui vira arquivo.
ler_nome() { # nome; a hora fica em $feita
  [[ "$1" =~ ^juker-([0-9]{4}-[0-9]{2}-[0-9]{2})-([0-9]{2})([0-9]{2})-[0-9a-f]{64}\.dump\.age$ ]] &&
    feita="$(TZ=America/Sao_Paulo date -d "${BASH_REMATCH[1]} ${BASH_REMATCH[2]}:${BASH_REMATCH[3]}" +%s 2> /dev/null)"
}

# O nome de uma cópia termina com o SHA-256 dos bytes dela.
esta_inteira() { # arquivo, nome
  local soma
  soma="$(sha256sum < "$1")" && [[ "$2" == *"-${soma%% *}.dump.age" ]]
}

# A cópia mais nova daqui, sem contar as que se estragaram no disco: o nome em $mais_nova e a idade em $idade. Sem nenhuma, o nome
# fica vazio.
achar_mais_nova() {
  local arquivos feita nome i
  arquivos=("$pasta"/juker-*.dump.age)
  for ((i = ${#arquivos[@]} - 1; i >= 0; i--)); do
    nome="${arquivos[i]##*/}"
    if ler_nome "$nome" && esta_inteira "${arquivos[i]}" "$nome"; then
      mais_nova="$nome" idade=$((agora - feita))
      return
    fi
  done
  mais_nova="" idade=0
}

recusar() { # nome, motivo. O nome veio de fora: o %q não deixa nada nele mexer com a tela.
  recusada=sim
  printf 'Recusei %q: %s.\n' "$1" "$2" >&2
}

# Todas as versões guardadas, também as escondidas: a hora do envio, que é o B2 quem marca, o código e o nome, da cópia mais nova para
# a mais antiga. O @tsv troca quebra de linha, tab e barra invertida por letras, e nome assim já não passa no ler_nome.
listar() {
  local corpo pagina
  versoes=""
  corpo="$(jq -nc --arg balde "$balde" '{bucketId: $balde, maxFileCount: 1000}')"
  while [[ -n "$corpo" ]]; do
    pedir b2_list_file_versions "$corpo" || return
    pagina="$(printf '%s' "$resposta" | jq -r '.files[] | select(.action == "upload") |
      [.uploadTimestamp, .fileId, .fileName] | @tsv' 2> /dev/null)" &&
      corpo="$(printf '%s' "$resposta" | jq -c --arg balde "$balde" 'select(.nextFileName) | {bucketId: $balde, maxFileCount: 1000,
        startFileName: .nextFileName, startFileId: .nextFileId} | with_entries(select(.value))' 2> /dev/null)" ||
      desistir busca "Não entendi a lista do B2." || return
    versoes+="$pagina"$'\n'
  done
  versoes="$(printf '%s' "$versoes" | sort -s -r -t $'\t' -k3,3)"
}

# Traz uma versão. Ela chega com outro nome e só ganha o dela depois de conferida.
baixar() { # código, nome
  pela_metade="$(mktemp "$pasta/.incompleta-XXXXXX")" || desistir busca "Não consegui gravar em $pasta." || return
  conversar "header = \"Authorization: $passe\"" --speed-limit 1 --speed-time "$ESPERA_PARADA" --output "$pela_metade" \
    "$entrega/b2api/v4/b2_download_file_by_id?fileId=$1" || return
  if esta_inteira "$pela_metade" "$2"; then
    { sync -- "$pela_metade" && mv -fT -- "$pela_metade" "$pasta/$2"; } || desistir busca "Não consegui gravar em $pasta." || return
    echo "Chegou $2."
  else
    recusar "$2" "os bytes não são os do nome"
    rm -f -- "$pela_metade"
  fi
  pela_metade=""
}

# Traz as que faltam e as que se estragaram aqui, da mais nova para a mais antiga. Para no primeiro erro.
trazer() {
  local enviada id nome distancia feita
  { mkdir -p -- "$pasta" && chmod 700 -- "$pasta" && rm -f -- "$pasta"/.incompleta-*; } ||
    desistir busca "Não consegui gravar em $pasta." || return
  entrar_no_b2 "$le_id" "$le" || return
  listar || return

  while IFS=$'\t' read -r enviada id nome; do
    [[ -n "$enviada" ]] || continue
    [[ "$enviada" =~ ^[0-9]{1,15}$ && "$id" =~ ^[A-Za-z0-9_-]+$ ]] || desistir busca "Não entendi a lista do B2." || return
    if ! ler_nome "$nome"; then
      recusar "$nome" "o nome não é de uma cópia"
      continue
    fi
    if [[ -e "$pasta/$nome" ]] && esta_inteira "$pasta/$nome" "$nome"; then continue; fi
    distancia=$((feita - enviada / 1000))
    if ((distancia > DIA || distancia < -DIA)); then
      recusar "$nome" "a data do nome está longe da data do envio"
      continue
    fi
    # Uma que já passou do prazo só interessa se aqui não houver outra mais nova: senão, ela iria e voltaria todo dia.
    if ((agora - feita > PRAZO)); then
      achar_mais_nova
      [[ ! "$nome" < "$mais_nova" ]] || continue
    fi
    baixar "$id" "$nome" || return
  done <<< "$versoes"
}

# Apaga daqui as de mais de 21 dias, menos a mais nova que está inteira. Não depende do B2, porque o aviso de privacidade promete o
# prazo. Sem nenhuma inteira, não apaga: pode ser o disco que não deixa ler.
limpar() {
  local arquivo nome feita
  [[ -n "$mais_nova" ]] || return 0
  for arquivo in "$pasta"/juker-*.dump.age; do
    nome="${arquivo##*/}"
    if [[ "$nome" != "$mais_nova" ]] && ler_nome "$nome" && ((agora - feita > PRAZO)); then
      rm -f -- "$arquivo" || desistir busca "Não consegui apagar $arquivo." || true
    fi
  done
}

# O sinal bom vai vazio; o de falha leva só o nome do passo. O endereço é segredo, e por isso o erro do curl não aparece. Falha só
# quando alguém apagou a verificação no site, que a pessoa precisa consertar: o Healthchecks.io também responde 200, e só o texto diz.
avisar() { # nome do passo, ou nada
  local dito
  # Só o começo da resposta, que não vai para a tela. O resto é lido e jogado fora, para o curl não acusar um erro.
  if ! dito="$(printf 'url = "%s"\n' "$sinal${1:+/fail}" |
    curl -q --config - --silent --fail --globoff --max-time 20 --retry 2 --data-raw "${1:-}" 2> /dev/null |
    { head -c 100 | tr -d '\0\r\n'; cat > /dev/null; })"; then
    echo "O sinal não chegou ao serviço de avisos." >&2
  elif [[ "$dito" == "OK (not found)" ]]; then
    echo "O endereço do sinal da busca não existe mais no Healthchecks.io, e nenhum aviso chega." \
      "O que fazer está em \"Cópias e restauração\", no docs/operations.md." >&2
    return 1
  fi
}

ler_configuracao() {
  [[ -f "$configuracao" ]] || falhar "As cópias não estão ligadas neste computador. Rode: ./servidor/buscar-copias.sh instalar"
  balde="$(sed -n 's/^balde=//p' "$configuracao")"
  le_id="$(sed -n 's/^chave_id=//p' "$configuracao")"
  le="$(sed -n 's/^chave=//p' "$configuracao")"
  sinal="$(sed -n 's/^sinal=//p' "$configuracao")"
  [[ "$balde" =~ ^[A-Za-z0-9]+$ && "$le_id" =~ ^[A-Za-z0-9]+$ && "$le" =~ ^[A-Za-z0-9/+=_-]+$ && "$sinal" =~ ^$ENDERECO$ ]] ||
    falhar "O arquivo $configuracao está estragado. Apague-o e rode: ./servidor/buscar-copias.sh instalar"
}

buscar() {
  local recusada="" passo="" sem_sinal=""
  ler_configuracao
  printf -v agora '%(%s)T' -1
  trazer || true
  # Nesta ordem: a que acabou de chegar já conta como a mais nova.
  achar_mais_nova
  limpar

  # O motivo que diz o que consertar vem primeiro. Com o B2 fora, só avisa se a mais nova daqui já estiver velha.
  if [[ "$erro" == busca ]]; then
    passo=busca
  elif [[ -z "$erro" && -n "$recusada" ]]; then
    passo=recusada
  elif [[ -z "$mais_nova" ]] || ((idade > NOVA_O_BASTANTE)); then
    passo=velha
    echo "Aqui não há cópia inteira de até 2 dias. A mais nova: ${mais_nova:-nenhuma}." >&2
  elif [[ -n "$erro" ]]; then
    falhar "Não trouxe tudo. Amanhã a busca tenta de novo."
  fi
  avisar "$passo" || sem_sinal=sim
  [[ -z "$passo" ]] || falhar "A busca não terminou bem. O que fazer está em \"Cópias e restauração\", no docs/operations.md: $passo."
  [[ -z "$sem_sinal" ]] || falhar "As cópias estão aqui, e a mais nova é $mais_nova. Falta consertar o sinal."
  echo "Tudo certo. A mais nova é $mais_nova."
}

# ---- abrir

abrir() { # cópia, arquivo
  local copia="$1" destino="$2"
  [[ -f "$chave" ]] || falhar "Falta a chave que abre as cópias. Ponha a segunda via aqui com: ./servidor/buscar-copias.sh instalar <segunda via>"
  [[ -f "$copia" && -r "$copia" ]] || falhar "Não consegui ler $copia."
  [[ ! -e "$destino" && ! -L "$destino" ]] || falhar "$destino já existe. Escolha outro nome."
  perguntar_segredo "Senha das cópias: "
  senha="$resposta"
  ler_publica "$chave" || falhar "Senha errada."

  # Sem trocar o que já existe, nem se aparecer agora. O nome é o que a pessoa deu: se a luz acabar no meio, ela vê o que sobrou.
  (set -o noclobber && : > "$destino") 2> /dev/null || falhar "Não consegui criar $destino."
  pela_metade="$destino"
  CHAVE="$chave" COPIA="$copia" DESTINO="$destino" com_senha 'age -d -i "$CHAVE" < "$COPIA" > "$DESTINO"' "$senha" ||
    falhar "Não abri $copia: ela não está inteira, é de outra chave, ou falta espaço no disco."
  pela_metade=""
  echo "Pronto: $destino. Ele está aberto e tem os dados do bar. Apague-o assim que terminar, com rm."
}

# ---- começo

principal() {
  local comando="${1:-}"
  case "$comando $#" in
    "instalar 1" | "buscar 1") ;;
    "instalar 2" | "abrir 3") [[ -n "$2" && -n "${3-sem}" ]] || comando="" ;;
    *) comando="" ;;
  esac
  [[ -n "$comando" ]] ||
    falhar "Uso: ./servidor/buscar-copias.sh instalar [segunda via] | buscar | abrir <cópia> <arquivo.dump>"
  [[ "${HOME:-}" == /* && -d "$HOME" ]] || falhar "Não achei a sua pasta pessoal."
  precisar_de curl jq age age-keygen script

  pasta="$HOME/juker-copias"
  guardados="$HOME/.config/juker-copias"
  chave="$guardados/chave-das-copias.age"
  configuracao="$guardados/configuracao"
  para_o_servidor="$guardados/para-o-servidor.env"
  if [[ "$comando" == abrir ]]; then
    abrir "$2" "$3"
    return
  fi

  # Um instalar ou um buscar por vez. A reserva é da pasta e acaba com o programa, até quando ele morre.
  mkdir -p -- "$guardados"
  chmod 700 -- "$guardados"
  exec 9< "$guardados"
  flock -n 9 || falhar "Este programa já está rodando em outra janela, ou o relógio o chamou. Espere ele terminar."
  if [[ "$comando" == instalar ]]; then instalar "${2:-}"; else buscar; fi
}

# Num bloco só: o bash o lê inteiro antes de começar, e um git pull no meio não muda o que já está rodando.
{ principal "$@"; exit; }
