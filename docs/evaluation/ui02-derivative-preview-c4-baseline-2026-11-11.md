# Existing derivative-backed capture preview on checkpoint 4

The actual sealed checkpoint 4 CLI and API ran once on a fresh generated store. Two CLI calls created and imported the local PAGE fixture. An owned seed update registered a separate 16 × 16 red PNG capture with a derivative frame and assigned one line and region to that frame. The original capture retained a different frame and named an unavailable TIFF path. The test sent eight HTTP requests only to the owned loopback API.

| Request | Result |
| --- | --- |
| Derivative-backed capture descriptor | 200 with exact capture/frame, verified SHA-256, raw dimensions and ETag |
| Matching image request | 200 with the descriptor's output digest and 256 independently checked red pixels |
| Original capture descriptor | 404 input missing |
| Capture with wrong SHA-256 | 422 checksum mismatch |
| Capture with wrong recorded dimensions | 422 frame unregistered |
| Derivative entity ID as capture route ID | 400 |
| Original-frame line geometry through derivative-backed capture | 422 frame unregistered, with unchanged project bytes and version |
| Exact derivative-frame line geometry using the same loaded geometry | 200, one exact-frame audit event and project version 2 → 3 |

Independent read-only replay matched all body hashes and process receipts. The final SQLite row has one new geometry event with the exact capture, frame and display derivative identity. All remaining native values were equal to the seed, and the generated source files were preserved. The successful tool exit was chunk `a8c350`, and the corrected independent read-only verifier was chunk `58983f`. Its first attempt looked for the wrong geometry-event field, `targetId`; the persisted field is `lineId`. The verifier reran only read-only checks, with no repeated product request. All three exact children exited zero and were reaped, and the independent bounded census found no matching groups or known PIDs. Terminal SHA-256 is `88f962b13f6ecf38cf6d0806a27104ecf0d4e238b633c34fbb73627564e1ca1b`.

This demonstrates explicit access to a capture backed by its own derivative pixel frame, and refusal to edit a line bound to the original frame through that capture. It does not transfer geometry between frames or establish TIFF decoder compatibility. The unavailable original path proves the selected derivative does not require a readable original. The separate retained checkpoint 4 API cases cover typed refusal of actual generated TIFF and GIF bytes. No codec policy, product code or packages changed.
