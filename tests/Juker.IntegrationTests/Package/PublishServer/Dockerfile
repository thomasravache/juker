# O servidor dos testes de publicação: um Ubuntu com os programas que o de verdade tem, todos do próprio Ubuntu. Montado uma vez por
# máquina: o Docker guarda o resultado. As chaves do SSH que a instalação cria são apagadas: cada servidor sorteia as dele.
# O age é o que o preparar-servidor.sh instala para cifrar a cópia. O socat e o strace são só dos testes dela.
# O jq é só do computador de quem publica, e fica fora do lugar: um programa do servidor que precisasse dele falharia no de verdade.
FROM ubuntu:24.04@sha256:541f4bc68ba6724c7bbf055e3f8e9fd1be134f690a5521a22e7904249ed82f09
RUN apt-get update -q \
  && DEBIAN_FRONTEND=noninteractive apt-get install -q -y --no-install-recommends \
    age ca-certificates curl docker.io docker-compose-v2 git iproute2 iptables jq openssh-server procps python3 socat strace sudo \
  && mv /usr/bin/jq /opt/jq \
  && rm -rf /var/lib/apt/lists/* /etc/ssh/ssh_host_*
