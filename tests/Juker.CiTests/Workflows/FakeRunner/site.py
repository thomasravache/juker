#!/usr/bin/python3 -I
"""O site visto de fora. Uso: site.py <caminho=código>...   Escreve a porta na primeira linha e atende até a entrada fechar."""
import http.server
import sys
import threading

CODIGOS = dict(par.split("=", 1) for par in sys.argv[1:])


class Pedido(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(int(CODIGOS.get(self.path, "404")))
        self.send_header("Content-Length", "0")
        self.end_headers()

    do_HEAD = do_GET

    def log_message(self, *_):
        pass


servidor = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Pedido)
print(servidor.server_port, flush=True)
threading.Thread(target=servidor.serve_forever, daemon=True).start()
sys.stdin.read()
