"""Write final API usage receipts to WhaleBar, with no network or SDK dependency."""
from __future__ import annotations

import argparse
import json
import math
import os
import re
import sys
import threading
import time
import uuid
from contextlib import contextmanager
from datetime import datetime, timezone
from functools import lru_cache
from pathlib import Path
from typing import Any


def _count(n: int) -> int:
    if type(n) is not int or not 0 <= n <= 10_000_000_000:
        raise ValueError("invalid token count")
    return n


def _label(value: str) -> str:
    if not isinstance(value, str) or not re.fullmatch(r"[\w./:+@-]{1,192}", value):
        raise ValueError("use a short identifier")
    return value


def _claude_status(response: dict, usage: dict) -> tuple[dict, dict]:
    """Retain only the structured final disposition, never the refusal explanation."""
    steps = [s for s in (usage.get("iterations") or []) if isinstance(s, dict)]
    fallback = [s for s in steps if s.get("type") == "fallback_message"]
    hops = [b for b in (response.get("content") or []) if isinstance(b, dict) and b.get("type") == "fallback"]
    reason = response.get("stop_reason")
    refused = (reason.get("type") if isinstance(reason, dict) else reason) == "refusal"
    refused |= (response.get("stop_details") or {}).get("type") == "refusal"
    if not (refused or fallback or hops):
        return {}, usage
    handover = any((b.get("trigger") or {}).get("type") == "refusal" for b in hops)
    handover |= bool(fallback and any(s.get("type") == "message" for s in steps))
    result = {"claude_event": "refusal" if refused else "safety_fallback" if handover else "fallback"}
    if hops:
        before = (hops[0].get("from") or {}).get("model")
        if before:
            result["fallback_from"] = _label(before)
    final = (fallback[-1].get("model") if fallback else None) or ((hops[-1].get("to") or {}).get("model") if hops else None)
    if final:
        result["response_model"] = _label(final)
    if len(steps) > 1 and fallback and all(s.get("type") in {"message", "fallback_message"} and
                                          "input_tokens" in s and "output_tokens" in s for s in steps):
        usage = {key: sum(_count(s.get(key, 0)) for s in steps) for key in
                 ("input_tokens", "output_tokens", "cache_read_input_tokens", "cache_creation_input_tokens")}
    return result, usage


