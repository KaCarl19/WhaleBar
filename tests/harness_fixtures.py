"""Run native tests against disposable ledgers, without touching installed clients."""
import json
import sqlite3
import subprocess
import tempfile
import time
from contextlib import closing, contextmanager
from datetime import datetime, timezone
from pathlib import Path

NOW = int(time.time() * 1000) - 5000
STAMP = datetime.fromtimestamp(NOW / 1000, timezone.utc).isoformat()


def dump(data):
    return json.dumps(data, ensure_ascii=False)


def agents(home):
    def write(path, content):
        target = home / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(content, encoding="utf-8")

    def event(i, provider, **extras):
        return dict(type="message", timestamp=STAMP, id=i, message=dict(
            role="assistant", provider=provider, model="alias", stopReason="stop",
            usage=dict(input=10, output=8, cacheRead=6, cacheWrite=4, totalTokens=28,
                       cost=dict(total=1.50), reasoning=3), **extras))

    receipt = event("p1", "openrouter", responseId="response1", responseModel="deepseek",
                    providerThinkingLevel="high", thinkingLevel="low")
    receipt["message"]["usage"]["cost"]["totalFromProvider"] = True
    for key in ["original", "fork"]:
        write(f".pi/agent/sessions/project/{key}.jsonl", "".join(dump(row) + "\n" for row in [
            dict(type="session", id=key), receipt, dict(type="session_info", name="整理代码"),
            dict(type="message", timestamp=STAMP, id="pending",
                 message=dict(receipt["message"], responseId="not-yet", stopReason="pending"))]))
    write(".omp/agent/sessions/project/a.jsonl", dump(event("o1", "custom", upstreamModel="upstream",
          upstreamProvider="xai")) + "\n")
    write(".openclaw/agents/older/sessions/thread.jsonl", dump(event("old", "google")) + "\n")
    with database(home, ".openclaw/agents/main/agent/openclaw-agent.sqlite") as db:
        db.execute("CREATE TABLE transcript_events(session_id, seq, created_at, event_json, event_zstd)")
        db.execute("INSERT INTO transcript_events VALUES('thread-b',1,?,?,null)",
                   (NOW, dump(event("c1", "mistral", responseId="abc"))))

    task = dict(type="say", say="api_req_started", ts=NOW, text=dump(
        dict(tokensIn=30, tokensOut=4, cacheReads=5, cacheWrites=3, cost=8)))
    for name, sid in [("saoudrizwan.claude-dev", "old"), ("rooveterinaryinc.roo-cline", "roo")]:
        write(f"AppData/Roaming/Code/User/globalStorage/{name}/tasks/{sid}/ui_messages.json",
              dump([task, dict(task, ts=NOW + 20, text="{}"), dict(task, say="subagent_usage")]))
    write(".cline/data/tasks/split/ui_messages.json", dump([
        dict(task, text="{}", modelInfo=dict(modelId="kimi", providerId="moonshot")),
        dict(task, say="api_req_finished", ts=NOW + 100)]))
    write(".cline/data/tasks/sdk/ui_messages.json", dump([task]))
    write(".cline/data/sessions/sdk/a.messages.json", dump(dict(
        version=1, sessionId="sdk", messages=[dict(role="assistant", id="answer", ts=NOW,
        modelInfo=dict(id="k2", provider="moonshot"), metrics=dict(inputTokens=20, outputTokens=9,
        cacheReadTokens=7, cacheWriteTokens=2, cost=7))])))


@contextmanager
def database(home, path):
    target = home / path
    target.parent.mkdir(parents=True, exist_ok=True)
    with closing(sqlite3.connect(target)) as connection, connection:
        yield connection


def ledgers(home):
    with database(home, ".local/share/opencode/opencode.db") as db:
        for sessions, messages in [("session_v2", "session_message"), ("session", "message")]:
            db.execute(f"CREATE TABLE {sessions}(id TEXT PRIMARY KEY, title TEXT, time_updated INTEGER)")
            db.execute(f"INSERT INTO {sessions} VALUES ('sid','检查用量',?)", (NOW,))
            db.execute(f"CREATE TABLE {messages}(id TEXT PRIMARY KEY, session_id TEXT, time_updated INTEGER, type TEXT, data TEXT)")
        body = dict(model=dict(providerID="deepseek", id="v4", variant="high"),
                    time=dict(completed=NOW), tokens=dict(input=26, output=9, reasoning=3,
                    cache=dict(read=12, write=2)))
        db.execute("INSERT INTO session_message VALUES ('modern','sid',?,'assistant',?)", (NOW, dump(body)))
        db.execute("INSERT INTO session_message VALUES ('busy','sid',?,'assistant',?)", (NOW, dump(dict(body, time={}))))
        db.execute("ALTER TABLE session_v2 ADD COLUMN fork_session_id TEXT")
        db.execute("ALTER TABLE session_v2 ADD COLUMN time_created INTEGER")
        db.execute("ALTER TABLE session_message ADD COLUMN time_created INTEGER")
        db.execute("INSERT INTO session_v2 VALUES ('clone','copy',?,'sid',?)", (NOW, NOW))
        db.execute("INSERT INTO session_message VALUES ('copy','clone',?,'assistant',?,?)", (NOW, dump(body), NOW - 1))
        for key, total in [("modern", 49), ("inc", 49), ("exc", 52)]:
            data = dict(body, role="assistant", modelID="v3", providerID="custom",
                        tokens=dict(body["tokens"], total=total))
            db.execute("INSERT INTO message VALUES (?,'sid',?,'',?)", (key, NOW, dump(data)))
    with database(home, ".cc-switch/cc-switch.db") as db:
        db.execute("""CREATE TABLE proxy_request_logs(request_id,session_id,app_type,created_at,
                     model,request_model,reasoning_effort,input_tokens,output_tokens,cache_read_tokens,
                     cache_creation_tokens,input_token_semantics,data_source,status_code)""")
        for app, flag, source, status in [("codex", 1, "proxy", 200), ("claude", 2, "proxy", 200),
                                          ("opencode", 2, "proxy", 200), ("fail", 2, "proxy", 502),
                                          ("copy", 1, "session", 200)]:
            db.execute("INSERT INTO proxy_request_logs VALUES (?,'dev',?,?,'actual','alias','low',20,3,5,4,?,?,?)",
                       (app, app, NOW // 1000, flag, source, status))


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(dir="out") as folder:
        root = Path(folder).resolve()
        agents(root)
        ledgers(root)
        subprocess.run([str(Path("out/Tests.exe").resolve()), str(root)], check=True)
