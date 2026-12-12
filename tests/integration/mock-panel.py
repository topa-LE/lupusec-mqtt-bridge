import json
import ssl
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        print("GET", self.path, flush=True)

        if self.path.startswith("/action/tokenGet"):
            result = {
                "message": "test-token",
                "result": 1
            }
        else:
            result = {
                "message": "",
                "result": 1,
                "data": [],
                "devices": [],
                "rows": [],
                "total": 0
            }

        body = json.dumps(result).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_POST(self):
        from pathlib import Path
        from urllib.parse import urlsplit

        endpoint = urlsplit(self.path).path

        allowed = {
            "/action/deviceListGet",
            "/action/deviceGet",
            "/action/recordListGet",
            "/action/deviceListPSSGet",
            "/action/panelCondGet"
        }

        length = int(self.headers.get("Content-Length", "0"))
        if length:
            self.rfile.read(length)

        if endpoint not in allowed:
            print("BLOCKED POST", endpoint, flush=True)
            self.send_error(405)
            return

        fixture = (
            Path("/test/fixtures")
            / (endpoint.rsplit("/", 1)[-1] + ".json")
        )

        if not fixture.is_file():
            print("MISSING FIXTURE", endpoint, flush=True)
            self.send_error(503)
            return

        body = fixture.read_bytes()
        json.loads(body)

        print("READ POST", endpoint, flush=True)
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


server = ThreadingHTTPServer(("0.0.0.0", 443), Handler)
context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
context.load_cert_chain("/test/panel.crt", "/test/panel.key")
server.socket = context.wrap_socket(
    server.socket, server_side=True
)
print("HTTPS test panel ready", flush=True)
server.serve_forever()
