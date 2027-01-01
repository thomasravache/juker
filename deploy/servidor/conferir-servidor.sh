#!/usr/bin/env bash
# Confere se o servidor continua dentro das regras. Só lê, e de um segredo só diz que ele existe.
#
# Uso: sudo ./conferir-servidor.sh    uma linha por item: ok, aviso ou grave
# Saída: 0 = tudo certo | 1 = há aviso | 2 = há grave
set -euo pipefail

pacote="$(dirname "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")")"
# shellcheck source=../comum.bash
source "$pacote/comum.bash"
# Os programas respondem em inglês em qualquer servidor.
export LC_ALL=C

[[ $# -eq 0 ]] || falhar "Uso: sudo ./conferir-servidor.sh"
[[ $EUID -eq 0 ]] || falhar "Rode com sudo."

pior=0
ok() { printf 'ok     %s\n' "$1"; }
aviso() {
  printf 'aviso  %s\n' "$1"
  ((pior >= 1)) || pior=1
}
grave() {
  printf 'grave  %s\n' "$1"
  pior=2
}
# Uma linha ok se não há nada fora da regra; senão, uma do nível dado, com tudo o que há.
conferir() { # nível, o que está certo, o que está errado, o que há de errado, o que fazer
  if [[ -z "$4" ]]; then ok "$2"; else "$1" "$3: $(sort -u <<< "$4" | paste -sd ' ' | sed 's/ /, /g'). $5"; fi
}

# Um erro no meio deixaria itens sem linha, e ninguém notaria.
terminou=""
trap '[[ -n "$terminou" ]] || { grave "a conferência parou no meio: os itens que faltam não foram vistos"; exit 2; }' EXIT

mapfile -t contas < <(getent passwd | cut -d: -f1)
mapfile -t com_terminal < <(getent passwd | awk -F: '$7 !~ /(nologin|false)$/ { print $1 }')

# --- Quem entra ---

# A regra pode mudar de uma conta para outra, num bloco Match: por isso pergunta conta por conta.
com_senha="" root_entra="" sem_resposta=""
for conta in "${com_terminal[@]}"; do
  regras="$(sshd -T -C "user=$conta,host=exemplo,addr=203.0.113.1" 2> /dev/null)" || sem_resposta=sim
  if [[ $'\n'"$regras"$'\n' == *$'\n'@(password|kbdinteractive)"authentication yes"$'\n'* ]]; then com_senha+="$conta"$'\n'; fi
  if [[ "$conta" == root && $'\n'"$regras"$'\n' != *$'\npermitrootlogin no\n'* ]]; then root_entra=sim; fi
done
if [[ -n "$sem_resposta" ]]; then
  grave "SSH: não consegui ler a configuração, e não sei se ele aceita senha nem se o root entra. Rode: sudo sshd -t"
else
  conferir grave "SSH não aceita senha, só chave" "SSH aceita senha" "${com_senha%$'\n'}" "Veja \"Proteger o acesso\" no roteiro."
  if [[ -z "$root_entra" ]]; then
    ok "root não entra por SSH"
  else
    grave "root entra por SSH. Veja \"Proteger o acesso\" no roteiro."
  fi
fi

# Quem está no grupo docker manda no servidor inteiro, sem senha.
IFS=: read -r _ _ numero membros <<< "$(getent group docker || true)"
no_grupo="${membros//,/$'\n'}"
if [[ -n "$numero" ]]; then no_grupo+="$(getent passwd | awk -F: -v grupo="$numero" '$4 == grupo { print "\n" $1 }')"; fi
conferir grave "ninguém no grupo docker" "há conta no grupo docker" "$(sed '/^$/d' <<< "$no_grupo")" \
  "Tire cada uma com: sudo gpasswd -d CONTA docker"

# A única linha sem senha é a da publicação: a conta publicador, e um programa só.
sem_senha="" sem_resposta=""
for conta in "${contas[@]}"; do
  [[ "$conta" != root ]] || continue
  poderes="$(sudo -l -U "$conta" 2> /dev/null || true)"
  # O sudo responde até por quem não tem poder nenhum.
  [[ -n "$poderes" ]] || sem_resposta=sim
  if [[ "$conta" == publicador ]]; then
    poderes="$(sed -E '/^ *\(root\) NOPASSWD: \/usr\/local\/sbin\/publicar-app$/d' <<< "$poderes")"
  fi
  if [[ "$poderes" == *NOPASSWD* || "$poderes" == *"!authenticate"* ]]; then sem_senha+="$conta"$'\n'; fi
done
if [[ -n "$sem_resposta" && -z "$sem_senha" ]]; then
  grave "sudo: não consegui ler as regras, e não sei se alguma conta o usa sem senha. Rode: sudo visudo -c"
else
  conferir grave "sudo sempre pede senha, menos para publicar" "há sudo sem senha" "${sem_senha%$'\n'}" \
    "Veja \"Proteger o acesso\" no roteiro."
fi

# --- O que os contêineres podem ---

privilegiados="" com_socket="" publicadas=""
if conteineres="$(docker ps --all --quiet 2> /dev/null)"; then
  for codigo in $conteineres; do
    # A primeira linha é do contêiner; as outras, uma por pasta montada e uma por porta publicada.
    descricao="$(docker inspect --format '{{.Name}}|{{.HostConfig.Privileged}}|{{index .Config.Labels "com.docker.compose.project"}}/{{index .Config.Labels "com.docker.compose.service"}}
{{range .Mounts}}pasta {{.Source}}
{{end}}{{range .NetworkSettings.Ports}}{{range .}}porta {{.HostPort}} {{.HostIp}}
{{end}}{{end}}' "$codigo" 2> /dev/null)" || continue
    IFS='|' read -r nome privilegiado servico <<< "${descricao%%$'\n'*}"
    nome="${nome#/}"
    [[ "$privilegiado" != true ]] || privilegiados+="$nome"$'\n'
    while IFS= read -r linha; do
      case "$linha" in
        # A pasta em volta do docker.sock dá no mesmo que ele.
        "pasta "*/docker.sock | "pasta /run" | "pasta /var/run" | "pasta /")
          [[ "$servico" == painel/filtro ]] || com_socket+="$nome"$'\n'
          ;;
        "porta "*" 127."* | "porta "*" ::1") ;;
        "porta "*)
          read -r _ porta _ <<< "$linha"
          publicadas+="$porta $nome"$'\n'
          ;;
      esac
    done <<< "${descricao#*$'\n'}"
  done
  conferir grave "nenhum contêiner privilegiado" "há contêiner privilegiado" "${privilegiados%$'\n'}" \
    "Quem o invadir manda no servidor: tire o privileged do compose.yaml dele."
  conferir grave "docker.sock só no filtro do painel" "há contêiner com o docker.sock" "${com_socket%$'\n'}" \
    "Quem o invadir manda no servidor: tire essa pasta do compose.yaml dele."
