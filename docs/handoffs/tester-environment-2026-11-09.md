<!-- Copyright (c) 2026 QuantForgeSoftware. SPDX-License-Identifier: Apache-2.0 -->
# Disposable tester readiness — November 9, 2026

**Historical local readiness record for November 9.** A separate generated-data installation was prepared and ran on this Mac over loopback, subject to the owner's tester/session coordination. Remote hosting, the tester's actual machine/browser and scholarly acceptance remain unverified. No training, live providers, recognition, LM Studio operation, commit or push occurred.

## Use it

The November 9 session used `http://127.0.0.1:41909/ui/` and had an
approximately **4:55 PM CST November 9** automatic stop. The address only
works while a local launch is running. The operator-only checkout directory
`.artifacts/tester-preparation-2026-11-09/environment/` contains its
`README.md`, `START-TESTER.command`, and `STOP-TESTER.command`. They are
not included in a tester package.

The operator can run the local start file after the previous process stops.
Ctrl+C or the local stop file requests bounded supervisor shutdown. Each
launch is capped at four hours. For a new sealed package, use the
[tester preparation checklist](../handbook/tester-preparation-checklist.md).

Use a fresh browser profile and the locally stored annotator key. Key values are not included in this report. Operator-only credential files are under `.artifacts/tester-preparation-2026-11-09/environment/private/`, with0600 file permissions beneath a protected environment directory. Do not share the whole directory or its account-bearing backups.

## Checklist execution

| Preparation area | Actual result | Remaining limitation |
| --- | --- | --- |
| Session scope | Ordinary generated-data workflow: manual sections5–10; report template prepared | Owner names tester, session time and available maintainer |
| Build identity | Dirty checkout commit/status and1,322-file source manifest retained; copied runtime/web frozen in339-file package manifest | This is a specific uncommitted build, not a clean release |
| Backend | Fresh Release build:0warnings/errors; audited engineering selection2,418Passed/18actualNotExecuted/0Failed across15receipts | No fitting/corpus/locked opt-ins; not complete-suite or Greek accuracy acceptance |
| Frontend | Integrated686/686 passes; build441401initialJavaScriptbytes, no warnings | Tester browser/OS remains to be qualified |
| Isolation | Dedicated runtime, store, source/cache, exports, reports, empty model directories and clean content root | Local machine only; no remote listener opened |
| Accounts | CLI-created annotator/reviewer/reader members; separate nonmember and admin; membership enforced | Private delivery to the chosen tester remains an owner task |
| Corpus | Generated1200×480PNG/PAGE,3Greek lines and coordinate landmarks, original source retained; actual CLI import | Not manuscript/papyrus/inscription accuracy evidence |
| Browser preflight | Page/overlay display, line selection, polytonic save/reload, annotation add/retract, ordinary same-owner draft recovery and cross-owner concealment observed | Actual tester font/input/browser and download completion remain human checks |
| API preflight |25checks pass; exact saved-ledger follow-up substantiates annotation retraction and review anchoring | Initial harness mistakes retained; not a substitute for every UI action |
| Exports | TEI parses, loss report inspected; bundle opens and includes exact source PNG/native project | TEI is explicitly lossy; no TEI round-trip acceptance |
| Backup/reset | Stopped-writer backup includes exact PNG/PAGE; fresh restore and product rebind;12verification checks pass | Local preserved-original path is part of legacy-checksum verification; no portable installer claim |
| Final session | Fresh baseline restore, unique namespace, exact frozen web index, authenticated image, outsider denial and empty model/provider lists checked | Fresh launch lifecycle remains bounded; service must be restarted after expiry |

The initial backend attempt could build but its test runner could not bind a sandbox socket. Initial Angular attempts aborted or encountered a denied Karma listener. Those failures remain in the evidence; admitted localhost runs then passed. API smoke initially used an overly strict Cache-Control equality check and the wrong provider-list shape; corrected assertions were qualified, and successful mutations were not replayed to repair the report. Independent read-only review found no blocker in isolation, account preparation or backup/reset design.

## Exact environment and expected behavior

Environment root: `/Users/johnbaima/Code/LeviathanText/.artifacts/tester-preparation-2026-11-09/environment/`.

- Running profile: `tester-session-01/`; API and image cache point here explicitly. Original `profile/` is retained preparation evidence.
- Project: `col-a8f9d1248e6f`; surface: `surf-surf0001-80a9b3da`; capture: `cap-cap0001-335f05d2`.
- Deployment namespace is unique per restored session and remains stable within it. Reset creates a new directory/namespace and preserves prior work.
- Runtime uses installed .NET; models/providers are empty, no worker runs, all four fitting/corpus/locked/live flags are0. Source captures reside in the store-adjacent images directory so the product backup includes them.
- PAGE import records original checksum as unavailable/pending. Browser displays that warning while serving the verified PNG. It is an expected fixture limitation, not a hidden image failure.
- Preflight edits/history are intentionally present in the baseline. The answer sheet distinguishes source-image text from current L1. Latin `browser` intentionally produces QA flags; the technical review is not scholarly acceptance.
- TEI loss entries report annotation mapping1, diplomatic layer1, editorial layer1 and geometry3. Preserve native project/bundle. Training JSON bundled by the export is an output artifact only; no training ran.
- Browser assertions were observed directly; saved screenshots support the image/alignment and account-concealment observations. Saved accessibility files are incremental diffs and do not constitute independent full snapshots.

