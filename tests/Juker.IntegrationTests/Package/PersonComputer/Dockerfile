# O computador da pessoa: um Ubuntu com o que a busca das cópias usa de verdade, o age, o curl e o systemd. Montado uma vez por máquina:
# o Docker guarda o resultado. O strace é do teste: ele anota cada programa chamado, com os argumentos.
FROM ubuntu:24.04@sha256:541f4bc68ba6724c7bbf055e3f8e9fd1be134f690a5521a22e7904249ed82f09
RUN apt-get update -q \
  && DEBIAN_FRONTEND=noninteractive apt-get install -q -y --no-install-recommends \
    age ca-certificates curl dbus-user-session jq libpam-systemd perl procps python3 strace systemd tzdata \
  && rm -rf /var/lib/apt/lists/*
