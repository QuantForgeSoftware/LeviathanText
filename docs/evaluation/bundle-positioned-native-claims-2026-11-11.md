# Positioned bundle omission claims and native inventories

The offline inspector now checks that each omitted format's line and region references are backed by the selected native surface. It counts each claimed ID within that format and refuses claims exceeding the native occurrence count. This preserves repeated line IDs across formats and legitimate repeated region IDs with matching native occurrences. The prior unique surface and primary capture/frame binding still applies. No report fields or omission formats changed.

The baseline accepted all six generated contradictions, covering absent and wrong-surface line and region IDs and excess repetitions of each type. A compatible fixture with repeated region IDs in native rows and one line repeated across formats passed before and after. The candidate passed all 17 focused methods, including ordinary and native-rescue controls.

Read-only inspection of the same retained actual bundle verified trusted SHA-256 `ede74acfc0689f136afd175d455f31cbcfd6db6191feeca5ae010ac9f4cbbd41`. The 23-member report remained byte-identical to the previous report, with one positioned sidecar and three omitted format members. The input hash was unchanged. Logs and the receipt are under `.artifacts/experiments/bundle-positioned-native-claims-2026-11-11/`.

The check establishes native identity and occurrence agreement only. Geometry and the decision to omit each format remain outside this structural inspection. No export was rerun.

All 297 tests in the full documented Python suite passed;
`.artifacts/engineering-scripts-2026-11-11-v11/python-full.log` retains
the result.
