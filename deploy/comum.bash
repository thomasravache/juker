# O que os scripts do pacote e os do servidor têm em comum. Não se roda sozinho: eles leem este arquivo.
# shellcheck shell=bash

falhar() { # o que houve, e a saída, se não for 1
  echo "$1" >&2 || true
  exit "${2:-1}"
}

# Só um entre atualizar.sh, copia.sh e restaurar.sh roda por vez. A reserva é um flock na própria pasta, pelo descritor 9, e
# acaba com o script, até quando ele morre. O copia.sh chamado por outro script recebe o descritor dele e passa.
reservar() {
  flock -n 9 || falhar "Outro comando do Juker está rodando nesta pasta. Espere ele terminar e tente de novo."
}

# Entra na pasta do pacote e a reserva.
entrar_na_pasta() {
  cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")" || exit 1
  [[ -f .env ]] || falhar "Falta o .env. Rode ./preparar.sh primeiro."
  [[ /proc/self/fd/9 -ef . ]] || exec 9< .
  reservar

  espera="${JUKER_WAIT_SECONDS:-90}"
  [[ "$espera" =~ ^[1-9][0-9]*$ ]] || falhar "JUKER_WAIT_SECONDS é um número inteiro de segundos."

  # Vale o que está no .env: o Compose daria preferência a uma variável de mesmo nome exportada no terminal de quem chamou.
  unset JUKER_DOMAIN JUKER_CONTACT JUKER_DB_PASSWORD JUKER_IMAGE JUKER_PUBLIC_URL YOUTUBE_API_KEY JUKER_ALERTS_URL \
    JUKER_HTTP_PORT JUKER_HTTPS_PORT JUKER_SUBNET_V4 JUKER_SUBNET_V6 JUKER_ENTRADA_V4 JUKER_ENTRADA_V6 \
    COPIA_CHAVE_PUBLICA COPIA_B2_BALDE COPIA_B2_CHAVE_ID COPIA_B2_CHAVE COPIA_SINAL_URL COMPOSE_FILE
}

# docker compose. Com protegido=sim, ele vai até o fim mesmo com Ctrl+C ou terminal fechado: roda em outra sessão, porque
# ouve o Ctrl+C mesmo quando nasce ignorando, e só depois mostra o que disse, porque não sobe nada se a tela sumiu.
protegido=""
compose() {
  if [[ -z "$protegido" ]]; then
    docker compose "$@"
    return
  fi
  local saida codigo=0
  saida="$(
    trap '' INT TERM HUP PIPE
    setsid -w docker compose "$@" < /dev/null 2>&1
  )" || codigo=$?
  [[ -z "$saida" ]] || echo "$saida" >&2 || true
  return "$codigo"
}

# Daqui em diante, nada interrompe o script.
proteger() {
  trap '' INT TERM HUP PIPE
  protegido=sim
}