def receipt(response: Any, *, provider: str, session: str, requested_model: str | None = None,
            effort: str | None = None, billing: str = "api", tier: str | None = None,
            cost_usd: float | None = None, credits: float | None = None, pid: int | None = None,
            response_id: str | None = None, at: str | None = None, title: str | None = None,
            task_signals: str | None = None, session_total: int | None = None) -> dict:
    """Map a completed response. Supply an opaque session id, never a prompt."""
    if hasattr(response, "model_dump"):
        response = response.model_dump(mode="json", by_alias=True, exclude_none=True)
    if not isinstance(response, dict):
        raise ValueError("expected a final response")
    if response.get("type") == "response.completed":
        response = response["response"]
    if response.get("status") in ("in_progress", "queued") or response.get("error"):
        raise ValueError("incomplete response")
    if not re.fullmatch(r"[a-z0-9][a-z0-9_.-]{0,47}", provider):
        raise ValueError("invalid provider")
    if billing not in {"api", "subscription", "local"}:
        raise ValueError("invalid billing")
    model = response.get("model")
    status = {}
    rid = response.get("id") or response.get("responseId") or response_id
    cached = thinking = written = hour = None
    if "usageMetadata" in response:
        u = response["usageMetadata"]
        model = response.get("modelVersion")
        cached = u.get("cachedContentTokenCount")
        thinking = u.get("thoughtsTokenCount")
        inp = _count(u["promptTokenCount"]) + _count(u.get("toolUsePromptTokenCount", 0))
        out = _count(u.get("candidatesTokenCount", 0)) + _count(u.get("thoughtsTokenCount", 0))
        if u.get("totalTokenCount") != inp + out:
            raise ValueError("inconsistent total")
    elif provider == "ollama":
        if response.get("done") is not True:
            raise ValueError("need final Ollama response")
        inp, out = response["prompt_eval_count"], response["eval_count"]
        billing = "local"
        rid = rid or response.get("created_at")
    else:
        u = response["usage"]
        if provider == "anthropic":
            status, u = _claude_status(response, u)
        if "prompt_tokens" in u:
            inp, out = u["prompt_tokens"], u["completion_tokens"]
            cached = (u.get("prompt_tokens_details") or {}).get("cached_tokens", u.get("prompt_cache_hit_tokens"))
            thinking = (u.get("completion_tokens_details") or {}).get("reasoning_tokens")
        else:
            inp, out = u["input_tokens"], u["output_tokens"]
            thinking = (u.get("output_tokens_details") or {}).get("reasoning_tokens")
            cached = (u.get("input_tokens_details") or {}).get("cached_tokens")
            written = (u.get("input_tokens_details") or {}).get("cache_write_tokens")
            if provider == "anthropic" or "cache_creation_input_tokens" in u:
                cached = u.get("cache_read_input_tokens")
                written = u.get("cache_creation_input_tokens")
                hour = (u.get("cache_creation") or {}).get("ephemeral_1h_input_tokens")
                thinking = (u.get("output_tokens_details") or {}).get("thinking_tokens")
                inp = _count(inp) + _count(cached or 0) + _count(written or 0)
        if u.get("total_tokens") is not None and u["total_tokens"] != _count(inp) + _count(out):
            raise ValueError("inconsistent total")
        if provider == "openrouter" and cost_usd is None:
            cost_usd = u.get("cost")
        tier = (u.get("speed") if provider == "anthropic" else None) or response.get("service_tier") or u.get("service_tier") or tier
        if tier == "default" and provider == "openai":
            tier = "standard"
        effort = (response.get("reasoning") or {}).get("effort") or effort
    if not rid:
        raise ValueError("provide a stable response_id")
    if at is None:
        at = datetime.now(timezone.utc).isoformat()
    instant = datetime.fromisoformat(at.replace("Z", "+00:00"))
    if instant.tzinfo is None:
        raise ValueError("timestamp needs offset")
    event = dict(v=1, provider=provider, session=_label(session), id=_label(rid),
                 at=instant.astimezone(timezone.utc).isoformat(), billing=billing,
                 input=_count(inp), output=_count(out))
    if title is not None:
        if not isinstance(title, str) or not title.strip() or not title.isprintable() or len(title) > 192:
            raise ValueError("supply a short, single-line session title")
        event["title"] = title.strip()
    if task_signals is not None:
        allowed = {"simple", "complex", "parallel", "verify", "long", "urgent", "budget", "stop",
                   "correct", "background", "follow", "chat", "noparallel", "nofast"}
        tags = task_signals.lower().split(",")
        if not set(tags).issubset(allowed):
            raise ValueError("supply only supported task tags")
        event["task_signals"] = ",".join(dict.fromkeys(tags))
    for key, value in (("response_model", model), ("requested_model", requested_model),
                       ("effort", effort), ("tier", tier)):
        if value:
            event[key] = _label(value)
    for key, number in (("cached", cached), ("reasoning", thinking), ("cache_write", written),
                        ("cache_write_1h", hour), ("pid", pid)):
        if number is not None:
            event[key] = _count(number)
    if (cached or 0) + (written or 0) > inp or (thinking or 0) > out or (hour or 0) > (written or 0):
        raise ValueError("invalid token breakdown")
    if session_total is not None:
        if type(session_total) is not int or not inp + out <= session_total <= 9_007_199_254_740_991:
            raise ValueError("invalid cumulative session usage")
        event["session_total"] = session_total
    for key, value, required in (("cost_usd", cost_usd, "api"), ("credits", credits, "subscription")):
        if value is not None:
            if billing != required or type(value) not in (int, float) or not math.isfinite(value) or value < 0:
                raise ValueError("invalid charge")
            event[key] = value
    event.update(status)
    return event


_WRITER = uuid.uuid4().hex[:10]
_write_lock = threading.Lock()


def record(response: Any, *, inbox: Path | None = None, **options: Any) -> dict:
    """Call in the API client process. Pass pid=None to suppress process matching."""
    options.setdefault("pid", os.getpid())
    return _append(receipt(response, **options), inbox)


def record_resources(*, provider: str, session: str, source: str | None = None, cpu_us: int | None = None,
                     elapsed_us: int | None = None, resident_bytes: int | None = None,
                     pid: int | None = None, inbox: Path | None = None, title: str | None = None) -> dict:
    """Report measured task counters only. Never pass whole-process usage for a shared host."""
    event = _resource_event(provider, session, title, pid, source, cpu_us, elapsed_us, resident_bytes)
    return _append(event, inbox)


