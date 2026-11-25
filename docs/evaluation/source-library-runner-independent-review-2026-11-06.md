# Source-library replay runner independent review — 6 November 2026

Scope: reusable `scripts/replay-source-library-lmstudio.py` and its explicit Python test file. No live replay, model load, provider request, references, training or current live artifact was touched. Optional resume was subsequently reviewed and tested below; the earlier20-case result remains explicitly tied to its pre-resume source.

## Verified current runner

The reviewed pre-resume runner SHA256 is `cfd01fd1f4402212c5debe7e0c4210077544645db3fa0dcca3121ca212a28811`; test-file SHA256 is `9a06bbe66e2f33bb390770a8ef066059f40303793edb715f6d4294653e99d5b5`. The exact command was:

```sh
LEVIATHANTEXT_RUN_FITTING=0 LEVIATHANTEXT_RUN_CORPUS=0 LEVIATHANTEXT_RUN_LOCKED=0 LEVIATHAN_OLLAMA_LIVE=0 python3 -m unittest scripts/tests/test_source_library_replay.py
```

Result: **20/20 passed**. All lms/curl commands were injected fakes; the one real child was a generated Python sleeper used only to prove deadline/reaping. The test source was inspected before execution. Receipts are in `.artifacts/experiments/source-library-independent-review-v1/`; the source-hash receipt was taken after the test, not presented as preregistration.

The request URL is fixed to IPv4 loopback `/v1/chat/completions`. Curl disables its configuration file, bypasses proxies, does not follow redirects or retry, carries no credential fallback, and bounds child wall time, response bytes and captured command logs. Inputs are read from pinned page/image manifests; image bytes are rehashed per slot before base64 construction. Reference text fields are not request inputs. The planned successful workload is44pages×3repetitions, with explicit statuses for truncation and invalid finish reasons.

The runner refuses a non-idle service before loading, creates a unique owned model identifier, and verifies its reported model path, vision flag and context. Cleanup unloads only that identifier and checks its absence, including when post-load receipt writes or unload fail. Successful execution requires verified cleanup, successful unload, no receipt errors and completed slots. Generated controls cover failures at these boundaries. SIGTERM handling unwinds once and restores the previous handler.

## Qualifications and resume requirements

- File hashes attest the local files read during preflight; reported daemon path/context/vision are not an independent measurement of loaded weights. Projector selection is explicitly unattested. Concurrent model-file mutation and daemon-internal behavior are outside the proof.
- Killing the curl child does not prove cancellation of daemon-side generation. A timed-out dispatched request may already have completed. Current pre-resume code records such exceptions as `Failed`; that is not evidence the slot was never attempted.
- Consequently resume must distinguish provably unattempted slots from unknown completion, never silently retry dispatched failures, and bind inherited results to exact prior plan/manifests/model/projector/prompt plus request/response hashes and slot identity. These requirements were sent to the owner before resume handoff.
- The pre-resume summary reports allocated slots, which can be zero when a manifest fails before allocation. A future resume summary should retain the fixed protocol denominator132 separately from admitted/dispatched/inherited counts; no quality denominator should be inferred from a successful-row subset.
- Process cleanup is bounded best effort, not an OS-enforced daemon/process-tree guarantee. SIGKILL/host loss remain explicit limitations. No independent hostile process-group reuse or native daemon cancellation test was performed here.

No new product fix is asserted by this review. Resume adversarial results will be appended after the owner publishes a stable version and the isolated tests have been inspected.

## Optional resume: independently reproduced and corrected false success

The first published resume branch preserved terminal rows and allowed only pristine `NotAttempted` records to dispatch. It rejected in-flight/unknown statuses, bound slot order/identity and pinned manifests/model/projector/prompt parameters, reconstructed prior request bytes with per-slot serving identifiers, and checked copied response hashes/content/reasons. However, it trusted the ledger's terminal classification without deriving it from the verified finish reason.

Independent `scripts/tests/test_source_library_resume_review.py` generated132actual fake-command responses with `finish_reason=length`, verified that the first run classified all as `Truncated`, then changed only their ledger status to `Completed`. Response bytes, hashes, request/image provenance, raw text and finish reasons remained unchanged. **Before: the resumed run returned success0 instead of refusing1.** The complete pre-fix runner is retained as `resume-before-status-validation.py.txt`; `resume-status-before.log` records the actual assertion failure. This is a resume-validation bug, not an observation about the separate live replay.

The owner added an admission check: output-bearing terminal rows require HTTP200 and status derived exactly from stop→Completed, length→Truncated, other→InvalidFinishReason. Verified response reason/content must still equal the ledger. **After: the unchanged original regression passed**, plus adjacent generated cases for stop relabeled Truncated, content_filter relabeled Completed, HTTP503 relabeled Completed and missing HTTP status. Two independent methods, five adversarial variants passed with zero fake lms/curl dispatch on refusal. `resume-status-after.log` is the receipt.

The current summary also keeps fixed `plannedRequests=132` separately from admitted records and this-window eligibility. Previously dispatched Failed/Truncated/InvalidFinishReason rows are preserved and never eligible for automatic retry; `NotAttempted` with any attempt evidence is refused. Multi-window request reconstruction retains original per-slot serving identity rather than pretending all outputs came from the new model instance. Legacy v1 image binding is explicitly operator-pinned because its old plan did not cryptographically embed the image receipt; that limitation remains, not a retroactive provenance upgrade.

Independent execution command:

```sh
LEVIATHANTEXT_RUN_FITTING=0 LEVIATHANTEXT_RUN_CORPUS=0 LEVIATHANTEXT_RUN_LOCKED=0 LEVIATHAN_OLLAMA_LIVE=0 python3 -m unittest scripts/tests/test_source_library_resume_review.py
```

No additional concrete blocker was found in the inspected resume branch after this correction. This is a bounded source/hermetic-test review, not permission for live execution, a daemon cancellation guarantee, loaded-projector attestation or label/quality acceptance.