# Espera o Juker responder que está pronto, por dentro da rede do pacote.
esperar() {
  local fim=$((SECONDS + espera))
  # Num subshell: sem ele, um Ctrl+C aqui faria o script se despedir com a tela ainda desviada para /dev/null.
  until (compose exec -T caddy \
    wget -q -T 5 -O /dev/null http://juker:8080/health/ready < /dev/null) > /dev/null 2>&1; do
    ((SECONDS < fim)) || return 1
    sleep 2
  done
}

# O pacote está mesmo aqui? O dpkg -s também diz que sim para um removido que deixou a configuração.
instalado() { [[ "$(dpkg-query -W -f '${db:Status-Status}' "$1" 2> /dev/null)" == installed ]]; }

# As portas que alguém atende, uma por linha: tipo, porta, programa e processo. Só com a palavra "todas" entram as que atendem
# apenas o próprio servidor. Quem dá nome ao programa pode ser qualquer conta: daqui só saem letras, números, ponto e traço.
portas_abertas() {
  local tipo saida atende porta endereco quem programa processo
  for tipo in tcp udp; do
    saida="$(ss "-Hln${tipo:0:1}p")" || return 1
    while read -r _ _ _ atende _ quem; do
      [[ -n "$atende" ]] || continue
      porta="${atende##*:}"
      endereco="${atende%:*}"
      endereco="${endereco//[\[\]]/}"
      [[ "${1:-}" == todas || ! "${endereco%%%*}" =~ ^(127\.|::1$|::ffff:127\.) ]] || continue
      programa="" processo=""
      if [[ "$quem" =~ \(\(\"(.*)\",pid=([0-9]+) ]]; then
        programa="${BASH_REMATCH[1]%%\"*}"
        programa="${programa//[^A-Za-z0-9._-]/}"
        processo="${BASH_REMATCH[2]}"
      fi
      echo "$tipo $porta ${programa:-desconhecido} ${processo:-0}"
    done <<< "$saida"
  done
}

# A configuração do SSH que vale para todos, sem nenhum bloco Match. O sshd só responde com a pasta dele em /run, que no Ubuntu
# 24.04 some num reinício e só volta na primeira conexão. Ele ignora o bloco que pede um dado que não recebeu, menos o de porta
# (LocalPort), que o faz parar: por isso vai uma porta, e é uma em que o SSH não atende.
configuracao_do_ssh() {
  [[ -d /run/sshd ]] || mkdir -m 755 /run/sshd
  sshd -T -C lport=65535 2> /dev/null
}

# As portas em que o SSH atende: a da configuração, a do programa que está no ar e a do systemd, que no Ubuntu 24.04 abre a
# porta no lugar dele. Um programa só vale como SSH se for do root: o nome, qualquer conta pode usar.
portas_do_ssh() {
  local tipo porta programa processo
  {
    { configuracao_do_ssh || true; } | sed -n 's/^port //p'
    while read -r tipo porta programa processo; do
      if [[ "$tipo $programa" == "tcp sshd" && -O "/proc/$processo" ]]; then echo "$porta"; fi
    done <<< "$(portas_abertas)"
    if systemctl is-active --quiet ssh.socket; then
      systemctl show ssh.socket --property=Listen | sed -nE 's/.*[:=]([0-9]+) \(Stream\)$/\1/p'
    fi
  } | sort -un
}

# Separa uma linha do "ufw show added" em regra_acao, regra_de (de quem) e regra_alvos (as portas, como "22/tcp 80"). Sem alvo, a
# regra vale para todas as portas. O que não trata de quem chega ao servidor, como "route" e "out", fica sem ação.
# shellcheck disable=SC2034 # quem usa estas três é o script que chama
ler_regra() {
  local palavras nome="" protocolo="" i
  read -ra palavras <<< "${1%% comment *}"
  regra_acao="${palavras[1]:-}" regra_de=any regra_alvos=""
  [[ "$regra_acao" == @(allow|limit|deny|reject) && "${palavras[2]:-}" != out ]] || regra_acao=""
  for ((i = 2; i < ${#palavras[@]}; i++)); do
    case "${palavras[i]}" in
      in | log | log-all | app) ;;
      on | to) i=$((i + 1)) ;;
      proto) protocolo="/${palavras[++i]}" ;;
      port) regra_alvos="${palavras[++i]}" ;;
      from)
        regra_de="${palavras[++i]}"
        # A porta de quem chama não diz nada das daqui.
        [[ "${palavras[i + 1]:-}" != port ]] || i=$((i + 2))
        ;;
      *) nome+="${nome:+ }${palavras[i]}" ;;
    esac
  done
  if [[ "$nome" =~ ^[0-9:,]+(/[a-z]+)?$ ]]; then
    regra_alvos="$nome"
  elif [[ -n "$nome" ]]; then
    # Um programa que o ufw conhece, como OpenSSH ou 'Nginx Full'. Se ele não disser as portas, fica o nome.
    regra_alvos="$(ufw app info "${nome//\'/}" 2> /dev/null | sed -n '/^Ports\{0,1\}:/,$ s/^  //p' | paste -sd ' ' || true)"
    regra_alvos="${regra_alvos:-$nome}"
  elif [[ -n "$regra_alvos" ]]; then
    regra_alvos+="$protocolo"
  fi
}

# A regra que o ler_regra leu vale para esta porta, em TCP? Um nome que o ufw não explica conta como sim.
alcanca() { # porta
  local alvo faixa
  [[ -n "$regra_alvos" ]] || return 0
  for alvo in $regra_alvos; do
    [[ "$alvo" != */udp ]] || continue
    alvo="${alvo%/tcp}"
    [[ "$alvo" =~ ^[0-9:,]+$ ]] || return 0
    for faixa in ${alvo//,/ }; do
      if (($1 >= ${faixa%:*} && $1 <= ${faixa#*:})); then return 0; fi
    done
  done
  return 1
}
