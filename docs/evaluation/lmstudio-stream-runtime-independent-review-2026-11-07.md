# Independent offline stream-runtime evaluator review

Reviewed the exact evaluator, generated controls and actual-producer fixture listed below. No blocking issue found in the registered engineering-proof scope. This is source/control qualification, not evidence that the actual endpoint, model, study or cleanup has succeeded. No token, provider, model, mutable original log or training was accessed.

```json
{
  "scripts/extract-source-library-stream-runtime.py": "99f9de91c4be85d62901d98e94ca0cca61b2002808f70aa3e6af84595dcaf134",
  "scripts/tests/test_source_library_stream_runtime.py": "ae23778ae36a0f0c62b7d9d25fac25ba17310caef0309120ac8c926c463164c3",
  "scripts/tests/source-library-stream-producer.fixture.mjs": "9d2ad7767f4579c9392743bea96f5de3bf362b605dbfa7b7c9a45939a78d4fbe"
}
```

Independent rerun: `python3 -m unittest discover -s scripts/tests -p test_source_library_stream_runtime.py` — **44 passed, zero failures**. Receipt: `.artifacts/vlm/lmstudio-stream-engineering-2026-11-07/independent-evaluator-controls-v1.txt`. Fitting/corpus/locked/live environment opt-ins were explicitly zero. The generated producer test uses the pinned collector and synthetic event emitters/local temporary files; it exercises collector/auth/guard/evaluator serialization without real model/provider/network access.

The CLI fixes sealed cohort/config trust and exact final collector/base/auth/helper source hashes. The twelve-slot identities, source order in both arms, unchanged prompt/images/decoding payload, explicit 600-second request/9000-second whole-study settings and exact owned identifiers bind to the ledger. It independently reconstructs bounded fatal-UTF8 SSE, stable response identity, content/reasoning, usage, terminal frames and canonical JSON. A sidecar is checked against the exact ledger and retained SSE bytes. Complete source transport, `finish_reason:length`, normal client completion and substantive OCR acceptance remain separate outcomes.

Positive client completion requires normal stop, HTTP end, exact owned model identity, known settlement, successful outer gate, exact assembled output and no partial substitution. Failed/late/identity-refused/truncated outcomes and all untouched slots remain negative and visible in the full denominator. A valid partial prefix is replayed supplementally without inventing transport end/DONE; malformed/withheld streams do not create empty successful output. Client receive timestamps are consistency checked observations, not independently measured server prefill or backend/GPU memory.

Both parent authentication and new stream completion bind current plan/ledger/summary/closure/admission/source pins; neither can replace the other. Only credential-guarded regular safe snapshot files enter log parsers, with exact byte/size/guard/admission closure; original mutable log paths and credential locators are never followed. Actual cap load readbacks and pinned log metadata/grid parsers apply to admitted rows including failure, with global nonoverlap, complete owned event counts, unique narrow timestamp joins and foreign-request rejection. The separately registered second owned arm is excluded from foreign contamination only after both owned admission identities and nonoverlap are checked.

The final applied-budget gate additionally requires source/input closure, both owned cleanup receipts, an independently pinned CLI absence check after the last client request, twelve normal responses and all six required paired grid increases. The broader `complete` field describes the complete registered client/grid dataset; the stronger `appliedBudgetProven` field is the one that additionally requires physical cleanup/closure and intervention ratios. Neither field claims Greek accuracy, adoption, general speed, process/backend peak RSS or training readiness.

All source/control inputs are rehashed before output publication and an existing destination is refused. Actual guarded collection still needs root execution and independent physical cleanup; these offline controls cannot establish either result.
