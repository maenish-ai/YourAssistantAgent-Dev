"""Loopback-only TLS fixture for the two clients' resume dialogs."""
import json
import os
import ssl
from http.server import BaseHTTPRequestHandler, HTTPServer

JOB = "12345678-1234-1234-1234-123456789abc"
TICKET = "0123456789abcdef" * 2
STEPS = [("GET", "/jobs/latest"), ("GET", "/jobs/latest"),
         ("PUT", f"/images/{JOB}/resume"), ("GET", f"/jobs/{JOB}")]


class ResumeHandler(BaseHTTPRequestHandler):
    def exchange(self):
        index = self.server.step
        self.server.step = -1
        if (index < 0 or (self.command, self.path) != STEPS[index]
                or self.headers.get("Authorization") != "Bearer " + os.environ["AGENT_TOKEN"]):
            return self.send_error(409)
        if self.command == "PUT":
            if (self.headers.get("X-Public-Consent") != "pollinations-public-v1"
                    or self.headers.get("Content-Length") != "32" or self.rfile.read(32) != TICKET.encode()):
                return self.send_error(403)
            # Commit the operation but lose its response before the client sees headers.
            self.server.step = index + 1
            self.close_connection = True
            return
        reply = dict(id=JOB, prompt="sea", result="paused", image_state="failed", resume_ticket=TICKET)
        if index == 3:
            reply = dict(id=JOB, prompt="sea", result="resume-complete", image_state="ready")
        data = json.dumps(reply).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)
        self.server.step = index + 1

    do_GET = do_PUT = exchange


if __name__ == "__main__":
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.load_cert_chain(os.environ["AGENT_CERT"], os.environ["AGENT_KEY"])
    with HTTPServer(("127.0.0.1", 8791), ResumeHandler) as server:
        server.socket = context.wrap_socket(server.socket, server_side=True)
        server.step = 0
        server.timeout = 45
        while 0 <= server.step < len(STEPS):
            before = server.step
            server.handle_request()
            if server.step == before:
                raise SystemExit("Resume fixture timed out")
        if server.step != len(STEPS):
            raise SystemExit("Unexpected consent request sequence")
        print("Verified cancellation, one PUT and same-job GET")
