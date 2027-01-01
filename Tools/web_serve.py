"""Build/SheepDerby-Web を手元のブラウザで試す。GitHub Pages と同じく、圧縮のヘッダーは付けない。

    python Tools/web_serve.py [番号]   →  http://localhost:8123/SheepDerby/
"""
import functools
import http.server
import os
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Build", "SheepDerby-Web")


class Handler(http.server.SimpleHTTPRequestHandler):
    def translate_path(self, path):  # Pages では /リポジトリ名/ の下に置かれる
        return super().translate_path(path[len("/SheepDerby"):] if path.startswith("/SheepDerby/") else "/404")


port = int(sys.argv[1]) if len(sys.argv) > 1 else 8123
http.server.ThreadingHTTPServer(("127.0.0.1", port), functools.partial(Handler, directory=ROOT)).serve_forever()
