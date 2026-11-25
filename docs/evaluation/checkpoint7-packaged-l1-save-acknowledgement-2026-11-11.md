# Checkpoint 7 mounted L1 Save with a wrong-surface acknowledgement

The sealed macOS arm64 checkpoint 7 package passed this generated
browser and API check. The real editor displayed the earlier declared
current L1 revision A while retaining the later chronological sibling B
in the history. Save sent one request with the exact submitted text and
A as parent. The local fixture adapter captured the genuine HTTP 200 and
changed only the surface ID delivered to the browser.

The editor preserved the exact submitted draft, the original text and
parent, and one unknown-outcome journal entry under the generated account.
A next-line click stayed on the edited line. The browser made no metadata
refresh or repeated write after the malformed acknowledgement. Read-only
replay of the closed generated SQLite store confirmed version 2→3, a single
new revision `rev-f2a980131569` from A, and the exact preserved B and
remaining native state.

The package manifest covered 1,045 payload files. The actual observer
exited zero in tool session `33956`, chunk `90d3f9`. The detached replay
verified the mounted static asset bytes, all five child receipts, and 26
public evidence files. Its filtered census found zero matches for the
seven retained PIDs and groups 65388 and 65389. The first read-only replay
attempt was denied permission to launch the census tool in the sandbox.
The identical replay completed with census access, using the original
browser and API evidence.

| Evidence | SHA-256 |
| --- | --- |
| C7 package manifest | `edeeabfe51928223591279e550eefca385753079a97216897a6ebc85055c1a56` |
| Exact probe registration | `feb208b8e06547ccaeb02a41fcdf4980bd15446cd2390a434080a962ef0d6083` |
| Browser receipt | `6fcb36cfca2d6e15dc7a20d5f004d0720f2450f06a9da16a5054a2fbc172c512` |
| Terminal receipt | `0e500cd21e1511c669ebc73a75afa902be0badeee0023df7e4ecd8df2b97afea` |
| Closed SQLite file | `c893f8c94882b6ffe5c44780791a3269a32a8ab8b4fdcec71bc51c759687ca34` |
| Detached replay | `d5a81b6c96ef4ff77460d1b79f986a3707f7ce261d15ea512272ba4923f4f879` |

Evidence is retained under
`.artifacts/experiments/checkpoint7-packaged-l1-save-ack-source-2026-11-11/`.
This one generated response substitution demonstrates the editor's
unknown-outcome handling. It grants no replay permission and establishes
no general reconciliation rule for an ambiguous response.