def _resource_event(provider, session, title, pid=None, source=None, cpu_us=None, elapsed_us=None, resident_bytes=None):
    if pid is None:
        pid = os.getpid()
    if type(pid) is not int or not 0 < pid <= 2_147_483_647:
        raise ValueError("invalid host PID")
    provider = _label(provider).lower()
    if not re.fullmatch(r"[a-z0-9][a-z0-9_.-]{0,47}", provider):
        raise ValueError("invalid provider")
    if cpu_us is None and resident_bytes is None:
        raise ValueError("missing resource sample")
    event = dict(v=1, method="session/resources", at=datetime.now(timezone.utc).isoformat(),
                 provider=provider, session=_label(session), pid=pid)
    if title is not None:
        if not isinstance(title, str) or not title.strip() or not title.isprintable() or len(title) > 192:
            raise ValueError("supply a short, single-line session title")
        event["title"] = title.strip()
    if source is not None:
        if not isinstance(source, str) or not re.fullmatch(r"[\w .-]{1,48}", source) or not source.strip():
            raise ValueError("invalid client source")
        event["source"] = source.strip()
    if cpu_us is not None or elapsed_us is not None:
        if (type(cpu_us) is not int or type(elapsed_us) is not int or not 0 < elapsed_us <= 60_000_000
                or not 0 <= cpu_us <= elapsed_us * (os.cpu_count() or 1)):
            raise ValueError("invalid CPU time or sampling interval")
        event.update(cpu_us=cpu_us, elapsed_us=elapsed_us)
    if resident_bytes is not None:
        if type(resident_bytes) is not int or not 0 <= resident_bytes <= 9_007_199_254_740_991:
            raise ValueError("invalid conversation resident memory")
        event["resident_bytes"] = resident_bytes
    return event


_workers = {}
_worker_lock = threading.Lock()
_sampler = None


@lru_cache(maxsize=1)
def _thread_api():
    import ctypes
    kernel = ctypes.WinDLL("kernel32")
    kernel.OpenThread.restype = ctypes.c_void_p
    kernel.OpenThread.argtypes = (ctypes.c_uint32, ctypes.c_int, ctypes.c_uint32)
    kernel.GetThreadTimes.argtypes = (ctypes.c_void_p,) + (ctypes.POINTER(ctypes.c_ulonglong),) * 4
    kernel.CloseHandle.argtypes = (ctypes.c_void_p,)
    return kernel


