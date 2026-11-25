# Relative capture working directory proof

The fixed source packet uses two generated projects and two explicit working directories. Both projects store the exact relative capture path `assets/page.png`. Each directory contains a distinct generated 48 × 24 PNG at that path. One project records SHA-256 for the first image. The other keeps the legacy unavailable checksum.

Four fresh CLI children use the same absolute store path and the same pinned audited runtime. The known-checksum project should include the exact first image from the first directory and omit the second image with an exact checksum mismatch message from the second directory. The legacy project should include each directory's distinct image. The latter is a negative portability control. Every bundle retains the original relative path and checksum. The verifier checks exact database bytes, raw image entries, omission messages, runtime and fixture pins, and closed command stream hashes.

The packet reuses the 164-file CLI graph from the accepted generated collection rollback proof and the same pinned host and framework. Its new SQLite fixture copies only the stock table and index definitions from that proof's closed generated database. The fixture has current schema and both project versions are 1. The runtime opens a disposable copy of the fixture, and each of the four calls must leave the copy byte-identical to the original.

The root must retain a fresh runner process group before releasing the one-byte startup barrier. Four serial child calls inherit that group, with eight seconds per call, a 45-second runner work limit and a 60-second root total. Root observes actual runner exit zero, group absence and the terminal hash before accepting the result. All images and output paths are generated and local. Seven pure controls passed with generated SQLite and ZIP data. No managed CLI was launched for this source packet.

This proof concerns legacy relative-path resolution. It leaves rebind policy and remote portability open.
