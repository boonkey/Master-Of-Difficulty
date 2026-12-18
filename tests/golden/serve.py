"""Serves the mockup with export.js added, and saves what export.js posts.

    python tests/golden/serve.py

GET  /golden.html  the mockup with <script src="/export.js"> added at the end of <body>
GET  /export.js    tests/golden/export.js
POST /golden       body is written to tests/golden/weather.json
POST /texts        body is written to tests/golden/texts.json
POST /log          body is printed (progress and page errors from export.js)

Open http://127.0.0.1:8766/golden.html in a browser. Headless Edge works:
    msedge --headless=new --user-data-dir=<temp folder> http://127.0.0.1:8766/golden.html
The page posts both files when it is done; stop the server and the browser yourself.
The mockup itself is never changed.
"""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOCKUP = HERE.parent.parent / "docs" / "mockup" / "index.html"
PORT = 8766
POSTS = {"/golden": HERE / "weather.json", "/texts": HERE / "texts.json"}


class Handler(BaseHTTPRequestHandler):
    def _send(self, status, body, kind):
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        path = self.path.split("?")[0]
        if path == "/golden.html":
            html = MOCKUP.read_text(encoding="utf-8")
            tag = '<script src="/export.js"></script>'
            head, sep, tail = html.rpartition("</body>")
            html = head + tag + "\n" + sep + tail if sep else html + tag
            self._send(200, html.encode("utf-8"), "text/html; charset=utf-8")
        elif path == "/export.js":
            self._send(200, (HERE / "export.js").read_bytes(), "text/javascript; charset=utf-8")
        else:
            self._send(404, b"not found", "text/plain")

    def do_POST(self):
        path = self.path.split("?")[0]
        body = self.rfile.read(int(self.headers.get("Content-Length", 0)))
        if path in POSTS:
            POSTS[path].write_bytes(body)
            print(f"wrote {POSTS[path].name} ({len(body)} bytes)", flush=True)
            self._send(200, b"ok", "text/plain")
        elif path == "/log":
            print("page:", body.decode("utf-8", "replace"), flush=True)
            self._send(200, b"ok", "text/plain")
        else:
            self._send(404, b"not found", "text/plain")

    def log_message(self, *args):
        pass


if __name__ == "__main__":
    print(f"serving on http://127.0.0.1:{PORT}/golden.html", flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), Handler).serve_forever()
