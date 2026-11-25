# Mounted editor after a lost annotation response

The sealed macOS arm64 checkpoint 3 API and UI passed a fresh generated
headless Chrome 157.0.8103.50 run. The browser used an isolated profile,
one registered loopback origin, a generated key provisioned before app
startup, and a direct link to the exact project, surface and line. This
qualified the mounted form behavior, rather than manual sign-in.

Ten browser checks passed. The editor retained an unsent annotation
form while an L1 edit was acknowledged and correctly marked that form
as stale. The browser discarded the unsent stale form, re-entered it
against the saved revision, and sent exactly one annotation request.
The local API returned HTTP 200. The harness used the
[Chrome DevTools Fetch domain](https://chromedevtools.github.io/devtools-protocol/tot/Fetch/)
to drop that response before the app received it. The editor displayed
the unknown-outcome state, kept the exact fields mounted, disabled Add
and Discard, and refused the next-line action. No second annotation
POST, empty-neighbor read, or outsider page request was observed.

The [independent native replay](checkpoint3-mounted-browser-native-independent-2026-11-11.md)
confirmed exactly one new L1 revision and one annotation anchored to
it. The unrelated graph, empty neighbor, original PAGE and PNG stayed
exact. All five workload children exited zero. A separate host check
found none of the seven recorded PIDs, the owned group or any process
using the generated profile. Actual owner exit was zero. The terminal
SHA-256 is `c48ec1daf99ede31e05a8c17c11168337649ada95534ca7128cb1c2177c3449e`.

The earlier isolated attempt reached the packaged UI but stopped in
selection with zero revision or annotation requests. Its database
remained at version 2 and its profile and group were gone. The new
registration changed fixture startup and split selection observations;
it did not reuse the failed profile or database. Both are retained in
`.artifacts/experiments/checkpoint3-mounted-browser-source-2026-11-11*`.

This proves one generated browser and API interaction. The earlier
[actual socket disconnect](editor-forms-api-only-commit-drop-2026-11-10.md)
remains separate. Browser account switching, authoritative receipt
resolution, arbitrary host teardown and tester acceptance remain open.
