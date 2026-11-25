# Review uses the declared current diplomatic revision — November 11, 2026

The packet uses the exact current L1 pointer, even when a newer
historical branch exists. If the pointer is missing, ambiguous, or
belongs to another line or layer, the packet leaves the current
reading and correction field blank. It keeps the local crop and
independent L2 reference. Review summaries exclude invalid current
bindings, retain valid sibling results, and leave historical decisions
and native evidence unchanged.

The generated baseline failed nine of twelve controls: packet rows
used timestamp history, summary rows counted wrong-scope and wrong-layer
readings, and a duplicate target could throw. The candidate passed 121
focused review, training export, and bundle tests. The integrated gate
passed 3,313 with 18 intended exclusions and zero warnings or errors.

Local receipts: `.artifacts/review-current-l1-binding-2026-11-11/`
and `.artifacts/engineering-2026-11-11-review-current-l1-final/`.
