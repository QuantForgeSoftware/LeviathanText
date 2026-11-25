# Wrong-target retraction acknowledgement in checkpoint 6

The sealed checkpoint 6 API and production UI passed one generated
shared-mode retraction in a fresh private Chrome profile. Setup
created a single Unclear annotation on the generated L1. One mounted
Retract click sent exactly one request for that annotation. The
adapter captured the genuine HTTP 200 and changed only the annotation
ID in the delivered acknowledgement. The separately observed Network
body matched that substitution exactly.

The editor retained the original annotation and L1 reading, showed
the unknown-outcome lock and disabled Retract. A next-line click left
the same annotation and line mounted. The three raw owner journal
records formed one complete lineage. The tip retained the original
annotation ID, reviewer and L1 ancestor with no accepted result.
The browser sent no follow-up metadata request or retry. Four served
production assets matched the sealed manifest.

Detached read-only SQLite replay found the exact generated version
sequence 2→3→4. Setup appended only `ann-8ccae5391130`. The browser
write appended only ledger entry `ar-5153cee2ff42` for that original
annotation, with the authenticated generated reviewer. The original
annotation, L1 pointer, membership, capture and source artifacts
matched. SQLite integrity passed and no sidecars remained.

Tool session 90955 exited zero, chunk `3d1d7b`. All five workload
children exited zero and were reaped. A separate filtered census
found none of the seven recorded PIDs or two groups. The detached
receipt binds 28 public files, with private credentials and the
browser profile excluded.

- Package archive SHA-256 `81b679c289d29dff7f653ff192f4dafce33d6be631c720f80be061d65f744a3f`.
- Package manifest SHA-256 `459901cee330f13184e3c8b15fb6b7981bda72987aefde21c45db4e63eee98fd`.
- Terminal SHA-256 `e0ad7549226aa310078580f1008975afa228d1f8cdf2e3176a50f4b38cd6d27a`.
- Detached receipt SHA-256 `5289fc530fb7c902e49d6f95db71639fc3fd48c4f2329494bc8620999bed5db3`.

The exact source and receipts are under
`.artifacts/experiments/checkpoint6-packaged-retraction-ack-source-2026-11-11/`.
This single generated case demonstrates preservation after a
contradictory acknowledgement, without authoritative reconciliation
or replay permission.
