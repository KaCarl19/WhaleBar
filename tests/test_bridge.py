import json
import os
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path

from bridge.whalebar import receipt, record, record_route, record_resources, track_worker


class AdapterTests(unittest.TestCase):
    @unittest.skipUnless(sys.platform == "win32", "Windows thread CPU")
    def test_auto_worker_live_shared_process(self):
        with tempfile.TemporaryDirectory() as root:
            ctx = dict(provider="openai", inbox=Path(root))
            stop = threading.Event()

            def busy():
                with track_worker(**ctx, session="busy", title="Active"):
                    while not stop.wait(0.032):
                        until = time.perf_counter() + 0.025
                        while time.perf_counter() < until:
                            pass

            def samples():
                return [json.loads(line) for file in Path(root).glob("*.jsonl")
                        for line in file.read_text(encoding="utf8").splitlines() if line.endswith("}")]

            thread = threading.Thread(target=busy)
            thread.start()
            try:
                with track_worker(**ctx, session="idle"):
                    until = time.monotonic() + 6
                    while time.monotonic() < until:
                        time.sleep(0.1)
                        live = {s["session"]: s for s in samples()}
                        if len(live) == 2 and live["busy"]["elapsed_us"] > 800000:
                            break
                    self.assertEqual(set(live), {"busy", "idle"})
                    self.assertEqual(live["busy"]["title"], "Active")
                    self.assertGreater(live["busy"]["cpu_us"], live["idle"]["cpu_us"] + 100000)
                    for s in live.values():
                        self.assertEqual((s["pid"], s["method"], s["scope"]), (os.getpid(), "session/resources", "worker_thread"))
                        self.assertFalse(set(s) & {"resident_bytes", "input", "output"})
            finally:
                stop.set()
                thread.join(3)

    def test_auto_worker_unavailable_and_ambiguous(self):
        import asyncio
        with tempfile.TemporaryDirectory() as root:
            ctx = dict(provider="openai", session="a", inbox=Path(root))

            async def shared_loop():
                with track_worker(**ctx):
                    await asyncio.sleep(.3)

            asyncio.run(shared_loop())
            with track_worker(**ctx):
                with track_worker(provider="openai", session="b", inbox=Path(root)):
                    time.sleep(.3)
            self.assertEqual(list(Path(root).iterdir()), [])
            with self.assertRaisesRegex(RuntimeError, "original"):
                with track_worker(provider="openai", session="a", inbox=Path(__file__)):
                    time.sleep(.3)
                    raise RuntimeError("original")

    def test_scoped_resource_sample(self):
        with tempfile.TemporaryDirectory() as root:
            ctx = dict(provider="openai", session="alpha", inbox=Path(root))
            event = record_resources(**ctx, cpu_us=32000, elapsed_us=2000000)
            self.assertEqual((event["method"], event["pid"]), ("session/resources", os.getpid()))
            self.assertNotIn("resident_bytes", event)
            mem = record_resources(**ctx, source="Codex", resident_bytes=4096)
            self.assertEqual(mem["source"], "Codex")
            self.assertNotIn("cpu_us", mem)
            for bad in ({}, {"elapsed_us": 1}, {"cpu_us": 5}, {"resident_bytes": -4},
                        {"cpu_us": 3, "elapsed_us": 0}, {"pid": 0, "resident_bytes": 1},
                        {"source": "bad\nfield", "resident_bytes": 1}):
                with self.assertRaises(ValueError):
                    record_resources(**ctx, **bad)
            records = [json.loads(line) for file in Path(root).glob("*.jsonl")
                       for line in file.read_text(encoding="utf8").splitlines()]
            self.assertEqual(len(records), 2)
            self.assertTrue(all("input" not in row and "output" not in row for row in records))

    def test_session_total_is_separate(self):
        msg = dict(id="a", model="model", usage=dict(input_tokens=10, output_tokens=4))
        event = receipt(msg, provider="openai", session="s", session_total=23400)
        self.assertEqual((event["session_total"], event["input"], event["output"]), (23400, 10, 4))
        for invalid in [True, 13, -1, 87.4, 2**63]:
            with self.assertRaises(ValueError):
                receipt(msg, provider="openai", session="s", session_total=invalid)

    def test_claude_notice_privacy(self):
        msg = dict(id="a", model="claude", usage=dict(input_tokens=1, output_tokens=2),
                   stop_reason="refusal", stop_details=dict(type="refusal", explanation="PRIVATE"),
                   content=[dict(type="text", text="PRIVATE")])
        event = receipt(msg, provider="anthropic", session="s")
        self.assertEqual(event["claude_event"], "refusal")
        self.assertNotIn("PRIVATE", json.dumps(event))
        msg.update(stop_reason="end_turn", stop_details=None)
        self.assertNotIn("claude_event", receipt(msg, provider="anthropic", session="s"))

    def test_claude_fallback(self):
        hop = {"type": "fallback", "trigger": {"type": "refusal"}, "from": {"model": "old"}, "to": {"model": "new"}}
        step = dict(type="fallback_message", model="new", input_tokens=3, output_tokens=2, cache_read_input_tokens=4)
        usage = dict(input_tokens=3, output_tokens=2, iterations=[dict(type="message", model="old", input_tokens=10, output_tokens=1), step])
        event = receipt(dict(id="a", model="old", usage=usage, content=[hop]), provider="anthropic", session="s")
        self.assertEqual((event["claude_event"], event["fallback_from"], event["response_model"]), ("safety_fallback", "old", "new"))
        self.assertEqual((event["input"], event["output"]), (17, 3))
        usage["iterations"] = [step]
        event = receipt(dict(id="a", model="new", usage=usage), provider="anthropic", session="s")
        self.assertEqual(event["claude_event"], "fallback")

    def setUp(self):
        self.response = {
            "id": "r1", "model": "gpt-6.3-astra", "output": "PRIVATE",
            "service_tier": "default", "reasoning": {"effort": "high"},
            "usage": {"input_tokens": 550, "output_tokens": 200, "total_tokens": 750,
                      "input_tokens_details": {"cached_tokens": 100},
                      "output_tokens_details": {"reasoning_tokens": 120}},
        }

    def test_explicit_title_only(self):
        self.response["title"] = "ignore this"
        self.assertNotIn("title", receipt(self.response, provider="openai", session="a"))
        event = receipt(self.response, provider="openai", session="a", title=" 检查动画 ")
        self.assertEqual(event["title"], "检查动画")
        with self.assertRaises(ValueError):
            receipt(self.response, provider="openai", session="a", title="first\nsecond")

    def test_codex_route_notification(self):
        with tempfile.TemporaryDirectory() as tmp:
            params = dict(threadId="a", turnId="b", fromModel="old", toModel="new", extra="PRIVATE")
            event = record_route({"method": "model/rerouted", "params": params}, inbox=Path(tmp))
            self.assertNotIn("extra", event["params"])
            self.assertNotIn("input", event)
            self.assertEqual(json.loads(next(Path(tmp).glob("*.jsonl")).read_text(encoding="utf8")), event)
            with self.assertRaises(ValueError):
                record_route({"method": "thread/started", "params": params}, inbox=Path(tmp))

    def test_task_tags(self):
        event = receipt(self.response, provider="openai", session="s", task_signals="parallel,verify,verify")
        self.assertEqual(event["task_signals"], "parallel,verify")
        with self.assertRaises(ValueError):
            receipt(self.response, provider="openai", session="s", task_signals="paste raw messages")

    def test_response_fields(self):
        event = receipt(self.response, provider="openai", session="a", requested_model="alias",
                        response_id="fallback", cost_usd=0.0123)
        self.assertEqual(event["id"], "r1")
        self.assertEqual(event["tier"], "standard")
        self.assertEqual(event["effort"], "high")
        self.assertEqual(event["cached"], 100)
        self.assertEqual(event["reasoning"], 120)
        self.assertEqual(event["response_model"], "gpt-6.3-astra")
        self.assertEqual(event["requested_model"], "alias")
        self.assertEqual(event["cost_usd"], .0123)
        self.assertNotIn("PRIVATE", str(event))

    def test_openrouter(self):
        raw = {"model": "provider/name", "id": "c1", "usage": {
            "prompt_tokens": 120, "completion_tokens": 75, "cost": .018,
            "prompt_tokens_details": {"cached_tokens": 80},
            "completion_tokens_details": {"reasoning_tokens": 40}}}
        e = receipt(raw, provider="openrouter", session="h")
        self.assertEqual((e["input"], e["output"], e["cached"], e["reasoning"], e["cost_usd"]), (120, 75, 80, 40, .018))

    def test_gemini(self):
        raw = {"responseId": "g1", "modelVersion": "gemini", "usageMetadata": {
            "promptTokenCount": 100, "toolUsePromptTokenCount": 8, "thoughtsTokenCount": 20,
            "candidatesTokenCount": 10, "cachedContentTokenCount": 31, "totalTokenCount": 138}}
        event = receipt(raw, provider="google", session="c")
        self.assertEqual((event["input"], event["output"], event["reasoning"]), (108, 30, 20))
        raw["usageMetadata"]["totalTokenCount"] = 101
        with self.assertRaises(ValueError):
            receipt(raw, provider="google", session="c")

    def test_anthropic(self):
        raw = {"id": "m1", "model": "claude-opus-5-6", "usage": {
            "input_tokens": 12, "output_tokens": 25, "cache_creation_input_tokens": 80,
            "cache_read_input_tokens": 70, "cache_creation": {"ephemeral_1h_input_tokens": 58}}}
        e = receipt(raw, provider="anthropic", session="a")
        self.assertEqual((e["input"], e["output"], e["cache_write"], e["cache_write_1h"]), (162, 25, 80, 58))

    def test_local(self):
        raw = {"done": True, "created_at": "2026-12-29T19:30:51.001Z", "model": "local",
               "prompt_eval_count": 12, "eval_count": 55}
        self.assertEqual(receipt(raw, provider="ollama", session="c")["billing"], "local")
        raw["done"] = False
        with self.assertRaises(ValueError):
            receipt(raw, provider="ollama", session="c")

    def test_reject_bad_usage(self):
        for bad in (-2, True, 3.2, "1", None):
            with self.assertRaises(ValueError):
                self.response["usage"]["input_tokens"] = bad
                receipt(self.response, provider="openai", session="a")

    def test_disk(self):
        with tempfile.TemporaryDirectory() as folder:
            record(self.response, provider="openai", session="a", inbox=Path(folder))
            data = next(Path(folder).glob("*.jsonl")).read_bytes()
            self.assertNotIn(b"PRIVATE", data)
            self.assertEqual(json.loads(data)["pid"], os.getpid())

    def test_pipe(self):
        with tempfile.TemporaryDirectory() as folder:
            blob = (json.dumps(self.response) + "\n" + json.dumps(dict(self.response, id="r2")) + "\n").encode()
            cmd = [sys.executable, "-B", "bridge/whalebar.py", "--provider", "openai", "--session", "a"]
            env = dict(os.environ, LOCALAPPDATA=folder)
            output = subprocess.run(cmd, input=blob, capture_output=True, env=env, check=True)
            self.assertEqual(output.stdout, b"")
            log = next(Path(folder).rglob("*.jsonl")).read_text().splitlines()
            self.assertEqual([json.loads(line)["id"] for line in log], ["r1", "r2"])
            self.assertNotIn("pid", json.loads(log[0]))
            failure = subprocess.run(cmd + ["--response-id", "manual"], input=blob, capture_output=True, env=env)
            self.assertEqual(failure.returncode, 1)
            self.assertNotIn(b"PRIVATE", failure.stderr)


if __name__ == "__main__":
    unittest.main()
