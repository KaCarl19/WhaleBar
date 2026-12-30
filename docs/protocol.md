# WhaleBar v1 local receipt contract

Append one UTF-8 JSON object per line, newline terminated, to
`%LOCALAPPDATA%\WhaleBar\inbox\<name>.jsonl`. Each file has one writer.
Include only the fields below. Never include prompts, raw headers, keys or messages.
Required fields are shown below. All token counters are nonnegative integers.

```json
{"v":1,"at":"2026-12-29T22:30:00Z","id":"resp_123","provider":"openai","session":"opaque","input":1000,"output":100,"cached":500,"reasoning":65,"response_model":"gpt-6.3-astra","requested_model":"alias","effort":"high","billing":"api","tier":"standard","cost_usd":0.00902,"pid":1234}
```

- Required: v=1, at UTC ISO 8601 with offset, id (stable response ID, unique per provider), provider, session, input, output.
- Optional: cached (subset of input), reasoning (subset of output), cache_write (subset of input separate from cached), response_model (only model from actual provider response), requested_model (only request), effort, pid (specific client), tier (standard/fast/other), billing (api/subscription/local), cost_usd or credits (actual reported charge for this response only). Use lower-case provider ids openai, anthropic, google, deepseek, openrouter, ollama or another stable slug. If cache, effort, billing etc. not known omit them. No currency conversion. Use one final event per response. No timings inferred from file mtime. No repeated cumulative snapshots.
- Optional `session_total` is the source's cumulative input plus output for this single conversation through this response. Never use remaining context, account quota, or a rolling period total. Keep per-response `input` and `output` unchanged. Omit it if unknown. The Python bridge accepts the same keyword or `--session-total` for one final response.
- Optional quota object with id, used_percent (nonnegative, nominally 0..100), window_minutes, resets_at (Unix seconds). Use session-independent quota id scoped to account and pool. Do not send account names.
- Optional cache_write_1h (subset of cache_write) for the Anthropic API. DeepSeek pricing requires explicit tier peak or offpeak. The app never guesses the tier.
- Duplicate (provider, id) receipts are coalesced. Send both new and updated receipts with the same immutable counters and real event timestamp. Native client records take precedence over API receipts and OpenTelemetry traces. Keep session IDs consistent across sources. Conflicting response models disable the standard-price comparison. A reported charge for the same session and usage is retained.
- The example is synthetic. Set at to the real event time. Only the past 6 hours are retained in RAM. Select 6 hours from the interface to see that range.
- Optional `title` is a local display name of up to 192 characters. Supply it explicitly to `record(..., title="Design review")` or `--title`. A title is stored in plaintext in the same inbox file. Omit this field if it is sensitive.

## Optional per-conversation resource samples

Use a separate `session/resources` event for measurements from a task-aware client. A valid API sample can populate the resource view before the first token receipt. It never adds token usage, a model record or a recommendation. An optional single-line `title` labels the resource row. This synthetic example reports a half-second of CPU time within a two-second interval.

```json
{"v":1,"method":"session/resources","at":"2026-12-29T22:30:00Z","provider":"openai","session":"opaque","pid":1234,"cpu_us":500000,"elapsed_us":2000000,"resident_bytes":4194304}
```

Match an existing conversation by provider and session. For native client records also specify the exact source name, such as `Codex`. Native records require independent PID association. The host must still be running and must predate the measurement interval. An API receipt without a PID can use the sample's host. The latest sample replaces the prior one and expires after 15 seconds at the next refresh.

Set `scope` to `worker_thread` for a dedicated thread. This identifies the CPU of one synchronous worker dedicated to the conversation. It requires `cpu_us <= elapsed_us` and forbids `resident_bytes`. On Windows, `track_worker(provider=..., session=..., title=...)` samples the calling thread approximately every two seconds within a synchronous Python context manager. It skips intervals shorter than 250 milliseconds. Keep unrelated work, nested tasks and event loops outside this scope. Omit `scope` when reporting measured totals for the whole task.

Send CPU time summed over this task's workers as integer microseconds together with an elapsed interval of 1 to 60,000,000 microseconds. The monitor divides CPU time by elapsed time and logical processor count to display the fraction of the whole PC. Only send `resident_bytes` when the client tracks resident memory attributable to this task. Omit unknown fields. At least one metric is required. Do not substitute the host working set or divide by token counts. The Python helper is `record_resources` and uses the calling process's PID by default.

For a dedicated Windows child, use `run_worker(argv, provider="local", session=conversation_id)`. It runs the supplied argument list synchronously without a shell, returns the child exit code and samples its working set and CPU approximately once per second using the original child handle. This produces `scope: "worker_process"`. Excludes descendants. Send token receipts from that child, or omit the PID with `record(..., pid=None)` if forwarding from a parent. Multiple claims on the same PID invalidate a dedicated reading. Short jobs may finish before a refresh.

