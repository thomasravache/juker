#!/usr/bin/python3 -I
"""Roda um comando num terminal de verdade (um pty), responde às perguntas dele e conta o que apareceu na tela.

Uso: terminal.py < pedido.json
  {"comando": [...], "ambiente": {...}, "pasta": "...", "regras": [{"quando": "regex", "envia": "texto\\n", "vezes": 1, "antes": [...]}],
   "limite": 60}

Uma pergunta é a última linha da tela, sem quebra no fim, quando a tela para. Responde a primeira regra que combina com ela e ainda tem
vezes sobrando; "antes" é um comando que roda depois da pergunta e antes da resposta. Pergunta sem regra por 10 segundos: a janela fecha.

Responde {"saida", "tela", "respostas": [{"regra", "em"}], "sem_resposta", "venceu"}; "em" é quanto da tela já tinha aparecido.
"""
import codecs
import fcntl
import json
import os
import pty
import re
import select
import signal
import struct
import subprocess
import sys
import termios
import time

QUIETO = 0.05
SEM_RESPOSTA = 10

pedido = json.load(sys.stdin)
filho, terminal = pty.fork()
if filho == 0:
    fcntl.ioctl(0, termios.TIOCSWINSZ, struct.pack("HHHH", 50, 200, 0, 0))
    # O Python ignora este sinal, e o comando herdaria isso: os canos dele se comportariam de outro jeito.
    signal.signal(signal.SIGPIPE, signal.SIG_DFL)
    os.chdir(pedido["pasta"])
    try:
        os.execve(pedido["comando"][0], pedido["comando"], pedido["ambiente"])
    except OSError as erro:
        print(f"não consegui rodar {pedido['comando'][0]}: {erro}", flush=True)
        os._exit(127)

ler = codecs.getincrementaldecoder("utf-8")(errors="replace")
tela, respondida, respostas = "", 0, []
fim = time.monotonic() + pedido.get("limite", 60)
parada = None
venceu, sem_resposta = False, None

while True:
    if time.monotonic() > fim:
        venceu = True
        break
    prontos, _, _ = select.select([terminal], [], [], QUIETO)
    if prontos:
        try:
            dados = os.read(terminal, 65536)
        except OSError:
            break
        if not dados:
            break
        tela += ler.decode(dados)
        parada = None
        continue
    pergunta = tela[max(respondida, tela.rfind("\n") + 1):]
    if not pergunta.strip():
        continue
    regra = next((regra for regra in pedido["regras"] if regra.get("vezes", 1) > 0 and re.search(regra["quando"], pergunta)), None)
    if regra is None:
        parada = parada or time.monotonic()
        if time.monotonic() - parada > SEM_RESPOSTA:
            sem_resposta = pergunta
            break
        continue
    regra["vezes"] = regra.get("vezes", 1) - 1
    respostas.append({"regra": pedido["regras"].index(regra), "em": len(tela.replace("\r\n", "\n"))})
    respondida = len(tela)
    parada = None
    if regra.get("antes"):
        subprocess.run(regra["antes"], check=True, stdout=subprocess.DEVNULL)
    os.write(terminal, regra["envia"].encode())

if venceu or sem_resposta is not None:
    os.killpg(filho, signal.SIGKILL)
os.close(terminal)
codigo = os.waitstatus_to_exitcode(os.waitpid(filho, 0)[1])
json.dump(
    {"saida": codigo, "tela": tela.replace("\r\n", "\n"), "respostas": respostas, "sem_resposta": sem_resposta, "venceu": venceu}, sys.stdout)