else
  grave "o Docker não respondeu: não sei se há contêiner privilegiado, com docker.sock ou com porta pública. Rode: sudo systemctl status docker"
fi

# --- Firewall e portas ---

firewall="$(ufw status verbose 2> /dev/null || true)"
firewall_certo=""
if [[ "$firewall" == "Status: active"* && "$firewall" =~ Default:\ (deny|reject)\ \(incoming\) ]]; then
  firewall_certo=sim
  ok "firewall ligado"
else
  grave "firewall desligado, ou aberto por padrão. Rode de novo o preparar-servidor.sh e confira com: sudo ufw status verbose"
fi

# São públicas: as que o firewall libera para qualquer um, as do Docker, que passam por fora dele e, sem firewall, todas.
permitidas=" $(portas_do_ssh | paste -sd ' ') 80 443 "
a_mais=""
somar() { # porta e de onde ela vem
  [[ "$permitidas" == *" $1 "* ]] || a_mais+="$1${2:+ ($2)}"$'\n'
}
while read -r porta nome; do [[ -z "$porta" ]] || somar "$porta" "$nome"; done <<< "$publicadas"
while IFS= read -r linha; do
  [[ "$linha" =~ ^(.*[^ ])\ +(ALLOW|LIMIT)\ IN\ +Anywhere ]] || continue
  alvo="${BASH_REMATCH[1]}"
  portas=""
  for parte in $alvo; do
    if [[ "$parte" =~ ^([0-9]+([,:][0-9]+)*)(/(tcp|udp))?$ ]]; then portas="${BASH_REMATCH[1]}"; fi
  done
  # Uma regra sem porta libera todas.
  for porta in ${portas//,/ }; do somar "$porta" "regra do firewall"; done
  [[ -n "$portas" ]] || somar todas "regra do firewall"
done <<< "$firewall"
if [[ -z "$firewall_certo" ]]; then
  while read -r _ porta programa _; do [[ -z "$porta" ]] || somar "$porta" "$programa"; done <<< "$(portas_abertas)"
fi
if [[ -z "$a_mais" ]]; then
  ok "nenhuma porta pública além das do SSH, 80 e 443"
else
  grave "há porta pública a mais: $(sort -u <<< "${a_mais%$'\n'}" | paste -sd ';' | sed 's/;/, /g'). Se é do Docker, tire ou ponha 127.0.0.1: na frente dela no compose.yaml. Se é regra do firewall: sudo ufw delete allow PORTA"
fi

# --- Segredos de quem desenvolve: o servidor não é lugar para eles ---

com_chave="" com_login=""
while IFS=: read -r conta _ _ _ _ casa _; do
  [[ -d "$casa" ]] || continue
  # Só o nome da conta sai daqui: o do arquivo é ela quem escolhe.
  if [[ -n "$(find "$casa/.ssh/" -maxdepth 1 -name 'id_*' ! -name '*.pub' -print -quit 2> /dev/null)" ]]; then com_chave+="$conta"$'\n'; fi
  for arquivo in .config/gh/hosts.yml .git-credentials .claude/.credentials.json; do
    if [[ -e "$casa/$arquivo" ]]; then com_login+="$conta ($arquivo)"$'\n'; fi
  done
done <<< "$(getent passwd)"
conferir grave "nenhuma chave privada de SSH guardada aqui" "há chave privada de SSH na conta" "${com_chave%$'\n'}" \
  "Troque essa chave onde ela é usada e apague-a daqui."
if [[ -z "$com_login" ]]; then
  ok "nenhum login de ferramenta de desenvolvimento guardado aqui"
else
  grave "há login de ferramenta de desenvolvimento na conta: $(paste -sd ';' <<< "${com_login%$'\n'}" | sed 's/;/, /g'). Saia dessa ferramenta, apague o arquivo e troque a credencial."
fi

# --- Manutenção ---

if [[ -e /var/run/reboot-required ]]; then
  aviso "há um reinício pendente. Ele acontece sozinho às 07:00, ou rode com o bar fechado: sudo reboot"
else
  ok "nenhum reinício pendente"
fi

ligado() { systemctl is-enabled --quiet "$1" 2> /dev/null && systemctl is-active --quiet "$1"; }
configuracao="$(apt-config dump)"
correcoes=sim
for nome in Update-Package-Lists Unattended-Upgrade; do
  [[ "$configuracao" =~ APT::Periodic::$nome\ \"([^\"]*)\" && "${BASH_REMATCH[1]}" != @(|0) ]] || correcoes=""
done
for unidade in apt-daily.timer apt-daily-upgrade.timer; do ligado "$unidade" || correcoes=""; done
if [[ -n "$correcoes" ]]; then
  ok "correções de segurança automáticas ligadas"
else
  aviso "correções de segurança automáticas desligadas. Rode de novo o preparar-servidor.sh."
fi

# Cada pasta de /srv/apps é um app, menos a entrada e o painel, que não têm dados para copiar.
sem_copia=""
for pasta in /srv/apps/*/; do
  app="$(basename "$pasta")"
  [[ -d "$pasta" && "$app" != entrada && "$app" != painel ]] || continue
  ligado "$app-copia.timer" || sem_copia+="$app"$'\n'
done
conferir aviso "cópia das 04:30 ligada em todos os apps" "cópia das 04:30 desligada" "${sem_copia%$'\n'}" \
  "Rode de novo o preparar-servidor.sh com o nome do app."

# A correção automática não alcança o Docker. Ele é o docker.io, do Ubuntu, ou o docker-ce, do site do Docker.
versoes="$(apt-cache policy docker.io docker-ce 2> /dev/null | awk '
  /^[^ ]/ { pacote = $1 }
  $1 == "Installed:" { instalada = $2 }
  $1 == "Candidate:" && instalada != "(none)" && !vista[pacote]++ { print instalada, $2; exit }' || true)"
read -r instalada nova <<< "$versoes"
if [[ -z "$instalada" ]]; then
  aviso "não achei o pacote do Docker, e não sei se há versão nova dele. Confira à mão: docker version"
elif [[ "$instalada" == "$nova" ]]; then
  ok "Docker na versão mais nova do Ubuntu daqui"
else
  aviso "há versão nova do Docker esperando: $nova. Veja \"Todo mês\" no roteiro."
fi

# Uma versão LTS, a de abril de ano par, tem 5 anos de suporte padrão, até maio; as outras, 9 meses.
sistema="$(. /etc/os-release && echo "$ID $VERSION_ID")"
if [[ "$sistema" =~ ^ubuntu\ ([0-9]{2})\.([0-9]{2})$ ]]; then
  versao="${sistema#ubuntu }"
  ano=$((2000 + 10#${BASH_REMATCH[1]})) mes=$((10#${BASH_REMATCH[2]}))
  if ((ano % 2 == 0 && mes == 4)); then ano=$((ano + 5)) mes=5; else mes=$((mes + 9)); fi
  if ((mes > 12)); then ano=$((ano + 1)) mes=$((mes - 12)); fi
  if ((ano * 100 + mes <= $(date -d '6 months' +%Y%m))); then
    aviso "Ubuntu $versao: o suporte padrão acaba em $(printf '%02d/%d' "$mes" "$ano"). Veja \"Trocar o Ubuntu\" no roteiro."
  else
    ok "Ubuntu $versao, com suporte padrão até $(printf '%02d/%d' "$mes" "$ano")"
  fi
else
  aviso "não sei até quando este sistema tem suporte: ele não é um Ubuntu que eu conheça"
fi

livre="$(df -B1 --output=avail / | tail -n 1 | tr -d ' ')"
if ((livre < 10 * 1024 * 1024 * 1024)); then
  aviso "menos de 10 GB de disco livre: $((livre / 1024 / 1024 / 1024)) GB. Veja \"Todo mês\" no roteiro."
else
  ok "disco com $((livre / 1024 / 1024 / 1024)) GB livres"
fi

terminou=sim
exit "$pior"