## API integration and existing traces

The Python helper can omit `session` when a completed response has a single unambiguous `conversation.id`, `conversation_id`, `session_id` or `thread_id`. Provide a stable session explicitly when absent or ambiguous. A bare `conversation` string may contain private text and is ignored. Include optional `configured_model` and `reported_model` only when observed. Workflow and timing fields are optional. Use booleans for `ultracode` and `persistent`, positive integers for `turn_index` (1-based), `first_token_ms` and `generation_ms` (output generation only). Missing flags stay unknown. Ollama eval_duration is converted from nanoseconds. Timing never creates a charge.

The default scanner also reads existing `%USERPROFILE%\.otel\**\traces*.jsonl` and inbox JSONL containing OTLP `resourceSpans[].scopeSpans[].spans[]`. Each line must fit under 1 MiB. Use completed CLIENT inference spans with endTimeUnixNano, no error status and GenAI attributes for operation.name, provider.name (or system), conversation.id, response.id and usage.input_tokens / usage.output_tokens. Supported operations are chat, text_completion, generate_content and generate_response. Use stringValue for identifiers and intValue for token counts. No exporter is enabled. The same provider and response ID count once. Avoid exporting the same usage under different IDs.

For OpenRouter, a matching `model/evidence` event can link the gateway ID to an upstream `response.id` via `upstream_id`. A later event can fill in a missing ID. WhaleBar suppresses the unbilled upstream trace only when the provider, conversation, model and usage agree and the timestamps differ by at most five minutes. Conflicting evidence blocks this match.

## Optional checks and upstream evidence

~~~python
from bridge.whalebar import record, record_outcome, record_generation
event = record(response, provider="openrouter")  # Requires a session ID in the response.
record_outcome(provider=event["provider"], session=event["session"], response_id=event["id"],
               call_id=check_id, kind="test", ok=passed)
record_generation(existing_metadata, session=event["session"], generation_id=event["id"])
~~~

Each check uses `method: "session/outcome"`, v, at, provider, session, id (response ID), call_id (stable check ID), kind (test, build, tool, instruction, context or incomplete) and a boolean ok. Use false when a check fails. The latest result for the same check replaces an earlier one. Omit commands, output, file names and prompts.

For OpenRouter, an explicit response provider can be recorded in upstream_provider. A separate `model/evidence` object contains v, at, provider=openrouter, session, id, model, upstream_provider and optional upstream_id. The offline helper requires an exact metadata.data.id match. It never imports usage or charges. If authorized, the calling application may explicitly invoke `check_generation(session=..., generation_id=..., api_key=...)` outside its response path. Only that function makes a request to the [OpenRouter generation endpoint](https://openrouter.ai/docs/api/api-reference/generations/get-generation), with a five-second socket timeout, no retries or redirects and a 64 KiB response limit. Handle lookup errors in the caller. Never put credentials in receipts or command lines. The desktop monitor does not invoke this function.

## Optional Claude notices

For provider `anthropic`, the Python adapter derives `claude_event` from the completed message. Supported values are `refusal` (explicit stop), `safety_fallback` (evidence of a refusal and handover), and `fallback` (a fallback model ran, possibly via sticky routing). Optional `fallback_from` names the preceding model. Use `response_model` for the final model. Do not forward response text, explanations or fallback credentials. The JSONL reader accepts a notice with both counters omitted if no usage exists. A complete fallback chain with per-attempt usage is counted once, summing the attempts without adding the top-level usage.

## Optional route notifications

A harness already receiving Codex app-server events can forward a copy of `model/rerouted` to its own background event worker. Pass that copy to `bridge.whalebar.record_route(notification)` at receipt time. Keep disk I/O and any logging failures out of the conversation path. The helper emits only the following fields, stamped with local UTC receipt time.

```json
{"v":1,"at":"2026-12-29T22:30:00Z","method":"model/rerouted","params":{"threadId":"thread-example","turnId":"turn-example","fromModel":"model-a","toModel":"model-b"}}
```

Use the real thread and turn IDs and preserve the notification timestamp if emitting JSONL directly. This event has no usage counters. Do not synthesize it from a settings change or request/response mismatch. Without a notification, the monitor cannot recover a hidden backend route.

## Optional task signals

Provide a comma-separated `task_signals` value to `record` or use `--task-signals parallel,verify,long` with the CLI. Supply only categorical tags. Never write prompts to the inbox. The adapter accepts `simple, complex, parallel, verify, long, urgent, budget, stop, correct, background, follow, chat, noparallel, nofast` without spaces. The monitor ignores these tags when local conversation analysis is off. A new user task should supply fresh tags. Attach `correct` to the response to a corrective follow-up. When two successive corrections qualify for an alert, the vote targets the earlier reply identified on screen. A dismissed alert has a separate undo action.
