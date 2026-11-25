# Torch package selection follows the target RID

Training and Recognition now select `libtorch-cpu-osx-arm64` when the explicit target is `osx-arm64`. When no target is supplied, the condition uses the SDK portable RID. The managed TorchSharp reference and package versions are unchanged.

Read-only MSBuild evaluation on the macOS arm64 host covered both projects with the default RID and explicit `osx-arm64`, `osx-x64`, `win-x64`, and `linux-x64`. The baseline included the arm64 macOS package for all ten evaluations. The candidate retained it for the four default and explicit macOS arm64 evaluations and omitted it for the other six. The remaining package references were identical.

This evidence covers MSBuild item evaluation. It does not qualify restore, publication, or execution on other platforms. Before and after project files and raw evaluation output are under `.artifacts/torch-package-target-rid-2026-11-11/`.
