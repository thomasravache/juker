#!/usr/bin/env bash
# Roda no servidor toda madrugada, pelo juker-copia.timer: copia o banco, prova que a cópia abre, cifra, envia ao Backblaze B2 e dá o
# sinal. Sem as linhas do envio no .env, copia, prova e diz quais faltam.
#
# Se um passo falha, sai um aviso só: em COPIA_SINAL_URL, com o nome do passo, ou, sem ele, em JUKER_ALERTS_URL.
set -euo pipefail
export LC_ALL=C
unset COMPOSE_FILE
umask 077

# Nada troca estes valores: nem opção, nem variável, nem arquivo. Os tempos são em segundos: o prazo inteiro do envio, o intervalo entre
# uma tentativa e outra, quanto uma chamada pode ficar parada, e quanto esperar por um Postgres que está ligando.
B2=https://api.backblazeb2.com
ESPERA=1800
INTERVALO=60
SEM_RESPOSTA=60
ESPERA_BANCO=180

# O nome é fixo, e a pasta também: a vez seguinte acha e apaga o que uma queda deixou.
prova=juker-prova
enviando=copias/.enviando

falhar() {
  echo "$1" >&2 || true
  exit 1
}

# Vale a última linha com esse nome. Vazia é o mesmo que nenhuma.
do_env() { sed -n "s/^$1=//p" .env 2> /dev/null | tail -n 1 | tr -d "\"' \r" || true; }

# --- O aviso e a limpeza ---

# O endereço é segredo: vai pela entrada, porque a lista de processos mostra os argumentos, e o erro do curl, que o repetiria, não é
# mostrado.
chamar() { # endereço, opções do curl
  printf 'url = "%s"\n' "${1//\\/\\\\}" |
    curl --disable --config - --silent --fail --globoff --max-time 10 "${@:2}" 2> /dev/null
}

# Para uma verificação que alguém apagou no site, o Healthchecks.io também responde 200, e só o texto diz que ninguém foi avisado.
# Saída: 0 = chegou | 1 = não chegou | 2 = o endereço não existe
dar_sinal() { # endereço, opções do curl
  local dito
  # Só o começo da resposta, que não vai para a tela. O resto é lido e jogado fora, para o curl não acusar um erro.
  dito="$(chamar "$@" --retry 3 | { head -c 100 | tr -d '\0\r\n'; cat > /dev/null; })" || return 1
  [[ "$dito" == "OK (not found)" ]] || return 0
  echo "O endereço que está em COPIA_SINAL_URL não existe mais no Healthchecks.io, e o sinal não avisa ninguém." >&2 || true
  return 2
}

# shellcheck disable=SC2329 # quem a chama é o ao_sair
avisar() {
  local codigo=0
  if [[ -n "$sinal" ]]; then
    dar_sinal "${sinal%/}/fail" --data "$passo" || codigo=$?
    # Com um endereço que não existe, o sinal não está ligado: vale o de antes.
    [[ "$codigo" -eq 2 ]] || return "$codigo"
  fi
  [[ -z "$avisos" ]] ||
    chamar "$avisos" --output /dev/null --header 'Content-Type: application/json' \
      --data '{ "text": "A cópia de segurança do Juker falhou." }'
}

limpar() {
  # Com o -v vão junto os dados dele: a imagem do Postgres os põe num volume sem nome.
  docker rm -fv "$prova" > /dev/null 2>&1 || true
  rm -rf -- "$enviando" || true
}

# shellcheck disable=SC2329 # quem a chama é o trap
ao_sair() {
  local codigo=$?
  trap '' INT TERM HUP PIPE
  limpar
  [[ "$codigo" -eq 0 || -z "$passo" ]] || avisar || echo "O aviso da falha não chegou ao destino." >&2 || true
  exit "$codigo"
}

# --- 1. copia ---

banco_no_ar() { docker compose ps -q postgres; }

banco_ligando() {
  [[ "$(docker inspect --format '{{.State.Health.Status}}' "$(banco_no_ar 2> /dev/null)" 2> /dev/null)" == starting ]]
}

copiar() {
  local fim=$((SECONDS + ESPERA_BANCO)) saida
  # Se o servidor estava desligado às 04:30, isto roda assim que ele liga, antes de o banco atender.
  while banco_ligando && ((SECONDS < fim)); do sleep 1; done
  saida="$(./copia.sh)"
  echo "$saida"
  copia="${saida##*Cópia pronta: }"
}

# --- 2. prova ---

# O que a cópia precisa ter igual ao banco no ar: o número de bares e de pessoas da equipe, e cada migration de cada módulo.
resumo() { # contêiner
  docker exec -i "$1" psql -X -q -A -t -v ON_ERROR_STOP=1 -U juker -d juker << 'FIM'
select 'bares ' || count(*) from venues.venues;
select 'equipe ' || count(*) from venues.staff;
select format('select %L || "MigrationId" from %I."__EFMigrationsHistory" order by "MigrationId"', schemaname || ' ', schemaname)
  from pg_tables where tablename = '__EFMigrationsHistory' order by schemaname \gexec
FIM
}

