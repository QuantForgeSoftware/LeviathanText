# Lessons

Corrections from the user, converted into rules for future sessions.

**Show progress in the plan itself (2026-12-02).** Use Markdown checkboxes for every actionable deliverable in a plan. Update them as work is verified, and record why conditional or blocked items are still open. A schedule table can accompany the checklist.

1. **Deadline = wall-clock, not subjective effort.** When the user gives a stop time
   (`until 11 AM CDT`), check the machine clock (`date`) at the start and periodically;
   do not estimate elapsed time from how much work was done. State the timezone explicitly
   when confirming the stop. (Correction: 2026-10-19 — reported stopping at 11 AM when the
   clock was 08:01 CDT.)
2. **Do not announce completion before verifying the clock against the goal.**
   Finish with a real `date` check, not an assumed elapsed duration.
3. **Shared worktree: stage explicit paths, never `git add -A`.** Two instances share one
   working tree; `-A` swept another instance's in-flight files into the wrong commit
   (2026-10-19, `51eb654`). Prefer separate worktrees; otherwise stage only owned paths.


4. **Cycle-end archiving (standing instruction, 2026-10-19).** At the end of every work
   cycle, move completed checklist items from `todo.md` to `completed.md` (verbatim, grouped
   under the original section headings); leave open/in-progress items in `todo.md` and plan
   narrative/reference records (tables, registers, decisions, estimates) in `project-plan.md`.
   Add a section note where a section's items are all archived, refresh `completed.md`'s build
   date/item count, and commit both files together. "Cycle" = a closed work session or
   assignment handoff.

## 5. Imported document ids are not globally unique
PAGE/ALTO/hOCR ids (`ln1`, `line_…`) repeat across documents. Namespace them per import
(`ln1-<capture token>`) or globally addressed endpoints can act on the wrong project. Added
2026-10-19 after a real cross-project mutation was reproduced in a test.

## 6. CPU training is not bit-reproducible across processes
Identical seed/config can yield materially different CER (control range 0.878–0.953 for the
same code). Report seed spreads for end-to-end claims, not a single favorable run.

## 7. Dev-selected rules must be validated on out-of-domain held-out pages
A merge rule that improved M02a dev collapsed P01 (precision 0). Keep domain-split reporting
so selection overfitting is visible.

## 8. Treat analyzer warnings as defects
`dotnet build` warnings (e.g. xUnit2031) count against the release gate; fix at the source
rather than suppressing, and confirm `0 Warning(s)` before closing a cycle.

## 9. Validate a resource counter before treating it as a lifetime oracle

TorchSharp0.107 `Tensor.TotalCount` can retain a counter increment when a raw tensor's
handle moves into `nn.Parameter`, even after both handles are empty. Model-construction
loops therefore need validated disposal-scope lifetime statistics and explicit handle/
ownership checks, not a zero-`TotalCount` requirement or a tolerated leak allowance.
Preserve the failed exploratory measurements and independently reproduce the counter
control. Fixed-model relative deltas and actual OS RSS are distinct evidence; neither
proves universal native-memory behavior. Added2026-11-02 after the failed-model-load audit.

## 10. Learnability tests must not assert near-perfect single-run accuracy
CPU scheduling/thread variance produced an intermittent >2% CER failure in a synthetic
training test that otherwise passed on repeated runs. Assert loss improvement plus a loose
learnability ceiling (or a multi-seed/repeated protocol), not a precision threshold that
turns normal training variance into a red build. Added 2026-11-02.

## 11. Reproduce migrations and trust boundaries through their actual entry points

Migration tests must construct the old table shape, not just lower a current database's
schema marker. Concurrency tests must include the initially empty revision state and bases
from other lines/layers. Registry security tests must exercise the API/CLI transport: an
initial host check does not cover redirects, and an archive-member check does not constrain
an unsafe package-directory name. Preserve whole-response timeouts when switching to
header-only HTTP completion. Added 2026-11-03 after the review corrections.

## 12. TEI text equality does not establish annotation-coordinate equality

Test nested/equal ranges, inline boundary spaces, zero-width markers, repeated substrings,
and explicit abbreviation/editorial spans even when complete L1/L2 strings are equal.
Retain source IDs as metadata while minting unique native IDs per import; remap every
revision/annotation reference together. Report ambiguous mappings instead of assigning
them to the first matching letters. Added 2026-11-03.

## 13. A cross-layer text map must respect the target layer's claimed spans

