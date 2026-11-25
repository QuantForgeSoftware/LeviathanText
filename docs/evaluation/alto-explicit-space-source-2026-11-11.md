# ALTO explicit whitespace import proposal

The isolated packet is under `.artifacts/experiments/alto-explicit-space-source-2026-11-11/`. The proposal concatenates direct ALTO String CONTENT and one U+0020 for each direct SP in XML order. Existing CONTENT whitespace is preserved. Consecutive, leading and trailing SP remain explicit spaces. A line containing no SP keeps its existing concatenation behavior. SP widths have no effect on the number of characters.

Each mapped SP retains a loss entry explaining the text mapping and omitted geometry and attributes. HYP and other unsupported children follow the existing omission and reporting path. Nested and foreign-namespace SP do not contribute text. Source XML attachments follow the existing import path and remain the record of the original declarations.

The primary Library of Congress ALTO layout reference identifies SP as whitespace. The one-space mapping is the local bounded import policy. This bounded mapping does not infer absent spacing or expand hyphenation. [Library of Congress ALTO layout description](https://www.loc.gov/standards/alto/techcenter/layout.html)

Eight prospective C# cases cover Unicode, multiple/leading/trailing SP, no-SP concatenation, existing CONTENT whitespace, a space-only line, unsupported HYP and empty text. The source-only freeze is preserved. The eight new cases produced six baseline failures and two passes. After integration all eight passed. Both focused Release builds completed with zero warnings and errors; receipts are retained in the packet's baseline-tests and candidate-tests directories. The complete integrated gate remains root-owned. No format-completeness claim follows.
