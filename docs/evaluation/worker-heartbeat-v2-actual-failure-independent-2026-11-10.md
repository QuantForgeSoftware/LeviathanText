# Worker heartbeat v2 actual failure review

The external tool recorded exit 1 after 0.671193125 seconds. The tool receipt's SHA-256 matches the detached root failure, and independent inventory hashing reproduced the partial slot seal. The run had zero accepted slots, one partial OFF Noop warmup, and 27 unattempted slots. The detached root failure records all retained groups absent.

I opened the retained SQLite store in immutable read-only mode. Integrity check returned `ok`. Jobs 0001–0152 succeeded with zero retries and produced 152 claim events and 152 terminal events. Worker stdout ends at 0152. Jobs 0153–0200 remained pending with zero retries. The database contains no projects. The worker exited 0 and was reaped, with group cleanup required. Both sampler children exited 0 and were recorded as reaped with groups absent. These observations describe the partial warmup only. The campaign yields no accepted overhead estimate.

The inner campaign recorded `FileNotFoundError`. The detached root recorded the downstream `ValueError` after the inner failure. The live evidence scan walks the database directory while SQLite is writing and can see a transient sidecar disappear before its metadata read. That sequence is consistent with the failure. The retained exception type gives no filename or traceback, so the originating operation remains unconfirmed.

Evidence is under `.artifacts/experiments/worker-heartbeat-overhead-source-2026-11-10-v2/` in `actual-v2/`, `root-observation-v2/`, and `root-external-tool-exit-v2.json`. This review used only retained artifacts and launched no worker or sampler.
