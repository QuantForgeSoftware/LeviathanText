# Source-only four-call relative image rebind proof

This packet uses the two projects and conflicting same-name PNGs from the earlier sealed generated CWD proof. It copies only the seed SQLite file and the known PNG into a fresh run directory. The copied PNG is the proposed destination. The original base is the prior `cwd-a`, and each command runs from the prior `cwd-b`, which contains a different PNG at the same relative path. The previously sealed fixture and results remain untouched.

| Call | Required evidence |
| --- | --- |
| Known project dry run | Exit zero, exactly one matching capture and digest, applied false, identical database bytes. |
| Known project apply | Exit zero, exactly the same planned capture, applied true, version 1 to 2, only the capture path and one checksummed v2 receipt changed. The other project stays byte-exact at version 1. |
| Known project export from the wrong CWD | Exit zero and the exact moved PNG in the bundle, with the complete applied native graph and no image omission. The database remains byte-exact. |
| Unavailable legacy rebind | Exit one and the exact recorded-SHA-256 refusal. Database bytes, the legacy project, and both source fixture PNGs remain unchanged. |

The packet retains the exact before and after databases and bounded raw output streams for all four calls. It checks the known receipt's exact object, surface and capture IDs, original relative spelling, explicit absolute base, old/new roots, checksum, original version, and UTC within the owned apply call. The SQLite verifier checks both raw project rows, schema and unrelated fixture tables. The closed bundle checks the exact moved PNG bytes, applied native graph, and bounded archive contents. Any wrong transition stops further calls.

The owned CLI snapshot matches the current main Release graph file by file. Its registration binds the audited annotation gate, including the stock relative-base and unavailable-image CLI tests, the pinned .NET 10.0.9 host/runtime and the prior sealed fixture. The root process directly owns each CLI group, requires actual reap and group absence before advancing, and retains signal authority after leader exit. Each call has an eight-second envelope with six seconds for work and two for cleanup. Total root time is capped at 60 seconds, including initial pin checks and publication. Positive terminal publication and replay must finish before 55 seconds. The external operator must still observe the actual root exit and bind the terminal digest independently.

The source packet is `.artifacts/experiments/relative-capture-rebind-cli-proof-source-2026-11-10/`. For a separately approved run, execute the exact verified `runner.py` buffer with pinned Python `-I -B -c` from the workspace. Pass `--freeze-sha`, `--approval`, `--approval-sha` and a fresh canonical `--result`. The approval binds `executionAuthorized` true, scope `generated-cli-relative-capture-rebind-four`, `sourceFreezeSha256`, and `registrationSha256`. The packet supplies no approval.

Five pure controls pass, including a full generated four-stage evidence replay, a wrong-CWD image substitution, an unrelated-row mutation, a mismatched receipt digest, and retained process-group authority after leader exit. No native CLI was launched.
