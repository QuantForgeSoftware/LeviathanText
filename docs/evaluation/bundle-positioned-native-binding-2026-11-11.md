# Positioned bundle omissions and native capture identity

The offline inspector now checks each positioned omission sidecar against the retained native project. A sidecar must match one native surface and that surface's first capture ID and frame ID. This follows the bundle exporter's primary-capture selection. The output still reports omission counts and file digests without printing the sidecar's capture, frame, line or region IDs. The native binding check runs only when positioned sidecars are present.

The pre-change inspector accepted all five new generated contradictions, covering a wrong capture, a wrong frame, an exact secondary capture/frame pair, a missing native surface and an ambiguous native surface. The corrected focused suite passed all 15 test methods. Its ordinary and native-rescue cases remained covered. The generated positive includes a valid derivative frame on the first capture and a distinct secondary capture.

A read-only inspection of the retained actual 208,021-byte generated bundle matched the trusted SHA-256 `ede74acfc0689f136afd175d455f31cbcfd6db6191feeca5ae010ac9f4cbbd41`, 23 archive members, one sidecar and three omitted positioned members. The archive hash was identical before and after. No export was rerun. Focused logs and the inspector receipt are retained under `.artifacts/experiments/bundle-positioned-native-binding-2026-11-11/`.

The added check establishes exact sidecar identity agreement with the included native document. It does not validate geometry, certify the omission decision, authenticate the archive independently of its supplied digest, or authorize import.

The full documented Python suite passed all 295 tests. Its log is
`.artifacts/engineering-scripts-2026-11-11-v10/python-full.log`.