provar() {
  local original esperado imagem erro fim=$((SECONDS + ESPERA_BANCO))
  # Logo depois da cópia: a trava da pasta já está livre, e uma publicação pode mudar o banco no ar enquanto a prova corre.
  original="$(banco_no_ar)"
  esperado="$(resumo "$original")" || falhar "Não consegui ler o banco no ar para comparar com a cópia."
  imagem="$(docker inspect --format '{{.Image}}' "$original")"

  # Fora do Compose, que numa publicação tira o que não conhece. Sem rede, ninguém chega nele: não precisa de senha.
  docker run --detach --name "$prova" --pull never --network none --memory 512m \
    --env POSTGRES_USER=juker --env POSTGRES_HOST_AUTH_METHOD=trust "$imagem" > /dev/null || falhar "O banco da prova não começou."
  # Sem o -h, ele responde durante a preparação, antes de o banco existir.
  until docker exec "$prova" pg_isready -q -h 127.0.0.1 -U juker 2> /dev/null; do
    ((SECONDS < fim)) || falhar "O banco da prova não ligou em $ESPERA_BANCO s."
    sleep 1
  done

  # Do erro, só a primeira linha: as outras podem trazer dados do bar.
  if ! erro="$(exec 8<&-; docker exec -i "$prova" pg_restore --exit-on-error -U juker -d juker < "$copia" 2>&1)"; then
    [[ ! "$erro" =~ pg_restore:\ error:\ [^$'\n']* ]] || echo "${BASH_REMATCH[0]}" >&2
    falhar "A cópia não abre: $copia"
  fi
  [[ "$(resumo "$prova")" == "$esperado" ]] ||
    falhar "A cópia abre, mas não tem as mesmas migrations, bares e pessoas da equipe que o banco no ar: $copia"
  # O envio pode levar meia hora, e a memória dele faz falta.
  limpar
  echo "Cópia provada: $copia"
}

# --- 3. cifra ---

cifrar() {
  local data codigo
  # Quem colar aqui a chave que abre as cópias não pode vê-la na tela nem na lista de processos.
  [[ "$chave_publica" =~ ^age1[0-9a-z]{58}$ ]] ||
    falhar "COPIA_CHAVE_PUBLICA não é uma chave pública, que é age1 e mais 58 letras e números."
  command -v age > /dev/null || falhar "Falta o programa age. Rode de novo o preparar-servidor.sh."
  # Sem o número que ela ganha quando há outra no mesmo minuto.
  [[ "$copia" =~ ^copias/(juker-[0-9]{4}-[0-9]{2}-[0-9]{2}-[0-9]{4})(-[0-9]+)?\.dump$ ]] || falhar "Não entendi o nome da cópia: $copia"
  data="${BASH_REMATCH[1]}"

  # Cifrar de novo daria outros bytes e outro nome: as tentativas de envio usam todas este arquivo.
  mkdir "$enviando"
  cifrada="$enviando/copia.age"
  age --encrypt --recipient "$chave_publica" --output "$cifrada" "$copia" || falhar "O age não cifrou a cópia."
  codigo="$(sha256sum < "$cifrada")"
  nome="$data-${codigo%% *}.dump.age"
}

# --- 4. envia ---

