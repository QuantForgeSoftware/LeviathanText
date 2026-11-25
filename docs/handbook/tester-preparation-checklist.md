<!-- Copyright (c) 2026 QuantForgeSoftware. SPDX-License-Identifier: Apache-2.0 -->
# Preparing LeviathanText for a tester

Prepared November 7, 2026. This is the **maintainer/operator checklist before inviting a tester**, paired with the [user/tester manual](user-tester-manual.md). It records work to do, not a claim that a deployment is already ready. No new deployment, accounts, imports, training or runtime checks were performed to write this document.

**Executed local preparation:** see the [November 9 readiness report](../handoffs/tester-environment-2026-11-09.md) for the prepared environment, fresh verification results and remaining owner/tester actions. The checkboxes below remain a reusable checklist, not an implicit sign-off for another deployment.

The first session should exercise the integrated browser workspace with disposable data: image display, line selection, Greek input, saving, annotations, review and exports. It does not need a recognition model or LM Studio. Do not make specialist adjudication or unfinished experimental features prerequisites for this basic session.

## 1. Define the session and assign people

**Owner: project owner / test coordinator**

- [ ] Name the maintainer available during the session and the person receiving reports.
- [ ] Choose the tester's assignment: ordinary workflow testing, Greek specialist review, account-boundary testing, or a separately reviewed experiment.
- [ ] Choose a supported test machine/browser and record their versions. macOS ARM64 has existing pilot evidence; other targets need explicit qualification rather than an assumed support claim.
- [ ] Agree on the session length and the sections of the manual to execute. Start with a short smoke test before a longer session.
- [ ] Define success: completed PASS/FAIL/BLOCKED records, not an expectation that every test passes.
- [ ] Identify the report location and a private way to exchange credentials or sensitive evidence. Do not send invitations or publish material without the owner's instruction.

**Output:** a named assignment, operator, environment and reporting destination.

## 2. Freeze and check the software being tested

**Owner: maintainer**

