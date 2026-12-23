import importlib.util
import io
import json
import os
import sys
import tempfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("verify_olx_live", Path(__file__).parents[1] / "verify-olx-live.py")
verification = importlib.util.module_from_spec(spec)
spec.loader.exec_module(verification)


class VerificationClientTests(unittest.TestCase):
    def setUp(self):
        self.calls = []
        calls = self.calls

        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):
                calls.append((self.path, self.headers.get("X-Api-Key")))
                self.send_response(302 if self.path == "/redirect" else 403)
                if self.path == "/redirect":
                    self.send_header("Location", "/should-not-receive-credentials")
                self.end_headers()
                self.wfile.write(b'{"message":"synthetic-operator-key"}')

            def log_message(self, *args):
                pass

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.thread = Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()
        self.request = verification.create_requester(
            "http://127.0.0.1:" + str(self.server.server_port), "synthetic-operator-key")

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=2)

    def test_redirect_does_not_forward_operator_credentials(self):
        with self.assertRaisesRegex(RuntimeError, "HTTP 302"):
            self.request("/redirect")
        self.assertEqual(self.calls, [("/redirect", "synthetic-operator-key")])

    def test_error_response_bodies_are_not_echoed(self):
        with self.assertRaises(RuntimeError) as result:
            self.request("/failure")
        self.assertNotIn("synthetic-operator-key", str(result.exception))


class VerificationWireTests(unittest.TestCase):
    """main() against a local stand-in that answers with the API's field names; the bodies are written by hand."""

    def test_main_reads_and_sends_the_current_field_names(self):
        posted = {}
        answers = {
            "/api/tenants": [{"id": "t1", "slug": "olx-verification"}],
            "/api/content-sources": [{"id": "s1", "platformInstanceType": "other", "url": "https://www.olx.uz/",
                                      "isAiAllowed": False, "robotsPolicyType": "obey"}],
            "/api/pipelines": [],
            "/api/subscriptions?tenantId=t1": [],
            "/api/posts?limit=100": [{"base": {"type": "listing", "prices": [{"amount": 1}]},
                                      "links": [{"lastCheckRunId": "r1", "sourceFields": {"schema": "olx.ad.v1"}}]}],
            "/api/subscriptions/u1/events": {"data": [{"eventId": "e1"}], "next": "c", "hasMore": False},
        }

        class Handler(BaseHTTPRequestHandler):
            def do_GET(self):
                self.answer(answers[self.path])

            def do_POST(self):
                body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                posted[self.path] = body
                if self.path == "/api/pipelines":
                    self.answer({**body, "id": "p1", "schedules": []})
                elif self.path == "/api/subscriptions":
                    self.answer({"id": "u1"})
                else:
                    self.answer({"id": "r1", "status": "completed", "completionReasonType": "itemLimit",
                                 "captured": 1, "unchanged": 0, "failed": 0, "requests": 2, "pages": 1})

            def answer(self, data):
                body = json.dumps({"data": data}).encode()
                self.send_response(200)
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

            def log_message(self, *args):
                pass

        server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        thread = Thread(target=server.serve_forever, daemon=True)
        thread.start()
        try:
            with tempfile.TemporaryDirectory() as folder, patch.dict(os.environ, {"SCFD_API_KEY": "synthetic-key"}), \
                    patch.object(sys, "argv", ["verify-olx-live.py", "--api", f"http://127.0.0.1:{server.server_port}",
                                               "--url", "https://www.olx.uz/nedvizhimost/",
                                               "--output", str(Path(folder) / "evidence.json")]), \
                    patch("sys.stdout", new_callable=io.StringIO) as printed:
                verification.main()
        finally:
            server.shutdown()
            server.server_close()
            thread.join(timeout=2)

        self.assertEqual(posted["/api/pipelines"]["aiModeType"], "off")
        self.assertEqual(posted["/api/runs"], {"pipelineId": "p1", "type": "capture"})
        summary = json.loads(printed.getvalue())
        self.assertEqual((summary["reason"], summary["records"], summary["deliveryEvents"]), ("itemLimit", 1, 1))


if __name__ == "__main__":
    unittest.main()
