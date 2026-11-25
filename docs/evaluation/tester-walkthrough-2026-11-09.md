# First-time tester walkthrough and presentation — November 9, 2026

The owner requested a walkthrough using the page's own instructions, repairs to confusing/broken steps, and a better visual design. The updated static page is live in the disposable tester environment. No training, recognition or live-provider calls ran.

## Findings and repairs

| Finding | Change / evidence |
| --- | --- |
| Empty collection instructed the tester to open a nonexistent surface | Conditional empty-state guidance explains choosing another collection or obtaining page/layout imports; CSV text import is explicitly for existing lines. Verified before/after on the user's existing empty collection without adding/deleting data there. |
| Annotation shortcuts used stale cursor position | Mouse/keyboard/selection movement now updates Unicode scalar caret without changing text, undo or journal. Pre-fix DOM tests submitted0–1 instead of2–3. Seven focused regressions pass; live test moved before sigma at position6 and created exactly[6,7), then retracted it. |
| Unclear button silently did nothing at end of text | Disabled at end; point gap/boundary operations still support valid endpoints. |
| Keyboard line selectors did not activate | Enter/Space invoke the same guarded selection path as clicking. Regression controls preserve a dirty line against navigation. Actual Enter selection verified. |
| Save/review/annotation state was unexplained | Conservative loaded-revision/saving/unsaved feedback, shortcut and scalar-range examples, and a reviewer-role explanation. No claim that matching loaded text proves all workflows saved. |
| Creation failure could appear as a created collection ID | Separate error signal explains unconfirmed creation and checking before retry. Regression verifies no false success text. |
| Search returned several versions of the same line without explanation | Guidance states that search includes revision history; each result identifies its revision and opens the current line. Empty-query Search is disabled with an adjacent instruction. |
| Image checksum warning looked like a failed load | Successful delivery explicitly says Image loaded while preserving the unverified recorded-checksum warning. No checksum assurance was invented. |
| Empty page/model state was a dead end | Guidance distinguishes missing line layout from optional recognition and explains editing remains possible without a model. |
| Export status claimed a completed download | Status now says export ready and directs users to browser downloads; file delivery/location is not asserted without evidence. |
| Help fragments could resolve against /ui/ and drop the open query | Normal help clicks scroll directly without native navigation. Actual Jobs link preserves the project/surface URL; regression covers prevented navigation. |
| Plain/default styling and narrow overflow | Slate/teal palette, readable typography, white cards, clearer controls/focus/disabled states and wrapping/stacking. File input and rendering table overflow were reproduced at390px and contained; final document scrollWidth375 at viewport390. |

## Actual browser path

The independent tab started with the existing disposable annotator account already confirmed. Sign-in instructions were inspected; this pass did not reset credentials/browser storage to repeat first sign-in. The tester followed the page to the existing empty collection, back to the supplied sample, through surface and keyboard line selection, visible text editing, saving, cursor annotation, retraction, saved-text search and TEI export preparation. No external manual was used to choose those actions.

The generated sample's third L1 line was deliberately corrected from the earlier preflight suffix back to the visible image text `ΛΟΓΟΣ ϹΩΜΑ`. This creates a new revision and preserves its history. The test annotation at[6,7) was retracted, preserving the ledger. The existing other collection and user data were not reset. Search's three historical hits led to the explicit revision-history explanation.

The TEI button reports export ready, and a response reached the browser. A completed downloaded artifact/destination was **not independently verified**; no blocking download-event wait was used. The page now honestly tells the tester where to look instead of claiming completion.

Actual image/line overlay alignment and Fit page were inspected at desktop width. No source geometry edits were submitted. Narrow layout was checked at390×844; the temporary viewport was reset. A normal help click preserved the open project and surface. The verification tab was closed, leaving the user's tab and drafts untouched.

## Verification and rollout

- Final **701/701 frontend tests pass**, including13 added cases relative to the prior688 baseline. Production build succeeds within the unchanged500000byte initial-asset warning threshold; exact bytes are in the final receipt.
- Independent reviews checked access/hidden/inert behavior, keyboard/caret guards, empty states, wording and styling. Image/SVG/canvas sizing and transforms remain component-owned.
- Initial old search test required change detection after typing before clicking a newly enabled button. An AOT build then caught a private signal referenced by new status markup; it was made protected without changing behavior. Failures and intermediate passes are retained; final acceptance uses v7 logs/receipts.
- Static assets were versioned, published before an atomic index replacement and old assets retained. Final rollback tree: `environment/web-before-walkthrough-v2/`; current version: `environment/web-walkthrough-v2/`. No API/worker restart, store reset, package upgrade or backend change.
- Read-only API follow-up confirms the exact saved revision, annotation range/retraction, preserved history and empty model/provider lists. No broad backend suite was rerun for these frontend changes.

Evidence root: `.artifacts/tester-walkthrough-2026-11-09/`. Relevant files: `verification.json`, `deployment-v2.json`, `source-manifest.json`, `tests-v7.log/json`, `build-v7.log/json`, `caret/before-v2.log`, `caret/after-v2.log`, before/after empty-state snapshots, `desktop.png`, `narrow.png`, `image-alignment.png` and `final-ax.txt`.

Save/resolve current text, forms and geometry before refreshing an old page. Keep uncertain writes open; use a new tab to inspect the new design when reloading would be unsafe. No scholarly adjudication, training, model promotion, commit or push occurred.
