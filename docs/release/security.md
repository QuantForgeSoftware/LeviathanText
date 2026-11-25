# Security and threat model (pilot)

Scope: a local-first transcription tool that can optionally be exposed to a small trusted group.
It is not hardened for the public internet.

## Assets

- Project documents and revisions (scholarly evidence), annotations, review decisions.
- API keys (user and bootstrap) and the auth audit.
- Images/crops/checkpoints and model packages (weights + metadata).
- Server filesystem paths referenced by imports/exports (PAGE, EpiDoc, images, packages).

## Trust boundaries

1. **Local mode** (no accounts, no bootstrap key): the API is open and must bind localhost only.
2. **Shared mode**: account or bootstrap credentials authorize `/api/v1` requests by role;
   invitation acceptance uses its own invitation token. The current workspace job stream
   sends its credential in a request header. The server still accepts `?api_key=` as a
   compatibility fallback, and URLs can be logged. Prefer header credentials; see the
   [verified workspace transport](../evaluation/header-authenticated-job-stream-2026-11-06.md).
3. **Worker** trusts jobs in the same SQLite store. A job may name a model package directory; the
   worker verifies the package (architecture, label/weights/data digests) before use.
4. **Browser**: the workspace stores the API key and read caches in localStorage. Caches are
   cleared when the key changes; shared machines should clear site data after use.

## Controls implemented

- SHA-256 account key hashes; plaintext keys are shown once. Rotation and disable are
  enforced by the next applicable authorization check.
- Roles: reader (GET), annotator (mutations), reviewer (+ review decisions), admin (+ users,
  audit, project deletion). `Auth:ReadOnly` overrides all roles for mutations.
- Auth audit records mutations/denials with user/role/path/status; no key material.
- Encoded-image size/dimension limits; remote image fetch bounded (64 MB) into a checksummed cache.
- Import paths must be absolute and readable on the server host; model selection via API is by
  package name under a configured directory (no path traversal).
- Model packages are data-only; the loader reads named artifacts and rejects architecture/digest
  mismatches. No script execution.
- CSV text imports go through the revision service and check current write access at
  every save. Access loss stops the import; any earlier confirmed rows remain committed.
- SQLite store refuses newer schemas; backups use `VACUUM INTO`; restore verifies database and
  image checksums before writing.

## Known gaps

- No SSO/OIDC, refresh tokens, session expiry policy, CSRF/CORS hardening or per-object
  membership; the workspace key is a long-lived bearer token.
- No rate limiting, brute-force lockout or key-expiry policy.
- No structured per-request access log beyond the auth audit; no SIEM integration.
- Local mode must not be exposed; there is no automatic refusal to bind non-loopback addresses.
- Model/weights licensing and distribution rights are not enforced technically.
- Browser caches contain project text; clearing requires manual or key-change action.
- The [authorized dependency audit](../evaluation/dependency-audit-2026-11-10.md)
  still reports six advisories for the retained ImageSharp 3.1.11 dependency.

The retained ImageSharp fallback is reachable from the imaging library's
dimension probe and raster decode when the preferred decoder cannot handle
an input. Project import, line excerpts, recognition and exports use those
imaging paths. Raster decode checks encoded bytes and source dimensions;
those checks are not a process memory cap. In particular, a bounded output preview
can still decode the full admitted source raster before resizing in the
fallback. A verified checksum identifies bytes and does not make them safe
to decode. Use generated or separately trusted images for the disposable
tester and keep the API on loopback. The audit and package smoke do not
close the replacement codec's compatibility, resource, license or rollout
gates.
