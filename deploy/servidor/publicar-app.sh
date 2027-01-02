#!/bin/bash
# Roda no servidor, como root: põe no ar uma versão assinada de um app, ou volta para a anterior. Se a nova não fica pronta, a de
# antes continua no ar, com os arquivos dela. O que vem do GitHub e da etiqueta é só texto: nada é executado antes da assinatura.
# O preparar-servidor.sh o instala em /usr/local/sbin/publicar-app, e uma publicação nunca o troca.
#
# Uso: sudo publicar-app <app> publicar vX.Y.Z
#      sudo publicar-app <app> voltar
#      sudo publicar-app <app> situacao
# A tela mostra uma frase só, e o resto fica em /var/log/publicar-app.
# Saída: 0 = feito | 1 = recusado, e nada mudou | 3 = não ficou pronta, e a de antes continua no ar | 4 = precisa de você
set -euo pipefail
export PATH=/usr/sbin:/usr/bin:/sbin:/bin LC_ALL=C
unset COMPOSE_FILE COMPOSE_PROJECT_NAME COMPOSE_PROFILES COMPOSE_ENV_FILES
umask 077

# Nada troca estes valores: nem opção, nem variável, nem arquivo.
github=https://github.com/
registro_de_imagens=ghcr.io/
apps=/srv/apps
configuracoes=/etc/apps
estados=/var/lib/publicar-app
registros=/var/log/publicar-app
livre_minimo=5120 # MB
dias_de_registro=30
# Quanto esperar por cada um, em segundos. A espera pela versão nova é do atualizar.sh.
espera_github=120
espera_imagem=300
espera_docker=60

# A frase sai pelo descritor 3, e mais nada: o que os programas mostram vai para o registro.
exec 3>&1 >&2

registro=""
anotar() { [[ -z "$registro" ]] || echo "$(date '+%H:%M:%S') $1" >&2 || true; }

respondido=""
responder() { # saída, frase
  respondido=sim
  anotar "$2"
  echo "$2" >&3 || true
  exit "$1"
}
recusar() { responder 1 "$1"; }

# --- O pedido ---

[[ $EUID -eq 0 ]] || recusar "Rode com sudo."
app="${1:-}"
pedido="${*:2}"
numero='(0|[1-9][0-9]{0,8})'
if [[ ! "$app" =~ ^[a-z]([a-z0-9-]{0,30}[a-z0-9])?$ || "$app" == entrada ||
  ! "$pedido" =~ ^(publicar\ v$numero\.$numero\.$numero|voltar|situacao)$ ]]; then
  recusar "Pedido recusado."
fi
versao="${pedido#publicar }"

pasta="$apps/$app"
entrada="$apps/entrada"
configuracao="$configuracoes/$app"
estado="$estados/$app"
guardados="$estado/arquivos"
temporaria="$estado/passando"

# shellcheck disable=SC2329 # quem a chama é o trap
ao_sair() {
  [[ -z "$registro" ]] || rm -rf -- "$temporaria"
  # Um defeito, ou um Ctrl+C antes da troca.
  [[ -n "$respondido" ]] || responder 4 "Não sei o que aconteceu no servidor. Peça a situação."
}
trap ao_sair EXIT
trap 'exit 1' INT TERM HUP

# --- O que o servidor guarda sobre o app ---

valor() { sed -n "/^$1=/{s///p;q}" "$2" 2> /dev/null || true; } # nome, arquivo

# no_ar e anterior têm a versão e a imagem, como "v1.2.0 ghcr.io/...". ultima é a última que chegou a trocar algo, e trocando só
# tem valor no meio de uma troca: se sobrou, ela foi cortada, e quem vale continua a ser o no_ar. a_mao só vale sem nenhuma no ar: é a
# imagem que já rodava aqui, posta pela pessoa com o atualizar.sh.
ler_estado() {
  no_ar="$(valor no-ar "$estado/situacao")"
  anterior="$(valor anterior "$estado/situacao")"
  ultima="$(valor ultima "$estado/situacao")"
  trocando="$(valor trocando "$estado/situacao")"
  a_mao="$(valor a-mao "$estado/situacao")"
}
# Num arquivo só, que troca de uma vez.
gravar_estado() {
  printf '%s\n' "no-ar=$no_ar" "anterior=$anterior" "ultima=$ultima" "trocando=$trocando" "a-mao=$a_mao" > "$estado/situacao.novo" &&
    sync -- "$estado/situacao.novo" && mv -f -- "$estado/situacao.novo" "$estado/situacao" && sync -- "$estado"
}

