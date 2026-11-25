# UI-02 local preview format evidence

The authenticated capture display descriptor and image endpoints share `CaptureDisplayService`. Admission uses the bytes of a local snapshot and checks its recorded SHA-256 when available. The signature and Skia codec must identify PNG or JPEG, and the service requires a single static frame. It returns an ephemeral raw-frame PNG with EXIF rotation unapplied. Source limits are 16 MiB encoded, 16 million pixels and 12,000 pixels per dimension. Display limits are 2,048 pixels per edge, 4 million pixels and 16 MiB encoded. The service checks the format before allocating the source bitmap. TIFF and other signatures produce an actionable stage-contract error, which the API maps to HTTP 422. See [capture display service](../../src/LeviathanText.Application/CaptureDisplayService.cs), [controller](../../src/LeviathanText.Api/CaptureDisplayController.cs), and [API error mapping](../../src/LeviathanText.Api/Program.cs#L97).

| Generated input | Capture display evidence | Separate core codec evidence |
| --- | --- | --- |
| Static PNG | Actual HTTP descriptor and pinned PNG delivery passed. Application tests cover alpha and oversized compressed PNG refusal. | Existing core codec support. |
| Static JPEG | Actual HTTP descriptor and pinned PNG delivery passed. Independent HTTP tests cover asymmetric raw-frame fiducials across EXIF orientations. | Existing core codec support. |
| TIFF | The application refusal test uses a TIFF-like marker followed by invalid image bytes. A valid generated TIFF through both HTTP endpoints remains a distinct control. | Generated two-directory TIFF tests passed for first-frame pixels and encoded identity. The bounded result uses the ImageSharp fallback and may decode the full first frame before resizing. |
| Other local format | The signature gate refuses GIF and similar inputs. A valid generated GIF with a misleading filename remains a distinct HTTP control. | Codec behavior varies by format and entry point. |

The retained audited gate records 34 passing CaptureDisplay application rows, 83 passing CaptureDisplay API rows and two passing generated multi-frame TIFF imaging rows. The counts come from the Application, API and Imaging TRX files in `.artifacts/engineering-2026-11-10-version-affinity-final/`.

The unadopted fork6 comparison covered two generated tiled RGB DEFLATE inputs with 12 visits and 72 measured calls. Its reference arms were earlier forks. Fork7 dictionary qualification covered 342 scoped rows. Its whole-path follow-up stopped after 14 closed slots with one partial failed slot and 208 unattempted. These scopes leave production-comparator, deployment-runtime and route-specific bounded decode evidence open. See [fork6 actual](tiff-fork6-matched-resource-actual-2026-11-10.md), [fork7 dictionary](tiff-fork7-dictionary-actual-independent-2026-11-10.md), and [fork7 whole-path failure](tiff-fork7-wholepath-v2-actual-failure-independent-2026-11-10.md).

The smallest useful follow-up is one HTTP theory with a tiny valid two-directory TIFF and a tiny valid GIF, each saved with a PNG or JPEG suffix and registered with correct dimensions and SHA-256. Exercise the authorized descriptor and image endpoints for each input. Supply a syntactically valid quoted `If-Match` to reach the image format gate. Assert the explicit HTTP 422 format refusal on both endpoints, no PNG response or derivative identity, and unchanged native bytes, version and source hash. Reuse the existing PNG/JPEG HTTP positives and generated TIFF imaging test. This would qualify the existing refusal contract independently of dependency selection.

A positive TIFF preview would need evidence for the chosen codec on the deployment runtimes, including raw orientation and first-frame policy, exact dimensions and source identity, alpha and representative pixels, bounded decode allocations and work, cancellation, and safe refusal with no full-frame fallback. The descriptor/image authorization and stale-identity checks would remain part of that route qualification. This assessment used source and retained reports only.

The proposed refusal test is now implemented. A generated valid two-directory
TIFF and single-frame GIF had correct dimensions and registered SHA-256 values
under misleading PNG/JPEG suffixes. Both descriptor and image routes returned
the exact format refusal with HTTP 422, no ETag or derivative, and unchanged
source bytes, native payload, version and non-store files. All 85 focused
CaptureDisplay API cases and the 2,922-pass audited gate passed. This verifies
the existing refusal boundary; no TIFF preview was enabled.
