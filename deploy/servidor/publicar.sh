#!/bin/bash -p
# Roda no computador de quem publica, instalado em nome do root: mostra o que mudou, confere tudo, assina a versão com a senha da
# pessoa, pede ao GitHub que a leve ao servidor e mostra a resposta dele (ADR-0028).
#
# Uso: publicar juker                       põe no ar o que está na main
#      publicar criar-chave [segunda via]   cria a chave da assinatura, ou põe aqui a segunda via, que está no cofre
#      publicar atualizar                   troca este programa pelo da última versão assinada
#
# Saída: 0 = no ar | 1 = nada foi publicado | 3 = não ficou pronta, e a de antes continua no ar | 4 = precisa de você
set -euo pipefail

# O que é fixo. Nenhuma variável, opção ou arquivo muda isto; os testes instalam uma cópia com outros valores.
readonly GITHUB=https://github.com
readonly REGISTRO=https://ghcr.io
readonly PROGRAMAS=/usr/bin:/bin
readonly INSTALADO=/usr/local/bin/publicar
readonly TEMPORARIOS=/tmp
# Em segundos: entre uma pergunta e outra ao GitHub, e a espera inteira pelo servidor.
readonly INTERVALO=5
readonly ESPERA=1200

# O app que traz este programa, e onde ele está no repositório.
readonly APP_DO_PROGRAMA=juker
readonly CAMINHO_DO_PROGRAMA=deploy/servidor/publicar.sh
# Os jobs do ci.yml que precisam estar verdes (docs/ci.md).
readonly CHECAGENS=(build lint unit integration architecture e2e security coverage sdd image)
readonly NUMERO='^v(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})$'
readonly NAO_SEI="Não sei o que aconteceu no servidor. Peça a situação."

falhar() {
  echo "$1" >&2
  exit 1
}

# ---- um lugar limpo para trabalhar

# Recomeça com o ambiente vazio: nenhum programa chamado daqui recebe variável ou função da pessoa. Da segunda vez, o ambiente já é
# este, e o programa segue. O "-p" da primeira linha faz o bash ignorar o BASH_ENV e as funções antes disto.
comecar_limpo() {
  local limpo=("HOME=${HOME:-}" LANG=C.UTF-8 "PATH=$PROGRAMAS") atual
  mapfile -d '' -t atual < /proc/self/environ
  [[ "${atual[*]}" == "${limpo[*]}" ]] || exec -c /usr/bin/env "${limpo[@]}" "$INSTALADO" "$@"
}

# A pasta temporária, que some no fim. Ela vira também a pasta pessoal dos programas: o git, o gh e o curl não leem a da pessoa.
preparar_pasta() {
  umask 077
  tela="$(stty -g)"
  pasta="$(mktemp -d "$TEMPORARIOS/publicar.XXXXXXXXXX")"
  trap arrumar EXIT
  trap interromper INT TERM HUP
  cd "$pasta"
  export HOME="$pasta" TMPDIR="$pasta" GIT_DIR="$pasta/codigo"
  export GIT_CONFIG_NOSYSTEM=1 GIT_CONFIG_GLOBAL=/dev/null GIT_ATTR_NOSYSTEM=1 GIT_NO_REPLACE_OBJECTS=1 GIT_TERMINAL_PROMPT=0
  export GH_PROMPT_DISABLED=1 GH_NO_UPDATE_NOTIFIER=1 GH_TELEMETRY=false NO_COLOR=1
}

# shellcheck disable=SC2329 # quem a chama é o trap
arrumar() {
  rm -rf -- "$pasta"
  # Um Ctrl+C na hora da senha deixaria o terminal sem mostrar o que se digita.
  stty "$tela" 2> /dev/null || true
}

pedido=""
# shellcheck disable=SC2329 # quem a chama é o trap
interromper() {
  trap '' INT TERM HUP
  if [[ -n "$pedido" ]]; then
    { echo && echo "Parei de esperar, mas o pedido está com o GitHub e continua. $NAO_SEI"; } 2> /dev/null || true
    exit 4
  fi
  { echo && echo "Parei. Nada foi publicado."; } 2> /dev/null || true
  exit 1
}

