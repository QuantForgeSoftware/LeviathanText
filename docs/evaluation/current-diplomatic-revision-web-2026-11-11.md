# Current diplomatic revision in the web editor

The line payload can now name the current L1 revision independently of chronological history. The editor uses the same selection for the initial draft base, current annotation and write parent, retained pending proposal, and fresh reconciliation. DualPane uses the named L1 anchor for boundary display. Audit ordering and L2 selection remain unchanged.

A supplied ID must uniquely match a history entry with the same text as the diplomatic reading. Explicit null is accepted with null diplomatic text even when audit rows exist. Omission retains compatibility with an older server that supplies only the reading and chronological history.

Contradictory current-reading evidence blocks editing and mutation. On a bad refresh, the editor keeps its admitted draft text, ancestor and unsettled evidence. An acknowledged save can reload its metadata without submitting the write again. Quarantined proposal state keeps its previously admitted revision and remains blocked. DualPane shows an unavailable L1 placeholder while its independently loaded L2 stays available.

The same final 12 generated browser tests failed against the preserved pre-change sources and passed on the candidate. The focused Chrome Headless 157 candidate run also passed 82 neighboring DualPane, recovery fence and manual outcome cases, for 94 total. Tests used local Angular API doubles. Backend response serialization and the complete integrated gate are separate evidence.

Receipts and exact fixture bytes are under `.artifacts/experiments/current-diplomatic-read-audit-2026-11-11/`. The final baseline log SHA-256 is `1e48527c1655ab1d58bf2269181a3657e344c77636bf64701803cd95505b7656`. The final candidate log SHA-256 is `203d94ba122de08183c91ac75b4d1e0b83bf05feb3227919e42f92d3a857933b`. An earlier candidate run caught a generated selector that picked the plain reading paragraph instead of the distinct boundary paragraph. That receipt remains alongside the final runs.

The full frontend gate passed **909** ChromeHeadless tests. The
production build completed with a 495.76 kB initial bundle. Receipts:
`.artifacts/engineering-web-2026-11-11-current-l1/`.
