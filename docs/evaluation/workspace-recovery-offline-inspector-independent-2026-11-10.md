# Independent review of the offline recovery inspector

All nine pure tests passed. Read-only replay also accepted both retained Firefox downloads, with two and three records respectively. Their SHA-256 values match the browser receipts. Both reports keep replay authorization false. [Actual browser evidence](workspace-recovery-download-browser-2026-11-10.md)

The inspector follows the 16 MiB packet, 2 MiB raw record, 4 MiB aggregate and 512 record limits. It checks depth and node limits, exact scope/key relations and lineage structure. Its raw hash preserves the UTF-16 units without displaying draft or component payloads. The packet byte limit bounds file input. Count and node limits are applied after JSON parsing and do not by themselves bound peak parser memory. The current regular-file open uses POSIX flags, so Windows support would need a separate check.

The store validates parsed records but exports the original stored JSON string. The inspector is stricter than that path for some valid-shape legacy raw records.

- JavaScript accepts duplicate inner JSON keys using the last value. The inspector rejects them. Keeping that refusal is reasonable for offline inspection, with the narrower accepted subset documented.
- A legacy raw scope field containing an escaped high surrogate followed by a literal low surrogate has the same UTF-16 units as the outer emoji scope in JavaScript. Python's nested JSON parser keeps the units separate in this mixed representation. An in-memory Node-to-Python test confirmed JavaScript scope equality and inspector refusal as `snapshot-schema-or-scope`. Scope equality can compare UTF-16LE units, preserving the original raw hash and text. Any emulation of JavaScript string serialization or TextEncoder should handle paired units before replacing or escaping unpaired units.
- A negative integer token with 309 digits, such as the decimal spelling of `-10^308`, parses to a finite JavaScript number. The inspector counts the minus sign in its 309-character limit and refuses it. Fresh JavaScript serialization uses exponent notation. The difference concerns retained noncanonical raw history.
- Python's dot in the forbidden-property regex matches CR, U+2028 and U+2029, where JavaScript dot without the dotAll flag does not. A key with U+2028 between `api` and `key` demonstrates the stricter offline refusal. Retaining a stricter property filter can be documented as such.

These results leave the two actual Firefox packets accepted. The script can continue as a conservative file-structure inspector. The narrower acceptance rule matters for operator interpretation of a refusal. Browser ownership, authenticity, current authorization, and recovery or replay decisions require their separate evidence.
