# Read-only diagnostics for null annotation containers

The native integrity audit now reports explicit null annotation lists and null entries. It continues checking available annotations and their revision ranges, expansion links and retraction references. An explicit null list leaves retraction target presence undetermined. A present empty list or an omitted list that defaults to empty still reports a known missing retraction target.

The generated NativeJson baseline crashed in all four explicit-null cases, with three null reference errors and one null source argument error. Both compatibility cases passed. The candidate passed all six controls within the 37-test focused Release integrity suite. The fixtures compared exact native serialization before and after auditing, and the mixed-entry cases retained valid sibling range, anchor and expansion findings. The suite ran with fitting, corpus, locked data and live providers disabled.

Baseline source, logs and pins are in `.artifacts/annotation-audit-container-2026-11-10/`.
