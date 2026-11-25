# Checkpoint 5 archive reproduces from exact payload bytes

The exact frozen sealer reproduced checkpoint 5's entire
249,180,464-byte archive and release manifest byte for byte.
The independent replay copied all 1,009 staged payload files into
a fresh directory, matched their lengths, modes and SHA-256, and
changed every copied file's modification time. It then invoked the
captured frozen sealing and staging source with the same manifest
metadata. The original manifest and archive stayed unchanged.

Actual tool session 92766 exited zero in chunk `acfcc2`. The
archive SHA-256 is
`fd0af5cbca60a1f0d1d6eb58536a8379b030a67b8150bff13d3d1952b9d42daf`.
The exact replay source SHA-256 is
`7f9239538db0ac2a827f9939fde42819353764e9186e442a02d5169959d50f20`
and the result receipt SHA-256 is
`6e0fa71f904db857fc1cd26dc19d22c63c9e74169ac54632ed49a3b2d310cd48`.
Both are in `.artifacts/experiments/tester-package-checkpoint5-deterministic-seal-2026-11-11/`.

This verifies deterministic sealing on this host for this exact
payload and metadata. It does not establish reproducible compilation
or identical archives from a different SDK or payload.
