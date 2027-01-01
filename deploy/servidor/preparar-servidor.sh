#!/usr/bin/env bash
# Prepara um servidor Ubuntu, novo ou já em uso, para receber um app atrás da entrada comum. Só acrescenta o que falta e troca o
# que ele mesmo pôs e mudou: pode rodar quantas vezes quiser. O que tira acesso de alguém fica no docs/operations.md.
#
# Uso: sudo ./preparar-servidor.sh [app]    sem dizer o app, é o juker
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
conferir_docker() {
  local versao
  versao="$(docker version --format '{{.Server.Version}}')" || falhar "Passo 1: o Docker está instalado, mas não responde."
  if [[ ! "$versao" =~ ^([0-9]+)\. ]] || ((BASH_REMATCH[1] < 27)); then
    falhar "Passo 1: o Docker daqui é o $versao, e precisa ser o 27 ou mais novo. Atualize-o com os apps parados e rode de novo."
  fi
}
tem_docker=""
if command -v docker > /dev/null; then
  tem_docker=sim
  conferir_docker
fi

# 6. As portas 80 e 443 são da entrada.
ocupantes="$(portas_abertas)" || falhar "Não consegui ver as portas abertas. Nada foi mudado."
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

# 4. Com o firewall já ligado, nada fecha agora. A porta publicada pelo Docker passa por fora dele e também não fecha.
ssh="$(portas_do_ssh)"
[[ -n "$ssh" ]] || falhar "Passo 4: não achei a porta do SSH. Sem ela, o firewall deixaria você do lado de fora. Nada foi mudado."
firewall_ligado() { [[ "$(ufw status 2> /dev/null)" == "Status: active"* ]]; }
vao_fechar=" nenhuma"
if ! firewall_ligado; then
  # As que já têm uma regra continuam abertas. As três de UDP lá embaixo são as que o Ubuntu usa para pegar o próprio endereço e
  # achar vizinhos: o ufw nunca as fecha.
  liberadas="$(ufw show added 2> /dev/null | sed -nE 's/^ufw (allow|limit) (in )?([0-9]+(\/(tcp|udp))?)( comment .*)?$/\3/p' || true)"
  continuam="${ssh//$'\n'//tcp }/tcp 80/tcp 443/tcp ${liberadas//$'\n'/ }"
  vao_fechar="$(awk -v continuam="$continuam" '
    BEGIN { split(continuam, lista, " "); for (i in lista) fica[lista[i]] = 1 }
    $3 == "docker-proxy" || $2 in fica || $2 "/" $1 in fica { next }
    $1 == "udp" && ($2 == 68 || $2 == 546 || $2 == 5353) { next }
    !vista[$1 $2]++ { print "       " $2 ($1 == "udp" ? "/udp" : "") " (" $3 ")" }
  ' <<< "$ocupantes")"
  # Uma por linha, embaixo do título; sem nenhuma, na mesma linha.
  if [[ -n "$vao_fechar" ]]; then vao_fechar=$'\n'"$vao_fechar"; else vao_fechar=" nenhuma"; fi
fi

cat << FIM
Isto prepara este servidor para o app $app. O que já estiver certo fica como está.
  1. Docker e Compose: instala, se não houver
  2. conta publicador: sem senha, sem sudo e fora do grupo docker
  3. pastas $apps, $apps/$app e $entrada: do root, e só o grupo sudo lê
  4. firewall ligado, aberto só para o SSH (${ssh//$'\n'/, }) e para o site (80 e 443)
     Portas abertas hoje que vão fechar:$vao_fechar
  5. correções de segurança automáticas, com reinício às 07:00 quando precisar; horário de São Paulo; cópia do $app às 04:30
  6. rede entrada-$app, e a entrada nas portas 80 e 443. Se ela já está no ar, os sites param por uns 2 segundos
FIM
read -rp "Digite PREPARAR para continuar: " resposta || true
[[ "$resposta" == PREPARAR ]] || falhar "Nada foi mudado."

# --- Os passos ---

lista_nova=""
# Nunca troca a versão de um pacote que já está aqui, nem reinicia serviço: os apps continuam no ar.
instalar() {
  if [[ -z "$lista_nova" ]]; then
    apt-get -o DPkg::Lock::Timeout=300 update -q
    lista_nova=sim
  fi
  NEEDRESTART_MODE=l apt-get -o DPkg::Lock::Timeout=300 install -q -y --no-upgrade "$@"
}

# Põe um arquivo no lugar de outro, só se for diferente, e diz qual. Quem lê nunca vê um pela metade.
mudou=""
por() {
  if [[ -f "$2" && ! -L "$2" ]] && cmp -s -- "$1" "$2"; then return 0; fi
  install -o root -g root -m 644 -- "$1" "$2.novo"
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
  ! dpkg -s docker-ce > /dev/null 2>&1 || compose_do_docker=docker-compose-plugin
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
dpkg -s ufw > /dev/null 2>&1 || instalar ufw
# Primeiro libera, e só depois liga: o contrário deixaria a pessoa do lado de fora.
for porta in $ssh 80 443; do
  ufw allow "$porta/tcp" > /dev/null
done
if ! firewall_ligado; then
  ufw default deny incoming > /dev/null
  ufw --force enable > /dev/null
  echo "Ligado: o firewall"
fi

passo=5
dpkg -s unattended-upgrades > /dev/null 2>&1 || instalar unattended-upgrades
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
rede="entrada-$app"
if ! docker network inspect "$rede" > /dev/null 2>&1; then
  docker network create --internal --ipv6 "$rede" > /dev/null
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
  falhar "A entrada não ficou no ar."
fi
passo=""

echo "Pronto: o servidor está preparado para o app $app."
if [[ "$app" == juker && ! -e "$apps/juker/.env" ]]; then
  echo "Agora rode: sudo $apps/juker/preparar.sh servidor"
fi
