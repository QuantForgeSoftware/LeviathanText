# Bind line crops to the registered pixel frame

The line crop endpoint applied line geometry to the surface's first capture regardless of the line's frame. A surface could therefore return a valid PNG from the wrong image. The browser requests the crop by line ID and uses its own capture preview only for presentation. A matching preview link could be absent while the wrong excerpt still appeared.

The endpoint now selects the unique capture on the line's surface whose `Frame.ImageRef` matches the line's declared frame. A directly available secondary capture can supply its own capture or derivative pixels. Missing, unplaced, foreign or ambiguous frames refuse before image resolution. The native placement converter represents legacy `col-` and `null` as explicit absence, and the coordinate contract requires a declared frame for geometry. The endpoint uses no implicit primary fallback or inferred transform. Local checksum admission and decoded dimensions are checked against the selected frame. Existing remote resolution remains available for an exact primary match. A remote secondary capture refuses before any HTTP request or cache publication.

The generated HTTP fixture uses red primary and lime secondary PNGs of the same size and a polygon that fits both. The baseline passed the primary control, returned red pixels for both valid secondary frame cases, and returned HTTP 200 for seven cases requiring refusal. The candidate passed all ten cases. Each case verifies the native project snapshot, both source files, no remote handler call and no cache directory. The focused Release build reported zero warnings or errors. Retained TRX SHA-256 digests are `bee6bcba485c9a864395d7e466650669a881cb264abd0f54841193bd7d746b1c` for the baseline and `d76be083bce9a1768fa9691935163bbd9e65ebc633fb245239969ff87eb72773` for the candidate. Receipts are under `.artifacts/experiments/line-crop-frame-source-2026-11-11/`.

The integrated engineering gate passed **3,216 tests**, with 18
intentionally excluded and zero build warnings or errors. Results:
`.artifacts/engineering-2026-11-11-line-crop-frame-final/`.
