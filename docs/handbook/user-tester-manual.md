<!-- Copyright (c) 2026 Quant Forge Software. SPDX-License-Identifier: Apache-2.0 -->
# LeviathanText user and tester manual

LeviathanText is created and maintained by **John Baima**. Project steward: **Quant Forge Software**.

Current checkout guide, **November 10, 2026**. Audience: project owner, annotators, Greek specialists and volunteer testers. This is pilot software. A successful automated test or export does not establish a correct Greek reading. Use the exact build identified by the operator; an older frozen tester environment does not automatically include current checkout changes.

Before inviting a tester, the maintainer should complete the separate [tester-preparation checklist](tester-preparation-checklist.md).

## 1. Choose your assignment

| Person | Human help needed | Deliverable |
| --- | --- | --- |
| Ordinary tester | Check images, navigation, saving, Greek input and exports on a disposable project | Completed test record, screenshots and reproducible defects |
| Greek specialist | Decide visible readings, uncertainty, line boundaries and editorial conventions | Dated worksheets with explicit decisions and unresolved questions |
| Independent second reviewer | Check the same evidence independently and identify disagreements | Separate review, followed by recorded adjudication |
| Project owner / operator | Provide accounts, permitted source material, deployment details and experiment authorization | Test environment and explicit decisions on open gates |
| Maintainer | Resolve uncertain writes, review experimental code, run bounded diagnostics and assess dependencies | Reviewed fixes and reproducible evidence |

Start with sections 2–4. Ordinary testers continue through sections 5–10. Greek specialists use section 11. LM Studio operators use section 12. Section 13 lists the remaining human decisions in priority order.

**Current boundaries:** all 81 P46 specialist decisions remain pending. No Greek model is promoted for release. The recovery-history download is integrated as a limited preservation copy; mutation-receipt and imaging replacement prototypes remain isolated. Unsubmitted form edits remain only in the open editor. This manual does not authorize training, model downloads, public dataset release or replay of uncertain writes.

## 2. Arrange a safe test session

1. Ask the maintainer for a **disposable test deployment and project**, the browser URL, your account role, and an approved test image. Record the checkout/build identifier they provide.
2. Use invented text and copies of permitted images. Do not experiment on the only copy of scholarly work. Keep original images and transcriptions unchanged.
3. Ask whether project membership is enabled and whether the account has durable browser draft ownership. Account deployments need a stable deployment namespace; local and bootstrap modes do not provide account-owned durable drafts.
4. Confirm the owner has backed up any existing data before a restore, migration or destructive test. External capture files need their own backup; a database backup alone is insufficient.
5. Create a test record using section 14. Record browser/version, operating system, role and project/surface/line identifiers. Do not record API keys or tokens.
6. Leave model recognition, AI proposal generation and all training controls unused unless that specific activity has been assigned. Basic editing and display checks do not require a model.

**Pass:** you know which data may be changed and how results will be returned. **Blocked:** no disposable environment, unclear image permissions, missing role or unknown backup status. Ask the maintainer to resolve those prerequisites.

## 3. Start or open the workspace

### Tester with an existing installation

1. Open the URL supplied by the operator. Packaged hosting normally uses `/ui/`; the development workspace normally uses `http://localhost:4200`.
2. Open the **API key** panel and enter only the credential supplied for this test account. Use a private channel to receive it; do not put it in a screenshot, issue, URL or test report.
3. Confirm the expected account and project are available. A permission error is not a reason to switch to an administrator's key.
4. Select the project, then a surface and a line. Record their identifiers.
5. If access must be retried, use the displayed retry control after the operator confirms the account is valid. Do not repeatedly submit edits while identity is uncertain.

### Maintainer preparing the environment

