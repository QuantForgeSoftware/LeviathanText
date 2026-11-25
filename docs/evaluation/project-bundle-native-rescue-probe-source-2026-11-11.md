# Product native rescue bundle probe recipe

The source-only helper is under `.artifacts/experiments/project-bundle-native-rescue-inspector-source-2026-11-11/`. It calls the existing `ProjectBundle.Export` once with a generated project containing two surfaces with the same ID. Both surfaces have empty capture and layout collections. The duplicate surface ID is the sole intentional malformed condition. The request disables image inclusion. The helper verifies the exact four-entry ZIP inventory, the rescue mode and reason, and equality of the archived native bytes with the original in-memory project. Stdout contains counts and digests.

For a future approved run, freeze the selected audited Release CLI runtime and host/framework graph. Use the pinned local SDK and resolved runtime paths. In the isolated packet directory, restore `NativeRescueProbe.csproj` with `--configfile NuGet.Config -p:FrozenCliRuntime="$frozen_runtime"`. The project uses three local assembly references and the supplied config clears package sources. Build it with `dotnet build NativeRescueProbe.csproj -c Release --no-restore -m:1 -p:UseSharedCompilation=false -p:FrozenCliRuntime="$frozen_runtime"`. Keep restore and build logs in fresh evidence files.

Make a fresh run copy of the pinned runtime graph. Add only the built `NativeRescueProbe.dll` at its root and bind the complete run-copy file inventory. With the audited .NET host, use the copied CLI dependency and runtime configuration as follows.

```sh
"$dotnet_host" exec --fx-version "$framework_version" \
  --depsfile "$run_runtime/LeviathanText.Cli.deps.json" \
  --runtimeconfig "$run_runtime/LeviathanText.Cli.runtimeconfig.json" \
  "$run_runtime/NativeRescueProbe.dll" "$fresh_output"
```

Use a fresh absolute output path under the experiment directory. Run one owned child with a 30-second total envelope, at most 20 seconds work and ten seconds for termination, reap and closure. Cap stdout and stderr at 64 KiB each. The source requires a ZIP of at most 256 KiB and members of at most 64 KiB. Retain the actual exit and group absence, exact commands, runtime and output pins, the one-line helper receipt, and the selected archive hash before and after offline inspection. The inspector can require the helper's archive SHA-256 as `--trusted-sha256`. The helper's native member digest must match the inspector's computed `project.json` digest.

This recipe is a single generated product call. The four-call interchange rehearsal and timing protocols remain separate. The approved generated run used a copy of the audited 164-file CLI graph, the 188-file .NET 10.0.9 framework and their pinned host and hostfxr. Offline restore and build passed with zero warnings and errors. The helper and tool both exited 0. The owner recorded the child reaped and its process group absent in 1.120 seconds.

The 1,684-byte ZIP contained four members and 2,625 expanded bytes. The inspector matched the helper's trusted archive SHA-256, `0c98408e08aaa76d1ea60e6e2831d6ba21d52b01b44ec49778b83d024ed9ba14`, before and after inspection. The independently computed `project.json` digest matched the helper's exact native bytes. Runtime, stream, command, tool exit and inspector receipts are retained in the packet's `run-stage-v1/` directory.
