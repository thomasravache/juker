#!/usr/bin/python3 -I
"""O GitHub e o registro de imagens de mentira, num endereço só desta máquina.

Uso: github.py <pasta do mundo>     escreve a porta na primeira linha e atende até ser encerrado

Por baixo, o git é o de verdade (git http-backend): ler é de todos, e escrever pede a senha de uma conta que pode escrever.
O registro faz como o do GitHub: sem senha responde 401, diz onde pegar uma, e a dá a qualquer um se o pacote for aberto ao público.
Na pasta ficam github/<dono>/<nome>.git e estado.json; cada pedido vira uma linha de pedidos.jsonl.
"""
import base64
import hashlib
import http.server
import json
import os
import subprocess
import sys
import threading
import urllib.parse

MUNDO = os.path.abspath(sys.argv[1])
TRAVA = threading.Lock()
LIDAS = {}
MANIFESTO = "application/vnd.docker.distribution.manifest.v2+json"


def estado():
    with open(os.path.join(MUNDO, "estado.json"), encoding="utf-8") as arquivo:
        return json.load(arquivo)


def anotar(nome, **dados):
    with TRAVA, open(os.path.join(MUNDO, nome), "a", encoding="utf-8") as arquivo:
        arquivo.write(json.dumps(dados) + "\n")


def arquivos_com(texto):
    """Os arquivos da pessoa, e os temporários do programa, que têm este texto."""
    for pasta in ("casa", "temporarios"):
        for raiz, _, nomes in os.walk(os.path.join(MUNDO, pasta)):
            for nome in nomes:
                try:
                    with open(os.path.join(raiz, nome), "rb") as arquivo:
                        if texto.encode() in arquivo.read():
                            yield os.path.relpath(os.path.join(raiz, nome), MUNDO)
                except OSError:
                    pass