# Uma chamada ao B2, sem passar do prazo do envio. O que ele responde fica em resposta. O segredo vai pela entrada do curl.
pedir() { # endereço, a linha do curl com o segredo, outras opções
  local restam=$((prazo - SECONDS)) inteira=sim situacao motivo=""
  ((restam > 0)) || return 1
  resposta="$(exec 8<&-; printf 'url = "%s"\n%s\n' "$1" "$2" |
    curl --disable --config - --silent --globoff --proto "=${B2%%:*}" --connect-timeout "$SEM_RESPOSTA" \
      --speed-limit 1 --speed-time "$SEM_RESPOSTA" --max-time "$restam" --write-out '\n%{http_code}' "${@:3}" 2> /dev/null)" || inteira=""
  situacao="${resposta##*$'\n'}"
  resposta="${resposta%$'\n'*}"
  [[ -z "$inteira" || "$situacao" != 200 ]] || return 0

  if [[ -z "$inteira" ]]; then
    echo "O B2 não respondeu, ou a conexão caiu." >&2
  else
    [[ ! "$resposta" =~ \"code\"[[:space:]]*:[[:space:]]*\"([a-z0-9_]+)\" ]] || motivo=" ${BASH_REMATCH[1]}"
    echo "O B2 recusou: $situacao$motivo." >&2
  fi
  return 1
}

# O valor de um campo de texto do JSON, em valor. Com aspas, barra invertida ou espaço não serve: ele vai para a configuração do curl.
campo() { # nome, JSON
  local forma="\"$1\"[[:space:]]*:[[:space:]]*\"([^\"\\[:space:]]+)\""
  [[ "$2" =~ $forma ]] || { echo "Não entendi a resposta do B2: falta $1." >&2; return 1; }
  valor="${BASH_REMATCH[1]}"
}

# Sempre desde o começo: depois de uma recusa, o endereço de envio não vale mais, e o código de acesso pode ter vencido.
tentar_envio() { # SHA-1
  local api acesso
  pedir "$B2/b2api/v4/b2_authorize_account" "user = \"${chave_id//\\/\\\\}:${chave//\\/\\\\}\"" || return 1
  campo apiUrl "$resposta" || return 1
  api="$valor"
  campo authorizationToken "$resposta" || return 1
  acesso="$valor"
  # A chave que só grava não pode perguntar o código do balde, e ele vem aqui, ao lado do nome.
  [[ "$resposta" =~ \{([^{}]*\"name\"[[:space:]]*:[[:space:]]*\""$balde"\"[^{}]*)\} ]] ||
    { echo "A chave do B2 não é do balde que está em COPIA_B2_BALDE." >&2; return 1; }
  campo id "${BASH_REMATCH[1]}" || return 1

  pedir "$api/b2api/v4/b2_get_upload_url?bucketId=$valor" "header = \"Authorization: $acesso\"" || return 1
  campo authorizationToken "$resposta" || return 1
  acesso="$valor"
  campo uploadUrl "$resposta" || return 1
  pedir "$valor" "header = \"Authorization: $acesso\"" --request POST --upload-file "$cifrada" --header 'Expect:' \
    --header 'Content-Type: application/octet-stream' --header "X-Bz-File-Name: $nome" --header "X-Bz-Content-Sha1: $1"
}

enviar() {
  local prazo=$((SECONDS + ESPERA)) sha1 resposta valor
  sha1="$(sha1sum < "$cifrada")"
  until tentar_envio "${sha1%% *}"; do
    ((SECONDS + INTERVALO < prazo)) || falhar "A cópia não foi enviada. Ela continua no servidor: $copia"
    sleep "$INTERVALO" 8<&-
  done
  echo "Cópia enviada: $nome"
}

# --- Os passos, na ordem. O nome do que falha vai no aviso ---

passos() {
  local codigo=0
  limpar
  copiar
  passo=prova
  provar

  if [[ -n "$faltam" ]]; then
    echo "A cópia ficou só no servidor. Para ela sair daqui, falta no .env:$faltam"
    return
  fi

  passo=cifra
  cifrar
  passo=envia
  enviar

  # Ela já chegou: daqui em diante nada vira aviso de falha.
  trap '' INT TERM HUP PIPE
  passo=""
  [[ -n "$sinal" ]] || return 0
  dar_sinal "$sinal" || codigo=$?
  case "$codigo" in
    1) echo "A cópia foi enviada, mas o sinal não chegou ao destino." >&2 || true ;;
    # O systemd mostra a falha, e a pessoa conserta o endereço.
    2) exit 1 ;;
  esac
}

principal() {
  cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/.."
  passo=copia
  sinal="$(do_env COPIA_SINAL_URL)"
  avisos="$(do_env JUKER_ALERTS_URL)"
  chave_publica="$(do_env COPIA_CHAVE_PUBLICA)"
  balde="$(do_env COPIA_B2_BALDE)"
  chave_id="$(do_env COPIA_B2_CHAVE_ID)"
  chave="$(do_env COPIA_B2_CHAVE)"
  faltam=""
  [[ -n "$chave_publica" ]] || faltam+=" COPIA_CHAVE_PUBLICA"
  [[ -n "$balde" ]] || faltam+=" COPIA_B2_BALDE"
  [[ -n "$chave_id" ]] || faltam+=" COPIA_B2_CHAVE_ID"
  [[ -n "$chave" ]] || faltam+=" COPIA_B2_CHAVE"
  trap ao_sair EXIT
  trap 'exit 1' INT TERM HUP PIPE

  # Uma por vez, ou uma apagaria o banco da prova da outra. Não é a trava da pasta, que só o copia.sh segura. Os comandos demorados
  # fecham o descritor 8: um que sobrasse de uma cópia morta seguraria a trava da vez seguinte. Os curtos acabam nos 10 s da espera.
  mkdir -p copias
  exec 8< copias
  flock -w 10 8 || { trap - EXIT; falhar "Outra cópia diária está em andamento."; }
  passos
}

# Uma publicação pode trocar este arquivo enquanto ele roda: o bash só começa depois de ler tudo, e não volta a ele.
{
  principal
  exit
}
