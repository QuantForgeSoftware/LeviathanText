# Independent source review: image-budget trace route v2

November 6, 2026. **Approved for the prospectively registered twelve-request engineering trace**, subject to root's pinned input/resource/idle admission and unconditional owned cleanup. No blocking source finding. This reviewer inspected source deltas, registration and the independent actual no-image probe review, and ran generated tests only. No token file, provider endpoint, model, inference, mutable server log or training was accessed by the reviewer.

## Exact reviewed pins and changes

| Source | SHA256 | Change from frozen predecessor |
| --- | --- | --- |
| `scripts/run-lmstudio-budget-trace-v2.mjs` | `53cd60d43a6cba957e56052fc14945d834320b8643d8c6062287940f871e20f6` | Comments and omission of `engineConfigFileContents:''` only, in both arm configs. |
| `scripts/run-lmstudio-budget-trace-auth-v2.mjs` | `24d61b5ad73c7b915c4eb80ce488aa7d6d328e195520d9ec93153325f6acf174` | Comments and import/pin of the v2 base only. |
| `scripts/extract-lmstudio-load-metadata-v2.py` | `562a8bf37f7887ba6458f1aed318c3760931d8250e025fb39115db898cc8ef94` | New protocol version; narrowly parse the actual numeric custom-value annotation. |
| `scripts/extract-source-library-budget-runtime-v2.py` | `a53c24078ab8bb54e3ab5c144aa3e5ca36df3e55d05df3b55cfdf47f06827a8d` | New protocol version and exact v2 load-helper import/pin only. |

The runner delta was checked directly against the frozen original. Both configs retain context32768, GPUmax, parallel1 and the exact4096/8192 argument construction; the native readback still requires `engineConfigFileEnabled:false`. Missing/true mode refuses before images, so omission cannot silently admit inherited engine-file mode. Authentication, fixed loopback, explicit owner-file admission, no ambient fallback, secret-echo checks, full dependency/source/input closure, deadlines, request payloads/order and per-arm lifecycle are unchanged. The original failures, frozen originals and no-image diagnostic remain separate records.

The successful [actual no-image probe review](lmstudio-budget-config-probe-actual-independent-review-2026-11-06.md) supports the route's 4k load admission when only the privileged empty config-file write is omitted. It does not establish an8k load, actual request grids or quality. The [v2 registration](lmstudio-budget-trace-v2-registration-2026-11-06.md) correctly preserves those as prospective requirements.

## Parser review

The load parser now captures the complete value and admits only canonical ASCII integer syntax, optionally followed by exactly ` (custom value)`, for numeric hparams. Positive-value checks remain. Projector names must remain one non-whitespace token, and cannot acquire the numeric annotation. Malformed suffixes, doubled spaces, tabs before the annotation, Unicode digits, signs, decimals, exponent forms, leading zeros, duplicate fields and nonpositive values refuse. This is not arbitrary trailing-text acceptance or permissive numeric coercion.

The surrounding exact model/projector attribution, timed load window, duplicate/ambiguity refusal, path and log/source hash bindings remain unchanged. The budget extractor's semantic acceptance still checks actual4,194,304→8,388,608pixel caps, unchanged patch/merge/minimum, all twelve normal wire outcomes and unique event/grid/batch joins, per-image growth thresholds, source closure, primary success/cleanup and independent final absence. Accepting the backend annotation does not lower any cap/grid threshold or turn complete transport into applied-budget evidence. Authentication completion and credential-free immutable log provenance remain separate mandatory evaluator checks.

## Independent generated verification

Ran the two versioned Node suites: **51passed,0failed,0skipped**. The copied29base/21auth controls remain, with the explicit absent-field assertion and one extra exact-both-arms delta control. Ran the two versioned Python suites: **43passed,0failed,0skipped**. They preserve the19load/17budget controls and add seven regression cases covering both annotated caps, numeric-only annotations, malformed syntax, duplicate fields, full twelve-event integration, denominator preservation and syntactically valid but incorrect cap refusal.

No provider or credential calls occur in these generated controls. They qualify tooling and preserved contracts, not actual runtime application, OCR improvement or peak-resource adequacy. Root may execute only the separately registered run with fresh idle/headroom admission, one owned model and request stream, Debug unchanged and verified cleanup even on failure. The actual two-arm runtime evidence must still pass independent review before claiming applied budget; no training, scholarly acceptance or product adoption is implied.
