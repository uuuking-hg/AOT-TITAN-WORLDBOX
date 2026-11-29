#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Local vulnerable fixture used to validate webstrike detections."""
import threading
import time
import urllib.parse
import urllib.request
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

PORT = 8899
HITS = []


class H(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *a):
        pass

    def _send(self, code, body, ctype="text/html; charset=utf-8", extra=None):
        raw = body.encode("utf-8", "ignore") if isinstance(body, str) else body
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(raw)))
        self.send_header("Server", "Fixture/1.0 (nginx)")
        for k, v in (extra or {}).items():
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(raw)

    def do_OPTIONS(self):
        self._send(200, "", extra={"Allow": "GET, POST, OPTIONS"})

    def do_GET(self):
        u = urllib.parse.urlparse(self.path)
        q = urllib.parse.parse_qs(u.query)
        path = u.path
        if path == "/":
            return self._send(200, "<html><title>Vuln Fixture</title><body>home</body></html>")
        if path == "/robots.txt":
            return self._send(200, "User-agent: *\nDisallow: /admin\nDisallow: /backup\n", "text/plain")
        if path == "/admin":
            return self._send(403, "forbidden")
        if path == "/backup":
            return self._send(200, "<a href=db.sql>db.sql</a>" * 30)
        if path == "/api/user":
            v = q.get("id", ["1"])[0]
            if "sleep" in v.lower():
                time.sleep(2.0)
                rows = 1
            elif "1=2" in v or "'1'='2'" in v or "1) and (1=2" in v.lower():
                rows = 0
            else:
                rows = 1
            body = "".join("<div>user_%d:alice</div>" % i for i in range(rows)) or "<div>empty</div>"
            return self._send(200, "<html><body>%s</body></html>" % body)
        if path == "/search":
            s = q.get("q", [""])[0]
            return self._send(200, "<html><body><h1>result: %s</h1></body></html>" % s)
        if path == "/fetch":
            t = q.get("url", [""])[0]
            try:
                with urllib.request.urlopen(t, timeout=3) as r:
                    data = r.read()[:400].decode("utf-8", "ignore")
            except Exception as e:
                data = "ERR " + str(e)[:80]
            return self._send(200, "<pre>%s</pre>" % data)
        if path == "/uploads":
            return self._send(200, "<html><body>upload dir</body></html>")
        return self._send(404, "not found")

    def do_POST(self):
        n = int(self.headers.get("Content-Length") or 0)
        raw = self.rfile.read(n)
        if self.path.startswith("/upload"):
            body = raw.decode("latin-1", "ignore")
            name = ""
            for line in body.split("\r\n"):
                if "filename=" in line:
                    name = line.split("filename=")[1].strip('"')
            ok = name.lower().endswith((".php", ".phtml", ".jsp", ".jspx", ".jpg"))
            return self._send(200 if ok else 415,
                              "<html>stored %s at http://127.0.0.1:%d/uploads/%s</html>"
                              % (name, PORT, name))
        if self.path.startswith("/login"):
            p = urllib.parse.parse_qs(raw.decode())
            u = p.get("username", [""])[0]
            pw = p.get("password", [""])[0]
            if u == "admin" and pw == "admin123":
                return self._send(200, "<html>Login successful</html>")
            return self._send(200, "<html>Invalid credentials</html>")
        if self.path.startswith("/hook"):
            HITS.append(self.path)
            return self._send(200, "ok")
        return self._send(404, "not found")


if __name__ == "__main__":
    print("fixture listening on http://127.0.0.1:%d" % PORT, flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), H).serve_forever()
