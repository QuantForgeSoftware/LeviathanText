# Chrome history isolation for the generated frontend suite

Use the explicit loopback launcher for the high-volume generated suite
from the `web` directory.

```sh
npm run test:headless
LEVIATHANTEXT_JASMINE_SEED=41358 npm run test:headless
```

The launcher prints the actual Jasmine seed. The optional seed accepts
one to twelve ASCII digits. Only this named launcher passes Chrome's
`--disable-ipc-flooding-protection` flag. Packaged and ordinary Chrome
sessions retain the native behavior exercised by isolated browser
proofs.

Two isolated full diagnostics retained the same 1,025 spec order under
seed 41358 and reproduced one search test failure. The second run
witnessed the failing native `replaceState` call at history operation
203. The call requested a different URL, returned normally and left the
URL unchanged. In two fresh private Chrome profiles, a fixed generated
page applied 200 of 240 history writes with default Chrome and all 240
with the test-only flag. Default Chrome emitted its native navigation
throttling warning. The earlier C9 deep-link and C10 workspace failures
have no equivalent history witness, so their causes remain unconfirmed.

The explicit launcher passed all 1,025 tests with seed 41358 and all
1,025 with random seed 38777. An invalid seed was refused before
Chrome launch. These runs verify the harness on the current checkout.
The sealed C10 gate retains its own unchanged successful and failed
receipts.

| Evidence | Tool session / exit chunk | SHA-256 |
| --- | --- | --- |
| First complete failed spec order | `53860` / `89e23a` | `084bc48da8553614c94145aa0c69d5f29897a7d067d620330e2587c0bac1c4e7` |
| Same-seed redacted history witness | `49566` / `c7e974` | `a86779c2c2f692c227262e7ecfb845cf4e3dcc3ff7126a2124c2c980e5540f74` |
| Two generated Chrome controls | `49249` / `4d939c` | `f2fba459ba073abbdfda4eb223ddce64b6017e9a179dc76e8a10f7d476012259` |
| Exact-seed corrected suite log | `23932` / `ede1f9` | `6bb47f61ba1ee9c4444770e97ceafb72f627377dff5069e3871da348e31b7885` |
| Random corrected suite log | `69460` / `57ea8c` | `f97622053963fba0046f9636c69fd4cb44aba8f8200e201d784991fce9083aa4` |
