# Mounted evidence for an unconfirmed reading order request

The geometry editor now offers a read-only details view for an unconfirmed region reading-order request. It retains the submitted capture-local order, the full expected surface order, and the original capture and source frame. Later edits to the working order leave that captured evidence intact.

The view requires current access under the exact original account, workspace namespace, project and surface. A forced scope change or suspension conceals it. A known route refusal does not open the unknown-outcome view. The request remains mounted evidence, and opening the view makes no network request. Existing save, retry and discard guards continue to apply.

Three focused component specs cover exact subset and full-order preservation after later local edits, concealment for another owner or surface, suspension and same-owner return, and a known 409 refusal. The integrated headless suite passed all 876 tests, and the production build passed. A real browser acceptance run remains separate.