## What still needs John / the tester

1. **Choose the tester and where they will work.** This Mac is prepared. Another computer requires a separate authenticated connection/hosting plan and an actual remote-browser check; do not substitute a LAN URL for the loopback address.
2. **Choose a session time and contact person.** The default suggested scope is a short smoke followed by the assigned user-manual checks. Agree on where reports should be returned; a local template is prepared.
3. **Deliver the correct disposable key privately.** Ordinary editing uses annotator; review uses reviewer. Do not distribute the admin key. A dedicated browser profile avoids sharing draft storage with other work.
4. **Have the tester confirm their own input/font and downloads.** API exports pass, but actual browser download completion/location and browser reviewer-button behavior were not accepted in this session. These are explicit first-session checks, not hidden passes.
5. **Arrange specialist review separately if desired.** The generated fixture can test UI behavior without Greek adjudication. P46's81decisions and broader provisional-target review remain pending; no scholarly labels were accepted.

No owner decision is needed to preserve the prepared local files. The environment is not exposed publicly and no invitations/messages were sent.

## Evidence and reset safety

Fresh receipts under `.artifacts/tester-preparation-2026-11-09/`:

- `checkout-manifest.json`, `package-manifest.json`, `host.json`.
- `backend-v1/build.log`, `backend-v2/*.trx`, `backend-summary.json`.
- `frontend-summary.json`, `frontend-v2/dist-manifest.json`, `frontend-v3/execution.json`, `frontend-cleanup.json`.
- `environment/reports/api-smoke.json`, `semantic-followup.json`, `restore-verification.json`, `readiness.json`.
- `environment/reports/browser-image.png`, `browser-nonmember.png` and owned-server closure receipts.
- `environment/baseline/backup-manifest.json`, separate restore/reset receipts and local answer sheet.

`prepare.py` and `smoke.py` are one-time mutating preparation helpers, **not repeatable health checks**. Do not rerun them against the existing profile. Use the documented fresh-target reset and manual test steps. Stop the server and preserve reports/unresolved work before reset; no command overwrites an existing reset target. Do not delete retained original capture files while relying on the legacy-checksum rebind procedure.

The [preparation checklist](../handbook/tester-preparation-checklist.md) remains a reusable template. This report records its actual execution and open items. Use the [user/tester manual](../handbook/user-tester-manual.md) during the session.


## Sign-in clarification after operator feedback

The owner started the launcher but saw “workspace access is paused.” Fresh local checks confirm anonymous `/me` returns401 and the prepared annotator key returns200/account identity with the restored session namespace. Server startup does not sign the browser in. Enter the **contents** of the local annotator key file in the API key panel, Save, then Retry access. Use the exact127.0.0.1URL and a dedicated browser profile; preserve existing browser storage if an original-owner message appears. No credentials, storage or server policy were changed for this diagnosis.


## Worker enabled and UI verified — November 9

This supersedes the original “no worker” setup. The owner authorized processing the two pending noop jobs. A copied worker runtime matches the frozen API's shared product assemblies and polls only the exact active tester profile, with an empty layout-model directory and all four opt-ins0. Both `job-ba9ee9a78ec3` and `job-5474806325de` now have **succeeded**, zero retries, no failure and no remaining lease. In an independent browser tab, Watch showed **job.completed** for each, and both rows showed succeeded. Screenshots/full accessibility snapshots and before/after jobs are retained in `environment/reports/noop-worker-v1/`. The user's own tab/drafts were not cleared.

A duplicate API launcher invocation had overwritten active metadata with an exited child's record (the port was already occupied). The actual original owned API remained healthy. Its session was recovered from the owned listener/log identity and frozen readiness expiry, without restarting it. The launcher now checks an exclusive supervisor lock and occupied port before creating a child or writing active metadata; a real duplicate-start regression proves refusal and byte-identical preservation.

Duplicate-worker refusal also passes; the first owned worker stopped with exit0 and was reaped. A second worker is left polling and is bounded by the current API session's lifetime/closure. The environment README documents separate START-WORKER/STOP-WORKER commands. START-TESTER alone still starts only the API. No production source changes, training, live providers or additional jobs were introduced. These actual integration checks qualify the local helper change; no broad product suite was rerun.


## Guidance now in the live page

The workspace now includes Start here, top sign-in and contextual editing/jobs/experiment/export instructions. [Verification report](../evaluation/in-page-guidance-2026-11-09.md):688frontend tests pass and live web-only publish verified. Original package manifest remains historical, with original static bytes preserved in web-before-guidance-v1 and new deployment manifest under .artifacts/ui-guidance-2026-11-09. API/worker/store were not restarted/reset. Save and resolve current text/forms/geometry before reloading; keep uncertain work open.


## First-time walkthrough and visual refresh

The live page now includes the [reviewed walkthrough repairs and responsive styling](../evaluation/tester-walkthrough-2026-11-09.md).701frontend tests/build pass. Empty collection/page guidance, caret and keyboard targeting, creation errors, search history, export feedback and query-preserving help were improved. Browser checks covered save, annotation/retraction, search, export-ready, image alignment and390px layout. The generated third line was corrected to its source-image text in a new preserved revision; no store reset. Final web version is web-walkthrough-v2; current receipts supersede earlier asset counts while original manifests remain historical. Save/resolve work before refresh; no training.
