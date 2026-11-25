# Imaging resource comparison — November 6

**Outcome: all 12 visits completed; strict resource screen failed. No production adoption.**
The seven runner controls use generated fake processes and remain separate from the actual
image measurements. Collection started after the coordinator reported LM Studio/enum-probe
cleanup and completed with every owned process group absent. No model or training was part
of this campaign.

The four generated 2048×1024 TIFF/QOI/TGA/binary-PPM frames encode the same opaque RGB
source pixels. Preflight verifies exact canonical RGBA, source SHA256 and dimensions against
both the current public production decoder and each isolated prototype. These are common
exact-parity profiles, not the known TIFF normalization/PNM/palette qualification failures.
No affected profile is silently reclassified as supported.

The frozen order is ABBA repeated three times:12 separate visits,6 per arm. Each visit
processes the same four formats in the same order, with 3 warm-up decodes (the first also
recorded as cold-first) and 8 measured decodes per format. The first result is checked against
the generated source pixels; every subsequent result must preserve its original source hash,
frame and exact native premultiplied pixel digest. All 384 measured decodes and 144 warm-ups
remain in the prescribed work count. A failed visit is retained and aborts further visits;
there is no retry or input/profile substitution.

The file-call comparison includes file reading in both arms. The candidate adapter then calls
the public byte-array prototype, which makes a defensive owned copy. This additional copy is
part of the current candidate's actual cost; it is not silently excluded. A future owned-file
API could be separately designed/registered, but no such optimization is assumed here.

Decode latency and process-total managed allocation are measured around decoding, excluding
pixel validation and disposal; process wall time and macOS `/usr/bin/time -l` capture broader
process work/peak RSS. The first decode per format includes that codec's first-use/JIT cost,
not independent cold operating-system startup for each format. OS-process-start-to-Main
readiness, final managed heap/commit and loaded assemblies are separately recorded. RSS is
whole-process memory, **not native-only allocation**; no subtraction is used to invent a
native-retention attribution. No forced GC, concurrency/scheduling changes or product GC
settings are introduced.

Comparison method is fixed before collection: use the median of six per-process mean
latencies/allocations per arm, with full per-process ranges and three paired ABBA-block ratios.
A conservative exploratory resource screen requires candidate medians not to exceed baseline
for **any** format's latency/managed allocation and for process peak RSS (ratio≤1.00). Any
observed median increase fails that screen; no rounding/tolerance relaxation follows results.
A speed improvement is described as beyond the observed run spread only if its median ratio
is≤0.95 and the candidate's slowest process mean is below the baseline's fastest. Otherwise
report overlap/inconclusive timing. Six process observations do not establish universal
performance or remove host-load uncertainty.

Quality and resource-screen outcomes are distinct. Even a passing resource screen would not
adopt the candidate: the whole-format/security/RID and natural-capture requirements in
[the TIFF/QOI](permissive-imaging-qualification-2026-11-06.md) and
[PNM/TGA](permissive-additional-formats-2026-11-06.md) reports remain open. Source/reference
pixels, capture coordinates, project authorization and production dependencies are unchanged.

Operational limits are 45 seconds per owned process,720 seconds for the whole campaign,
15 seconds cleanup reserve, one stream, and a 21:56 UTC latest finish. Each child's stdout/stderr
is bounded to 2 MB. The driver defaults to pin verification only; explicit execution records
the coordinator's idle confirmation, preserves all 12 ledger rows and verifies owned process
group cleanup and input closure. Generated controls cover default-no-dispatch, exact order,
failed-visit/no-retry accounting, expired deadline, changed pins, malformed/duplicate metrics,
and actual sleeping-child termination. The initial sandbox probe and a Darwin zombie-group
inspection edge are retained; cleanup was corrected to reap its owned parent before probing
group absence, and all seven controls now pass natively. A permission-denied group is never
reported absent.

Evidence lives under `.artifacts/experiments/permissive-imaging-resource-v1/`; the reusable
harness and driver are in `tools/LeviathanText.Imaging.Compatibility/benchmarks/`. Registration
pins fixtures, source, runtime/build inputs and executable/native/managed binaries before
collection. All code is qualification tooling outside the production solution. No fitting,
provider/model invocation, accepted labels, commits or pushes occur in this scope.