class _Worker:
    """Keep a query-only handle to our own calling thread, independent of thread ID reuse."""

    def __init__(self, provider, session, title, inbox):
        self.base = _resource_event(provider, session, title, cpu_us=0, elapsed_us=1)
        self.inbox = inbox
        self.kernel = _thread_api()
        self.handle = self.kernel.OpenThread(0x0800, False, threading.get_native_id())
        if not self.handle:
            raise OSError("cannot query worker")
        self.valid = True
        try:
            self.previous = self.read()
        except Exception:
            self.close()
            raise

    def read(self):
        import ctypes
        started, ended, kernel, user = (ctypes.c_ulonglong() for _ in range(4))
        if not self.kernel.GetThreadTimes(self.handle, ctypes.byref(started), ctypes.byref(ended),
                                          ctypes.byref(kernel), ctypes.byref(user)) or ended.value:
            raise OSError("worker unavailable")
        return time.monotonic_ns(), (kernel.value + user.value) * 100

    def sample(self):
        if not self.valid:
            return
        current = self.read()
        elapsed, cpu = ((a - b) // 1000 for a, b in zip(current, self.previous))
        # Skip very short tails. Windows accounts for thread CPU in discrete ticks.
        if elapsed < 250_000:
            return
        self.previous = current
        if elapsed <= 60_000_000 and 0 <= cpu <= elapsed:
            event = dict(self.base, cpu_us=cpu, elapsed_us=elapsed, scope="worker_thread",
                         at=datetime.now(timezone.utc).isoformat())
            return event, self.inbox

    def close(self):
        self.kernel.CloseHandle(self.handle)


def _publish(sample):
    if sample:
        try:
            _append(*sample)
        except Exception:
            pass  # A missing or unwritable inbox must not break the caller's request.


def _sample_workers():
    global _sampler
    while True:
        time.sleep(2)
        pending = []
        with _worker_lock:
            if not _workers:
                _sampler = None
                return
            for worker in _workers.values():
                try:
                    pending.append(worker.sample())
                except Exception:
                    worker.valid = False
        for sample in pending:
            _publish(sample)


def _register_worker(tid, provider, session, title, inbox):
    global _sampler
    if sys.platform != "win32":
        return
    import asyncio
    try:
        asyncio.get_running_loop()
    except RuntimeError:
        pass
    else:
        return  # Multiple async tasks can share the same thread.
    with _worker_lock:
        if tid in _workers:
            _workers[tid].valid = False
            return
        if _sampler is None:
            thread = threading.Thread(target=_sample_workers, name="WhaleBar CPU", daemon=True)
            thread.start()
            _sampler = thread
        worker = _Worker(provider, session, title, inbox)
        for active in _workers.values():
            if (active.base["provider"], active.base["session"]) == (worker.base["provider"], session):
                active.valid = worker.valid = False
        _workers[tid] = worker
        return worker


@contextmanager
def track_worker(*, provider: str, session: str, title: str | None = None, inbox: Path | None = None):
    """Windows only. Wrap a synchronous task with one exclusive worker thread per conversation."""
    worker = None
    tid = threading.get_ident()
    try:
        worker = _register_worker(tid, provider, session, title, inbox)
    except Exception:
        pass
    try:
        yield
    finally:
        if worker is not None:
            sample = None
            with _worker_lock:
                _workers.pop(tid, None)
                try:
                    sample = worker.sample()
                except Exception:
                    pass
                finally:
                    worker.close()
            _publish(sample)


def record_route(notification: dict, *, inbox: Path | None = None) -> dict:
    """Pass an already received Codex app-server notification, never the full stream."""
    if notification.get("method") != "model/rerouted" or not isinstance(notification.get("params"), dict):
        raise ValueError("expected a Codex model/rerouted event")
    params = {key: _label(notification["params"].get(key))
              for key in ("threadId", "turnId", "fromModel", "toModel")}
    return _append(dict(v=1, at=datetime.now(timezone.utc).isoformat(),
                        method="model/rerouted", params=params), inbox)


def _append(event: dict, inbox: Path | None) -> dict:
    root = inbox if inbox is not None else Path(os.environ["LOCALAPPDATA"]) / "WhaleBar" / "inbox"
    root.mkdir(parents=True, exist_ok=True)
    day = datetime.now(timezone.utc).strftime("%Y%m%d")
    with _write_lock, (root / f"{day}-{os.getpid()}-{_WRITER}.jsonl").open("ab") as stream:
        stream.write((json.dumps(event, ensure_ascii=False, allow_nan=False) + "\n").encode())
    return event


def main() -> int:
    parser = argparse.ArgumentParser(description="WhaleBar · final API response JSON or JSONL on stdin")
    parser.add_argument("--provider", required=True)
    parser.add_argument("--session", required=True)
    parser.add_argument("--session-total", type=int, help="cumulative input plus output through this response")
    parser.add_argument("--title", help="optional display title, saved in the local inbox")
    parser.add_argument("--task-signals", help="optional comma-separated task tags, never a prompt")
    parser.add_argument("--requested-model")
    parser.add_argument("--effort")
    parser.add_argument("--tier")
    parser.add_argument("--pid", type=int)
    parser.add_argument("--billing", default="api", choices=["api", "subscription", "local"])
    parser.add_argument("--cost-usd", type=float)
    parser.add_argument("--credits", type=float)
    parser.add_argument("--response-id")
    parser.add_argument("--at")
    args = vars(parser.parse_args())
    failed = False
    sent = 0
    for i, line in enumerate(sys.stdin.buffer, 1):
        try:
            if line.strip():
                if sent and any(args[key] is not None for key in ("response_id", "cost_usd", "credits", "at", "session_total")):
                    raise ValueError("manual id, timestamp or charge requires one response")
                record(json.loads(line), **args)
                sent += 1
        except (KeyError, ValueError, TypeError, AttributeError, OSError, OverflowError):
            failed = True
            print(f"Receipt {i} rejected. Check final usage, ids and path.", file=sys.stderr)
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())