class Pedido(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *_):
        pass

    def responder(self, codigo, corpo=b"", **cabecalhos):
        self.send_response(codigo)
        for nome, valor in cabecalhos.items():
            self.send_header(nome.replace("_", "-"), valor)
        self.send_header("Content-Length", str(len(corpo)))
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(corpo)

    def conta(self, contas):
        """Quem pede: o nome da conta, None sem senha nenhuma, ou "" com uma senha que não vale."""
        tipo, _, valor = self.headers.get("Authorization", "").partition(" ")
        if not tipo:
            return None
        senha = valor
        if tipo.lower() == "basic":
            senha = base64.b64decode(valor).decode(errors="replace").partition(":")[2]
        return next((nome for nome, conta in contas.items() if conta["senha"] == senha), "")

    def atender(self):
        endereco = urllib.parse.urlsplit(self.path)
        dados = estado()
        quem = self.conta(dados["contas"])
        anotar(
            "pedidos.jsonl",
            metodo=self.command,
            caminho=self.path,
            conta=quem,
            estranho=any("estranho" in f"{nome}{valor}".lower() for nome, valor in self.headers.items()),
        )
        if endereco.path == "/token" or endereco.path.startswith("/v2/"):
            self.registro(endereco, dados, quem)
        else:
            self.git(endereco, dados, quem)

    do_GET = do_HEAD = do_POST = atender

    # ---- registro de imagens

    def registro(self, endereco, dados, quem):
        aqui = f"127.0.0.1:{self.server.server_port}"
        if endereco.path == "/token":
            if dados["registro_fechado"] and not quem:
                self.responder(403, b'{"errors":[{"code":"DENIED","message":"requested access to the resource is denied"}]}')
            else:
                self.responder(200, b'{"token":"passe-do-registro"}', Content_Type="application/json")
            return
        if self.headers.get("Authorization") != "Bearer passe-do-registro":
            escopo = f"repository:{dados['repositorio']}:pull"
            self.responder(
                401,
                b'{"errors":[{"code":"UNAUTHORIZED","message":"authentication required"}]}',
                WWW_Authenticate=f'Bearer realm="http://{aqui}/token",service="{aqui}",scope="{escopo}"',
            )
            return
        if endereco.path == "/v2/":
            self.responder(200, b"{}")
            return
        nome, _, pedido = endereco.path.removeprefix("/v2/").partition("/manifests/")
        corpo = self.manifesto(dados["imagens"], pedido) if nome == dados["repositorio"] else None
        if corpo is None:
            self.responder(404, b'{"errors":[{"code":"MANIFEST_UNKNOWN","message":"manifest unknown"}]}')
            return
        codigo = "sha256:" + hashlib.sha256(corpo).hexdigest()
        self.responder(200, corpo, Content_Type=MANIFESTO, Docker_Content_Digest=codigo)

    @staticmethod
    def manifesto(imagens, pedido):
        """Uma etiqueta com mais de um manifesto é uma que alguém troca: cada leitura recebe o próximo, e o último fica."""
        if pedido.startswith("sha256:"):
            todos = (texto.encode() for textos in imagens.values() for texto in textos)
            return next((corpo for corpo in todos if "sha256:" + hashlib.sha256(corpo).hexdigest() == pedido), None)
        textos = imagens.get(pedido)
        if not textos:
            return None
        with TRAVA:
            vez = LIDAS.get(pedido, 0)
            LIDAS[pedido] = vez + 1
        return textos[min(vez, len(textos) - 1)].encode()

    # ---- git

    def git(self, endereco, dados, quem):
        escrever = "git-receive-pack" in self.path
        conta = dados["contas"].get(quem or "")
        if quem == "" or (escrever and quem is None):
            self.responder(401, b"Invalid username or token.\n", WWW_Authenticate='Basic realm="GitHub"')
            return
        if escrever and not conta["escreve"]:
            self.responder(403, b"Permission to this repository denied.\n")
            return
        corpo = self.rfile.read(int(self.headers.get("Content-Length") or 0))
        if escrever and self.command == "POST":
            anotar("envios.jsonl", conta=quem, arquivos_com_a_senha=list(arquivos_com(conta["senha"])))
        ambiente = {
            "PATH": "/usr/bin:/bin",
            "GIT_CONFIG_GLOBAL": "/dev/null",
            "GIT_CONFIG_NOSYSTEM": "1",
            "GIT_PROJECT_ROOT": os.path.join(MUNDO, "github"),
            "GIT_HTTP_EXPORT_ALL": "1",
            "REQUEST_METHOD": self.command,
            "PATH_INFO": endereco.path,
            "QUERY_STRING": endereco.query,
            "CONTENT_TYPE": self.headers.get("Content-Type", ""),
            "CONTENT_LENGTH": str(len(corpo)),
            "HTTP_CONTENT_ENCODING": self.headers.get("Content-Encoding", ""),
            "GIT_PROTOCOL": self.headers.get("Git-Protocol", ""),
            "REMOTE_ADDR": "127.0.0.1",
        }
        if quem:
            ambiente["REMOTE_USER"] = quem
        saida = subprocess.run(["/usr/bin/git", "http-backend"], input=corpo, env=ambiente, capture_output=True, check=False).stdout
        cabeca, _, resto = saida.partition(b"\r\n\r\n")
        campos = dict(linha.split(": ", 1) for linha in cabeca.decode().split("\r\n") if ": " in linha)
        codigo = int(campos.pop("Status", "200").split()[0])
        self.responder(codigo, resto, **campos)


class Servidor(http.server.ThreadingHTTPServer):
    daemon_threads = True


servidor = Servidor(("127.0.0.1", 0), Pedido)
print(servidor.server_port, flush=True)
# Quem o chamou segura a entrada aberta: quando ela fecha, ele sai, mesmo que ninguém o encerre.
threading.Thread(target=servidor.serve_forever, daemon=True).start()
sys.stdin.read()