Matching repeated text by context is not sufficient when the target contains another
annotation on the same occurrence: an L1-only unclear span in
`<del>ιͅ</del><unclear>ιͅ</unclear><del>ιͅ</del>` could be mapped onto the second deleted
span, displacing it and duplicating text on re-import. Treat target-layer annotation ranges
as occupied and report `annotation-mapping` instead. Fuzz combining marks and zero-width
spans, not only plain Greek strings. Added 2026-11-03.

## 14. Project access does not authorize arbitrary host-file access

Server-path imports and directory jobs need an administrator boundary before touching the
filesystem. An image export must validate the exact bounded bytes it copies, not the path
extension or an earlier read. Test both denied imports and authorized valid-image exports
through the API. Added 2026-11-04 after the bundle disclosure correction.

## 15. UI coordinates and asynchronous results belong to a source revision

Capture the line, revision and scalar range when requesting AI output; preserve that source
when saving. Render marks only on their anchored layer/revision. Reused editor components
must reset on input changes and reject late responses, including return-to-the-same-line
races. Test real API payload shapes and L1/L2 parent rules. Added 2026-11-04.

## 16. A responding port does not establish ownership of a service

Before a diagnostic script sends mutations, establish readiness from its own spawned
process and fresh listener announcement. Exercise occupied-port, stale-log and healthy
controls against disposable stores; clean up only the processes the script owns. Added
2026-11-04 after the worker-profiler correction.

## 17. A VLM model name does not add image evidence to a text-only request

The owner's VLM route is LM Studio (2026-11-04). Plan explicit image transport, pin the
model and matching vision projector, and verify that the installed runtime consumes images
before comparing Greek recognition. Keep inference benchmarking separate from training
authorization and preserve pending specialist decisions; no text-only fallback may be
reported as visual recognition.

## 18. Audit fitting inside tests before claiming a no-training verification run

An existing CLI alphabet test performs one synthetic epoch even though its name emphasizes
split integrity. Two VLM-session regression invocations excluded the diagnostics training
test but missed this second fitting test (2026-11-04). Search every invoked test's actual
entry points, not a truncated filename/name listing. Explicitly exclude all fitting tests
when training is out of scope, retain any accidental executions, and distinguish synthetic
fixture fits from collection/VLM training in the handoff. Never report an unqualified
"no training" result after a fitting test has run.

## 19. Admission and publication checks belong to the operation they protect

A quota check on a paged listing can undercount and races with insertion.
Enforce the count and admission in one database write. Export to a staged
file before replacing an existing result, and measure the completed archive.
Test late editor replies across every mutation and acknowledge submitted
snapshots. Review findings added 2026-11-05.

### 2026-11-05 fitting audit refinement

`LearnedLineDetectorTests` fits a row-logistic model on generated pages; it must also
be excluded from a no-fitting verification selection. The exclusion set therefore
covers six classes, including this non-TorchSharp trainer, rather than only the
five previously named neural/CLI fitting classes. Audit actual entry points again
when tests are added.

### 2026-11-05 pure utility selection and source-snapshot refinement

The mixed ML project may be selected only through an explicit inspected utility
class allowlist (currently LabelCodecTests and LabelCodecInvariantTests), each
with its own nonempty receipt. Never turn that exception into a project-wide run.
Keep retained C# baseline snapshots outside default Compile globs (for example
`.cs.txt`), or use explicit Compile includes. A shadowed source type can make a
green build or before/after comparison exercise the wrong implementation; inspect
compiler warnings and verify the actual referenced assembly. Discard and repeat
ambiguous harness receipts rather than attributing them to product behavior.

NuGet's signature-independent content hash differs from the raw signed nupkg ZIP
hash. Preserve those definitions separately; do not invent package-integrity
failures by comparing them. Notice collection is evidence, not signature
verification or a complete native-component license attestation.

### 2026-11-05 delegation and fitting-filter incident

Every delegated verification assignment must repeat the non-fitting command and
the six excluded classes explicitly. Saying “full Application/API suite” is unsafe:
both contain synthetic fitting fixtures outside the ML project. Use the audited
engineering entry point, or copy its exact exclusion filter for focused work.
Before reporting no fitting, inspect actual invocation filters and discovered tests,
not only data paths or passed totals. Record accidental generated fitting separately
from authorized corpus training and correct all blanket claims. Investigate a
default opt-in guard so a missed command-line filter cannot repeat this failure.

### 2026-11-06 LM Studio readiness and permission are separate observations

