# Imaging qualification continuation — November 6

Production Imaging and its ImageSharp dependency remain unchanged. SEC-01 stays open.
This assignment produced independent qualification tooling and stronger evidence; it did
not migrate a codec, accept labels, train, load a model or make a performance-adoption claim.

## Reconcile the existing branch first

The older [adapter prototype](../evaluation/permissive-imaging-adapter-prototype-2026-11-05.md),
[fork adoption review](../evaluation/permissive-imaging-fork-adoption-review-2026-11-06.md)
and [A21 archive comparison](../evaluation/tiff-a21-archive-resource-comparison-2026-11-06.md)
remain the primary migration context. They already document named PNM/Group3 exceptions,
far broader TIFF/fork matrices, archive/region routes and unresolved resource/provenance
issues. The new smaller reference implementations must not restart or supersede that work.
Today's source oracles independently reconfirm earlier known behavior; today's negative
resource ratios apply only to today's standalone code, not V17/A21.

The initial task followed the older replacement brief; later context reconciliation found
these advanced reports. The useful handoff is independent fixture/oracle/lifecycle evidence
and an explicit current gap register, not a claim of a second ready replacement.

## Delivered and verified

- [TIFF/QOI qualification](../evaluation/permissive-imaging-qualification-2026-11-06.md):
  54 named TIFF cases/51 unique hashes,40 exact full/bounded/band matches,13 differences,
  one baseline refusal; repaired source replay preserves the complete JSON exactly.
  QOI33/33 valid cases preserve exact pixels/frame/source. A16-case framing differential
  records13 mutual refusals,two mutual valid accepts,and one explicit stricter trailing-byte
  refusal. No tolerance changed.
- [Independent TIFF/QOI review](../evaluation/permissive-imaging-independent-review-2026-11-06.md):
  the new experimental TIFF decoder's caller-array race reproduced3/6 inconsistent identities;
  owned-byte correction yields0/6 on the same public-race harness. Three deterministic
  regressions also cover caller pixel/header reuse and refusal before a full oversized copy.
  Current dedicated suite57/57 passes. This defect/repair belongs to this new experiment,
  not production or the older fork's separately stated private-snapshot contract.
- [PNM/TGA qualification](../evaluation/permissive-additional-formats-2026-11-06.md):
  107 unique inputs: PNM18 exact/14 differences; TGA51 exact/24 baseline refusals after
  a one-level5-bit normalization correction, with old failures retained. Source arithmetic
  oracles30/30 and canonical reproductions15/15 match the prototypes; baseline17/30 and
  7/15 respectively. Current dedicated suite40/40 passes.
- [Independent PNM/TGA review](../evaluation/permissive-additional-formats-independent-review-2026-11-06.md):
  all40 controls,107 matrix rows and15 canonical rows independently reproduce; source-oracle
  targets checked independently using rational arithmetic/direct bit or palette data.
- [Resource comparison](../evaluation/permissive-imaging-resource-2026-11-06.md):
  all12 registered ABBA visits complete,384 measured decodes plus144 warm-ups, exact quality,
 16.51 seconds overall and verified owned groups/input closure. Strict screen fails:
  latency ratios TIFF0.962/QOI1.458/TGA1.505/PPM1.190; allocation3.282/1.999/1.998/1.998;
  process peak RSS119.38→174.62MiB. TIFF timing ranges overlap and its3.77% reduction misses
  the5%/spread criterion. Possible brief background authentication-wrapper test overlap is
  explicitly recorded; no observations discarded or retried. Seven generated runner controls
  pass after a Darwin zombie-group/reaping correction.

Both isolated projects are under `tools/LeviathanText.Imaging.Compatibility/`, outside the
production solution. The resource comparison harness intentionally references production
for its baseline; the prototype libraries themselves do not reference ImageSharp. Full
vendor/source notices are retained. Standalone audit has no listed advisory, which supplies
no parser-security or fork-maintenance certification. Production Imaging's unchanged148
focused tests also pass; root's larger engineering gate is separate evidence.

## Remaining work and parallel ownership

**A — existing migration owner:** reconcile the final exact published fork/Imaging/Core/
Contracts/native graph against the already qualified advanced branch; preserve its approved
pixel exceptions and all old negatives. Resolve raw16-bit/palette/associated-alpha policy,
OJPEG/gray-alpha typed deferrals, error/ownership behavior, metadata/source-resource caps,
archive versus ROI validation and packaging/notice maintenance. Use the independent new
fixtures as additional oracles, not as a replacement for existing cohorts.

**B — independent evaluator:** freeze exact intended binaries and all old/new source oracles
before comparison; exercise Dimensions/full/bounded/band/snapshot routes, old accepted and
refused inputs, source-frame/hash identity and caller ownership. Maintain separate natural-
capture, model-output, licensing and RID gates. No Greek-specialist acceptance is implied.

**Future resource hypothesis:** keep the proven byte-array ownership protection while
qualifying an owned-file entry point to avoid redundant copies; assess pooled TIFF raster
failure/lifetime/clearing and isolate hot-loop divisions/scaling. A new candidate needs a
new registration, all affected functional replays and a quiet matched comparison. Do not
tune/retry the closed failed standalone campaign or claim speed based on another favorable
metric. Preserve the older A21 large-input latency regression independently.

Evidence roots are `.artifacts/experiments/permissive-{tiff,qoi,other-formats,format-reproductions,imaging-resource}-v1/`
and the independent review roots linked in the reports. Versioned source `.cs.txt`, binaries,
registrations, raw outcomes, failed preparations and closure hashes remain retained. The
31 non-osx package assets in the resource closure are hash-only/unexecuted; there is no
cross-platform execution claim. No commits or pushes were made.
