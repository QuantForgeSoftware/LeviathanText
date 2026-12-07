# Custom Greek composition, December 6, 2026

In the line editor, open **Greek characters**, then **Manage custom Greek mappings**. Set a short key and the Greek text it should insert. Choose its tile, or enter the key in **Custom mapping key** and press Enter. The existing editor inserts the exact text at the diplomatic reading's selection. It keeps its normal Undo and **Save revision** actions.

**Download Greek preset** saves a version 1 UTF-8 JSON file. **Load Greek preset** replaces the active editor's mappings from a local file. Each preset accepts up to 24 distinct keys and up to 24 Unicode scalars of Greek text, marks or punctuation per mapping. The browser limits the file to 16 KiB. Mappings follow adjacent lines within the open editor and leave with that editor. The file transfers them between editors and sessions.

| Mounted control on the original images | Result |
| --- | ---: |
| Vaticanus 1352 and Sinaiticus 256r source crops loaded | 2 |
| Mappings configured through keyboard actions | 2 |
| Exact physical preset download and local reimport | 1 each |
| Unsupported preset refused with the admitted mappings preserved | 1 |
| Enter in the key field and native tile activation | 3 insertions |
| Existing Undo and neighboring-line navigation | 1 Undo and 2 moves |
| Explicit L1 saves confirmed after an independent API restart | 2 |
| Extra project writes | 0 |

The deposited readings were generated test edits in disposable copies of both manuscripts. The two saves preserved their previous readings, image bytes, region and line geometry, and all other lines. A reader re-opened a saved line with the custom palette concealed. Modified Enter stayed available to the browser. All 1,435 Chrome checks passed. The mounted run used zero new recognition calls, hosted requests or Neon spend. The scope covers custom composition and preset exchange. Font inheritance and comparative reader timing remain unmeasured. [Counts and verification hashes](greek-palette-2026-12-06-counts.json) · [Browser controls](../../web/src/app/greek-character-palette.spec.ts)