When the owner reports starting the GUI/server, refresh both endpoint reachability and loaded-model state. Preserve the earlier permission refusal as historical evidence; do not describe that old refusal as a newly verified current-state result. A responsive model-list endpoint does not establish SDK model-management permission. Recheck only through an explicitly scoped, owned operation with cleanup; never discover credentials or change permission policy to infer readiness.

### 2026-11-06 privileged runtime overrides are not ordinary API permissions

An SDK load denial naming system.manage does not establish missing ordinary model-management permission. Inspect the exact refusing stack and actual token-editor choices before instructing the owner to create or expand a token. This installed UI exposes baseline API access and MCP options only; guardPrivilegedConfigOverrides rejects the experimental load config. Never promise that a general API token grants internal privileged overrides. Prefer documented capability qualification/vendor clarification to repeated token requests or internal-client impersonation.

### 2026-11-06 isolate every supplied config field before attributing privilege refusal

A guardPrivilegedConfigOverrides stack identifies a class of checks, not the individual field. Inspect pinned schema metadata for every supplied value: an explicit empty engineConfigFileContents is still a privileged write, while omission is optional documented inheritance. Register exact single-field isolation, keep native modefalse verification and cleanup, and preserve the refusal as historical. Do not conclude the image-budget override itself is restricted until isolated evidence supports that conclusion. A modifier-click can begin a model load; use explicit manual controls and cancel/independently verify any incidental load immediately.

### 2026-11-07 qualify the real receipt serializer before a timed study

Anonymous C# projection preserves member casing: `child.ExitCode` emits `ExitCode`, even when a Python consumer expects `exitCode`. Exercise the actual producer serializer through the actual closure parser in a generated control before waiting on real processes. Name wire fields explicitly. Preserve a failed registered collection and its raw observations; a later parser fix must not turn that old campaign into a passing one. Bind candidate and measurement harness hashes prospectively, as well as workload and baseline hashes.


### 2026-11-07 isolate browser event waits from the primary work loop

A documented20second browser download wait held a tool call for approximately31252seconds and returned only after the owner's deadline. Do not equate a requested tool/event timeout with an observed wall-clock bound. Start download observation separately or delegate the bounded UI experiment so a stalled integration cannot occupy the primary timed-work loop. Keep disposable servers independently lifetime-limited; this host closed cleanly without relying on the browser call. Never report a successful download without its artifact or other authoritative completion evidence, and never silently resume development after the stop time.


### 2026-11-09 server readiness is not browser sign-in

When handing off an authenticated disposable workspace, state explicitly that launching the server leaves an unsigned browser paused. Give the exact origin, role-key file contents versus path distinction, Save then Retry access sequence, and expected identity. Diagnose anonymous and authorized identity separately before restarting services or touching browser storage; preserve old-account drafts across namespace changes.


### 2026-11-09 refuse duplicate launch before publishing ownership

An occupied-port API child may exit immediately while the original server remains healthy. Preserve active-session metadata until ownership is established, and refuse duplicate supervisors/occupied ports before overwriting it. Distinguish listener health from a failed replacement child. A tester launch handoff must separately explain API startup, browser sign-in and worker startup; queueing a noop does not process it without a worker.


### 2026-11-09 make the workspace explain its next action

A tester should not need chat explanations to distinguish sign-in, collection navigation, noop queue checks and recorded experiments. Put sign-in near the top, place short instructions beside their controls, and explain empty/unavailable features without nudging the tester to train. External manuals supplement the page; they do not replace visible next steps.


### 2026-11-09 exercise native interaction and empty states

A first-time walkthrough must include empty collections, keyboard activation and moving the caret without editing. Testing only text input misses stale-position annotation writes. Search results need explicit revision context when history is included. Verify help navigation preserves mounted state under the real base href, and inspect actual narrow-screen overflow rather than inferring responsiveness from CSS. Export-ready feedback must not claim the browser saved a file.

### 2026-11-10 validate regex behavior in the actual runtime

Do not transfer .NET/PCRE end-anchor semantics to JavaScript validators from memory.
The current Chrome/Node non-multiline numeric regex already rejects final line
terminators; generated controls disproved an initial suspicion. Report the actual
passing controls and classify an equivalent ASCII scan as clarity, never invent a
vulnerability/before-failure. Validate complete-token and sparse-array behavior in
the exact runtime before making a finding or acceptance claim.

### 2026-11-10 verify exact host receipts before generating launch admission

Copy process-evidence digests from their pinned artifacts and compare the
field, source path and computed digest before any launch. A mistyped digest
correctly stopped the first PAGE/ALTO wrapper before it could launch anything.
Keep that refusal distinct from a workload failure; use a fresh evidence
directory for the separately checked invocation.