# A mesma trava do atualizar.sh e da cópia das 04:30, pelo mesmo descritor: o atualizar.sh chamado daqui o recebe e passa.
travar() {
  exec 9< "$pasta"
  flock -n 9 || recusar "Já há uma publicação ou uma cópia em andamento."
}

if [[ "$pedido" == situacao ]]; then
  ler_estado
  if [[ -n "$trocando" ]]; then
    # Com a trava livre, ninguém está no meio de uma troca: ou ela acabou agora, ou foi cortada.
    travar
    ler_estado
  fi
  [[ -z "$trocando" ]] || responder 0 "A última troca foi cortada no meio. Publique de novo, ou use voltar."
  [[ -n "$no_ar" ]] || responder 0 "Nada no ar ainda."
  [[ -n "$anterior" ]] || responder 0 "No ar: ${no_ar%% *}. Não há anterior."
  responder 0 "No ar: ${no_ar%% *}. Anterior: ${anterior%% *}."
fi

# --- 1. O espaço e a trava ---

repositorio="$(valor repositorio "$configuracao/app.conf")"
imagem_do_app="$(valor imagem "$configuracao/app.conf")"
nome='[A-Za-z0-9][A-Za-z0-9._-]*'
if [[ ! -f "$pasta/.env" || ! -s "$configuracao/assinantes" ||
  "$repositorio" != "$github"* || ! "${repositorio#"$github"}" =~ ^$nome/$nome\.git$ ||
  "$imagem_do_app" != "$registro_de_imagens"* || ! "${imagem_do_app#"$registro_de_imagens"}" =~ ^$nome/$nome$ ]]; then
  recusar "Falta preparar o servidor. Nada mudou."
fi

livre="$(df -B1M --output=avail "$apps" /var/lib | tail -n +2 | sort -n | sed -n 1p)"
((livre >= livre_minimo)) || recusar "Menos de 5 GB livres. Nada mudou."
travar

mkdir -p "$estado" "$guardados" "$registros"
find "$registros" -type f -mtime "+$((dias_de_registro - 1))" -delete
registro="$registros/$app-$(date +%Y-%m-%d-%H%M%S).log"
exec >> "$registro" 2>&1
anotar "$app: $pedido"
# Se sobrou uma, a publicação dela morreu no meio.
rm -rf -- "$temporaria"
mkdir "$temporaria"
ler_estado

# --- 2 a 5. Só lê e confere: nenhuma recusa daqui muda algo no ar ---

com_limite() { timeout -k 10 "$@" < /dev/null; } # segundos, comando

repositorio_local="$temporaria/repositorio"
do_repositorio() { git -C "$repositorio_local" "$@"; }

# A variável do .env com a imagem do app, como JUKER_IMAGE.
variavel="${app^^}"
variavel="${variavel//-/_}_IMAGE"

# 2. A etiqueta e a main, sem nenhuma configuração do git além da de fábrica.
buscar_versao() {
  local etiqueta="refs/tags/$versao" sem_github="Não consegui falar com o GitHub. Nada mudou." existem
  export GIT_CONFIG_NOSYSTEM=1 GIT_CONFIG_GLOBAL=/dev/null GIT_TERMINAL_PROMPT=0 GIT_ALLOW_PROTOCOL=https
  existem="$(com_limite "$espera_github" git ls-remote "$repositorio" "$etiqueta")" || recusar "$sem_github"
  [[ $'\n'"$existem"$'\n' == *$'\t'"$etiqueta"$'\n'* ]] || recusar "Essa versão não existe."
  git init -q --bare "$repositorio_local"
  (
    # Tudo chega num arquivo só, que não passa de 1 GB: quem tem a conta do GitHub não enche o disco daqui.
    ulimit -f $((1024 * 1024))
    com_limite "$espera_github" git -C "$repositorio_local" -c fetch.unpackLimit=1 fetch -q --no-tags "$repositorio" \
      "+$etiqueta:$etiqueta" +refs/heads/main:refs/heads/main
  ) || recusar "$sem_github"
}

