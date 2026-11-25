# Source-only A20/A22 old-JPEG composition plan

A20's managed preopen old-JPEG disposition is still a separate source-only proposal. A22 is the measured A21 source plus the isolated RGBA workspace experiment; it does not contain A20. Neither policy is production-adopted. This plan introduces no source change, build, decoder call, fixture decode or new compatibility claim.

## Safe mechanical composition

Apply the existing A20 **deltas** to a fresh version of A22, never copy A20's entire `SafeTiffDecoder.cs`: A20 was based on A19 and a whole-file copy would erase A22's workspace guards. Retain A21's validation optimization and A22's exact typed budget propagation independently. The proposed additional edits are confined to `FallbackRasterDecoder.Header` flags and `SafeTiffDecoder`'s bounded first-IFD classification/managed preopen checks. Pin cumulative source and exact binary closure before any test.

The existing A20 source classifies raw Compression6 and the enabled vendor raw7-plus-legacy-tag layout before each of the three managed `Tiff.ClientOpen` calls (Decode, Band and snapshot traversal). The flag uses the first IFD only. It does not chase JPEG streams, subsequent directories or SubIFDs, and metadata-only dimensions remain distinct from pixel-route deferral. Noninteger storage, zero/over64 element count or conflicting per-sample values receive the separate unqualified-compression disposition. Scalar0/unknown integer codec values retain their earlier behavior unless the old-JPEG normalization rule applies; do not turn this into an unregistered global whitelist.

## Remaining native-first boundary

The public ImageDecoder still tries Skia before managed fallback. Therefore this composition can establish **managed** preopen deferral only; it cannot promise no native OJPEG header parse, no nested-frame allocation or global public refusal on every RID. Metadata-only native parsing is also outside that managed promise. A public preflight before every native codec construction would require separate root-approved admission semantics and compatibility measurement, because it would impose the bounded TIFF parser's metadata/segment policies on formerly native-admitted inputs. Do not silently include that broader change.

## Safe prospective qualification

1. Root approves a distinct managed-only policy experiment with explicit native-first limitation; preserve A20, A22, original post-open insufficient draft and all prior outcomes.
2. Freeze pure first-IFD classification cases for II/MM, Classic/BigTIFF, raw6, raw7 with each legacy marker, ordinary JPEG7 plus tables347, unsigned/signed/IFD integer storage, element-count/per-sample forms and malformed metadata. Source-byte oracles distinguish dimension-readability and pixel disposition. A header-shaped fixture is not a valid-old-JPEG image oracle.
3. Exercise the bounded classification path without calling a vendor/native JPEG parser. For managed guard ordering, use a candidate-only per-call opener sentinel or equivalent independently reviewed seam so a failed assertion cannot accidentally enter the old IJG decoder. No process-global hook, oversized JPEG frame or huge allocation. Keep error reason and exact source bytes separately verified.
4. Before public compatibility/adoption claims, obtain independently licensed **valid small OJPEG** inputs and baseline accepted/refused decisions. The current qualified matrix intentionally covers JPEG7, not valid Compression6; that gap is still real. A typed refusal on malformed metadata does not fill it. No outward data request or acquisition is authorized by this source plan.
5. Replay current accepted non-OJPEG frames, original strict negatives, first-frame/source/metadata behavior and the fixed512MiB guard controls against the exact composed candidate. Any newly refused valid input is an explicit compatibility-policy change; preserve its before/after result rather than calling it corrupt.
6. Keep resource/performance work separate and obtain a root quiet window. Managed guard ordering, a metadata cap and a subprocess watchdog do not create API cancellation, total RSS or all-platform security guarantees.

A source-only hash record is retained at `.artifacts/experiments/sec01-a22-workspace-v1/a20-a22-source-composition-plan-v1.json`. Final fork maintenance/notices, actual archive resource gates, model compatibility and other RID execution remain open.
