# Review packet output reservation

The builder now rejects an occupied `index.html`, `decisions.csv` or `crops/` before opening source pixels. An existing empty output root or empty ordinary crop directory remains usable. Unrelated root files remain untouched. Every packet file is opened with exclusive creation so a file or symbolic alias that appears after the preflight cannot be truncated. A later failure can leave files created by that attempt.

The generated baseline reproduced all ten negative cases. A returned decisions CSV was replaced, a source PNG at its exact crop destination was changed, and symbolic output aliases changed their targets or created a file through a dangling link. Occupied directory and file names also bypassed the typed refusal or left additional output. Seven baseline cases passed. The candidate passed all 17 focused cases, including the thirteen new output tests and four existing crop and frame tests. The generated cases compare retained source bytes, returned CSV, directory inventory and typed `RejectedPath`. The Unix symbolic alias controls ran on macOS.

The baseline and candidate TRX digests are `66a85c19746bf0c4b514279c6b0507d8999002763d52e953412d94fe92e59a31` and `4a8491662a6c75699ee3a18f56706444a449e8f4718158fb37eb70a29c7bd3de`. Both are retained under `.artifacts/experiments/review-packet-output-reservation-source-2026-11-11/`. The focused candidate build succeeded with two pre-existing PdfPig obsolete-property warnings in `PositionedMarkupFrameTests.cs` and zero errors. No CLI image candidate or recognition workload ran.

The integrated gate recorded **3,256 passed** and 18 intentionally
excluded across 15 TRX files. The recorded integrated build had zero
warnings or errors:
`.artifacts/engineering-2026-11-11-review-output-reservation-final/`.