# Nada espera para sempre pela rede. Com --foreground, o Ctrl+C chega ao programa.
com_limite() { # segundos, comando
  timeout --foreground --kill-after=5 "$@"
}

# Texto que veio de fora, sem nada que mexa com o terminal: controles, direção da escrita, letras invisíveis e quebras de linha
# disfarçadas. Com um número, corta cada linha nesse tamanho.
limpar() {
  LIMITE="${1:-}" perl -ne '
    utf8::decode($_) or s/[^\x00-\x7f]/?/g;
    s/[^\P{C}\n]|[\x{2028}\x{2029}]//g;
    s/^(.{$ENV{LIMITE}}).+/$1.../ if $ENV{LIMITE};
    utf8::encode($_);
    print'
}

# O que o último programa reclamou, para a pessoa entender o motivo que vem depois.
mostrar_erro() {
  tail -n 3 "$pasta/erro" | limpar 300 | sed 's/^/  /' >&2
}

perguntar() { # pergunta; a resposta fica em $resposta
  read -r -p "$1" resposta || falhar $'\nNada foi publicado.'
}

# ---- a chave da assinatura

# Uma chave que abre sem senha assinaria para quem achasse o arquivo.
abre_sem_senha() { ssh-keygen -y -P "" -f "$1" > /dev/null 2>&1; }

criar_chave() { # segunda via, ou nada
  local publica
  [[ ! -e "$chave" ]] || falhar "Já existe uma chave em $chave. Não mexi nela."

  if [[ -n "$1" ]]; then
    cat -- "$1" > "$pasta/chave" 2> /dev/null || falhar "Não consegui ler $1."
    if ! abre_sem_senha "$pasta/chave"; then
      echo "Digite a senha desta chave. Nada aparece enquanto você digita."
      publica="$(ssh-keygen -y -f "$pasta/chave" 2> "$pasta/erro")" || falhar "Não abri essa chave: a senha está errada, ou o arquivo não é ela."
    fi
  else
    echo "Crie uma senha só para esta chave, com 4 palavras ou mais. Ela é digitada duas vezes, e nada aparece."
    ssh-keygen -q -t ed25519 -a 100 -C publicar -f "$pasta/chave" || falhar "A chave não foi criada."
    publica="$(< "$pasta/chave.pub")"
  fi
  ! abre_sem_senha "$pasta/chave" || falhar "Uma chave sem senha não serve: quem achasse o arquivo assinaria por você. Nenhuma chave foi guardada."
  [[ "$publica" =~ ^(ssh-ed25519\ [A-Za-z0-9+/=]+)( |$) ]] || falhar "Essa chave não é do tipo ed25519. Nenhuma chave foi guardada."

  publica="${BASH_REMATCH[1]} publicar"

  mkdir -p -- "$guardados"
  chmod 700 -- "$guardados"
  echo "$publica" > "$chave.pub"
  cat "$pasta/chave" > "$chave"
  echo "A chave está em $chave. Esta é a linha pública, que o preparar-servidor.sh pede:"
  echo "$publica"
}

# ---- o GitHub

