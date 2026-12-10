# New Testament assistance with image-reviewed corrections

The CLI can use the bundled Patriarchal reference (or a [named runtime reference](new-testament-runtime-reference-2026-12-08.md)) to help correct saved OCR while retaining the original recognition and unresolved manuscript readings. This is a human-reviewed correction workflow. It does not add reference-biased decoding or establish an automatic OCR accuracy gain.

## Preparing and applying a review

```sh
leviathan new-testament assist raw-ocr.json review.json
leviathan new-testament apply raw-ocr.json review.json assisted.json
```

`assist` accepts the existing image OCR JSON format (`type: "ocr"`). It compares contiguous nonblank runs independently. Blank lines break coverage: they are never inferred to be manuscript omissions. Weak, short, ambiguous or oversized Greek-letter matches abstain under the existing passage-finder policy. Each passage records its line range and nullable citation and similarity. Similarity measures base-letter agreement with the edition, not confidence that a difference is an OCR error.

Every difference retains its original `observed` text, the `reference` alternative and its location. `observedStart` / `observedEnd` are half-open UTF-16 offsets into the unchanged raw line strings joined with LF. `firstLine` / `lastLine` are zero-based source row indices for finding the corresponding image geometry. These are review-file offsets, not persisted diplomatic annotation coordinates.

Edit only `review.reviewedBy` and each difference's `decision`, `replacement` and `imageEvidence`:

| Decision | Result |
| --- | --- |
| `unreviewed` | Preserve the observed reading; this is the default. |
| `keep` | Preserve the observed reading. This does not assert that it is an independently verified textual variant. |
| `correct` | Apply the explicitly supplied replacement to the separate assisted reading. Requires a reviewer name and an image-evidence note. |

For example, after actually checking an image that shows `ἑώρακε`, an OCR difference showing `ἑώραχε` can receive these **editable fields** (retain all other fields in the generated difference):

```json
{
  "decision": "correct",
  "replacement": "ἑώρακε",
  "imageEvidence": "The manuscript crop at this row shows kappa, not chi."
}
```

Set `review.reviewedBy` to the actual reviewer's name. The software records that assertion; it cannot verify that a person examined the image. Corrections may disagree with the reference. A damaged or uncertain reading should remain unreviewed; do not fill a lacuna, expand a nomen sacrum, or normalize spelling merely to match this edition. When replacing an empty omission span, supply any image-supported spaces explicitly. The reference excerpt is a comparison, not a preformatted diplomatic replacement.

`apply` verifies the exact source-file SHA-256, line-array digest, embedded reference digest, passage results and all immutable difference fields. Changed inputs or moved, altered or deleted differences require a new review. Corrections must preserve the exact CR/LF sequence so physical row assignment remains stable. Other characters are kept exactly unless covered by an explicit correction, including supplementary characters and decomposed combining marks. Inputs are bounded to 16 MiB of JSON and 40,000 UTF-16 code units of joined reading; the assisted text has the same text bound.

The output has `type: "reference-assisted-ocr"`. `rawOcr` retains the entire original document's values, including text, geometry, image and model metadata. `assisted.lines` contains the separate reading with `sourceLine` indices back to those rows. `review`, `sourceSha256` and `reviewSha256` retain decisions and input provenance. The source file remains byte-for-byte unchanged; JSON formatting in the embedded copy may differ. Original model confidences stay inside `rawOcr` and are not relabeled as confidence in corrected text. A derived output cannot be submitted as raw OCR for another review. No store is opened, no L0/L1 revision is replaced, and no provider or new optical recognition is invoked. Outputs must use new paths.

## Validation scope

The controlled development test combines the John 1:18 `θεὸς` reading (different from the reference's `υἱὸς`) with an injected single-character `ἑώρακε` → `ἑώραχε` error. A simulated review corrects the injected error and retains the variant: strict character edits change from **1 to 0**. An untouched review makes **zero changes**. A second example allows an explicit correction to recover `θεὸς` even though the reference proposes `υἱὸς`.

These are constructed software tests, not newly adjudicated manuscript readings or an estimate of automated CER improvement. Additional checks cover additions, omissions, ambiguous parallels, nonbiblical Greek, blank coverage, exact Unicode preservation, source binding, line assignment, required review evidence, raw metadata and overwrite refusal. Real accuracy gains depend on image review. The existing lookup's recognition and variant-detection limitations still apply.

The preservation replay reused all **32 archived inputs / 1,761 rows** from the [December 7 lookup evaluation](new-testament-lookup-unseen-2026-12-07.md), including nonbiblical controls. All raw documents and all unresolved assisted line strings were retained exactly; original archived files were rehashed unchanged. This is a development regression replay, not a new held-out accuracy study. It retained 1,620 difference blocks. The earlier whole-reading lookup reported 1,621: splitting at blank coverage changes block counts on GA 1219 225v (35 → 34), Sinaiticus 254r (309 → 310), and the paired GA 1241 091v reading (42 → 41). No differences were accepted in the replay. There were zero new OCR/provider requests.

The full application suite passed **1,018** tests and skipped three; the full CLI suite passed **812** and skipped five. All eight skips are existing fitting-gated tests; fitting was not enabled. The final focused application run passed all **23** New Testament tests. Builds reported existing ImageSharp package advisories; no dependency changed. `git diff --check` passed. Source, reference, binary and result hashes, baseline failure, environment and exact command configurations are in the [count evidence](new-testament-assisted-review-2026-12-08-counts.json). The working tree included unrelated existing changes; only the feature's source changes and two CLI help entries are attributed to this work.

Run the focused checks with:

```sh
dotnet test tests/LeviathanText.Application.Tests/LeviathanText.Application.Tests.csproj --filter 'FullyQualifiedName~NewTestament' --no-restore
dotnet test tests/LeviathanText.Cli.Tests/LeviathanText.Cli.Tests.csproj --filter 'FullyQualifiedName~NewTestament' --no-restore
```

The prior CLI supports `identify` only; the same `assist` invocation fails with its usage message. This change adds correction review and derived output; it leaves the recognizers, passage finder, web UI and API unchanged. Model-fitting, new image inference and cross-platform recognition benchmarks are outside this workflow's validation scope because no recognition, preprocessing, decoding, training or existing API route is changed.

Self-review checked that preparation has no acceptance path, application revalidates immutable inputs before rendering, edits use original offsets, and retained raw metadata is separate from corrected strings. This is an implementation self-review, not independent scholarly adjudication or release acceptance.