Follow [operations](../operations.md#components) for CLI/API/worker configuration and [workspace ownership](../operations.md#workspace-ownership-and-recovery) for account namespaces. API and worker must use the same database. Give testers the exact URL rather than asking them to discover a server port.

For a source-checkout frontend, the documented commands are run from `web/`:

```bash
npm ci
npx ng serve --proxy-config proxy.conf.json
```

The API must already be configured and running with a disposable store. Starting the frontend does not create accounts, import data or start a worker. Do not use `scripts/pilot-demo.sh` for this assignment: it includes training.

## 4. Understand the text you are editing

| Layer | Meaning | Human responsibility |
| --- | --- | --- |
| L0 | Raw recognition output | Treat as a proposal; inspect against the image |
| L1 | Diplomatic transcription | Record visible evidence under the agreed transcription profile |
| L2 | Editorial reading, expansion or AI-assisted interpretation | Keep additions distinct from visible evidence |
| L3 | Annotations | Record uncertainty, loss, alternatives and correction states |
| L4 | Revision history | Check who changed what and the exact revision reviewed |

Do not silently add biblical wording, accents, word divisions or abbreviation expansions to L1 because they seem linguistically likely. The [transcription guide](transcription-guide.md) is a draft: its open conventions need specialist decisions. In particular, do not treat its proposed sigma or sign rules as already adjudicated policy.

## 5. Test image display and line alignment

1. Open a surface with a known PNG or JPEG source. Confirm the displayed object is the intended manuscript page, papyrus or inscription face.
2. Compare at least three landmarks: one near each edge and one near the middle. Check orientation, crop, legibility and missing areas.
3. Select a line and inspect its highlighted geometry. Check that it includes the intended baseline, complete letters, overbars, accents and supralinear additions without selecting a neighboring row.
4. Use **Previous line** and **Next line**. Confirm text, highlight and image selection move together.
5. If multiple captures are offered, change the **View** and check that geometry is appropriate for that capture. Report wrong-frame overlays; do not move coordinates merely to hide an image-display defect.
6. Reload after all edits are saved. Confirm the project selection and intended view still work. If the image fails, try **Retry image** once and record the result.

**Pass:** the source is identifiable and the overlay is correctly aligned. **Fail:** wrong page, mirroring, clipping, stale image, distorted display or shifted coordinates. Record capture/line IDs and screenshots. Browser previews do not rewrite originals; do not infer TIFF compatibility from a passing PNG/JPEG check.

## 6. Test polytonic input, save and revision history

Use invented content in a disposable line, not an accepted scholarly label.

1. Record the saved L1 text and revision ID.
2. Enter a short polytonic sample such as `ἄνθρωπος ᾧ`. Separately paste a decomposed character made from a Greek base plus combining marks. Note the exact input if testing Unicode behavior.
3. Move the caret across marked letters; select, delete and undo a marked character. Check that marks remain attached and the text stays readable. A precomposed and canonically equivalent decomposed sequence need not retain identical internal bytes.
4. Click **Save revision** once. Wait for an explicit acknowledgement; record the resulting revision ID and displayed text.
5. Reopen the line after the successful save. Confirm the same reading returns and the revision history retains the earlier reading.
6. Make another edit, then use **Undo**. Check the visible result before saving. Undo is not deletion of the historical record.
7. On a fresh disposable edit, test **Discard text draft** only when intentionally discarding that edit. It must not be used as a recovery method for an uncertain server write.

**Pass:** text renders correctly, an acknowledged save survives reopening, and prior revisions remain available. **Fail:** lost marks, unexpected character changes, duplicate publication or a newer edit cleared by an older response. Preserve exact examples; distinguish a display/font defect from stored-text corruption.

## 7. Test annotations and scholarly review

1. Save L1 before annotating. Choose a short, unambiguous span in the disposable text.
2. Use **Mark unclear (at caret)** or the annotation form. Start/end values are Unicode scalar offsets, not screen columns or byte positions. Ask the maintainer to check offsets if combining marks or supplementary characters make the range unclear.
3. Add the annotation once. Confirm kind, span and note match the intended text and revision.
4. Use **Retract** on a disposable annotation. Confirm it is no longer active while its historical record remains available.
5. With a reviewer account, inspect the saved revision against its image. Choose **Accept**, **Dispute**, or **Correct with current text** according to the assigned task. Do not accept a line merely because it matches a familiar edition.
6. For double review, have a second reviewer inspect independently. Return disagreements for adjudication; do not overwrite the first review to create agreement.
7. Check any L2 expansion against current editorial text. If the application refuses replacement or asks for a fresh read, preserve that refusal and report it; do not bypass it with another interface.

Before submitting, test one unsent note and an invalid numeric entry on the disposable line. Changing lines, surfaces or collections should remain blocked while those form edits exist; the numeric text should remain visible rather than being silently clamped. **Discard unsubmitted form edits** discards only eligible unsent annotation/orientation fields. It must preserve the L1 text draft and undo history, and it cannot settle a pending or unknown server result. Do not use it to recover from a lost response.

If the saved L1 reading changes while an annotation form is open, the form must remain blocked against its old source. Discard and re-enter the fields against the current reading; do not assume offsets were mapped automatically. A line with no saved L1 reading cannot receive an annotation. These fields are not durable recovery records: keep the editor open and preserve an approved separate copy before a reload or account change.

**Pass:** annotations and decisions attach to the intended revision; corrections create history. A technical tester checks behavior, while a qualified Greek reviewer decides scholarly correctness.

## 8. Check exports

1. Save and acknowledge all intended edits. Record the exact project/surface and revision IDs.
2. Download **TEI/EpiDoc** and a **bundle (.zip)** from a disposable project. Inspect the displayed **Loss report** as part of the result, not as an optional warning to ignore.
3. Open the exported text/XML in a Unicode-capable viewer. Check Greek marks, line breaks, uncertainty and the separation of diplomatic and editorial content.
4. Ask a specialist to check whether the export represents the chosen conventions accurately. Report missing or flattened information even if the XML parses.
5. Give the files and loss report to the maintainer for a disposable round-trip check. Do not reimport into the original project as a casual test.
6. If assigned a searchable-PDF check, compare the visible image and text selection alignment. A readable PDF alone does not establish correct coordinate mapping.

**Pass:** the export and loss report accurately describe retained and omitted information. **Blocked:** format support or conventions are insufficient. Downloading training JSON is not permission to train or acceptance of its labels.

## 9. Test account boundaries and normal draft recovery

Coordinate this section with an operator and two generated accounts. Do not use genuine confidential text.

1. Under account A with project access, type a recognizable invented draft. Confirm no storage warning is shown.
2. Only if durable ownership is configured and there is no pending save, unresolved workflow, unsaved geometry or other unprotected form, reload and check recovery under the same account. Preserve a separate copy of the test text first.
3. Have the operator switch or revoke the test credential. Check that protected text/images conceal themselves and old controls cannot write under the replacement identity.
4. Under account B without project membership, confirm A's project and draft are unavailable. A matching display name must not transfer ownership.
5. Return to A only after the operator restores valid access. Confirm the application does not silently assign the old draft to B.
6. Record refusal, concealment and recovery separately. A blocked workspace can be the correct result when old work remains unresolved.

**Pass:** exact-owner access is enforced and ordinary supported recovery preserves the draft. **Fail:** cross-account text/image disclosure or writes under a replacement identity. Report these immediately and stop the test. Browser storage is not encrypted private storage; use a separate browser profile on shared machines.

## 10. What to do when saving or recovery is uncertain

1. **Keep the editor open.** Do not clear browser storage, change accounts, close the tab or reload to see whether the problem disappears.
2. If the application reports quota/storage failure, preserve the currently visible text separately in an approved local file. The last durable draft may be older than the mounted text.
3. Record the exact message, time, project/line/layer, intended action and known revision IDs. Capture a screenshot without credentials.
4. Do not click Save/Add/Accept again after a lost response. A network error can follow a successful server commit. Do not replay through CLI or another tab.
5. Ask the maintainer to compare server history and retained recovery evidence. Some uncertain annotation/L2 workflows still lack authoritative resolution; keeping them blocked is safer than guessing.
6. Do not delete, compact or choose a journal branch manually. Unknown and legacy records require maintainer review.

When the original persisted account has freshly verified access, the editor may show **Download local recovery history**. It copies already stored local history to `leviathan-recovery-history.json`; confirm completion in the browser's Downloads view and keep the file private. The integrated path has an [actual Firefox download and owner-boundary proof](../evaluation/workspace-recovery-download-browser-2026-11-10.md). Availability or completion on another build/browser still needs its own check. An operator can [inspect an authorized downloaded packet offline](../evaluation/workspace-recovery-offline-inspector-2026-11-10.md) to see branches and unresolved records without opening the transcription text. If the editor reports competing or invalid local recovery records, it keeps the current server reading visible and blocks new writes on that line. You can leave the line and keep the stored evidence for review; a download may refuse malformed records.

This copy excludes changes held only in the open editor, including unsubmitted form fields. It does not resolve a pending save, select a journal branch, import history, compact storage or authorize replay. An unavailable button does not mean that retained history is absent. Durable geometry recovery and universal form/proposal recovery remain incomplete. Do not promise that a reload will recover every kind of work.

The geometry editor may separately show **Download visible recovery evidence** after a successful fresh project read and exact current owner/source-frame/raster verification. It writes `leviathan-visible-recovery-evidence.json` containing only the prepared/acknowledged line-geometry, new-line, split/merge, region-order and line-order records currently visible for that selection. The copy is bounded, excludes credentials and is unavailable or disabled when the context is stale. It is not a full browser-store export, an import format, proof of server commit or replay authority; pending writes remain unresolved. Keep the downloaded file private because it contains project and account scope identifiers.

**Download all recovery evidence for this frame** writes `leviathan-full-recovery-evidence.json` with every stored target in the exact owner/project/surface/frame scope, including unselected or deleted targets. The editor displays the packet's SHA-256 after download so it can be checked separately. Malformed, mixed-scope, duplicate, oversized or concurrently changed evidence is refused rather than partially exported. This packet is also read-only and non-replayable; it does not compact or delete local records.

If another tab changes local recovery evidence, the editor conceals the old evidence and blocks editing/downloads. Use **Refresh recovery evidence** to run a bounded re-inspection; writes resume only if every applicable scope verifies. This does not make localStorage writes atomic across tabs, so simultaneous editing still requires operator coordination.

A maintainer can inspect that packet without applying it or displaying its identifiers, coordinates or inventory values:

```sh
python3 -B scripts/inspect-geometry-recovery.py leviathan-visible-recovery-evidence.json
```

Add `--trusted-sha256 HEX` when comparing against a separately recorded digest. The report contains only aggregate counts, the exact input hash and explicit `submissionKnown: false` / `replayAuthorized: false` findings. Malformed, mixed-scope or oversized packets are refused; the input file is never modified.

To compare two preserved copies from the same owner/frame without displaying their records:

```sh
python3 -B scripts/inspect-geometry-recovery.py older.json --compare-to newer.json \
  --trusted-sha256 ORIGINAL_SHA256 --trusted-comparison-sha256 CANDIDATE_SHA256
```

The comparison reports only same, changed, original-only and candidate-only record counts. It does not select a branch, settle a write, import evidence or authorize replay.

On builds that show a local recovery count, it describes the last verified number of records for this line and owner. Byte limits or browser quota can prevent another append before the record limit is reached. If the editor stops because the journal changed, leave the mounted text and acknowledgement in place for the maintainer. A count-only packet report does not show mounted work or prove a request reached the server.

If the geometry editor shows **Unconfirmed reading order request**, expand it while the original account and workspace are active. It shows the capture, source frame, submitted capture order and full expected surface order from the original request. The currently displayed working order can include later local changes. Keep the editor open and use the original details for comparison with the maintainer; the details do not establish whether the server applied the request.

If the line editor shows **Unconfirmed advisory request**, expand it to
check the original submitted text, source revision and range. Compare
those details with the maintainer while the original line is open. The
view does not tell you whether the advisory was saved.

If it shows **Retained L1 submission**, the submitted text and its parent
are available under the original verified scope, even if you edited the
visible text back to its saved value. **Save acknowledged. The current
line has not been confirmed.** describes an acknowledgement awaiting a
fresh read; **Save outcome unconfirmed.** does not establish a commit.
The view keeps the editor suspended. Use the details for comparison
without sending the write again.

For a settled local reading-order edit, **Download region order draft** saves
a private comparison file with the proposed order and the capture and frame
identifiers. It does not submit the edit or restore it on reload. Keep the
file private and check that the browser completed the download before
relying on the copy.

## 11. Greek specialist: P46 review, step by step

This is the highest-priority scholarly assistance. Use the [packet description](../data/p46-specialist-review-packet.md) and [structural addendum](../data/p46-specialist-addendum-2026-11-05.md) together.

1. Obtain the complete packet from the owner. The local entry point is `/Users/johnbaima/Code/LeviathanText/.artifacts/datasets/ntvmr-pilot/specialist-packet-v1/index.html`. A portable ZIP is available alongside the packet; extract it fully before opening.
2. Preserve the original packet. Make a new dated working folder for returned worksheets. Opening the HTML does **not** save decisions.
3. Read its README, attribution, transcription conventions and 18 adjudication questions. Tell the owner if the available image resolution is insufficient; do not infer absent detail.
4. Work page by page: **1440: 27 proposed records; 1450: 26; 1460: 28 — 81 total**. For each stable record ID, inspect full page, context crop, source transcription and alternatives.
5. First decide whether the crop matches the complete physical line. Include overbars, terminal strokes and supralinear ink; distinguish neighboring text, manuscript numerals and modern photographic objects. Record recrop requests in the retained width-2200 review-image coordinate frame.
6. Then record visible text and uncertainty separately from editorial restoration. Do not copy supplied letters or familiar biblical wording into accepted visible text. Keep first hand, correction and alternative interpretations distinct.
7. Address the specific page questions: 1440's catalogue/TEI count and correction alternatives; 1450's cancelled `τω`, Galatians 2:5 reading and edge damage; 1460's verse range, lambda correction and overlined contraction. For **P46-1440-L10**, check coverage across both Galatians 1:13 and 1:14; the original packet's V14-only association is questioned in the addendum.
8. Fill external `decisions.csv` and `adjudication-questions.csv`, preserving IDs and headers. Use explicit, explained statuses agreed with the review coordinator; the packet does not supply a closed status vocabulary. Include reviewer, date, profile/version and evidence notes. Leave unresolved questions explicitly pending rather than forcing agreement.
9. In `decisions.csv`, the decision fields are `alignment_status`, `text_status`, `visible_text`, `target_state`, `uncertain_missing_spans`, `marks_abbreviations`, `disposition`, `reviewer`, `date` and `notes`. In the question worksheet, fill `answer`, `reviewer`, `date` and `status` without changing question IDs or source context. Keep reading, geometry, reference-association and uncertainty decisions separately identifiable. Preserve literal Greek accurately when returning UTF-8 CSV; import spreadsheet columns as text if a spreadsheet is used.
10. Return both worksheets as **new dated artifacts**, with any annotated images. State reviewed and unresolved counts. Do not edit source TEI or photographs.
11. Ask for an independent second review of the same evidence. Record disagreements and their adjudication before declaring a reviewed corpus.

**Important:** these custom P46 worksheets must **not** be passed directly to the application's `review preview/apply` importer. Maintainers must validate and explicitly map them first. The generic application's reviewer packet is a different workflow, documented in [operations](../operations.md#reviewer-packets).

Source notation `[text]`, `{text}` and `OVER(text)` identifies supplied restoration, uncertainty and overbars; it is not literal accepted label text.

After the original packet, specialist work also includes **all 51 current provisional crop/target pairs**, including 27 expansion rows on pages 1470–1520. The expansion entry point is `/Users/johnbaima/Code/LeviathanText/.artifacts/datasets/ntvmr-pilot/expansion-provisional-2026-11-02-evening/index.html`; inspect its ledger and source maps with the original pages. Keep exclusions explicit and return a new reviewed version rather than overwriting frozen artifacts. Ask the coordinator for the current complete 51-row mapping before starting.

The three pages are development/review material, not a blind acceptance set. Matching 81 TEI milestones to 81 crops proves neither geometry nor reading. Historical provisional training targets are not accepted labels. Specialist return does not automatically authorize training or release.

## 12. Human help with LM Studio and VLM assessment

1. The operator starts the intended LM Studio server and supplies its exact reachable URL to the maintainer. Existing project setup uses a token file at `/Users/johnbaima/.config/leviathantext/lmstudio-token.txt`; do not paste its contents into reports or chat.
2. Before an assigned live run, confirm a quiet server and sufficient resources with the maintainer. Stop unrelated inference by agreement; do not unload another person's model without authorization.
3. Leave the log level at **Debug**, following the owner's current instruction. Change it only on a new explicit request. Installed UI controls can differ; report what is actually visible instead of following guessed menu paths.
4. The maintainer runs only the registered experiment and unloads its owned models afterward. A token permission refusal needs investigation; it is not a transcription failure and is not a reason to broaden permissions blindly.
5. For a human quality assessment, inspect output beside the exact source image. Mark omissions, insertions, wrong order, repeated text, supplied text, case/mark errors and unsupported confident readings. Examine blank controls as well as natural pages.
6. Return page-specific notes tied to the run ID and condition. Keep visible-evidence assessment separate from agreement with a published reference.

**What is already known:** the streaming diagnostic completed 12/12 requests and proved the two actual image budgets; both manuscript pages completed at the larger budget. All four original-prompt blank responses were nonempty. [Offline scoring](../evaluation/lmstudio-stream-scoring-independent-results-2026-11-10.md) found four failed manuscript passage guards and four passing print guards. Specialist judgment remains pending. The normalized published metric removes distinctions important to diplomatic Greek; it cannot replace specialist review. New experiments and scoring should follow the current repository `todo.md`.

## 13. Decisions and checks still needing people

| Priority | Next human action | Ready when / completion evidence |
| --- | --- | --- |
| 1 | Greek specialist returns the P46 worksheets and profile decisions | Reading/geometry/uncertainty/reference decisions have stable IDs, provenance and explicit unresolved counts |
| 2 | Independent specialist reviews and adjudicates disagreements | Separate reviews and a recorded resolution; no inferred agreement |
| 3 | Tester checks normal image/edit/export workflows | Sections 5–9 completed on a named build with reproducible reports |
| 4 | Tester checks integrated line-history and visible geometry-recovery downloads on the selected build and browser | Verified downloaded artifacts, exact owned records, current-frame scope and account-boundary behavior in a disposable profile |
| 5 | Greek specialist assesses the frozen VLM outputs if assigned | Reviewed visible readings and grounding evidence tied to the run; offline metrics remain a separate result |
| 6 | Operator approves and coordinates future bounded performance/imaging experiments | Fixed protocol, resource admission, isolated data and owned cleanup; no concurrent workload distorting results |
| 7 | Owner and qualified reviewers decide rights, dependency and release readiness | Item-level dataset terms, dependency/license/security evidence and supported-platform checks; software licensing does not license third-party data |

Current imaging replacements and receipt prototypes require maintainer work before user acceptance. The remaining ImageSharp dependency and fresh transitive audit are still open. No tester is expected to change dependencies or grant permissions.

## 14. Return a useful test report

Copy this template into a new local report or the project's agreed issue channel. Sending or publishing it is a separate action; do not include protected source material without permission.

```text
Test ID / date / tester:
Build or checkout identifier:
Browser + version / OS:
Account role / auth mode (no credentials):
Project / surface / capture / line / layer / revision IDs:
Manual section tested:
Preconditions and disposable fixture:
Exact steps:
Expected result:
Observed result:
Status: PASS / FAIL / BLOCKED / NOT TESTED
Reproducible: always / sometimes / once
Possible data loss, disclosure or uncertain server write:
Evidence files and timestamps:
Greek/profile decision needed (if any):
Unresolved questions:
```

For Greek defects, include the exact entered and returned text and describe the relevant marks. For geometry defects, identify the capture frame and original dimensions. For performance, record data size, cold/warm state and concurrent workloads; a single stopwatch observation is not a general speed claim. Redact keys, tokens and private account information from screenshots and logs.

Stop immediately for possible data loss, cross-account disclosure, unexpected overwrite or an uncertain write. Preserve evidence and contact the maintainer. A blocked result with a clear reason is useful; never mark an unexecuted check as passed.

## 15. Maintainer verification and follow-up

For an ordinary engineering assignment, use the [source engineering checks](../release/packaging.md#verify-a-source-checkout). Do not run the training demo or enable fitting/corpus/locked capabilities as a substitute for user testing. Automated totals are evidence for the tested checkout, not universal acceptance.

Before resolving a defect, retain the failing reproduction, add an appropriate regression check, and verify existing functions, text support and performance remain acceptable. In the repository, update `todo.md` and move only completed scoped items into `completed.md`. Contributions follow the repository's `CONTRIBUTING.md`, including the contributor's own DCO certification.

For recent measured engineering results and remaining experimental limits, consult the [November 10–11 handoff](../handoffs/overnight-todo-2026-11-11.md). This manual intentionally provides no training procedure.