## Measured outcome and limits

All 12 visits completed with 0 failed/0 unattempted,384 measured decodes and 144 warm-ups. Quality
and source/frame checks passed; all owned groups were absent and the 93 registered-file pins
matched at closure. Complete collection including visits/verification/cleanup took 16.51 seconds.
No visit was discarded, repeated or replaced. The current candidate stays unadopted.

| Common 2 MP profile | Baseline median ms | Candidate median ms | Latency ratio | Managed allocation ratio |
|---|---:|---:|---:|---:|
| TIFF |13.44|12.93|0.962|3.282|
| QOI |15.55|22.67|1.458|1.999|
| TGA |15.98|24.05|1.505|1.998|
| PPM |13.32|15.85|1.190|1.998|

Each cell is the median of six per-process means, not a pooled best iteration. TIFF's measured
range overlaps (baseline 13.09–14.13 ms, candidate 12.38–13.16 ms); its 3.77%median reduction
also misses the registered 5%criterion. No format meets the registered beyond-observed-spread
speed-improvement rule. The three other candidate profiles are slower in these observations.
Every format increases managed allocation, and whole-process peak RSS median rises from
119.38 MiB to 174.62 MiB (ratio 1.463). Known higher allocations are not dismissed as noise or
compensated by a different favorable metric. A license preference does not excuse these costs.

The candidate measurement processes did not load ImageSharp; the baseline processes did.
Median process-start-to-Main readiness was 16.62 ms baseline/18.54 ms candidate, and cold-first
codec observations, final managed heap/commit, per-process peak ranges and all three paired
ABBA-block ratios remain in `analysis-v1.json`. These descriptive startup/heap measurements do
not establish native allocation attribution or production package startup behavior.

A parallel agent reported 18 tiny generated authentication-wrapper controls around the timing
window's start. Exact overlap was not established. It made no SDK/model/provider calls, but
it is an additional possible source of short background CPU activity. All visits and their
observations are retained; this disclosure is not a reason to discard or retry measurements.
No production performance acceptance is claimed, irrespective of that qualification.

The resource costs identify concrete design work for a **new separately registered candidate**:
retain the byte-array ownership fix while adding a genuinely owned-file entry point that
avoids a redundant caller-array copy; qualify pooled TIFF raster lifetime/clearing and its
failure paths; and profile avoidable per-pixel divisions/normalization branches before changing
loops. Never recover speed by borrowing mutable caller buffers, dropping alpha/detail, or
skipping source hashing. A new candidate must preserve the public race fix and all frozen
positive/negative format outcomes, then pass a fresh quiet-window comparison; this failed
candidate/protocol is closed without tuning or rerunning it here.

`analysis-v1.json` binds the registration, full ledger and collection summary and records all
per-process means, ranges and ratios. `source-archive-v1.json` maps 62 source/input/app/managed/
osx-asset files to exact retained bytes before this report was updated. The 31 unexecuted
non-osx package assets remain hash-pinned only; they supply no platform execution evidence.
The frozen preregistration and pre-collection report remain available unchanged.


## Relationship to the existing migration branch

The earlier [adapter/fork prototype](permissive-imaging-adapter-prototype-2026-11-05.md)
and [fork adoption review](permissive-imaging-fork-adoption-review-2026-11-06.md) already
record the named PNM/Group3 corrections, broad functional matrices, raw16-bit/alpha/BigTIFF
work and metadata/band/validation routes. The [A21 archive comparison](tiff-a21-archive-resource-comparison-2026-11-06.md)
still records a6MP latency regression and unresolved migration gates. That is the existing
migration branch; it is not superseded by this separate, smaller reference implementation.

This report's source oracles independently reconfirm earlier known behavior. They are not
newly discovered project bugs, newly approved exceptions, or a replacement for the mature
fork's broader evidence. The resource numbers concern only today's standalone prototypes,
not A21/V17. Reuse these independent fixtures/oracles and ownership controls in the existing
qualification workflow; do not silently substitute a parallel adapter or relabel historical
source/binary results. Production remains unchanged and SEC-01 remains open.
