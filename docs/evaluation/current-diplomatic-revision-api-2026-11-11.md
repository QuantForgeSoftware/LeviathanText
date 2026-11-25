# Current diplomatic revision on the line API — November 11, 2026

The line API now serves the declared current L1 text and revision ID.
The chronological L1 and all-layer histories remain separate. When
no pointer is declared, the text and ID are both explicitly null,
including when older history exists. Invalid pointers refuse with a
typed HTTP 422 and do not return a reading.

Seven generated HTTP cases failed on the baseline. A valid earlier
pointer and a missing pointer both showed the later historical text;
five invalid pointers returned HTTP 200 and reading text. The fixed
52-test API gate checked the exact JSON field, order, typed refusals,
and byte-identical generated SQLite/native evidence. The full backend
gate passed 3,320 tests with 18 intended exclusions and no warnings
or errors. No models, production data, or providers ran.

The [web changes](current-diplomatic-revision-web-2026-11-11.md) use
the exact ID for display, draft ancestry, mutation parents, and
annotation boundaries. Its full ChromeHeadless gate passed 909 tests,
and the production build succeeded.

Local receipts: `.artifacts/api-line-current-l1-binding-2026-11-11/`
and `.artifacts/engineering-2026-11-11-api-line-current-l1-final/`.
