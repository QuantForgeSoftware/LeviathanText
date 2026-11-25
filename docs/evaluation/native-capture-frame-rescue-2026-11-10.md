# Native rescue for missing capture frames and checksums

The integrity audit identifies each capture with a null frame or frame checksum. The bundle uses those findings to select native rescue. It retains the exact canonical NativeJson bytes, including the null value, and reports the original capture count. The rescue ZIP contains the native project, integrity report, omission reasons, and manifest.

Eight generated baseline exports threw a null reference exception. The cases crossed primary and secondary captures, both missing values, and both image settings. Crosswalk and overlap exports can encounter these values even when image inclusion is off. All eight candidate exports produced complete rescue ZIPs, omitted image payloads, preserved the original PNG bytes, and left no staged file. Both compatibility cases with a null image location and a legacy unavailable checksum retained full export. Frame identity and digest semantics remain outside this check.

All 104 focused audit and bundle tests passed. Baseline source, generated fixtures, and run logs are retained under `.artifacts/native-capture-frame-rescue-2026-11-10/`.
