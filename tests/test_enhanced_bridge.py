"""No client, credential, or live upstream is required."""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from bridge.whalebar import (check_generation, receipt, record_generation,
                              record_outcome, run_worker)


class EnhancedAdapterTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.response = dict(id="gen-1", model="m", provider="Host A", conversation={"id": "chat-1"},
                             usage=dict(prompt_tokens=10, completion_tokens=5))

    def events(self):
        return [json.loads(row) for path in self.root.glob("*.jsonl")
                for row in path.read_text("utf-8").splitlines()]

    def test_automatic_session_no_network(self):
        with patch("http.client.HTTPSConnection") as connection:
            event = receipt({"type": "response.completed", "response": self.response},
                            provider="openrouter", configured_model="auto", reported_model="alias")
            self.assertEqual(("chat-1", "Host A", "m", "auto", "alias"), tuple(
                event[k] for k in ("session", "upstream_provider", "response_model",
                                   "configured_model", "reported_model")))
            for extra in ({"thread_id": "different"}, {"conversation": None}):
                with self.assertRaises(ValueError):
                    receipt(dict(self.response, **extra), provider="openrouter")
            event = receipt(dict(self.response, session_id="chat-1"), provider="openai")
            self.assertNotIn("upstream_provider", event)
            connection.assert_not_called()

    def test_session_never_uses_unstructured_conversation(self):
        with self.assertRaises(ValueError):
            receipt(dict(self.response, conversation="project_notes"), provider="openrouter")
        self.assertEqual(receipt(dict(self.response, conversation="project_notes", thread_id="t"),
                                 provider="openrouter")["session"], "t")

    def test_measured_speed_and_workflows(self):
        raw = dict(id="r", done=True, model="local", conversation_id="s", eval_duration=2500000000,
                   prompt_eval_count=6, eval_count=10)
        event = receipt(raw, provider="ollama", persistent=False, turn_index=8)
        self.assertEqual(event["generation_ms"], 2500)
        self.assertFalse(event["persistent"])
        for data in ({"ultracode": 1}, {"first_token_ms": -2}, {"turn_index": 0}):
            with self.assertRaises(ValueError):
                receipt(raw, provider="ollama", **data)

    def test_outcomes_are_boolean_and_scoped(self):
        ctx = dict(provider="example", session="s", response_id="r", call_id="t", inbox=self.root)
        record_outcome(**ctx, kind="test", ok=False)
        for kind, value in (("test", 1), ("raw command", True)):
            with self.assertRaises(ValueError):
                record_outcome(**ctx, kind=kind, ok=value)
        event, = self.events()
        self.assertEqual(set(event), {"v", "at", "method", "provider", "session", "id", "call_id", "kind", "ok"})
        self.assertEqual(event["method"], "session/outcome")

    def test_upstream_only_explicit_and_no_credential_saved(self):
        meta = {"data": dict(id="gen-1", model="m", provider_name="Host A", upstream_id="z",
                             total_cost=123, prompt="private text")}
        ctx = dict(session="s", generation_id="gen-1", inbox=self.root)
        for wrong in (None, [], {"data": {}}, {"data": dict(meta["data"], id="other")}):
            with self.assertRaises(ValueError):
                record_generation(wrong, **ctx)
        with patch("http.client.HTTPSConnection") as client:
            conn = client.return_value
            response = conn.getresponse.return_value
            for code, body in ((302, b""), (200, b"x"*65537), (200, b"null"), (200, b"{")):
                response.status, response.read.return_value = code, body
                with self.assertRaises(ValueError):
                    check_generation(**ctx, api_key="offline-test")
            response.read.return_value = json.dumps(meta).encode()
            event = check_generation(**ctx, api_key="offline-test")
            client.assert_called_with("openrouter.ai", timeout=5)
            self.assertEqual(conn.request.call_args.args, ("GET", "/api/v1/generation?id=gen-1"))
            self.assertEqual(conn.close.call_count, 5)
        self.assertEqual(self.events(), [event])
        self.assertEqual(set(event), {"v", "at", "method", "provider", "session", "id",
                                      "model", "upstream_provider", "upstream_id"})
        self.assertNotIn("offline-test", json.dumps(event))

    @unittest.skipUnless(sys.platform == "win32", "Windows child process")
    def test_dedicated_live_child_and_write_failure(self):
        ctx = dict(provider="local", session="job", inbox=self.root)
        args = [sys.executable, "-c", "import time,sys;time.sleep(1.5);sys.exit(7)"]
        self.assertEqual(run_worker(args, **ctx), 7)
        events = self.events()
        self.assertTrue(any("elapsed_us" in e and e["resident_bytes"] > 0 for e in events))
        self.assertEqual(len({e["pid"] for e in events}), 1)
        self.assertTrue(all(e["pid"] != os.getpid() and e["scope"] == "worker_process"
                            and "command" not in e and "input" not in e for e in events))
        with patch("bridge.whalebar._append", side_effect=OSError()):
            self.assertEqual(run_worker([sys.executable, "-c", "raise SystemExit(9)"], **ctx), 9)
