#!/usr/bin/env bash
# Prepara um servidor Ubuntu, novo ou já em uso, para receber um app atrás da entrada comum. Só acrescenta o que falta e troca o
# que ele mesmo pôs e mudou: pode rodar quantas vezes quiser. O que tira acesso de alguém fica no docs/operations.md.
#
# Uso: sudo ./preparar-servidor.sh [app]    sem dizer o app, é o juker
# Depois da primeira publicação, só serve o de /srv/apps: é o que veio de uma versão assinada.
set -euo pipefail

pacote="$(dirname "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")")"
# shellcheck source=../comum.bash
source "$pacote/comum.bash"
# Os programas respondem em inglês em qualquer servidor, e o Compose só ouve o que está na pasta da entrada.
export LC_ALL=C DEBIAN_FRONTEND=noninteractive
unset COMPOSE_FILE COMPOSE_PROJECT_NAME
umask 022

apps=/srv/apps
entrada="$apps/entrada"
app="${1:-juker}"
# O nome vira pasta, rede e serviço do systemd.
[[ $# -le 1 && "$app" =~ ^[a-z]([a-z0-9-]{0,30}[a-z0-9])?$ && "$app" != entrada ]] ||
  falhar "Uso: sudo ./preparar-servidor.sh [app]. O nome do app só tem letras minúsculas, números e traço, e não pode ser entrada."
[[ $EUID -eq 0 ]] || falhar "Rode com sudo."
[[ -f "$pacote/entrada/compose.yaml" && -f "$pacote/geral.caddy" ]] || falhar "Falta a pasta entrada/ ao lado deste script. Nada foi mudado."
if [[ "$pacote" != "$apps"/* ]]; then
  # O publicar-app escreve aqui a versão no ar de cada app.
  for situacao in /var/lib/publicar-app/*/situacao; do
    [[ -f "$situacao" && "$(< "$situacao")" == *"no-ar=v"* ]] || continue
    publicado="$(basename "$(dirname "$situacao")")"
    instalado="$apps/$publicado/servidor/preparar-servidor.sh"
    [[ ! -f "$instalado" ]] ||
      falhar "Este servidor já recebe versões assinadas, e este arquivo não veio de uma. Rode: sudo $instalado${1:+ $1}. Nada foi mudado."
  done
fi

passo=""
temporaria="$(mktemp -d)"
ao_sair() {
  local codigo=$?
  rm -r -- "$temporaria"
  [[ "$codigo" -eq 0 || -z "$passo" ]] || echo "Parou no passo $passo. Os passos de antes valem: conserte e rode de novo." >&2
  [[ "$codigo" -eq 0 ]] || exit 1
}
trap ao_sair EXIT
trap 'exit 1' INT TERM HUP

# --- O que já está aqui. Até a pergunta, nada muda ---

# 1. Um Docker antigo não é trocado: isso reiniciaria os apps que estão no ar.
dica_do_docker=""
conferir_docker() {
  local versao
  versao="$(docker version --format '{{.Server.Version}}')" || falhar "Passo 1: o Docker está instalado, mas não responde."
  if [[ ! "$versao" =~ ^([0-9]+)\. ]] || ((BASH_REMATCH[1] < 27)); then
    falhar "Passo 1: o Docker daqui é o $versao, e precisa ser o 27 ou mais novo. Atualize-o com os apps parados e rode de novo."
  fi
  # O 27 nem sempre acha um endereço IPv6 para uma rede nova.
  [[ "$versao" != 27.* ]] || dica_do_docker=" Se o erro fala em rede ou IPv6, atualize o Docker, que é o $versao, com os apps parados, e rode de novo."
}
tem_docker=""
if command -v docker > /dev/null; then
  tem_docker=sim
  conferir_docker
fi

# 6. As portas 80 e 443 são da entrada, também no 127.0.0.1.
ocupantes="$(portas_abertas todas)" || falhar "Não consegui ver as portas abertas. Nada foi mudado."
for porta in 80 443; do
  if [[ -n "$tem_docker" ]]; then
    while IFS='|' read -r projeto nome; do
      [[ -z "$nome" || "$projeto" == entrada ]] ||
        falhar "Passo 6: a porta $porta está ocupada pelo contêiner $nome. Pare-o e rode de novo. Nada foi mudado."
    done <<< "$(docker ps --filter "publish=$porta" --format '{{.Label "com.docker.compose.project"}}|{{.Names}}')"
  fi
  # Com o Docker, a porta publicada aparece com o nome do programa dele.
  dono="$(awk -v porta="$porta" '$1 == "tcp" && $2 == porta && $3 != "docker-proxy" { print $3; exit }' <<< "$ocupantes")"
  [[ -z "$dono" ]] || falhar "Passo 6: a porta $porta está ocupada pelo programa $dono. Pare-o e rode de novo. Nada foi mudado."
done

# 4. Nenhuma regra de firewall que já existe pode sumir, nem deixar você do lado de fora.
for outro in iptables-persistent netfilter-persistent; do
  if instalado "$outro" && ! instalado ufw; then
    falhar "Passo 4: o firewall daqui é o $outro, e instalar o ufw o removeria, com as regras dele. Passe as regras para o ufw e rode de novo. Nada foi mudado."
  fi
done
if [[ -f /etc/default/ufw ]] && ! grep -qiE '^IPV6="?yes' /etc/default/ufw; then
  falhar "Passo 4: o firewall daqui não cuida do IPv6: ligado, ele fecha tudo o que chega por lá, e quem só entra por IPv6 ficaria do lado de fora. Em /etc/default/ufw, troque para IPV6=yes, rode sudo ufw reload e depois este script de novo. Nada foi mudado."
fi
ssh="$(portas_do_ssh)"
[[ -n "$ssh" ]] || falhar "Passo 4: não achei a porta do SSH. Sem ela, o firewall deixaria você do lado de fora. Nada foi mudado."
firewall_ligado() { [[ "$(ufw status 2> /dev/null)" == "Status: active"* ]]; }
# Ligado, mas aberto por padrão, ele só parece fechado.
firewall_fechado() { firewall_ligado && [[ "$(ufw status verbose)" =~ Default:\ (deny|reject)\ \(incoming\) ]]; }

# No ufw vale a primeira regra que serve: uma antiga que fecha o SSH ganharia da que este script põe depois dela. A que fecha só
# para um endereço não muda nada num firewall já ligado, mas ligá-lo com ela pode tirar você, se o endereço for o seu.
# Uma que já abre para todos só a porta do SSH fica como é. De uma que abre também outras portas, e que um dia alguém apaga por
# causa delas, só se aproveita a ação: uma "limit", que segura quem tenta muitas senhas, pede outra "limit" só para o SSH.
ssh_restrito=""
declare -A regra_do_ssh
conferir_regras() {
  local regra porta sozinha junta
  ssh_restrito="" regra_do_ssh=()
  for porta in $ssh; do
    sozinha="" junta=""
    while IFS= read -r regra; do
      ler_regra "$regra"
      if [[ -z "$regra_acao" ]] || ! alcanca "$porta"; then continue; fi
      if [[ "$regra_acao" == @(allow|limit) ]]; then
        # Só vale a que diz a porta e não fala de endereço, de placa de rede nem de um nome que o ufw não explica.
        if [[ "$regra_alvos" =~ ^[0-9] && ! "${regra%% comment *}" =~ \ (from|to|on)\  ]]; then
          if [[ "${regra_alvos%/tcp}" == "$porta" ]]; then sozinha="${sozinha:-${regra#ufw }}"; fi
          junta="${junta:-$regra_acao $porta/tcp}"
        fi
      elif [[ "$regra_de" == any ]] || ! firewall_ligado; then
        regra="${regra%% comment *}"
        falhar "Passo 4: uma regra antiga do firewall fecha o SSH: ${regra#ufw }. Tire com: sudo ufw delete ${regra#ufw }. Depois rode de novo."
      fi
    done <<< "$(ufw show added 2> /dev/null)"
    regra_do_ssh[$porta]="${sozinha:-$junta}"
    [[ -n "$junta" ]] || ssh_restrito=sim
  done
}
conferir_regras

aviso_do_ssh="" vao_fechar=" nenhuma"
if firewall_fechado; then
  [[ -z "$ssh_restrito" ]] || aviso_do_ssh=$'\n     Hoje o SSH só aceita alguns endereços, e vai aceitar qualquer endereço'
else
  # Com o firewall já fechado, nada mais fecha. A porta publicada pelo Docker passa por fora dele e também não fecha.
  # As que já têm uma regra continuam abertas. As três de UDP lá embaixo são as que o Ubuntu usa para pegar o próprio endereço e
  # achar vizinhos: o ufw nunca as fecha.
  liberadas="$(ufw show added 2> /dev/null | sed -nE 's/^ufw (allow|limit) (in )?([0-9]+(\/(tcp|udp))?)( comment .*)?$/\3/p' || true)"
  continuam="${ssh//$'\n'//tcp }/tcp 80/tcp 443/tcp ${liberadas//$'\n'/ }"
  vao_fechar="$(awk -v continuam="$continuam" '
    BEGIN { split(continuam, lista, " "); for (i in lista) fica[lista[i]] = 1 }
    $3 == "docker-proxy" || $2 in fica || $2 "/" $1 in fica { next }
    $1 == "udp" && ($2 == 68 || $2 == 546 || $2 == 5353) { next }
    !vista[$1 $2]++ { print "       " $2 ($1 == "udp" ? "/udp" : "") " (" $3 ")" }
  ' <<< "$(portas_abertas)")"
  # Uma por linha, embaixo do título; sem nenhuma, na mesma linha.
  if [[ -n "$vao_fechar" ]]; then vao_fechar=$'\n'"$vao_fechar"; else vao_fechar=" nenhuma"; fi
fi

cat << FIM
Isto prepara este servidor para o app $app. O que já estiver certo fica como está.
  1. Docker e Compose: instala, se não houver
  2. conta publicador: sem senha, sem sudo e fora do grupo docker
  3. pastas $apps, $apps/$app e $entrada: do root, e só o grupo sudo lê
  4. firewall ligado, aberto só para o SSH (${ssh//$'\n'/, }) e para o site (80 e 443)$aviso_do_ssh
     Portas abertas hoje que vão fechar:$vao_fechar
  5. correções de segurança automáticas, com reinício às 07:00 quando precisar; horário de São Paulo; cópia do $app às 04:30, com o programa age, que a cifra
  6. rede entrada-$app, e a entrada nas portas 80 e 443. Se ela já está no ar, os sites param por uns 2 segundos
  7. publicação: os programas porteiro e publicar-app, quem assina as versões do $app e a chave que o GitHub usa
FIM
read -rp "Digite PREPARAR para continuar: " resposta || true
[[ "$resposta" == PREPARAR ]] || falhar "Nada foi mudado."

# 7. As três respostas vêm antes de tudo: com uma torta, nada muda. Nenhuma delas é segredo.
configuracao="/etc/apps/$app"
casa="$(getent passwd publicador | cut -d: -f6 || true)"
chaves="${casa:=/home/publicador}/.ssh/authorized_keys"
# O começo da linha da chave que só fala deste app.
do_app="restrict,command=\"/usr/local/bin/porteiro $app\" "
# Uma linha que não passa pelo porteiro abriria um terminal na conta. A chave pode ser a de alguém, e quem a tira é a pessoa.
sem_solta() { # arquivo, o que serve além de comentário e linha vazia
  local solta
  solta="$(LC_ALL=C grep -anEv -m 1 "^[[:space:]]*(#|$)${2:+|$2}" "$1" 2> /dev/null | cut -d: -f1 || true)"
  [[ -z "$solta" ]] ||
    falhar "Passo 7: a linha $solta de $1 é uma chave que não passa pelo porteiro. Apague essa linha e rode de novo. Nada foi mudado."
}
sem_solta "$chaves" '^restrict,command="/usr/local/bin/porteiro [a-z][a-z0-9-]*" '
# O sshd também lê este, e as linhas dos apps ficam só no outro: aqui, nenhuma serve.
sem_solta "${chaves}2" ""
perguntar() { # o que é, o valor de hoje
  [[ -z "$2" ]] || echo "Hoje: $2"
  read -rp "$1: " resposta || true
}
# Uma chave pública ed25519 inteira, sem nada na frente. O nome que vem depois dela não é usado.
ler_chave() { # o que é, a de hoje
  perguntar "$1" "$2"
  [[ "$resposta" =~ ^(ssh-ed25519\ AAAAC3NzaC1lZDI1NTE5AAAAI[A-P][A-Za-z0-9+/]{42})(\ .*)?$ ]] ||
    falhar "Passo 7: isso não é uma chave pública ed25519, que é uma linha com ssh-ed25519 e mais 68 letras. Nada foi mudado."
  chave="${BASH_REMATCH[1]}"
}

echo "Para o passo 7, três respostas:"
perguntar "Repositório do $app no GitHub, como dono/nome" \
  "$(sed -nE 's|^repositorio=https://github\.com/(.*)\.git$|\1|p' "$configuracao/app.conf" 2> /dev/null || true)"
repositorio="$resposta"
[[ "$repositorio" =~ ^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9][A-Za-z0-9._-]*$ && "$repositorio" != *.git ]] ||
  falhar "Passo 7: digite só o dono e o nome do repositório, como bar/juker. Nada foi mudado."
ler_chave "Chave pública de quem assina, a que o publicar criar-chave mostrou" \
  "$(sed -n 's/^publicar namespaces="git" //p' "$configuracao/assinantes" 2> /dev/null || true)"
de_quem_assina="$chave"
ler_chave "Chave pública que o GitHub vai usar, a do arquivo .pub" \
  "$({ grep -F "$do_app" "$chaves" 2> /dev/null || true; } | cut -d ' ' -f 3-)"
do_github="$chave"
# Com a mesma nas duas pontas, quem tivesse a conta do GitHub também assinaria.
[[ "$de_quem_assina" != "$do_github" ]] ||
  falhar "Passo 7: a chave de quem assina e a do GitHub são a mesma, e precisam ser duas. Nada foi mudado."

# --- Os passos ---

# Um servidor recém-criado ainda faz a primeira atualização, e o DPkg::Lock::Timeout não espera pela trava da lista.
atualizar_lista() {
  local fim=$((SECONDS + 300)) erro="$temporaria/erro" avisou=""
  until apt-get update -q 2> "$erro"; do
    if [[ "$(< "$erro")" != *"Could not get lock"* ]] || ((SECONDS >= fim)); then
      cat "$erro" >&2
      return 1
    fi
    [[ -n "$avisou" ]] || echo "O Ubuntu está no meio de outra atualização. Esperando por ela, até 5 minutos."
    avisou=sim
    sleep 5
  done
}

lista_nova=""
# Nunca troca a versão de um pacote que já está aqui, nem reinicia serviço: os apps continuam no ar.
instalar() {
  if [[ -z "$lista_nova" ]]; then
    atualizar_lista || falhar "Não consegui atualizar a lista de pacotes do Ubuntu."
    lista_nova=sim
  fi
  NEEDRESTART_MODE=l apt-get -o DPkg::Lock::Timeout=300 install -q -y --no-upgrade "$@"
}

# Põe um arquivo no lugar de outro, só se for diferente, e diz qual. Quem lê nunca vê um pela metade.
mudou=""
por() { # arquivo, lugar, permissão
  if [[ -f "$2" && ! -L "$2" ]] && cmp -s -- "$1" "$2"; then return 0; fi
  install -o root -g root -m "${3:-644}" -- "$1" "$2.novo"
  mv -fT -- "$2.novo" "$2"
  mudou=sim
  echo "Novo: $2"
}

passo=1
if [[ -z "$tem_docker" ]]; then
  instalar docker.io docker-compose-v2
  conferir_docker
elif ! docker compose version > /dev/null 2>&1; then
  # Cada Docker tem o seu pacote do Compose: o do Ubuntu e o do site do Docker.
  compose_do_docker=docker-compose-v2
  ! instalado docker-ce || compose_do_docker=docker-compose-plugin
  instalar "$compose_do_docker"
fi
docker compose version > /dev/null

passo=2
id publicador > /dev/null 2>&1 || useradd --create-home --shell /bin/bash publicador
# Uma conta que já existia com esse nome pode ter mais do que devia.
[[ "$(passwd -S publicador)" == "publicador L "* ]] || falhar "A conta publicador já existia e tem senha. Tire com: sudo passwd -l publicador"
for grupo in $(id -nG publicador); do
  [[ "$grupo" == publicador || "$grupo" == users ]] ||
    falhar "A conta publicador já existia e está no grupo $grupo. Tire com: sudo gpasswd -d publicador $grupo"
done

passo=3
# Uma pasta que já era de outra conta pode ter arquivos que ela ainda muda, e daqui em diante o root os usaria.
for pasta in "$apps" "$apps/$app" "$entrada"; do
  [[ ! -L "$pasta" && (! -e "$pasta" || -d "$pasta") ]] || falhar "$pasta já existe e não é uma pasta."
  if [[ "$pasta" != "$apps" && -d "$pasta" && ! -O "$pasta" && -n "$(ls -A "$pasta")" ]]; then
    falhar "$pasta já existe, tem arquivos e não é do root. Confira o que está nela e mude-a de lugar."
  fi
  # A de /srv/apps vem primeiro: depois dela, só o root mexe nas de dentro.
  [[ "$pasta" == "$apps/juker" && ! -e "$pasta" ]] || install -d -o root -g sudo -m 750 "$pasta"
done
if [[ "$app" == juker && -z "$(ls -A "$apps/juker" 2> /dev/null)" ]]; then
  # Os arquivos do pacote, sem o que é de quem usa o Juker nesta pasta. A pasta só ganha o nome final depois de inteira.
  chegando="$apps/.juker-chegando"
  [[ ! -e "$chegando" ]] || rm -r -- "$chegando"
  install -d -o root -g sudo -m 750 "$chegando"
  tar -C "$pacote" --exclude='./.env*' --exclude=./.versao-anterior --exclude=./copias --mode='u=rwX,go=rX' -cf - . |
    tar -C "$chegando" --no-same-owner --no-overwrite-dir -xf -
  install -m 644 "$pacote/.env.exemplo" "$chegando/.env.exemplo"
  mv -T -- "$chegando" "$apps/juker"
  echo "Nova: $apps/juker, com os arquivos do pacote"
fi
install -d -m 755 "$entrada/sites"

passo=4
if ! instalado ufw; then
  instalar ufw
  # Um ufw que já esteve aqui deixa as regras antigas.
  conferir_regras
fi
# Primeiro libera, e só depois liga: o contrário deixaria a pessoa do lado de fora.
# A regra que já abre o SSH é só repetida: o ufw não a põe de novo, mas completa o IPv6, se faltar. O xargs entende as aspas dela.
for porta in $ssh 80 443; do
  xargs ufw <<< "${regra_do_ssh[$porta]:-allow $porta/tcp}" > /dev/null
done
if ! firewall_fechado; then
  ufw default deny incoming > /dev/null
  firewall_ligado || ufw --force enable > /dev/null
  echo "Ligado: o firewall, fechado para o que não está liberado"
fi

passo=5
instalado unattended-upgrades || instalar unattended-upgrades
# O número alto faz este arquivo valer mais que os do próprio Ubuntu.
cat > "$temporaria/apt" << 'FIM'
// Do preparar-servidor.sh: correções de segurança automáticas, com reinício às 07:00 quando precisar.
APT::Periodic::Enable "1";
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "07:00";
FIM
por "$temporaria/apt" /etc/apt/apt.conf.d/90servidor
systemctl enable --quiet --now apt-daily.timer apt-daily-upgrade.timer
[[ "$(timedatectl show --property=Timezone --value)" == America/Sao_Paulo ]] || timedatectl set-timezone America/Sao_Paulo

# Cifra a cópia antes de ela sair daqui.
instalado age || instalar age
copia="$apps/$app/servidor/copia-diaria.sh"
cat > "$temporaria/service" << FIM
[Unit]
Description=Cópia diária do app $app
# Enquanto o app não tem a cópia dele, não faz nada e não falha.
ConditionFileIsExecutable=$copia
After=docker.service

[Service]
Type=oneshot
ExecStart=$copia
FIM
cat > "$temporaria/timer" << FIM
[Unit]
Description=Cópia diária do app $app, às 04:30

[Timer]
OnCalendar=*-*-* 04:30:00 America/Sao_Paulo
Persistent=true

[Install]
WantedBy=timers.target
FIM
mudou=""
por "$temporaria/service" "/etc/systemd/system/$app-copia.service"
por "$temporaria/timer" "/etc/systemd/system/$app-copia.timer"
[[ -z "$mudou" ]] || systemctl daemon-reload
systemctl enable --quiet --now "$app-copia.timer"

passo=6
# Antes de mexer na entrada, a configuração nova é provada num contêiner à parte, com os sites de todos os apps: um arquivo
# quebrado de um deles derrubaria os outros.
prova="$temporaria/prova"
mkdir "$prova"
cp -r "$pacote/entrada/Caddyfile" "$pacote/geral.caddy" "$entrada/sites" "$prova/"
imagem="$(sed -nE 's/^ +image: +//p' "$pacote/entrada/compose.yaml")"
if ! docker run --rm --network none --tmpfs /registros --tmpfs /data --tmpfs /config -v "$prova:/etc/caddy:ro" "$imagem" \
  caddy validate --config /etc/caddy/Caddyfile > "$temporaria/erro" 2>&1; then
  # Só os erros, com a pasta daqui no lugar da que o Caddy vê.
  sed -E "/^\{\"level\":\"(info|warn)\"/d; s/^\{\"level\":\"error\",\"ts\":[0-9.]+,\"msg\":\"(.*)\"\}\$/\1/; s|/etc/caddy|$entrada|g" "$temporaria/erro" >&2
  falhar "A configuração da entrada não passou na prova. Nada mudou nela, e os sites continuam como estavam. Conserte o arquivo e rode de novo."
fi

rede="entrada-$app"
if ! docker network inspect "$rede" > /dev/null 2>&1; then
  docker network create --internal --ipv6 "$rede" > /dev/null || falhar "O Docker não criou a rede $rede.$dica_do_docker"
  echo "Nova: a rede $rede"
fi
[[ "$(docker network inspect --format '{{.Internal}} {{.EnableIPv6}}' "$rede")" == "true true" ]] ||
  falhar "A rede $rede já existia e sai para a internet, ou não tem IPv6. Veja quem a usa antes de mudar."

# A entrada entra na rede de cada app: as que já estavam no arquivo e a deste.
ligacoes="$entrada/compose.override.yaml"
redes="$({ sed -nE 's/^    name: (entrada-[a-z0-9-]+)$/\1/p' "$ligacoes" 2> /dev/null || true; echo "$rede"; } | sort -u)"
{
  echo "# Escrito pelo preparar-servidor.sh: a rede que a entrada divide com cada app."
  printf '%s\n' "services:" "  caddy:" "    networks:" "      default:"
  while IFS= read -r nome; do printf '      %s:\n' "$nome"; done <<< "$redes"
  echo "networks:"
  while IFS= read -r nome; do printf '  %s:\n    name: %s\n    external: true\n' "$nome" "$nome"; done <<< "$redes"
} > "$temporaria/compose.override.yaml"
cp "$pacote/entrada/compose.yaml" "$pacote/entrada/Caddyfile" "$pacote/geral.caddy" "$temporaria/"

cd "$entrada"
# O Compose só refaz a entrada se a configuração dela mudou. O Caddyfile novo vale pelo reload, que não derruba ninguém e,
# com um igual, não faz nada.
subir_entrada() {
  local fim=$((SECONDS + 30))
  docker compose up -d || return 1
  until docker compose exec -T caddy wget -q -T 2 -O /dev/null http://127.0.0.1:2019/config/ < /dev/null > /dev/null 2>&1; do
    ((SECONDS < fim)) || return 1
    sleep 1
  done
  docker compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile < /dev/null
}

mkdir "$temporaria/antes"
arquivos=(compose.yaml Caddyfile geral.caddy compose.override.yaml)
for arquivo in "${arquivos[@]}"; do
  [[ ! -f "$arquivo" ]] || cp "$arquivo" "$temporaria/antes/"
done
for arquivo in "${arquivos[@]}"; do
  por "$temporaria/$arquivo" "$entrada/$arquivo"
done
if ! subir_entrada; then
  docker compose logs --no-log-prefix --tail 20 caddy >&2 || true
  # Se ela já funcionava, volta a ser como era: dela dependem os sites de todos os apps.
  if [[ -f "$temporaria/antes/compose.yaml" ]]; then
    echo "Voltando a entrada para como estava." >&2
    for arquivo in "${arquivos[@]}"; do
      [[ ! -f "$temporaria/antes/$arquivo" ]] || por "$temporaria/antes/$arquivo" "$entrada/$arquivo" >&2
    done
    subir_entrada || echo "A entrada de antes também não subiu." >&2
  fi
  falhar "A entrada não ficou no ar.$dica_do_docker"
fi

passo=7
instalado git || instalar git
por "$pacote/servidor/porteiro.sh" /usr/local/bin/porteiro 755
por "$pacote/servidor/publicar-app.sh" /usr/local/sbin/publicar-app 755
install -d -m 755 /etc/apps "$configuracao"
printf '%s\n' "repositorio=https://github.com/$repositorio.git" "imagem=ghcr.io/${repositorio,,}" > "$temporaria/app.conf"
echo "publicar namespaces=\"git\" $de_quem_assina" > "$temporaria/assinantes"
por "$temporaria/app.conf" "$configuracao/app.conf"
por "$temporaria/assinantes" "$configuracao/assinantes"

# O único poder da conta que publica, sem senha. O publicar-app recusa todo pedido que não conhece.
mkdir -p /etc/sudoers.d
echo "publicador ALL=(root) NOPASSWD: /usr/local/sbin/publicar-app" > "$temporaria/sudo"
por "$temporaria/sudo" /etc/sudoers.d/publicar-app 440

# A casa dela passa a ser do root: dona da pasta, ela trocaria a linha da chave, ou o que a shell lê antes do porteiro.
[[ ! -L "$casa" && ! -L "$casa/.ssh" ]] || falhar "A pasta $casa, ou a .ssh dela, é um link. Confira o que é e mude-a de lugar."
chown -hR root "$casa"
chmod -R go-w "$casa"
install -d -m 755 "$casa/.ssh"
# Uma linha por app. As dos outros ficam como estão.
if ! grep -qsxF "$do_app$do_github" "$chaves"; then
  { grep -vF "$do_app" "$chaves" 2> /dev/null || true; echo "$do_app$do_github"; } > "$temporaria/chaves"
  por "$temporaria/chaves" "$chaves"
fi
if [[ "$(grep -cF "$do_github" "$chaves")" != 1 ]]; then
  echo "Aviso: essa chave do GitHub já é a de outro app, e o SSH só usa a primeira linha dela. Crie uma para cada app e rode de novo." >&2
fi
passo=""

echo "Pronto: o servidor está preparado para o app $app."
if [[ "$app" == juker && ! -e "$apps/juker/.env" ]]; then
  echo "Agora rode: sudo $apps/juker/preparar.sh servidor"
fi
