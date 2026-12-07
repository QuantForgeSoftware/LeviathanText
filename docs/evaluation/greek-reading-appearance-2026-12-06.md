# Greek reading appearance, December 6, 2026

Open **Reading appearance** in the line editor to choose a text size from 100% to 200% and a local serif, sans-serif or monospace typeface. The choice adjusts the diplomatic reading, marked reading and raw OCR in the current editor. Readers can use the same controls. The choices follow adjacent lines in the open editor and return to the default on a fresh page or session.

| Original source and access | Text size | Actual font used by Chrome | Reading size before and after |
| --- | ---: | --- | ---: |
| Vaticanus 1352, editor | 175% | Georgia and Times New Roman fallback | 20.8 → 36.4 px |
| Sinaiticus 256r, editor | 125% | Helvetica Neue | 20.8 → 26.0 px |
| Sinaiticus 256r, reader | 200% | Menlo | 20.8 → 41.6 px |

All three adjustments retained the same input element, text selection and exact crop bytes. Tab moved from the read-only diplomatic field to the appearance controls, and Shift+Tab moved back. In the disposable editor cases, Control+Z undid the generated edit and Control+S saved it explicitly. The mounted run wrote two deliberate revisions and zero additional project writes. An independent API reopen verified both revisions, their parents and the original geometry. The production build and all 1,438 Chrome checks passed, with zero external requests, new OCR or Neon spend. These controls use device fonts and editor-only choices. User, project and document font inheritance remains outside this implementation. [Counts and verification hashes](greek-reading-appearance-2026-12-06-counts.json) · [Line editor regressions](../../web/src/app/line-editor.spec.ts)