# O repositório e a conta do app: pergunta na primeira vez e, depois, lê o arquivo como texto.
ler_configuracao() {
  local arquivo="$guardados/$app.conf" nome
  if [[ -e "$arquivo" ]]; then
    repositorio="$(sed -n 's/^repositorio=//p' "$arquivo")"
    conta="$(sed -n 's/^conta=//p' "$arquivo")"
  else
    perguntar "Repositório no GitHub (dono/nome): "
    repositorio="$resposta"
    perguntar "Conta do GitHub que publica: "
    conta="$resposta"
  fi
  [[ "$repositorio" =~ ^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9._-]+$ && "$conta" =~ ^[A-Za-z0-9][A-Za-z0-9_-]*$ ]] ||
    falhar "O repositório é dono/nome, e a conta é um nome só. Se eles vieram de $arquivo, apague-o e rode de novo."

  # A única vez em que o gh lê a pasta da pessoa: é lá que ele sabe das contas. O chaveiro do sistema, ele acha sozinho.
  passe="$(HOME="$casa" com_limite 60 gh auth token --hostname github.com --user "$conta" < /dev/null 2> "$pasta/erro")" ||
    { mostrar_erro && falhar "O gh não conhece a conta $conta. Entre com ela por gh auth login e rode de novo."; }

  [[ ! -e "$arquivo" ]] || return 0
  # O nome como o GitHub o escreve: o atestado diferencia maiúsculas.
  nome="$(consultar "repos/$repositorio" .full_name)"
  [[ -n "$nome" ]] || falhar "A conta $conta não acha o repositório $repositorio no GitHub."
  repositorio="$nome"
  printf 'repositorio=%s\nconta=%s\n' "$repositorio" "$conta" > "$arquivo"
}

# Uma pergunta à API do GitHub, com a conta do app. O que não existe volta vazio; outro erro para tudo.
consultar() { # caminho, filtro
  local saida
  if saida="$(GH_TOKEN="$passe" com_limite 60 gh api "$1" --jq "$2" < /dev/null 2> "$pasta/erro")"; then
    echo "$saida"
  elif ! grep -q "HTTP 404" "$pasta/erro"; then
    mostrar_erro
    falhar "Não consegui a resposta do GitHub. Nada foi publicado."
  fi
}

# Um clone novo, só com a main e as etiquetas, sem usar conta: o repositório é público.
baixar_codigo() {
  echo "Baixando o código de $repositorio."
  git init --quiet --bare --template= "$GIT_DIR"
  com_limite 300 git -c http.lowSpeedLimit=1000 -c http.lowSpeedTime=30 fetch --quiet --no-tags "$GITHUB/$repositorio.git" \
    "+refs/heads/main:refs/heads/main" "+refs/tags/*:refs/tags/*" < /dev/null 2> "$pasta/erro" ||
    { mostrar_erro && falhar "Não consegui baixar o código do GitHub. Nada foi publicado."; }
  commit="$(git rev-parse --verify --quiet "refs/heads/main^{commit}")" || falhar "O repositório do GitHub não tem a main."
}

# ---- as versões assinadas

git_assinado() {
  git -c gpg.format=ssh -c gpg.ssh.allowedSignersFile="$pasta/assinantes" -c user.name=publicar -c user.email=publicar@localhost \
    -c user.signingkey="$chave" "$@"
}

# A etiqueta vale? Ela foi assinada com esta chave, para este app, com este nome, e está na main. O nome de dentro conta: uma
# assinatura antiga, posta num nome novo, continua certa para o git.
vale() { # etiqueta
  local dentro
  dentro="$(git for-each-ref --format='%(objecttype)%0a%(tag)%0a%(contents:subject)' "refs/tags/$1")"
  [[ "$dentro" == "tag"$'\n'"$1"$'\n'"$app $1" ]] &&
    git_assinado verify-tag "refs/tags/$1" > /dev/null 2>&1 &&
    git merge-base --is-ancestor "refs/tags/$1^{commit}" "$commit" 2> /dev/null
}

# Acha a maior etiqueta que existe, para o número passar dela, e a última que vale, para comparar. Avisa de toda etiqueta que não
# vale, também abaixo da última: ninguém além da pessoa devia criar uma.
ler_versoes() {
  local etiqueta
  maior="" ultima=""
  echo "publicar namespaces=\"git\" $(cut -d ' ' -f 1,2 "$chave.pub")" > "$pasta/assinantes"
  git for-each-ref --sort=-version:refname --format='%(refname:strip=2)' refs/tags > "$pasta/etiquetas"
  while read -r etiqueta; do
    [[ "$etiqueta" =~ $NUMERO ]] || continue
    maior="${maior:-$etiqueta}"
    if vale "$etiqueta"; then
      ultima="${ultima:-$etiqueta}"
    else
      echo "Aviso: a etiqueta $etiqueta existe no GitHub, mas não tem a sua assinatura ou está fora da main. Ela não conta."
    fi
  done < "$pasta/etiquetas"
}

