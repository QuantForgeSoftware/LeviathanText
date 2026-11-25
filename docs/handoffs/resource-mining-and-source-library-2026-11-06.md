# Resource mining and Source Library reproduction — November 6

**Closed:** requested resource mining and the selected39-slot Greek replay are complete. No owned benchmark model remains loaded. See the final closure below; earlier launch instructions are historical.

Owner requests mining TranscriboQuest2025latest/2024 and Greek minuscule NFC/NFD, plus reproducing Source Library OCR-Eval through LM Studio. No training. All changes remain uncommitted. Agent.md permits parallel agents. Root owns boards/integration/live model lifecycle; resource owner audits datasets/independent runner tests, model owner audits weights/implements replay lifecycle, protocol owner audits/reproduces metrics and privately recovers references.

## Completed acquisition

- [TranscriboQuest audit](../data/transcriboquest-intake-2026-11-06.md):2025record17062972 actual9images/9ALTO/561lines552nonempty;2024record13758190 actual9images/9ALTO/313lines259nonempty. All8publisherfiles verified;63integrity checks pass. Three Cologne photos CC BY4.0, but2025annotation GPL/CC BY conflict persists; Sorbonne/Berlin restricted. Three Uppsala2024pages have Public Domain Mark provenance pending pixel identity; BnF/Vatican rights not cleared. One empty2025line overruns8px. Proxy glyphs/187Cyrillicomegas and63emptylines remain review questions, not auto-corrections.
- [Model audit](../data/greek-minuscule-model-intake-2026-11-06.md):15838142NFC/15837901NFD,40,171,466bytes,4publisherfiles verified. Core ML specification2 /26layers /height120 /205vs121codec labels. Static inspection only; current C# CRNN incompatible. CC BY-SA4.0, image rights/exact training splits separate.
- No source labels accepted, no datasets assigned new held-out status and no fitting/external minuscule model execution. DATA-TQ-01/MIN-01 archived;193completed entries.

## Offline benchmark reproduction

Pinned deposit23678708 and scorer commit6a5456b9f41bdb4ce7a1f287d5aba22741bb0c82, metricsSHA c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7.1737raw/1724deduplicated observations. Public-only1037rescored/687withheld/900aligned; all539Greek observations rescored/465aligned. Two public-score disagreements trace inconsistent duplicate scores, not rounding.

Private primary-source recovery obtains9of17withheld references exacthashes (8Armenian+1Latin); ignored/private/no redistribution/training/model input. Augmented pass1401rescored/323unscored/1132aligned;4published-score differences total. Eight gaps:6Chinese access challenges,1Armenian punctuation mismatch,1Hebrew rights. Greek unchanged. [Reproduction report](../evaluation/source-library-reproduction-2026-11-06.md), [protocol audit](../evaluation/source-library-protocol-audit-2026-11-06.md), [private recovery metadata](../evaluation/source-library-private-recovery-2026-11-06.md). Source metric folds Greek marks/case/sigma and permits free insertions: not diplomatic full-page CER or P46 acceptance.

## Local run and user priority

Initial full44×3plan132slots, original plain Unicode prompt, Qwen3-VL-8B-InstructQ4_K_M+matchingF16projector,32kcontext/temp0/top-p1/seed42/max16000tokens. Current44JPEGs differ from oldmanifest:33byte-length changes/3dimension changes;11of13Greekbyte-length changes. Historical byte equality unavailable. Current-image arm only. Raw files `.artifacts/vlm/source-library-reproduction-2026-11-06/`.

First13Greekrequests completed normally. User then explicitly selected13Greekpages×3repetitions,39selectedslots. Root SIGINT only verified runnerPID19842 at firstnonGreek slot13; model`lt-source-library-ed32dd6ed58f` unloaded, runner+independentlmsps both[]. Rawledger retainedunchanged. Separateoperator-correctedledger `live-qwen3-current-snapshot/attempts-greek-priority-resume.json` SHA f08f5f098f995df3ce062a36266b1124ecb56e9513d10fed21d3b9f051728286 marks interruptednonGreekCancelled/unknowncompletion/no retry. ParentplanSHA d2311eb690f4ad9a56eb09673e59658531d4be4abba358872c8dffc95724fa7b. Operator correction and cleanup evidence in samefolder.

