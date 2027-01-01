#!/usr/bin/env bash
# Faz de um contêiner privilegiado um servidor para os testes de publicação, antes de qualquer script do Juker rodar nele.
# São de verdade: o Docker e o Compose, só deste contêiner, o sshd, o sudo, o git, as contas e as pastas.
# São de mentira, de tests/Juker.CiTests/Server/FakeServer: o firewall, o systemd, o fuso e o espaço livre, que são da máquina.
# O "GitHub" é um repositório em /github, e o registro de imagens atende em 127.0.0.1:5000.
#
# Uso: ligar.sh docker      liga o Docker, e quem chama carrega nele as imagens
#      ligar.sh servidor    o resto
set -euo pipefail
fonte=/falso/fonte
estado=/falso/estado

ligar_docker() {
  # Com os processos numa divisão só deles, o Docker daqui pode criar as dos contêineres, com limite de memória
  if [[ -f /sys/fs/cgroup/cgroup.controllers ]]; then
    mkdir -p /sys/fs/cgroup/teste
    xargs -rn1 < /sys/fs/cgroup/cgroup.procs > /sys/fs/cgroup/teste/cgroup.procs 2> /dev/null || true
    sed 's/ / +/g; s/^/+/' /sys/fs/cgroup/cgroup.controllers > /sys/fs/cgroup/cgroup.subtree_control
  fi
  setsid dockerd > /var/log/dockerd.log 2>&1 < /dev/null &
  local fim=$((SECONDS + 60))
  until docker version > /dev/null 2>&1; do
    ((SECONDS < fim)) || { tail -n 30 /var/log/dockerd.log >&2; exit 1; }
    sleep 0.1
  done
}

# O que é da máquina, e não deste contêiner.
por_mentiras() {
  mkdir -p "$estado/redes" /usr/share/zoneinfo
  : | tee "$estado"/{chamadas,pacotes,portas,conteineres,firewall-regras} > /dev/null
  printf '%s\n' ssh.service docker.service ufw.service > "$estado/unidades-ligadas"
  for nome in systemctl timedatectl; do install -m 755 "$fonte/comandos/$nome" "/usr/local/sbin/$nome"; done
  install -m 755 "$fonte/pacote" /usr/local/sbin/pacote
  for nome in ufw unattended-upgrades; do pacote "$nome" installed; done
  # No lugar do de verdade: um programa do servidor pode não procurar em /usr/local.
  echo 20480 > "$estado/disco-livre"
  install -m 755 "$fonte/comandos/df" /usr/bin/df
}

ligar_servidor() {
  por_mentiras
  useradd --create-home --shell /bin/bash --groups sudo ana
  ssh-keygen -q -A
  mkdir -p /run/sshd
  /usr/sbin/sshd
  docker run --detach --name registro --network host --restart always "$(< /teste/imagem-do-registro)" > /dev/null

  # As chaves de quem assina, de outra pessoa e do GitHub, sorteadas agora
  install -d -m 700 /chaves
  for nome in assina outra github; do ssh-keygen -q -t ed25519 -N '' -C "$nome" -f "/chaves/$nome"; done

  # O repositório, como o GitHub o serve
  git init -q --bare -b main /github/bar/juker.git
  git -C /github/bar/juker.git config uploadpack.allowFilter true
  git -C /github/bar/juker.git config uploadpack.allowAnySHA1InWant true
  git -C /github/bar/juker.git config http.receivepack true

  # O clone da primeira instalação: o deploy/ de verdade, com o que o teste precisa mudar
  mkdir -p /codigo /chave /parar
  cp -r /original /codigo/deploy
  chown -R root:root /codigo
  /teste/adaptar.sh /codigo/deploy
}

"ligar_$1"