### 2026-12-01 compare the applications CSNTM plans to operate

A cropped-image benchmark answers how well a recognizer reads a supplied line. For a platform decision, also run each application's own image preparation, recognition and reading order on the same scans. On Vienna Phil. gr. 130, running Kraken through eScriptorium changed its ranking against the local LeviathanText configuration.

### 2026-12-01 match credit checks to the provider selected for inference

Check the project's prepaid balance on the provider the user funded. Google AI Studio credit and OpenCode credit are separate. Preserve the requested reserve across queued requests and record the observed token counts separately from the dashboard balance.

### 2026-12-02 fix the competing workflow before testing product improvements

Use stock eScriptorium and the pinned published Kraken checkpoint as the competing workflow in LeviathanText benchmarks. Spend development effort on LeviathanText’s own layout, recognition, postprocessing and review features. Freeze the competitor’s version, preprocessing, layout, recognition settings and checkpoint before each holdout. Compare its original output on the same photographs and reference, and keep the full-page candidate on LeviathanText’s native layout.

### 2026-12-08 preserve accepted geometry when extending a search

Extending the vertical search window can change the horizontal bounds and slope of an already accepted text body, or make a previously successful fit fail. Retain the accepted bounded hypothesis, freeze its existing crop pixels, and append only contiguous tail rows supported by the image under the same anchors. Audit the complete historical image cohort: the initial 15-page regression sample missed a facing-page inclusion regression and a recovery-to-abstention regression. Keep source-only geometry decisions separate from reference-based evaluation and disclose any repair developed from that audit.

### 2026-12-08 reuse unchanged competing-workflow outputs

A complete benchmark rerun does not require repeating unchanged competitor inference. Before launching, audit cached outputs against the exact image bytes, recognizer checkpoint, segmentation model, runtime version and settings. Reuse verified matches and rescore them against the frozen reference; record historical inference separately from new inference. Run the competing workflow only for uncached cases or changed inputs/settings. The user corrected avoidable fresh repetition of archived Kraken cases in the December 8 rerun. A broader cache audit identified 161 eligible historical cases; the source inventory had initially bound only 104.

## Dense-line recovery qualification — 2026-12-08

- A matching row count does not establish line coverage. Check ordered one-to-one source coverage and visually inspect curved endpoints; disclose glyph clipping separately from whole-row recovery. Keep independent annotation coordinates out of detection inputs and tuning.
- For an added guarded stage, audit the gate uniformly on the frozen corpus. Hash-verify and reuse unchanged layout/OCR and unchanged external baselines; run new recognition only where geometry changes. State how many pages actually qualified.

## Case significance in benchmark scoring — 2026-12-08

The user clarified that letter case is generally insignificant. Use a clearly specified Unicode case-insensitive primary metric consistently for all workflows and comparisons, retain strict case-sensitive scores as secondary evidence, and preserve raw outputs. Do not rank model quality primarily by casing conventions or silently remove accents, punctuation, spaces or line breaks along with case. Recompute denominators after the chosen Unicode normalization/case-fold transform and disclose it.

The user further specified the product default: normal scoring/comparison must ignore case, with case-sensitive scoring enabled only by an explicit option. Do not leave strict scoring as the default merely to preserve legacy expectations; make historical strict uses explicit while preserving raw text and non-scoring edit/span semantics.

## Coverage regressions can hide behind lower CER — 2026-12-08

During the GA1219 199v audit, nine candidate replacements improved CER, but visual comparison found newly omitted existing body text on other pages. Do not equate lower pooled or per-page CER with preserved coverage. Compare changed source geometries with the prior layout and protect reliable prior rows and internal bands using source-only guards. Preserve rejected candidates and their scores; never use page-specific score selection to hide a coverage regression.

- Greek OCR spacing: check the whole form with accents ignored before interpreting a strict Morpheus miss as a join. Require positive boundary evidence and keep the raw transcription available.

### 2026-12-23 pin the local OCR package

For local-only LT retests, pass an explicit local package on every invocation,
including exploratory probes. The CLI default can resolve to a hosted provider.
Verify the local weights hash in the output and deny network access when the
test environment supports it.

### 2026-12-23 use biblical context in routine OCR review

Identify the passage from readable text and use the closest witness to
prioritize uncertain readings, missing rows and source mismatches. Confirm
corrections on the image. Keep raw OCR and its CER independent of
reference-assisted review.
