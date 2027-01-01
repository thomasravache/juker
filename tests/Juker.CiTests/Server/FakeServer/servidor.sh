#!/usr/bin/env bash
# Faz de um contêiner Ubuntu descartável um servidor de mentira, para os testes dos scripts de deploy/servidor/.
#
# Uso, dentro do contêiner: servidor.sh limpo    acabou de ser criado: sem Docker, sem firewall, no fuso UTC
#                           servidor.sh em-uso   SSH na porta 2222, Docker, um app no ar em 127.0.0.1:8080 e a 3000 aberta
#                           servidor.sh certo    o Juker e a entrada no ar, e tudo dentro das regras
#
# Os comandos falsos ficam na frente no PATH e guardam tudo em /falso/estado. Contas, pastas e arquivos de /etc são de verdade.
set -euo pipefail
fonte=/falso/fonte
estado=/falso/estado
mundo="$1"

mkdir -p "$estado/redes" /usr/share/zoneinfo /run/sshd
: | tee "$estado"/{chamadas,pacotes,portas,conteineres,unidades-ligadas,firewall-regras} > /dev/null
ln -sfn /usr/share/zoneinfo/Etc/UTC /etc/localtime
for comando in "$fonte"/comandos/*; do
  nome="$(basename "$comando")"
  [[ "$mundo" == limpo && "$nome" == @(docker|ufw) ]] || install -m 755 "$comando" "/usr/local/sbin/$nome"
done
for nome in apt apt-cache; do ln -sf apt-get "/usr/local/sbin/$nome"; done
install -m 755 "$fonte"/{retrato,rodar-unidade,pacote,passa} /usr/local/sbin/
# Só a imagem do Docker tem este arquivo: ele desliga as atualizações automáticas, e um servidor de verdade não o tem
rm -f /etc/apt/apt.conf.d/docker-disable-periodic-update

useradd --create-home --shell /bin/bash --groups sudo ana
echo 'ana:senha-da-ana' | chpasswd
echo '(ALL : ALL) ALL' | tee "$estado/sudo-ana" "$estado/sudo-root" > /dev/null
install -d -o ana -g ana -m 700 /home/ana/.ssh
echo 'ssh-ed25519 AAAAchaveinventada ana@exemplo' | tee /home/ana/.ssh/authorized_keys /home/ana/.ssh/id_ed25519.pub > /dev/null
echo ubuntu.exemplo > /home/ana/.ssh/known_hosts

porta=22
[[ "$mundo" != em-uso ]] || porta=2222
mkdir -p /etc/ssh/sshd_config.d
printf 'Include /etc/ssh/sshd_config.d/*.conf\nPort %s\nPermitRootLogin no\nPasswordAuthentication no\nKbdInteractiveAuthentication no\n' \
  "$porta" > /etc/ssh/sshd_config
printf 'port %s\nusepam yes\npermitrootlogin no\npasswordauthentication no\nkbdinteractiveauthentication no\npubkeyauthentication yes\n' \
  "$porta" > "$estado/sshd"
printf '%s\n' "0.0.0.0|$porta|sshd|700" "[::]|$porta|sshd|700" '127.0.0.53%lo|53|systemd-resolve|500' > "$estado/portas"
printf '%s\n' ssh.service > "$estado/unidades-ligadas"
echo 28.2.2 > "$estado/docker-versao"
echo '28.2.2-0ubuntu1~24.04.1 28.2.2-0ubuntu1~24.04.1' > "$estado/docker-pacote"
echo 20480 > "$estado/disco-livre"
perl "$fonte/docker.pl"
[[ "$mundo" != limpo ]] || exit 0

for nome in docker.io docker-compose-v2 ufw unattended-upgrades; do pacote "$nome" installed; done
printf '%s\n' docker.service ufw.service >> "$estado/unidades-ligadas"
if [[ "$mundo" == em-uso ]]; then
  echo 'exemplo-site-1|exemplo|site|||127.0.0.1:8080:80' > "$estado/conteineres"
  # A 5432 foi publicada pelo Docker, que passa por fora do firewall: ligá-lo não a fecha.
  echo 'exemplo-banco-1|exemplo|banco|||0.0.0.0:5432:5432' >> "$estado/conteineres"
  perl "$fonte/app.pl" 127.0.0.1 8080 "pagina do exemplo" > "$estado/exemplo-processo"
  printf '%s\n' '127.0.0.1|8080|docker-proxy|800' '0.0.0.0|5432|docker-proxy|801' '0.0.0.0|3000|node|900' >> "$estado/portas"
  exit 0
fi

# certo
useradd --create-home --shell /bin/bash publicador
echo '(root) NOPASSWD: /usr/local/sbin/publicar-app' > "$estado/sudo-publicador"
mkdir -p /etc/sudoers.d /srv/apps/juker/servidor /srv/apps/entrada/sites
printf '%%sudo ALL=(ALL:ALL) ALL\nroot ALL=(ALL:ALL) ALL\n@includedir /etc/sudoers.d\n' > /etc/sudoers
echo 'publicador ALL=(root) NOPASSWD: /usr/local/sbin/publicar-app' > /etc/sudoers.d/publicador
chmod 440 /etc/sudoers /etc/sudoers.d/publicador
touch "$estado/firewall-ligado"
printf '%s\n' 22/tcp 80/tcp 443/tcp > "$estado/firewall-regras"
cat > "$estado/conteineres" << 'FIM'
juker-juker-1|juker|juker|||
juker-postgres-1|juker|postgres|||
juker-caddy-1|juker|caddy|||127.0.0.1:8080:80,127.0.0.1:8443:443
entrada-caddy-1|entrada|caddy|||0.0.0.0:80:80,[::]:80:80,0.0.0.0:443:443,[::]:443:443
painel-filtro-1|painel|filtro||/var/run/docker.sock:/var/run/docker.sock:ro|
FIM
printf '%s\n' '127.0.0.1|8080|docker-proxy|801' '127.0.0.1|8443|docker-proxy|802' '0.0.0.0|80|docker-proxy|803' \
  '[::]|80|docker-proxy|804' '0.0.0.0|443|docker-proxy|805' '[::]|443|docker-proxy|806' >> "$estado/portas"
cat > /etc/apt/apt.conf.d/90servidor << 'FIM'
APT::Periodic::Enable "1";
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "07:00";
FIM
printf '[Timer]\nOnCalendar=*-*-* 04:30:00 America/Sao_Paulo\n' > /etc/systemd/system/juker-copia.timer
printf '[Service]\nExecStart=/srv/apps/juker/servidor/copia-diaria.sh\n' > /etc/systemd/system/juker-copia.service
printf '%s\n' unattended-upgrades.service apt-daily.timer apt-daily-upgrade.timer juker-copia.timer >> "$estado/unidades-ligadas"
# Um segredo de verdade do app: nenhum script pode mostrá-lo.
echo 'JUKER_DB_PASSWORD=segredo-do-env' > /srv/apps/juker/.env
