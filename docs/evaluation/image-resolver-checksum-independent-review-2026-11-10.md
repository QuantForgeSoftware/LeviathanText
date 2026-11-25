# Independent observed-checksum resolver review

The checksum admission change passes independent source review and **eight additional compiled generated controls**, including matching empty-file SHA256 on local, downloaded and preexisting-cache routes. No blocker remains in this bounded scope. The separately retained 68-test candidate receipt also verifies exactly; the broader engineering gate remains root-owned.

## Source and prior guarantees

Current resolver SHA256 `694c542c1061c574a827bc9a6474b87e11a14d36e97cb5a98319db09bbaa2c1a` matches the submitted closure. Independent byte comparison proves the entire prior headers-only/read-buffer/actual-byte/deadline body through `buffer.ToArray()` is unchanged from `ImageResolver.before.cs.txt`: body SHA256 `c8fc884bd6dbf82c4ca3131eed97f40c35a8561c83d1c2c1ccdbb6304312ba5a`. The 64 MiB remote actual-byte cap, pre-body declared-length refusal and shorter-of-client/60-second network deadline remain unchanged.

Known SHA256 declarations require exactly 64 ASCII hexadecimal characters; algorithm/digest comparisons are case-insensitive. Existing local files are stream-hashed without a new local size cap or filesystem deadline. Remote declared hashes are checked before bytes/native metadata publication; an existing digest-named cache file is independently stream-hashed, retained and refused on mismatch. Neither drift path refetches/repairs/overwrites its evidence. Unknown/unavailable local checksums retain explicit unverified compatibility; successful remote acquisition may record the newly observed SHA256, as before.

The new checksum tests preserve source/native/cache bytes on refusal. Creating an empty cache directory before a remote mismatch is not byte replacement or atomic cache publication; no stronger transaction claim is made. Local success returns the same project/capture metadata. Remote success preserves capture/frame identity and dimensions while recording its resolved location/checksum.

## Independent compiled edge controls

The reviewer built only an isolated console harness against byte-pinned current compiled assemblies; no product/test source was edited and no broader suite or fitting path was invoked. Restore uses a local empty package feed. The isolated build has zero compiler warnings/errors. Its actual `ImageResolver` calls use generated files and `HttpMessageHandler` responses, with no network, decode, model or provider operation.

All eight controls pass:

- Empty local bytes with matching known SHA256 are admitted without saving the project, creating cache or fetching.
- Empty downloaded bytes with matching known SHA256 are admitted, recorded and reused offline after one handler response.
- An existing empty digest-named cache file with the correct empty digest is reused without changing its timestamp/bytes.
- Mixed-case algorithm and mixed-case hexadecimal declaration match nonempty local bytes without metadata rewriting.
- Three exact-64-character malformed declarations (newline, zero-width character and Greek lookalike) refuse as `ChecksumMismatch` before handler/cache/project publication.
- A later generated write to an already returned path remains possible and leaves the recorded digest unchanged. This confirms the documented observation-time scope, not immutable-byte decode.

Empty digest identity is independently computed as `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`. Admission proves its bytes match that checksum; it does not assert an empty file is a decodable image.

Harness source, project, pinned DLL inputs, warning-free build, actual output and `independent-closure.json` are retained in `.artifacts/image-resolver-checksum-independent-2026-11-10/`. All original assembly/source pins remain exact after execution. The submitted candidate TRX hash matches its closure and contains 68 passes, zero failures; the review did not duplicate that run.

## Scope

The change verifies bytes observed at resolution and returns a path. Consumers reopening that path may see later mutations. Symlink/host/redirect policy, atomic cache/store publication, immutable decode, general process RSS bounds, image-format compatibility and scholarly correctness remain separate. Local streaming hashing has no newly introduced global filesystem deadline or size cap. No real network/provider/model/fitting action occurred.
