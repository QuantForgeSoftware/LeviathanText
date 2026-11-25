# Operator triage for bounded job events and leases

Use the current authorized job resource to establish durable job state. An SSE cursor belongs to the process-local advisory history. Record the observation time in UTC and one selected job ID, then take a fresh authorized `GET /api/v1/jobs/{id}` through the configured application. A trusted operator can instead inspect an authorized stable SQLite copy read-only. Keep the attempt identity and lease fields from the same snapshot.

| Observation | Operator action |
| --- | --- |
| `job.resync-required` with an empty event ID | Clear the saved cursor. Record the reason and refresh the selected job at the configured application route. Treat omitted history as unavailable. |
| `subscription_capacity` | Keep the authorized snapshot and stop the automatic reconnect loop. Wait for explicit observation before opening another watch. |
| Slow consumer or process restart | Take a fresh authorized snapshot. Use its state to replace stale advisory display. Keep the old cursor and gap reason only as incident evidence. |
| Access denied, credential changed, or job unavailable | Close the watch and clear the prior account's visible job data. Record the access result separately from job state. |
| Persisted Succeeded, Failed or Cancelled | End the watch and retain the durable terminal status. If needed, record finalized outputs through the authorized resource. |
| Persisted Running with expiry earlier than observed UTC | Record worker, claim ID, heartbeat, expiry and observation time. Expiry is not proof that the handler died and does not authorize reclaim. |
| Persisted Running with a fresh lease | Record the same fields. Fresh expiry shows a lease observation at that time. Completion and output require their own durable evidence. |
| Missing legacy claim ID or changed worker/claim pair | Mark attempt continuity unavailable for the missing identity, or start a separate record for the new pair. |

For an incident receipt, keep one bounded observation of the cursor and resync reason, the authorized job response status, and the durable job snapshot fields needed for the incident. Omit API keys, request headers, source content and unrelated jobs. Compare heartbeat movement only when worker and claim identity both match and the observations have known UTC ordering. This workflow observes state and leaves dispatch, retry, cancellation and reclaim decisions to their existing authorized procedures.

The browser/API proof exercised 16 required assertions, including history eviction, process restart, cursor clearing and credential revocation. Its fixed 300-event slow-consumer case produced an actual resynchronization marker. The worker proof separately observed a still-running handler with an expired lease and no live expired reclaim. The enabled renewal visit retained the same claim across its original expiry, and both visits completed. [Browser/API proof](job01-browser-api-proof-2026-11-05.md) · [Worker lease proof](worker-cli-expiry-independent-actual-v2-review-2026-11-07.md)

Seven generated, redacted examples are in `.artifacts/experiments/job-lease-operator-source-2026-11-10/redacted-examples.json`. This runbook combines the retained functional evidence with source review. It adds no worker launch or service contact.

For a separately authorized single-process renewal canary, use the [opt-in worker heartbeat handoff](worker-heartbeat-opt-in-operator-handoff-2026-11-10.md). It covers current CLI defaults, preflight, controlled drain, rollback and the evidence to retain.