# 3. A etiqueta é lida com todo o rigor: só vale o texto que a assinatura cobre, linha por linha.
conferir_assinatura() {
  local etiqueta="refs/tags/$versao" texto="$temporaria/texto" assinatura="$temporaria/assinatura" linhas
  [[ "$(do_repositorio cat-file -t "$etiqueta")" == tag ]] || return 1
  (($(do_repositorio cat-file -s "$etiqueta") <= 4096)) || return 1
  do_repositorio cat-file tag "$etiqueta" > "$temporaria/etiqueta" || return 1
  sed '/^-----BEGIN SSH SIGNATURE-----$/,$d' "$temporaria/etiqueta" > "$texto"
  sed -n '/^-----BEGIN SSH SIGNATURE-----$/,$p' "$temporaria/etiqueta" > "$assinatura"
  # O ssh-keygen não liga para o que vem depois do fim.
  [[ "$(tail -n 1 "$assinatura")" == "-----END SSH SIGNATURE-----" ]] || return 1
  ssh-keygen -Y verify -f "$configuracao/assinantes" -I publicar -n git -s "$assinatura" < "$texto" || return 1

  # object, type, tag, tagger, linha vazia, "<app> vX.Y.Z", linha vazia e a imagem. O nome de fora da etiqueta não prova nada: uma
  # antiga pode ganhar outro.
  mapfile -t linhas < "$texto"
  [[ ${#linhas[@]} -eq 8 && "${linhas[0]}" =~ ^object\ [0-9a-f]+$ && "${linhas[1]}" == "type commit" &&
    "${linhas[2]}" == "tag $versao" && "${linhas[3]}" == "tagger "* && -z "${linhas[4]}" &&
    "${linhas[5]}" == "$app $versao" && -z "${linhas[6]}" && "${linhas[7]}" == "imagem: $imagem_do_app@sha256:"* &&
    "${linhas[7]##*:}" =~ ^[0-9a-f]{64}$ ]] || return 1
  commit="${linhas[0]#object }"
  imagem="${linhas[7]#imagem: }"
}

mais_nova() { # esta versão é maior que a outra?
  [[ "$1" != "$2" && "$(printf '%s\n' "$1" "$2" | sort -V | tail -n 1)" == "$1" ]]
}

# 4. Pelo código, a imagem só pode ser a da etiqueta. A que já está aqui não é baixada.
ter_imagem() {
  docker image inspect "$imagem" > /dev/null 2>&1 || com_limite "$espera_imagem" docker pull -q "$imagem"
}

# 5. Os arquivos de deploy/ do commit assinado, em $novos.
novos="$temporaria/arquivos"
conferir_arquivos() {
  local estranhos projeto donos dono prova="$temporaria/prova" caddy
  # Só arquivos comuns: um link poderia levar o root para fora da pasta.
  estranhos="$(do_repositorio ls-tree -r "$commit:deploy" | sed -E '/^100(644|755) blob /d')" || return 1
  [[ -z "$estranhos" ]] || { anotar "Em deploy/ há algo que não é um arquivo comum: $estranhos"; return 1; }
  # Do root, e qualquer conta que entre na pasta lê.
  (umask 022 && mkdir "$novos" && do_repositorio archive "$commit:deploy" |
    tar -C "$novos" --no-same-owner --no-same-permissions -xf -) || return 1
  rm -rf -- "$novos/.env" "$novos/.versao-anterior" "$novos/copias"
  [[ -x "$novos/atualizar.sh" && -f "$novos/site.caddy" ]] || { anotar "Falta o atualizar.sh ou o site.caddy em deploy/."; return 1; }

  # Com o .env daqui e a imagem nova.
  do_compose() { (cd "$novos" && env "$variavel=$imagem" timeout -k 10 "$@" < /dev/null); }
  ln -s "$pasta/.env" "$novos/.env"
  if ! do_compose "$espera_docker" docker compose config -q > /dev/null 2>&1; then
    # O motivo inteiro pode trazer um valor do .env, que não vai para o registro. Sem trocar as variáveis, não.
    anotar "O Compose recusou os arquivos. Se não há um motivo aqui embaixo, é o valor de uma variável: falta no .env, ou não serve."
    do_compose "$espera_docker" docker compose config -q --no-interpolate > /dev/null || true
    return 1
  fi
  # O Compose só separa os apps pelo nome do projeto. Com o de outro, tirar o que sobra desta versão tiraria do ar o outro.
  projeto="$(do_compose "$espera_docker" docker compose config 2> /dev/null | sed -n 's/^name: //p' | tr -d '"')" || exit 1
  donos="$(com_limite "$espera_docker" docker ps -a --filter "label=com.docker.compose.project=$projeto" \
    --format '{{.Label "com.docker.compose.project.working_dir"}}')" || exit 1
  while IFS= read -r dono; do
    [[ "$dono" != "$apps"/* || "$dono" == "$pasta" ]] ||
      { anotar "O nome do projeto no compose.yaml, $projeto, já é o do app em $dono."; return 1; }
  done <<< "$donos"
  # As outras imagens chegam agora: depois, uma que não viesse prenderia a troca.
  do_compose "$espera_imagem" docker compose pull -q --policy missing ||
    recusar "Não consegui baixar a imagem dessa versão. Nada mudou."
  rm -- "$novos/.env"

  # Num contêiner à parte, com os sites de todos os apps: um com erro derrubaria os outros.
  mkdir "$prova"
  cp -r "$entrada/Caddyfile" "$entrada/geral.caddy" "$entrada/sites" "$prova/"
  install -D -m 644 "$novos/site.caddy" "$prova/sites/$app/site.caddy"
  caddy="$(sed -nE 's/^ +image: +//p' "$entrada/compose.yaml")"
  com_limite "$espera_docker" docker run --rm --pull never --network none --tmpfs /registros --tmpfs /data --tmpfs /config \
    -v "$prova:/etc/caddy:ro" "$caddy" caddy validate --config /etc/caddy/Caddyfile
}

if [[ "$pedido" == voltar ]]; then
  # Depois de uma troca cortada, voltar é para a que estava no ar antes dela.
  alvo="$anterior"
  [[ -z "$trocando" ]] || alvo="$no_ar"
  [[ -n "$alvo" ]] || recusar "Não há versão anterior."
  versao="${alvo%% *}"
  imagem="${alvo#* }"
  novos="$guardados/$versao"
  ter_imagem || recusar "Não consegui baixar a imagem dessa versão. Nada mudou."
else
  [[ -n "$trocando" || "${no_ar%% *}" != "$versao" ]] || responder 0 "A versão $versao já está no ar."
  buscar_versao
  conferir_assinatura || recusar "Essa versão não tem a assinatura de quem publica."
  do_repositorio merge-base --is-ancestor "$commit" refs/heads/main || recusar "Essa versão não está na main."
  [[ -z "$ultima" ]] || mais_nova "$versao" "$ultima" ||
    recusar "Essa versão não é mais nova que a última. Publique de novo, com outro número, ou use voltar."
  ter_imagem || recusar "Não consegui baixar a imagem dessa versão. Nada mudou."
  conferir_arquivos || recusar "Os arquivos dessa versão têm um erro. Nada mudou."
  alvo="$versao $imagem"
fi

# --- 6 a 8. A troca. Daqui em diante nada a interrompe: nem a conexão que cai, nem um Ctrl+C ---

trap '' INT TERM HUP PIPE
# Em outra sessão, porque o Docker ouve o Ctrl+C mesmo quando nasce ignorando.
a_parte() { setsid -w "$@" < /dev/null; }

# O que é de quem usa o servidor, e não da versão.
menos_os_daqui=(-mindepth 1 -maxdepth 1 ! -name .env ! -name .versao-anterior ! -name copias)

# Se faltar luz, o que o estado descreve já está no disco. Só isto: um sync de tudo esperaria pelo disco inteiro do servidor.
no_disco() { find "$1" -exec sync -- {} +; }

guardar_arquivos() { # nome
  local chegando="$guardados/chegando"
  rm -rf -- "$chegando" && mkdir "$chegando" && find "$pasta" "${menos_os_daqui[@]}" -exec cp -a -t "$chegando" -- {} + &&
    no_disco "$chegando" && rm -rf -- "${guardados:?}/$1" && mv -T -- "$chegando" "$guardados/$1" && sync -- "$guardados"
}

# Troca o que está na pasta do app, e nunca a pasta: a trava é nela. A cópia, que é o que pode faltar espaço, vem antes.
por_arquivos() { # de onde
  local chegando="$pasta/.chegando"
  rm -rf -- "$chegando" && cp -a -T -- "$1" "$chegando" && no_disco "$chegando" &&
    find "$pasta" "${menos_os_daqui[@]}" ! -name .chegando -exec rm -rf -- {} + &&
    find "$chegando" -mindepth 1 -maxdepth 1 -exec mv -t "$pasta" -- {} + && rmdir -- "$chegando" && sync -- "$pasta"
}

# O que ele mostra quando dá certo traz o endereço do site, e não vai para o registro.
atualizar() { # imagem
  anotar "atualizar.sh $1"
  a_parte "$pasta/atualizar.sh" "$1" > /dev/null
}

por_site() {
  local destino="$entrada/sites/$app/site.caddy"
  install -D -m 644 -- "$pasta/site.caddy" "$destino.novo" && mv -f -- "$destino.novo" "$destino" &&
    (cd "$entrada" && a_parte timeout -k 10 "$espera_docker" docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile)
}

# Na volta, vale a versão que responde: um erro no site de outro app também faz a entrada recusar a recarga, e não pode prender esta.
# O arquivo dela fica no lugar, para valer assim que a entrada recarregar.
por_site_na_volta() {
  por_site ||
    anotar "A entrada não recarregou, e mostra os sites como antes. O motivo está logo acima. Conserte o arquivo antes de reiniciar a entrada ou o servidor: com o erro, ela não sobe."
}

# O serviço que só a versão que saiu tinha continuaria rodando. Tira só ele: não cria, não refaz nem liga nenhum outro. A nova já
# responde, e não volta atrás por isto.
tirar_sobras() {
  (cd "$pasta" && a_parte timeout -k 10 "$espera_docker" docker compose up --no-start --no-recreate --remove-orphans) ||
    anotar "Não consegui tirar o que só a outra versão tinha. Pode haver um serviço dela ainda rodando: veja com docker ps."
}

# Sai com 1 só quando o atualizar.sh diz que nada mudou.
por_no_ar() { # imagem, de onde vêm os arquivos
  por_arquivos "$2" || return 3
  atualizar "$1" || return
  if [[ "$pedido" == voltar ]]; then por_site_na_volta; else por_site || return 3; fi
  tirar_sobras
}

# O que estava no ar, com a imagem e os arquivos dele.
devolver() {
  local nome="${no_ar%% *}" imagem_de_antes="${no_ar#* }"
  anotar "Voltando para ${nome:-o que já rodava aqui}."
  por_arquivos "$guardados/$de_antes" || return 1
  # O banco pode ter ficado com a configuração da outra, e o atualizar.sh só o liga, sem o refazer. O que só a outra tinha sai antes,
  # para não ficar com a porta de ninguém.
  (cd "$pasta" && a_parte timeout -k 10 "$espera_imagem" docker compose up -d --remove-orphans) ||
    anotar "O Compose não subiu tudo. Pode haver um serviço da outra versão ainda rodando: veja com docker ps."
  atualizar "${imagem_de_antes:-$a_mao}" && por_site_na_volta
}

# Tira do ar o que uma primeira versão subiu, com os arquivos dela ainda na pasta. Os volumes, com os dados, ficam. Um banco que ela
# deixou torto faria falhar a cópia de todas as seguintes.
derrubar() {
  (cd "$pasta" && a_parte env "$variavel=$imagem" timeout -k 10 "$espera_docker" docker compose down --remove-orphans) ||
    { anotar "Não consegui tirar do ar o que a primeira versão subiu."; return 1; }
}

# Antes da primeira versão pronta: ou volta o que a pessoa tinha posto à mão, ou nada fica no ar.
como_antes_da_primeira() {
  local codigo=0
  if [[ -n "$a_mao" ]]; then devolver; return; fi
  derrubar || codigo=1
  por_arquivos "$guardados/$de_antes" && return "$codigo"
}

# A imagem do .env, se há algo do app rodando. Sem a resposta do Docker, falha: dizer que não há nada tiraria do ar o que houvesse.
posta_a_mao() {
  local rodando
  rodando="$(a_parte timeout -k 10 "$espera_docker" docker ps -q --filter "label=com.docker.compose.project.working_dir=$pasta")" || return 1
  [[ -z "$rodando" ]] || valor "$variavel" "$pasta/.env" | tr -d "\"' "
}

# Ficam a imagem e os arquivos da anterior, para voltar.
limpar() {
  local outra
  find "$guardados" -mindepth 1 -maxdepth 1 ! -name "${anterior%% *}" -exec rm -rf -- {} +
  docker image ls --digests --format '{{.Repository}}@{{.Digest}}' | while IFS= read -r outra; do
    [[ "$outra" == "$imagem_do_app@sha256:"* && "$outra" != "${no_ar#* }" && "$outra" != "${anterior#* }" ]] || continue
    docker image rm "$outra"
  done
}

# 6. Numa troca cortada, os arquivos da pasta podem ser os da outra, e vale a guarda que ela fez.
cortada="$trocando"
de_antes="${no_ar%% *}"
de_antes="${de_antes:-nenhuma}"
# Uma primeira cortada no meio não tem para onde voltar, e é desfeita aqui.
if [[ -z "$no_ar" && -n "$cortada" ]] && como_antes_da_primeira; then cortada=""; fi
if [[ -z "$cortada" ]]; then
  [[ -n "$no_ar" ]] || a_mao="$(posta_a_mao)" || exit 1
  guardar_arquivos "$de_antes"
fi
trocando="$versao"
[[ "$pedido" == voltar ]] || ultima="$versao"
gravar_estado

codigo=0
if [[ "$alvo" == "$no_ar" ]]; then
  devolver || codigo=4
else
  por_no_ar "$imagem" "$novos" || codigo=$?
fi

case "$codigo" in
  0)
    if [[ "$alvo" != "$no_ar" ]]; then
      anterior="$no_ar"
      [[ "$pedido" != voltar ]] || anterior=""
      no_ar="$alvo"
      a_mao=""
    fi
    trocando=""
    gravar_estado
    limpar || true
    responder 0 "Versão $versao no ar."
    ;;
  1)
    trocando="$cortada"
    # Sem o que havia antes, o banco pode ser o desta. Se ele não sai, a troca fica em aberto, e a próxima tenta de novo.
    [[ -n "$no_ar$a_mao" ]] || derrubar || trocando="$versao"
    por_arquivos "$guardados/$de_antes"
    gravar_estado
    recusar "A cópia do banco falhou. Nada mudou."
    ;;
esac

if [[ -n "$no_ar" ]]; then
  # Sem nenhuma pronta, a troca continua em aberto: voltar tenta de novo a que estava no ar.
  if [[ "$alvo" != "$no_ar" ]] && devolver; then
    trocando=""
    gravar_estado
    responder 3 "A versão $versao não ficou pronta. Continua no ar a ${no_ar%% *}."
  fi
elif como_antes_da_primeira; then
  trocando=""
  gravar_estado
fi
responder 4 "Nenhuma versão ficou pronta. Entre no servidor."