# Compara este programa com o da última versão assinada. Só avisa: quem troca é o "publicar atualizar".
conferir_programa() {
  if ! git cat-file blob "refs/tags/$ultima:$CAMINHO_DO_PROGRAMA" > "$pasta/programa" 2> /dev/null; then return; fi
  cmp -s "$pasta/programa" "$INSTALADO" ||
    echo "Aviso: este programa não é o da $ultima. Para trocar, rode depois: publicar atualizar"
}

# ---- o que vai entrar

# Uma linha por commit da linha principal. De um merge do GitHub, o título do PR, que está no corpo. Guarda o maior tipo em $tipo.
mostrar_mudancas() {
  local codigo pais assunto corpo titulo linha quantas=0
  tipo=correcao
  git log -z --first-parent --reverse --format='%H%x00%P%x00%s%x00%b' "${ultima:+refs/tags/$ultima..}$commit" > "$pasta/commits"
  while IFS= read -r -d '' codigo && IFS= read -r -d '' pais && IFS= read -r -d '' assunto && IFS= read -r -d '' corpo; do
    titulo="$assunto"
    if [[ "$pais" == *" "* && "$assunto" == "Merge pull request #"* ]]; then
      while read -r linha; do
        if [[ -n "$linha" ]]; then
          titulo="$linha"
          break
        fi
      done <<< "$corpo"
    fi
    if [[ "${titulo,,}" =~ ^[a-z]+(\([^()]*\))?!: || $'\n'"$corpo" == *$'\n'BREAKING[\ -]CHANGE:* ]]; then
      tipo=quebra
    elif [[ "$tipo" == correcao && "${titulo,,}" =~ ^feat(\([^()]*\))?: ]]; then
      tipo=novidade
    fi
    quantas=$((quantas + 1))
    echo "  ${codigo:0:7} $titulo"
  done < "$pasta/commits" > "$pasta/titulos"

  echo
  echo "O que entra, ${ultima:+depois da $ultima, }do mais antigo para o mais novo ($quantas):"
  limpar 200 < "$pasta/titulos"
  echo
  mostrar_arquivos "No banco" ':(glob)**/Migrations/**'
  mostrar_arquivos "Em .github/, que é quem testa e publica" .github
  mostrar_arquivos "Em deploy/, que roda como root no servidor" deploy
}

# Todo arquivo que muda, entra, sai ou troca de nome. Sem versão assinada, compara com uma pasta vazia.
mostrar_arquivos() { # título, onde
  local antes="refs/tags/$ultima^{tree}"
  [[ -n "$ultima" ]] || antes="$(git hash-object -t tree /dev/null)"
  git -c core.quotePath=false diff-tree -r --name-only --no-renames --ignore-submodules=none "$antes" "$commit^{tree}" -- "$2" > "$pasta/arquivos"
  if [[ -s "$pasta/arquivos" ]]; then
    echo "$1:"
    limpar < "$pasta/arquivos" | sed 's/^/  /'
  else
    echo "$1: nada muda."
  fi
}

# ---- o que precisa estar certo antes da assinatura

conferir_ambiente() {
  local nome segredos ambiente="repos/$repositorio/environments/producao"
  nome="$(consultar "$ambiente" .name)"
  [[ -n "$nome" ]] || falhar "Falta no GitHub o ambiente producao. Siga \"Ligar a publicação\", no docs/operations.md."
  segredos="$(consultar "$ambiente/secrets?per_page=100" '.secrets[].name')"
  for nome in PUBLICAR_CHAVE PUBLICAR_SERVIDOR PUBLICAR_KNOWN_HOSTS; do
    grep -qx "$nome" <<< "$segredos" || falhar "Falta no GitHub, no ambiente producao, o segredo $nome."
  done
  nome="$(consultar "$ambiente/variables/PUBLICAR_SITE" .value)"
  [[ -n "$nome" ]] || falhar "Falta no GitHub, no ambiente producao, a variável PUBLICAR_SITE."
  nome="$(consultar "repos/$repositorio/actions/variables/PUBLISH_IMAGE" .value)"
  [[ "$nome" == true ]] || falhar "Falta no GitHub a variável PUBLISH_IMAGE, com o valor true. Sem ela, a CI não publica a imagem."
}

