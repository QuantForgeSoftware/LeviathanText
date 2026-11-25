# Current diplomatic revision in the packaged checkpoint 4 editor

One generated edit passed on the sealed macOS arm64 checkpoint 4 API and
production UI in private headless Chrome 157.0.8103.50. The fixture had
two L1 siblings sharing the same generated predecessor. The earlier
sibling A was declared current and later sibling B remained in
chronological history. The first real line GET returned both the A
identity and text, and the mounted editor showed A.

One Save sent one real revision POST naming A as its parent. The client
requested merge support and the API returned HTTP 200 with
`merged:false` and fresh revision C. The normal post-save GET and
mounted editor both showed C. Detached replay matched the exact bodies
of both HTTP 200 line reads and the revision POST request and response.
All four observed production assets matched the sealed manifest bytes.

The closed generated SQLite store passed `quick_check` with no
sidecars. The project advanced from version 2 to 3. The retained native
record identifies A as `rev-pg-l-526b8b45`, B as
`rev-checkpoint4-later`, and C as `rev-b3130b12da99`. The detached
verifier reconstructed the full native result by appending C with
parent A and changing the one current pointer. It matched the rest of
the native envelope exactly, including B and its parent and timestamp,
the untouched line, and the imported source attachment and capture.

The actual tool session 91219 exited zero, chunk `5ee0cb`. The
detached observer recorded owner exit zero and the held owner recorded
all five children reaped with exit zero. A separate filtered host
census found none of the seven retained PIDs or two groups. The
initial detached census lacked process-list permission. Its
permission-enabled replay passed without repeating the browser run.
The independent receipt binds 26 public files. Private browser and
credential files were excluded.

- Package archive SHA-256 `400fad86ca7b393298f8ee64c64e88bed72516c503869078ca90a14874b8a6a8`.
- Package manifest SHA-256 `d118d5ecc5b44a657986f7920d46d8d235744c3749d43cdc4f162f6b7eb55a66`.
- Terminal SHA-256 `1dc4f31c2390c45268c2ef768caa01a7902e64749973a0be049cfef13fd61e03`.
- Independent actual receipt SHA-256 `5868ba6f0d506cf059fa7dae9431d359c388ba688c5c7f9d29f89621e639fcde`.

Receipts and the detached verifier are under
`.artifacts/experiments/checkpoint4-current-l1-browser-design-source-2026-11-11-v2/`.
This was a single positive generated ancestry check. Invalid current
pointer refusal, response-loss recovery, multi-user concurrency and
tester-machine acceptance have separate evidence requirements.
