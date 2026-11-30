"""
Serve the web build (Builds/WebGL) to your phone over Wi-Fi.

1. In Unity: Story in Stock > Phone > Build for the phone's web browser (Wi-Fi)
2. Run this file (double-click it, or: python Tools/serve_phone.py)
3. On your phone (same Wi-Fi as this laptop) open the address it prints.
Press Ctrl+C in this window to stop.
"""
import http.server
import os
import socket
import socketserver
import sys

PORT = 8000
here = os.path.dirname(os.path.abspath(__file__))
folder = os.path.join(here, "..", "Builds", "WebGL")
if not os.path.isfile(os.path.join(folder, "index.html")):
    print("No web build yet. In Unity: Story in Stock > Phone > Build for the phone's web browser (Wi-Fi)")
    input("Press Enter to close.")
    sys.exit(1)


def lan_ip():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        s.connect(("10.255.255.255", 1))  # no data is sent; this only picks the Wi-Fi address
        return s.getsockname()[0]
    except OSError:
        return "127.0.0.1"
    finally:
        s.close()


class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {**http.server.SimpleHTTPRequestHandler.extensions_map,
                      ".wasm": "application/wasm", ".js": "application/javascript", ".data": "application/octet-stream"}

    def __init__(self, *a, **k):
        super().__init__(*a, directory=folder, **k)

    def end_headers(self):
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()


socketserver.TCPServer.allow_reuse_address = True
with socketserver.ThreadingTCPServer(("0.0.0.0", PORT), Handler) as httpd:
    print()
    print("  Story in Stock is ready for your phone.")
    print("  On your phone (same Wi-Fi), open:   http://%s:%d" % (lan_ip(), PORT))
    print("  If it does not load, allow Python through the Windows firewall (Private networks).")
    print("  Press Ctrl+C to stop.")
    print()
    httpd.serve_forever()