conferir_ci() {
  local execucao id estado fim verdes nome
  execucao="$(consultar "repos/$repositorio/actions/workflows/ci.yml/runs?branch=main&event=push&head_sha=$commit&per_page=1" \
    '.workflow_runs[] | "\(.id) \(.status) \(.conclusion)"')"
  [[ -n "$execucao" ]] || falhar "A CI não rodou neste commit da main. Nada foi publicado."
  read -r id estado fim <<< "$execucao"
  [[ "$estado" == completed ]] || falhar "A CI ainda está rodando neste commit. Espere ela acabar e rode de novo."
  verdes="$(consultar "repos/$repositorio/actions/runs/$id/jobs?per_page=100" '.jobs[] | select(.conclusion == "success") | .name')"
  for nome in "${CHECAGENS[@]}"; do
    grep -qx "$nome" <<< "$verdes" || falhar "A CI não está verde neste commit: veja o job $nome. Nada foi publicado."
  done
  [[ "$fim" == success ]] || falhar "A CI não está verde neste commit. Nada foi publicado."
}

# A imagem que a CI fez deste commit, lida como qualquer um a lê, sem conta. Daqui em diante vale o código dela: a etiqueta pode mudar.
conferir_imagem() {
  local nome="${repositorio,,}" visita cabecalhos tipos
  local fechada="A imagem não baixa sem conta. No GitHub, deixe o pacote ${nome#*/} público. Nada foi publicado."
  imagem="${REGISTRO#*://}/$nome"
  tipos="application/vnd.oci.image.index.v1+json, application/vnd.docker.distribution.manifest.list.v2+json"
  tipos+=", application/vnd.oci.image.manifest.v1+json, application/vnd.docker.distribution.manifest.v2+json"

  visita="$(curl -q -sS --connect-timeout 15 --max-time 30 "$REGISTRO/token?service=${REGISTRO#*://}&scope=repository:$nome:pull" 2> "$pasta/erro")" ||
    { mostrar_erro && falhar "Não consegui falar com o registro de imagens do GitHub. Nada foi publicado."; }
  visita="$(sed -nE 's/.*"token" *: *"([^"]+)".*/\1/p' <<< "$visita")"
  [[ -n "$visita" ]] || falhar "$fechada"
  cabecalhos="$(curl -q -sS --head --connect-timeout 15 --max-time 30 -H "Authorization: Bearer $visita" -H "Accept: $tipos" \
    "$REGISTRO/v2/$nome/manifests/$commit" 2> "$pasta/erro")" ||
    { mostrar_erro && falhar "Não consegui falar com o registro de imagens do GitHub. Nada foi publicado."; }
  case "$cabecalhos" in
    HTTP/*" 200"*) ;;
    HTTP/*" 401"* | HTTP/*" 403"*) falhar "$fechada" ;;
    *) falhar "O registro não tem a imagem deste commit. Ela só existe se a PUBLISH_IMAGE já estava ligada quando ele entrou na main." ;;
  esac
  codigo_da_imagem="$(sed -nE 's/^docker-content-digest: *(sha256:[0-9a-f]{64})\r?$/\1/Ip' <<< "$cabecalhos")"
  [[ "$codigo_da_imagem" =~ ^sha256:[0-9a-f]{64}$ ]] || falhar "O registro não disse o código da imagem. Nada foi publicado."

  # Outro workflow, ou outro ramo, também consegue atestar: por isso a identidade é inteira, e o commit é este.
  GH_TOKEN="$passe" com_limite 120 gh attestation verify "oci://$imagem@$codigo_da_imagem" --repo "$repositorio" \
    --cert-identity "https://github.com/$repositorio/.github/workflows/ci.yml@refs/heads/main" \
    --source-ref refs/heads/main --source-digest "$commit" --deny-self-hosted-runners < /dev/null > /dev/null 2> "$pasta/erro" ||
    { mostrar_erro && falhar "O atestado da imagem não diz que ela saiu do ci.yml, da main e deste commit. Nada foi publicado."; }
}

# ---- o número, a assinatura e o envio

passa_de() { # o primeiro número é maior que o segundo?
  local a b i
  IFS=. read -ra a <<< "${1#v}"
  IFS=. read -ra b <<< "${2#v}"
  for i in 0 1 2; do
    if ((a[i] != b[i])); then
      ((a[i] > b[i]))
      return
    fi
  done
  return 1
}

# O número que vem depois da maior etiqueta. Se ele não cabe no formato, nenhum outro é procurado: a pessoa precisa saber.
sugerir_numero() {
  local partes
  IFS=. read -ra partes <<< "${maior#v}"
  if [[ -z "$maior" || (-z "$ultima" && "${partes[0]}" == 0) ]]; then
    versao=v1.0.0
  else
    case "$tipo" in
      quebra) versao="v$((partes[0] + 1)).0.0" ;;
      novidade) versao="v${partes[0]}.$((partes[1] + 1)).0" ;;
      *) versao="v${partes[0]}.${partes[1]}.$((partes[2] + 1))" ;;
    esac
  fi
  [[ ! "$versao" =~ $NUMERO ]] || return 0
  # Uma versão assinada não se apaga: a comparação depende dela, e o servidor só aceita um número maior que o dela.
  [[ "$maior" != "$ultima" ]] ||
    falhar "Depois da $maior, o número seguinte não cabe. Ela é uma versão que você assinou: não a apague. Mostre esta frase ao agente. Nada foi publicado."
  falhar "A etiqueta $maior não vale, e depois dela o número seguinte não cabe. Apague a $maior no GitHub, em Tags, e rode de novo. Nada foi publicado."
}

escolher_numero() {
  perguntar "Número da versão (Enter aceita $versao): "
  versao="${resposta:-$versao}"
  [[ "$versao" =~ $NUMERO ]] || falhar "O número é como v1.2.3. Nada foi publicado."
  [[ -z "$maior" ]] || passa_de "$versao" "$maior" || falhar "O número precisa ser maior que $maior, que já existe. Nada foi publicado."
}

# Quem pede a senha é o ssh-keygen, direto no terminal: ela não passa por este programa.
assinar() {
  local vez
  ! abre_sem_senha "$chave" || falhar "A chave de assinar está sem senha, e assim ela não serve. Ponha uma com: ssh-keygen -p -f '$chave'"
  printf '%s %s\n\nimagem: %s@%s\n' "$app" "$versao" "$imagem" "$codigo_da_imagem" > "$pasta/mensagem"
  echo "Para assinar a $versao, digite a senha da sua chave. Nada aparece enquanto você digita."
  for vez in 1 2 3; do
    if git_assinado tag --sign --cleanup=verbatim --file="$pasta/mensagem" "$versao" "$commit" 2> "$pasta/erro"; then
      vale "$versao" || falhar "A assinatura não confere com $chave.pub. Nada foi publicado."
      return
    fi
    grep -q "incorrect passphrase" "$pasta/erro" || { mostrar_erro && falhar "Não consegui assinar. Nada foi publicado."; }
    ((vez == 3)) || echo "Senha errada. Tente de novo."
  done
  falhar "Senha errada 3 vezes. Nada foi publicado."
}

enviar() {
  GH_TOKEN="$passe" com_limite 120 git -c credential.helper='!gh auth git-credential' push --quiet \
    "$GITHUB/$repositorio.git" "refs/tags/$versao:refs/tags/$versao" < /dev/null 2> "$pasta/erro" ||
    { mostrar_erro && falhar "O GitHub não recebeu a etiqueta $versao. Nada foi publicado."; }

  # Daqui em diante, o servidor pode receber o pedido. Só uma recusa clara do GitHub garante que não.
  pedido=sim
  if ! GH_TOKEN="$passe" com_limite "$ESPERA" gh workflow run publicar.yml --repo "$repositorio" --ref main \
    --raw-field acao=publicar --raw-field "versao=$versao" < /dev/null > /dev/null 2> "$pasta/erro"; then
    mostrar_erro
    if grep -q "HTTP 4[0-9][0-9]" "$pasta/erro"; then
      falhar "O GitHub recusou o pedido. A etiqueta $versao ficou lá, mas nada foi publicado. Para tentar de novo, o número será o seguinte."
    fi
    return 1
  fi
}

# ---- a resposta do servidor

# Cada frase que um pedido de publicar pode receber, e a saída dela. O que não está aqui não é resposta.
saida_da_frase() {
  case "$1" in
    "Versão $versao no ar." | "A versão $versao já está no ar.") echo 0 ;;
    "A versão $versao não ficou pronta. Continua no ar a v"*)
      local outra="${1##* a }"
      if [[ "${outra%.}" =~ $NUMERO && "$outra" == *. ]]; then echo 3; fi
      ;;
    "Nenhuma versão ficou pronta. Entre no servidor." | \
      "Versão $versao no ar, mas o site não respondeu de fora." | "$NAO_SEI") echo 4 ;;
    "Pedido recusado." | \
      "Falta preparar o servidor. Nada mudou." | \
      "Não consegui falar com o GitHub. Nada mudou." | \
      "Essa versão não existe." | \
      "Essa versão não tem a assinatura de quem publica." | \
      "Essa versão não está na main." | \
      "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar." | \
      "Não consegui baixar a imagem dessa versão. Nada mudou." | \
      "Os arquivos dessa versão têm um erro. Nada mudou." | \
      "A cópia do banco falhou. Nada mudou." | \
      "Menos de 5 GB livres. Nada mudou." | \
      "Já há uma publicação ou uma cópia em andamento.") echo 1 ;;
  esac
}

# Espera o publicar.yml que este comando pediu, achado pelo título, e lê o registro dele. Uma pergunta que falha é feita de novo.
# No registro, cada linha tem o job, o passo e a hora antes do texto; fica a última frase conhecida depois de "resposta: ".
esperar_resposta() {
  local fim=$((SECONDS + ESPERA)) id="" estado="" leituras=0 linha
  while ((SECONDS < fim && leituras < 10)); do
    if [[ -z "$id" ]]; then
      id="$(consultar "repos/$repositorio/actions/workflows/publicar.yml/runs?event=workflow_dispatch&branch=main&per_page=30" \
        "[.workflow_runs[] | select(.display_title == \"publicar $versao\")][0].id // empty" 2> /dev/null)" || id=""
    else
      estado="$(consultar "repos/$repositorio/actions/runs/$id" .status 2> /dev/null)" || estado=""
    fi
    if [[ "$estado" == completed ]]; then
      leituras=$((leituras + 1))
      if GH_TOKEN="$passe" com_limite 60 gh run view "$id" --repo "$repositorio" --log < /dev/null > "$pasta/registro" 2> /dev/null; then
        while IFS= read -r linha; do
          if [[ -n "$(saida_da_frase "$linha")" ]]; then frase="$linha"; fi
        done < <(sed -nE $'s/\r$//; s/^[^\t]*\t[^\t]*\t[0-9TZ:.-]+ resposta: (.*)$/\\1/p' "$pasta/registro")
        return
      fi
    fi
    sleep "$INTERVALO"
  done
}

# ---- os comandos

publicar() {
  local frase="$NAO_SEI" saida
  ler_configuracao
  baixar_codigo
  ler_versoes
  [[ -z "$ultima" || "$app" != "$APP_DO_PROGRAMA" ]] || conferir_programa

  if [[ -n "$ultima" && "$(git rev-parse "refs/tags/$ultima^{commit}")" == "$commit" ]]; then
    echo "Nada novo: a main é a $ultima, que você já assinou."
    perguntar "Pôr o mesmo código no ar de novo, com o número seguinte? Digite sim, ou só Enter para não: "
    [[ "${resposta,,}" == @(s|sim) ]] || falhar "Nada foi publicado."
    tipo=correcao
  else
    mostrar_mudancas
  fi
  sugerir_numero

  echo
  echo "Conferindo o GitHub, a CI e a imagem."
  conferir_ambiente
  conferir_ci
  conferir_imagem
  echo "Tudo certo. Publique só com o bar fechado: o site para por alguns segundos."
  escolher_numero
  assinar

  echo "Assinada. Esperando o servidor, o que leva até 5 minutos. Não feche esta janela."
  if enviar; then esperar_resposta; fi
  saida="$(saida_da_frase "$frase")"
  echo "$frase"
  if [[ "$frase" == "$NAO_SEI" ]]; then
    echo "No GitHub: Actions, publicar, Run workflow, situacao. O que fazer depois está em \"Publicar e voltar\", no docs/operations.md."
  fi
  exit "$saida"
}

atualizar() {
  ler_configuracao
  baixar_codigo
  ler_versoes
  [[ -n "$ultima" ]] || falhar "Não há nenhuma versão com a sua assinatura. O programa continua o mesmo."
  git cat-file blob "refs/tags/$ultima:$CAMINHO_DO_PROGRAMA" > "$pasta/programa" 2> /dev/null ||
    falhar "A $ultima não traz este programa. Ele continua o mesmo."
  if cmp -s "$pasta/programa" "$INSTALADO"; then
    echo "Este programa já é o da $ultima."
    return
  fi
  echo "Trocando este programa pelo da $ultima. Quem pede a senha agora é o sudo."
  sudo install -m 755 "$pasta/programa" "$INSTALADO" || falhar "O programa não foi trocado."
  echo "Pronto: este programa é o da $ultima."
}

principal() {
  local comando="${1:-}" segunda_via="${2:-}" programa
  [[ "$0" -ef "$INSTALADO" ]] ||
    falhar "Este programa só roda instalado. Na pasta do código: sudo install -m 755 $CAMINHO_DO_PROGRAMA $INSTALADO"
  comecar_limpo "$@"
  [[ "$comando" =~ ^[a-z][a-z0-9-]*$ && ($# == 1 || ($# == 2 && "$comando" == criar-chave && -n "$segunda_via")) ]] ||
    falhar "Uso: publicar juker | publicar criar-chave [segunda via] | publicar atualizar"
  [[ -t 0 && -t 1 && -t 2 ]] || falhar "O publicar só roda num terminal, com você lendo a tela. Nada foi publicado."
  [[ "$HOME" == /* && -d "$HOME" ]] || falhar "Não achei a sua pasta pessoal."
  for programa in git gh curl ssh-keygen perl; do
    type -P "$programa" > /dev/null || falhar "Falta o $programa em $PROGRAMAS. O gh vem do repositório oficial, em https://cli.github.com"
  done

  casa="$HOME"
  guardados="$casa/.config/publicar"
  chave="$guardados/chave"
  [[ -z "$segunda_via" ]] || segunda_via="$(readlink -f -- "$segunda_via")" || falhar "Não achei o arquivo da segunda via."
  app="$comando"
  preparar_pasta
  case "$comando" in
    criar-chave)
      criar_chave "$segunda_via"
      return
      ;;
    atualizar) app="$APP_DO_PROGRAMA" ;;
  esac

  [[ -f "$chave" && -f "$chave.pub" ]] || falhar "Falta a chave de assinar. Crie a sua, ou ponha aqui a segunda via, com: publicar criar-chave"
  if [[ "$comando" == atualizar ]]; then atualizar; else publicar; fi
}

# Num bloco só: o bash o lê inteiro antes de começar, e trocar este arquivo, como faz o atualizar, não muda o que já está rodando.
{ principal "$@"; exit; }