- [ ] Select the exact checkout or package. Record commit ID **and whether there are uncommitted changes**; a commit ID alone does not identify a dirty build.
- [ ] Retain a source/package manifest or equivalent immutable build record for those changes. Do not update the test installation halfway through a session without recording a new build identity.
- [ ] For a checkout, run the [source engineering checks](../release/packaging.md#verify-a-source-checkout). For a frozen package, verify the exact manifest and run the preflight on that package. Retain logs, actual skips and warnings.
- [ ] Verify the current integrated build, not an isolated candidate folder. Historical results are context, not a fresh test receipt.
- [ ] Record known failures and unsupported cases in the tester's handoff.

The [macOS arm64 checkpoint 10 candidate](../evaluation/tester-package-checkpoint10-2026-11-11.md) records **3,603 backend passes / 18 intentionally not executed** and **1,025 frontend passes**. The sealed archive and packaged smoke passed on generated inputs. Its report retains the first workspace browser failures, a passing unchanged successor, and the production bundle warning. Use the exact archive and manifest digests from the report. Later [checkout results](../handoffs/overnight-todo-2026-11-11.md) do not change a sealed package. These are engineering checks; the assigned tester still needs to execute the manual on the selected build.

**Output:** exact build identity, verification receipts and known-limit list.

## 3. Create an isolated environment and a reset point

**Owner: operator**

- [ ] Use a dedicated directory, database, image cache, capture directory and export directory. Keep them separate from development, specialist evidence and genuine user work.
- [ ] Configure the API, CLI imports and any worker to use that exact test store. Verify the effective settings rather than relying on default database paths.
- [ ] Choose packaged hosting or the development frontend. Supply the exact browser URL. Packaged hosting normally serves `/ui/`; the development frontend uses port 4200 and its checked-in proxy targets `http://localhost:5000`.
- [ ] Confirm the API address matches the frontend proxy or packaged configuration. Test the URL from the tester's machine, not just the operator's terminal.
- [ ] For remote access, configure authenticated hosting and the deployment's transport/network controls. Do not expose unauthenticated local fallback as a shared server. Record any still-unqualified remote setup as blocked.
- [ ] Keep model directories/providers empty or disabled for the ordinary session. Do not start a worker unless the assignment requires jobs; when needed, point it at the same test database.
- [ ] Stop writers before taking a coordinated baseline backup. Include the image cache and separately preserve source captures outside it.
- [ ] Rehearse restoring into a **fresh disposable target** and reopening its project/image before relying on that reset point. Do not restore over the live test store to prove the backup works.
- [ ] Record the reset procedure, paths and person authorized to perform it. Use a new session baseline for each tester when appropriate; retain failed-session evidence before resetting.

Follow [operations](../operations.md#backup-and-restore) for backup/restore syntax and [hosting](../operations.md#packaged-workspace-hosting) for the packaged configuration. Do not use the demo script as setup: it includes training. Avoid default installer/store paths if they could reach an existing personal installation.

For a frozen local package, follow the [offline installation procedure](../release/packaging.md#install-a-frozen-local-package) with a dedicated prefix and explicit `LEVIATHAN_STORE`. Package rollback restores application files. Rehearse database and image recovery separately in a fresh destination.

**Output:** reachable disposable workspace, verified baseline and documented reset procedure.

## 4. Prepare accounts and browser ownership

**Owner: operator; tester confirms access**

- [ ] Create named test accounts with only the required roles. An annotator handles ordinary editing; a reviewer handles review decisions. Keep administrator credentials with the operator.
- [ ] Enable project membership if account isolation is being tested. Grant account A membership in its assigned project. Prepare account B without membership for the negative check; an administrator is unsuitable for that check because administrators bypass membership.
- [ ] Configure a unique, stable, nonempty canonical UUID as `LeviathanText__Auth__WorkspaceNamespace` for this account deployment. Record this public identifier. Do not copy an unrelated deployment's namespace or change it during a recovery test.
- [ ] Check fresh identity and project access before testing drafts. Local/bootstrap modes lack account-owned durable browser drafts and cannot demonstrate that feature.
- [ ] Deliver each test API key privately. Do not put it in URLs, reports, source files, screenshots or a shared setup sheet. New/rotated keys are shown once; have the operator ready for rotation if needed.
- [ ] Give the tester a dedicated browser profile. Explain that browser storage is not encryption and must not be cleared while it holds unresolved work.
- [ ] Verify account A can open the project and that B cannot. Confirm the intended role can save/review and that a reader cannot mutate.
- [ ] Plan credential rotation/revocation with the operator. Perform it only against generated accounts after ordinary smoke testing; do not surprise a tester with genuine unsaved work.

Account, role and membership commands are in [operations](../operations.md#shared-deployment-opt-in). Namespace and recovery rules are in [workspace ownership](../operations.md#workspace-ownership-and-recovery).

**Output:** working least-privilege accounts, correct membership and a confirmed draft-ownership mode.

## 5. Prepare a small, understandable test corpus

**Owner: maintainer / data steward; specialist assists only where needed**

- [ ] Import permitted **copies** through the actual supported product path, using the operator's administrative access when server-file imports require it. Do not seed the database with ad hoc SQL as a substitute for validating normal setup.
- [ ] Include one clear PNG/JPEG page with a few known lines and geometry, plus a separate disposable line for invented editing samples. Supply a simple image/line-ID map.
- [ ] Include a modest polytonic sample, such as `ἄνθρωπος ᾧ`, and a decomposed combining-mark sample. Keep technical test strings separate from scholarly labels.
- [ ] Add a saved L1 baseline, an editorial L2 example and a sample uncertainty annotation if those workflows are assigned. Record expected revision IDs and which items may be changed.
- [ ] Include a multi-capture or rotated case only when testing image-frame alignment; record the source capture and expected landmarks/geometry.
- [ ] Retain source attribution and asset-specific permissions. Record whether test evidence may be shared. Software licensing does not grant rights to photographs or transcriptions.
- [ ] For papyri or inscriptions, provide the corresponding sample and expected technical behavior explicitly. An invented sample or one P46 page cannot establish scholarly coverage of all three material types.
- [ ] Supply a brief answer sheet for technical checks: intended image, line count/order, visible landmarks, baseline text and expected access. Mark scholarly readings that remain provisional.

Start with PNG/JPEG. Imaging replacement forks and broader TIFF qualification remain unfinished; do not promise those formats based on isolated experiments.

**Output:** a small project a tester can recognize, with permitted data and an explicit expected-result sheet.

## 6. Perform the maintainer's preflight

**Owner: maintainer, before handing over credentials**

Complete these on the exact deployment the tester will use. Record date, build and results.

1. Open the supplied URL in a fresh test browser profile and authenticate as the intended non-admin account.
2. Select the project, surface and line. Confirm the image loads and its overlay matches identifiable landmarks.
3. Save one invented polytonic edit. Wait for acknowledgement, record the revision ID, then reopen the line and confirm the saved result.
4. Add and retract one disposable annotation. With a reviewer account, record one assigned review decision.
5. Download one TEI/EpiDoc file and one bundle; open them and inspect the loss report. Confirm the browser permits downloads to a known location.
6. If normal draft recovery is assigned, test it only under confirmed account-owned persistence, with a separate copy of the text and no pending writes, geometry changes or other unprotected forms.
7. Verify the second account cannot access the first account's project/draft. Check no key appears in image URLs or the evidence being collected.
8. Confirm the operator can obtain relevant logs without exposing secrets and can restore/reset the disposable environment.
9. Restore a clean baseline for the tester after preserving the preflight receipts.

**Do not hand over as ready** if ordinary image display or saving fails, accounts are wrong, the store is not isolated, source permissions are unknown, or the backup/reset procedure is unverified. A narrowly scoped investigation can still proceed if its failure is the explicit assignment and the evidence-preservation plan is clear.

**Output:** a signed/dated preflight record with PASS, FAIL or BLOCKED for each assigned workflow.

## 7. Assemble the tester's handoff packet

**Owner: test coordinator**

- [ ] Link the [user/tester manual](user-tester-manual.md) and identify the exact sections to run.
- [ ] Supply the browser URL, build identity, test-machine requirements and contact person.
- [ ] Supply account name/role separately from its secret, project/surface/line IDs, allowed changes and the technical answer sheet.
- [ ] Explain how to switch a Greek keyboard or paste the supplied sample; confirm an appropriate Greek font renders on the tester's actual machine.
- [ ] Name the download/report directory and provide the manual's report template.
- [ ] Include the known limitations below and the stop procedure.
- [ ] State what the tester must return: results, exact steps, IDs, timestamps, redacted screenshots and exported files where permitted.

### Known limitations to include

- Recovery-history download is integrated. Two downloads from an earlier disposable Firefox session preserved exact stored records. Checkpoint 3 also passed an [isolated mounted-form response-loss test](../evaluation/checkpoint3-mounted-browser-response-loss-2026-11-11.md). Repeat the download on the selected tester browser before relying on it. A download does not include mounted-only fields or resolve an unknown write.
- Uncertain writes can have committed on the server. Do not repeat them or bypass blocked controls.
- Storage warnings can mean mounted work is newer than the durable draft. Keep the editor open and preserve visible text separately.
- Geometry and reading-order drafts are mounted-only. Keep the tab open if an operation is unresolved; do not treat an offline packet as proof that all visible work was saved.
- Greek conventions and P46 labels remain pending specialist adjudication. No model is release-approved.
- ImageSharp replacement/security work is unfinished. Do not advertise production dependency clearance.

### Stop procedure

For possible data loss, unexpected overwrite, cross-account disclosure or an uncertain write: **stop mutations, keep the tab open, preserve visible text if safe, record the message/IDs/time and contact the maintainer**. Do not clear browser storage, blindly retry, replay through another interface or reset the environment before evidence is retained. The maintainer owns log/history reconciliation.

**Output:** a tester who knows the assignment, expected results, boundaries and how to obtain help.

## 8. Additional preparation for specialist or VLM sessions

These are separate assignments; the ordinary browser tester can begin without them.

### Greek specialist

- [ ] Obtain agreement from a named specialist and an independent second reviewer.
- [ ] Provide the full offline P46 packet, its structural addendum, original evidence and two external worksheets. Preserve the original; prepare new dated working copies.
- [ ] Confirm the specialist can open full pages/crops and return UTF-8 Greek unchanged.
- [ ] Explain the 81 pending line records, 18 questions, provisional geometry and separate 51-row current-target review. Source references are not approved labels.
- [ ] Agree on profile/version and explicit uncertainty/disposition reporting. Do not invent a closed worksheet status vocabulary or send these custom CSVs through the generic app review importer.
- [ ] Arrange a validation/conversion handoff to the maintainer; a returned spreadsheet does not authorize training or publication.

Use [manual section 11](user-tester-manual.md#11-greek-specialist-p46-review-step-by-step) for the exact workflow and local packet entry points.

### LM Studio / VLM

- [ ] Decide whether the task is offline review/scoring or live inference. Frozen-output assessment does not require a loaded model or a new live run.
- [ ] Before live work, review the registered protocol, server URL, model/settings, request/time limits, quiet window, resource admission and owned-model cleanup.
- [ ] Confirm the authorized token file can be used without exposing its contents. Do not ask the tester to guess permission settings or broaden credentials.
- [ ] Leave Debug unchanged under the owner's current instruction. Keep benchmark model lifecycle separate from ordinary UI testing.
- [ ] Give a human evaluator the exact image/output condition IDs, including blank controls. Normal completion and larger visual budgets do not establish Greek accuracy.

No live experiment is authorized merely by checking these boxes. Follow the current repository `todo.md` and the experiment-specific approvals.

## 9. Readiness sign-off and session close

Complete before inviting the tester:

```text
Session / date:
Coordinator / maintainer contact:
Build identity + uncommitted-change manifest:
Browser / OS:
Workspace URL / isolated store and capture locations:
Backup + successful fresh-target restore evidence:
Account roles / membership / namespace (no keys):
Test project / surface / line IDs:
Permitted data and attribution:
Assigned manual sections:
Preflight receipt:
Known limitations / excluded features:
Report destination / private credential channel:
Readiness: READY FOR ASSIGNED SCOPE / BLOCKED
Open blockers and owner:
```

After the session, collect results, preserve failure evidence, triage bugs and invalidate disposable credentials when their purpose ends. Keep unresolved browser work intact until it has been reconciled or safely preserved. Reset only the disposable environment, with the operator's approval. Record which checks actually ran; unexecuted tests remain NOT TESTED. Update todo.md with reproducible failures and follow-up owners rather than claiming broad acceptance from one session.
