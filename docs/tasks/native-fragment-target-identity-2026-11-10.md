# Physical fragment target preservation

`ProjectService.AddFragment` selects the first object with the requested ID, then appends the new fragment to every matching object. It also reduces the selected object's surface IDs to a set, so a referenced surface can be ambiguous. Its missing-reference `FirstOrDefault` sentinel can confuse an explicitly default ID with no missing reference. These are write-side native integrity risks.

Use generated SQLite stores to reproduce duplicate target objects, duplicate referenced surfaces within/across objects, and a default requested surface. Preserve exact DB bytes and raw stored native JSON before/after each original attempt, including an unreadable native result if one occurs. Then require one addressed object and one occurrence of each referenced surface, and refuse explicit default/absent references before publication. Keep the existing duplicate-request-list deduplication, one-version publication, and unrelated evidence unchanged.

Limit production edits to the fragment write use case. No public route, forensic loading, backup admission, content normalization or broad graph cleanup change. Confirm ordinary grouping/crosswalk behavior, independently review the narrow diff and run the audited engineering gate.