Next: freeze/review current reusable runner, then explicitGreekselectedcontinuation of26pristineNotAttemptedslots [44..56,88..100], preserving13inheritedCompleted and all132global rows. Newplan hasselectedSlotIds39; nonGreekoutsidequalitydenominator. Model reload and changed client are recorded serving differences. Do not rerun13successfulrequests or unknowncompletionnonGreek. Leave LM Studio Debug unchanged; unloadownedmodel even onfailure and independentlyverifyafterrun. No training.

Reusable scripts: `scripts/replay-source-library-lmstudio.py` (defaultpreflightonly; explicit--execute), `scripts/reproduce-source-library.mjs`, `scripts/score-source-library-replay.mjs`; focusedhermetictestsunder`scripts/tests/`. Parentliveone-shotrunner remains historical/unchanged; [static review](../evaluation/source-library-live-review-2026-11-06.md) and [independent review](../evaluation/source-library-runner-independent-review-2026-11-06.md) document actual fixes/limits. Newrunner useshard childtimeouts, unconditionalownedcleanup, no redirects/proxies, hash-boundinputs and strictlyvalidatedresume. No realcalls fromtests. Root must runpost-closure offlineGreek scoring, recordfinalcleanup, updateboards/archive and finalprojectsummary beforeendingturn.


### Greek continuation launched

Real preflight succeeded with26eligible/13inherited Greek completions,39selected/132global and0model/processcalls. Frozen runner copy `.artifacts/vlm/source-library-reproduction-2026-11-06/frozen-runner-greek.py`, SHA561be620cc98ba78626780a72348d933d20a046637837919a7e129ea68bd2447. Exactargs in`greek-live-command.json`; real execution with--execute running via native exec session85116. Live outputfolder`live-greek-reviewed-v1`; servingID`lt-source-library-e660aa87b7dd40c8a5532498eddf05a0`. Root verified currenthelper40Python tests and36Node tests pass, allhermetic/no fitting. OriginalimagesreceiptSHA f7140ab13728acae8d24629b77ebb4c179122e7be71c61529cd3e25b91a2c613.

Watch attempts.json selected39slots (13oldplus26new), then summary/cleanup. Do not disturbforeignmodels or rerun13old/unknowncompletionnonGreek. Onexitindependentlyrun native`lms ps --json`; unload onlyaboveownedID ifnecessary. LeaveDebug. Scorewithnewofflinehelperafterclosure, retainall132globalrecords/39selecteddenominator. Finalsource/helperreceipt/boardclosure stillpending.

Additional metadata-only mining: [cross-source identity check](../data/greek-resource-overlap-2026-11-06.md) confirms TQ2025inv.4783=P02TM61140/Test andP.Eleph.1=P03TM5836/trainingset; no new independent witness/pixel/training-exposure claim. [Codec audit](../data/greek-resource-codec-coverage-2026-11-06.md) checks811nonemptylines, substantial uppercase/proxy OOVs,160originalmanifestentriesunchanged. Currentfinaltests40Python+41Nodepass; evaluationtoolsfrozenwithseparatesource/modelgroups andstrict39Greekscoringvalidation.


## Final closure —17:00UTC

The owner-selected39Greek requests all complete HTTP200/stop with no failures/truncations. Localmodel cleanup succeeds and an independent native `lms ps --json` returns[]. The actualcallback session85116 exits0. All39request/response hashes match, first13parent rows and every out-of-scope row remain unchanged, globalledger is39Completed/1Cancelled/92NotAttempted. Every page's raw output is byte-identical across3repeats. Selectedalignment30/39=10/13pages; printed30/33, manuscript0/6. Aligned-only normalizedaccuracy98.57%, windowed98.32%; these are not literal diplomatic OCR rates.

Finalscored outputs `final-live-greek-scored-v1`; [readable report](../evaluation/source-library-reproduction-2026-11-06.md). Actualindependentclosure21/21 checks pass. Finalfocusedtests40Python/41Node pass; no fitting/providercalls fromtests. Freshfinalofflinepublic/private outputs preserve prior scores/identities, while separatingAPI/pipeline groups. Allfourrequestedresourcesmined, noCoreMLmodel execution, no labels accepted, no training or product promotion.

Boards updated and completed entries total195. Remaininggates: TQ2025annotationlicense conflict; per-itemphotos/identity; rawglyphproxy and geometry review; uppercase/lunate/proxy codec gaps; unsupported currentC#CoreMLgraph; eight non-Greek SourceLibrary reference gaps; originalP46Greek-specialist/acceptance requirements. Changes are uncommitted/unpushed; currentC#/Angular sources are unchanged. No further inference is running or needed for this requestedGreekscope.
