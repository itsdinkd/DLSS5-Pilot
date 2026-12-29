# Developer guide

[README](../README.md) · [Architecture](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Edit the app text](#edit-the-app-text)

Use this guide to reproduce the local checks, change a routing rule, update a package or collect the first in-game result. Run the PowerShell examples from the directory that contains [build.ps1](../build.ps1).

## Performance checks

Run the preview suite after changing [the model](PERFORMANCE.md). It uses fixture hardware and checks pass costs, HSF, multiplier eligibility, the NR warning and calibration reset. Inspect [the expanded panel](../tools/performance.png). To exercise only the optional hardware probe after a Release build, run the following from the project root.

```powershell
dotnet '.\src\bin\Release\net10.0-windows\win-x64\DLSS5 Pilot.dll' --benchmark-test
```

Exit code 0 means GPU copy timing succeeded. Code 2 means only CPU and RAM results are available. Keep real device tests separate from reproducible previews. When adding an engine, check its working scale, pass controls and generation restrictions in PerformancePanel.cs.

## UI theme requirement

All Pilot-owned UI must match the dark application theme, including tooltips, popups, menus, dialogs, errors and scrollbars. Avoid stock Windows or WPF visuals. Use the app-wide [tooltip template](../src/ToolTips.xaml) for hover text, including disabled controls. Keep copy in [strings.json](../data/strings.json). Check wrapping, contrast and keyboard access when adding controls.

## Edit the app text

Open [data/strings.json](../data/strings.json) in a UTF-8 editor. Change the values on the right, leaving the keys on the left intact.

- **Tour** contains the descriptions for all 20 cards. The performance overview shares its title with **Performance**, which also contains the calculator labels, Base FPS tooltip and advice. Save, exit the tour and open **Tour** again to see tour edits. Left and right arrows go back and forward. Escape exits.
- **Engines** contains the title and subtitle of each engine tile. Chicken has different subtitles for missing, installed and imported packages. Restart Pilot to see all changes outside the tour.
- **EngineGuide** contains feature tags separated by `|`, who each engine suits, settings to try and troubleshooting tips. **Generation** and **Unlock** explain availability.
- **Routes** contains the API preview badges and their explanations.
- **Welcome**, **Interface** and the remaining sections contain headings, prompts, help text, status messages and warnings. Search for the current wording to find a label. Game reports, paths, system messages and existing installation records come from their original sources.

Keep numbered fields such as `{0}` and `{1}` in formatted text. Use `\n` for a line break and `\"` for a quote. The [text loader](../src/Ui.cs) uses built-in defaults for missing keys, blank values and mismatched placeholders. For malformed JSON Pilot keeps the last valid wording and reports the error in the status bar. Keep a copy of custom wording before installing updates.

## What the Helper badge means

Reserve HELPER for a documented pairing of the selected engine build and helper. Use EXPERIMENTAL and provide an editable reason when only the transport is documented or Pilot substitutes another fork. A file-plan test verifies packaging only. Update [Routes.cs](../src/Routes.cs) with the package planner and check against the installed version's documentation.

- Paid Lecram v15 and v16 each document their host in INSTALL.txt, lines 10–11. DX9, DX10, OpenGL and 32-bit games use it. DX11 with MSAA can also need it. Pilot cannot infer MSAA from the executable.
- Stuffed Turkey v0.700.75 README.txt documents the DX9 TurkeyVK wrapper, Vulkan layer and 32-bit worker. Native Vulkan needs no DX9 wrapper.
- Chicken 7.0.1 README.txt documents dfc-helper64.exe for 32-bit games. Older imports do not inherit that status.
- [Feeder](https://github.com/jlrouzies-fr/DLSS5-Feeder) documents 32-bit hosting and DX10 helper limitations. Pilot uses the OptiScaler NR fork on legacy routes. The 64-bit DX10 route is experimental. [dgVoodoo2](https://github.com/dege-diosg/dgVoodoo2/releases/tag/v2.87.8) and [DXVK](https://github.com/doitsujin/dxvk/releases/tag/v3.2.1) translate APIs. Their support alone does not establish that an NR add-on works.

## Build and test

The checked workspace uses 64-bit Windows, PowerShell 7.6.9 and .NET SDK 10.0.405. The script prefers `tools\dotnet\dotnet.exe` and falls back to `dotnet` on PATH. It uses `tools\home` and `tools\nuget` for CLI state and packages. The published application is self-contained.

**Start with the existing workspace.** This builds Release and runs the fixture suite without publishing.

```powershell
.\build.ps1 -Test
```

**For a fresh development copy** with missing restore assets, restore once and then run the checks. Restore uses NuGet.org. The present script passes `NuGetAudit=false` on that step.

```powershell
.\build.ps1 -Restore
.\build.ps1 -Test
```

The full suite expects the non-Lecram components, the RTX 50 runtime at `required/Runtimes/Pilot/RTX50/nvngx_dlssnr.dll`, catalogs, compatibility data and both Windows architectures of `where.exe`. Allow several GB of temporary disk space. A source-only copy can compile after restore but lacks the package inputs. Keep personal binaries and active profiles out of shared source archives.

**Publish after the tests pass.** Close Pilot first. The command writes to `tools\publish` and replaces the executable in the workspace root. Preserve the previous build and matching catalogs if a rollback may be needed.

```powershell
.\build.ps1 -Test -Publish
```

**Verify the published executable** from the root. A zero exit code means the embedded self-test completed. The console build above gives more detail on failures.

```powershell
$root = (Get-Location).Path
$test = Start-Process -FilePath (Join-Path $root 'DLSS5 Pilot.exe') -ArgumentList @('--self-test', ('"' + $root + '"')) -WindowStyle Hidden -Wait -PassThru
if ($test.ExitCode -ne 0) { throw "Published self-test failed with exit code $($test.ExitCode)" }
```

The normal app resolves its library relative to the executable. A binary launched from `src\bin` or `tools\publish` alone will look there for the catalogs. The self-test explicitly accepts the workspace root as its second argument.

### Diagnose a failure

| Symptom | First check |
| --- | --- |
| Missing catalog or changed manifest on startup | Confirm the executable sits beside `data/`. Compare both JSON digests with the values in the [Library constructor](../src/Packages.cs). Restore the matching version of the file before trying a rebuild. |
| Self-test reports `cache`, `title` or `anti-cheat metadata` | Inspect `data/compatibility.json` and the expected rows in [Testing.Run](../src/Testing.cs). A refresh can change the fixture inputs. |
| Preview reports an existing loader | Inspect **View files** and the previous installation receipt. Use the owning app's restore operation. Preserve any unknown file until its owner is clear. |
| A managed game moved or installation was interrupted | Look under **Installations** for the original path. Reconnect a missing drive. If the original folder still exists, review the receipt and restore there. Keep the receipt and any edited files for recovery. |
| Files verify but no active pass appears | Check the actual renderer and launch mode, enter a 3D scene, then inspect the latest engine log and any `host64/` log. For a scoped Vulkan profile use **Launch Vulkan**. Turkey must be armed after each launch. |
| HSF reports motion and depth but generation is still pending | Complete the requested restart, inspect `HSF.log` and compare base and displayed frame counters. Keep the result inconclusive until more frames are observed. |

### What the suite exercises

- [Testing.Run](../src/Testing.cs) creates `tools/test-<guid>/`, copies x86 and x64 stand-ins and redirects test receipts into that directory. It never launches those stand-ins. Successful runs remove their temporary tree. A failed assertion can leave a directory for inspection.
- [TestLibrary.cs](../src/TestLibrary.cs) stages named non-Lecram inputs into the temporary library for both self-tests and previews. It creates the free Lecram files, an extracted v15 folder and a v16 ZIP from inert text. No Lecram download or purchase is required for testing. Both versions must pass, and the suite checks rejection of swapped hosts and test files under production hashes. These tests exercise package handling and restore, not the vendor binaries.
- The planning matrix covers six graphics APIs × eight engine choices × two architectures × four FG/MFG combinations, or **384 cases** with the native feature flags off. Separate cases cover selected native, HSF, Bridge, Frame Warp and rejected combinations.
- The suite checks all loaded catalog entries. It also exercises a corrupted asset, an existing loader, export, diagnostics, preservation of edits, an unrelated save and restore. It writes off-screen PNGs under `tools/`. Their game paths and GPU labels are test data.
- The 1.1 baseline is **1,084 checks** and **11 install/restore scenarios** with the supplied library. Check counts can change as inputs and assertions change. Review the reasons for any drop in coverage.

### Verification history

The v1.4.3 development build passed **1,630 checks** with no build warnings or errors, including fixture installs for paid Lecram v15 on DX12 and v16 on Vulkan and DX12. The earlier 1.1 published executable also passed its self-test. Fixture results cover planning and file operations. In-game rendering, generated frames, latency and stability require a [game trial](#record-a-game-trial).

Earlier synthetic RTX 4090 runs used Feeder 2.0.0. The 300/300 counters measure a 640 × 360 DLAA loop. Separate log entries showed one effective NR pass for both OptiScaler builds and successful neural evaluation for ShortFuse, Lecram and Chicken 7. ShortFuse and Lecram each completed the loop with HSF before and after restart. HSF received motion and depth, but additional displayed frames remained unconfirmed. Turkey and HSF alone had fixture coverage for package layout and restore only.

## Change a planning rule

1. Reproduce the issue in [Testing.cs](../src/Testing.cs). Build a `Settings` record with explicit engine, API, game architecture and native feature flags. Use `Build`, `Has` and `Content` to check files and generated settings. Include a neighboring case that must stay blocked.
2. Put eligibility checks in [Plan.Prepare](../src/Packages.cs) or a shared predicate such as [Plan.HsfIssue](../src/MoreEngines.cs). The planner must reject invalid requests even when a caller constructs settings without the UI.
3. Update [MainWindow.xaml.cs](../src/MainWindow.xaml.cs) to show the reason and clear incompatible selections. Test switching engines, APIs and games in the same window. Check that reopening a receipt displays its original settings.
4. Add files through `FileFrom`, `C`, `Tree` or `Asset.Text`. Use unique relative targets. Keep all game writes in [Install.Apply](../src/Install.cs). Call `CheckConflicts` before returning from a new successful branch.
5. Assert required **and excluded** files, configuration values, the number of NR runtimes and the selected FG provider. Add a representative plan to the `installs` list to exercise actual temporary copies and restore. Update the user guide if the selection or first-launch steps changed.

**Worked regression case.** Start from the existing `withHs` fixture. Change the multiplier to 3 and set `NativeDlss=false`. Expect `host64/renodx-dlss5.addon64`, `hsf.addon64`, `NR-Feeder.ini` with Lumenite, and `DlssgFrames=2` in `HSF.ini`. Assert that `renodx-mfgunlock.addon64` and a second `NR-HSF.ini` are absent. Compare against the native DLSS case, where the Lecram add-on belongs beside the game.

### Adding a new engine or API

- Append new `Engine` or `Api` values in [Scanner.cs](../src/Scanner.cs). Existing receipts serialize nested enum values numerically. Reordering them can change the meaning of saved selections. The API dropdown also depends on enum order.
- Update the [XAML](../src/MainWindow.xaml), `Current`, `Settings.Label`, `ShowGame`, option visibility, instructions and library information. The receipt also stores the display label as text. Keep old labels readable when renaming a profile.
- Specify supported API and bitness, who owns motion and depth, who supplies FG, where NR runs, whether a helper or Vulkan layer is needed, and whether export is appropriate. Reject undocumented combinations with an actionable message.
- Extend the matrix's expected results and add targeted tests for native FG, mixed providers, the wrong architecture, existing loaders and rollback. Use a real log sample before adding a new success pattern to `Diagnostics`.

## Update a component

Work in a separate development copy when updating packages. The catalog scripts overwrite JSON files. The current executable checks their exact bytes on startup, so changing even whitespace can prevent that copy from opening.

1. Record the publisher, version, release URL, archive digest and provenance. Compare the release digest or publisher signature when available. Review local user-supplied builds separately. Do not regenerate a catalog just to silence a mismatch.
2. Compare the new package layout, default INI keys, bitness, helper versions and first-run behavior with the current plan. Keep matching add-ons and helpers together.
3. Update only the relevant inputs and script below. Review the changed paths and file hashes before changing the corresponding embedded digest.
4. Run the full suite, inspect **View files** for representative plans and recheck rollback. Publish the matching app, data and library together. Keep live receipts in place.

| Input | Maintenance path |
| --- | --- |
| NVIDIA files, OptiScaler, ReShade, Feeder, bridges and RenoDX | [tools/catalog.ps1](../tools/catalog.ps1) enumerates selected library paths and writes [components.json](../data/components.json). Check its folder and exclusion filters. Update the catalog digest in `Library`. A change to the NR runtime also needs a separate review of `CompatNR`. |
| HSF or Turkey | [tools/options.ps1](../tools/options.ps1) verifies the HSF ZIP and its extracted entries and hashes the selected local Turkey files. It writes [options.json](../data/options.json). Review the ZIP digest, folder constants, file list and the options digest in `Library`. An existing HSF extraction is checked in place. |
| Chicken | `Library.DiscoverChicken` checks the author's `dfc-payload.json` against `DfcManifest`. Review the payload, manifest paths, settings and `Chicken7` branch together. A new release may need different handling. |
| Frame Warp | `Plan.PrepareWarp` checks one specific filename and digest. Review any newly supported build and add positive and negative cases. The file remains a separate local dependency. |
| Compatibility reports | Use **Refresh list**. This cache is independent of the binary catalogs. The suite currently expects at least 500 reports and specific Subnautica 2 and protected-title rows. |

These read-only commands show the current catalog digests and NVIDIA signatures.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath 'data\components.json','data\options.json'
Get-ChildItem -LiteralPath 'required\NVIDIA' -File |
    Get-AuthenticodeSignature |
    Select-Object Path, Status, SignerCertificate
```

## Record a game trial

Use an offline, unprotected title where local graphics mods are permitted. Start with an unmodified baseline in a repeatable scene. Keep resolution, camera route, graphics settings and driver fixed. Change one variable per run.

1. Record the game build, executable filename, API and architecture. Check detected native features against the game's menu. Capture the clean baseline.
2. Test NR alone. Verify an active pass in a fresh log and compare motion, menus, transparent objects, HUD text and scene transitions with the effect off.
3. For a game without native FG, test HSF alone at 2× before combining with one RenoDX profile. Restart when prompted. Record base, generated and displayed FPS separately. A selected multiplier or an initialized Streamline feature cannot establish delivered frames.
4. Try 3× only after the 2× result is understood. Record stutter, frame times and visible defects. Report latency only if measured. Test Frame Warp separately with an eligible runtime.
5. Close the game and use **Restore original files** before changing packages. Confirm original game files and saves remain intact. Record additional runtime-created files separately. Redact personal paths before sharing evidence.

Copy this record for each trial. Use `unknown` for unavailable measurements.

```markdown
### Game, build and test date

- Pilot version, engine build, GPU and driver
- Executable filename, x86/x64, graphics API, resolution and display mode
- Native DLSS and FG settings, added provider and requested multiplier
- Scene, duration, baseline and single change for this run
- NR evaluation evidence and timestamp
- Base FPS, generated FPS, displayed FPS and frame-time observations
- HUD, image quality, latency measurement method and stability
- Restore outcome and remaining files
- Verdict, unresolved questions and links to redacted evidence
```

## Runtime builds

A normal `.\build.ps1 -Restore -Publish` produces a source-only build. It does not embed vendor binaries. Keep the executable and matching data folder together. For runtime builds with reviewed local files, use PowerShell 7 and the following inputs.

- Verify the cataloged `NVIDIA`, `Components/ReShade` and `Components/Streamline` files. Use the NVIDIA SDK release directories in the [runtime table](GUIDE.md#nvidia-runtime-files). Streamline uses the x64 production files. Keep the older `sl.latewarp.dll` and the separate optional `nvngx_latewarp.dll` out of the pack.
- Place the signed 310.9.16 NR file in `required/Runtimes/Pilot/RTX50/`. Only private `-BundleRuntimes` builds also embed the verified ShortFuse copy from `required/nvngx_dlssnr.dll`. Public builds fetch the pinned ShortFuse archive on RTX 20–40 when needed. To test the download offline, save the [original archive](https://github.com/janblade/dlssnr-runtimes/releases/tag/310.9.16) as `tools/vendor-check/nvngx_dlssnr_310.9.16-shortfuse.zip`.
- Save the upstream [DLSS license](https://raw.githubusercontent.com/NVIDIA/DLSS/v310.9.16/LICENSE.txt), [Streamline license](https://raw.githubusercontent.com/NVIDIA-RTX/Streamline/v2.14.16/license.txt), [Streamline third-party notices](https://raw.githubusercontent.com/NVIDIA-RTX/Streamline/v2.14.16/3rd-party-licenses.md) and [ReShade license](https://raw.githubusercontent.com/crosire/reshade/v6.8.0/LICENSE.md) under `tools/vendor-check/` as `dlss-license.txt`, `streamline-license.txt`, `streamline-3rd-party-licenses.md` and `reshade-license.md`. Preserve original bytes. Public builds also read the two Nsight licenses from the original Streamline 2.14.16 release ZIP at `tools/vendor-check/streamline.zip`.
- For AMD package checks, place both unmodified [Windows preview ZIPs](https://github.com/TheAutomatic/DLSSNR-AMD/releases/tag/v0.1.2m1) under `required/AMD/0.1.2m1/`. The full public suite runs the verified model reader against the signed source in an isolated fixture, checks both model hashes and exercises the feeder layouts and restore. These archives are independent of the NVIDIA pack.

~~~powershell
$env:PILOT_FIXTURE_IMAGES = '1'
.\build.ps1 -PublicRuntimes -Test -Publish
~~~

`PILOT_FIXTURE_IMAGES` directs preview images to the temporary test tree. Unset it to regenerate the tracked previews. Tests isolate the real Latewarp DLL. The public staging script accepts only the digest from a fresh `-PublicRuntimes` publish. This rebuilds a staging archive and generates `tools/public-runtimes.json` from the reviewed inputs. Only the lengths and SHA-256 pins go into the executable. Keep the versioned ZIP filename in sync with RuntimePack.ArchiveName for local and GitHub recovery. For a private offline build, run `.\tools\pack-runtime.ps1` followed by `.\build.ps1 -BundleRuntimes -Publish`.

### Engine packages

[EngineSetup.cs](../src/EngineSetup.cs) lists upstream sources. Add only pinned files. Test archive imports against the release catalogs, including rejected hashes, preserved files and path confinement. Keep the Feeder ReShade.fxh header beside the other build inputs. Place `HSF-0.14.zip` under `required/HSF/` and the [ANR FG V.B20 add-on](https://github.com/apex-compute/ANR/releases/tag/FG-V.B20) in `tools/vendor-check/`. Run `tools/options.ps1` to verify both archives and pin only provider files. Signed Discord attachment URLs are temporary credentials. Never save them in Git, settings or logs.

For an individual development machine, `.\build.ps1 -Offline -Publish` packages the local GeForce library from reviewed manifests, including free Lecram, Chicken, Turkey and PresentMon. Keep this personal build local. It cannot be staged for public release. Public builds use upstream downloads. Radeon downloads its architecture-specific archive on request in both modes. Neither build embeds paid Lecram or Latewarp.

## Benchmark service

[Pilot Benchmarks](https://dlss5-pilot-benchmarks.choicebatch16.chatgpt.site) runs as a separate Sites project. The public site and desktop app share one API. The website source lives in the Sites repository. The API, catalog and migration in this project support local compatibility tests.

- Run `node benchmarks/test.mjs` with Node 24. The tests load [the schema](../benchmarks/schema.sql) into an in-memory SQLite database and exercise the [request handlers](../benchmarks/api.mjs) without posting any reports.
- Keep [validation](../benchmarks/schema.mjs), the [title catalog](../benchmarks/games.json) and the request handlers synchronized with the site's `lib/` modules. Keep the title catalog aligned with [Pilot’s executable mapping](../data/benchmark-games.json). Use only reviewed game names. Never deploy local measurements, the compatibility cache or raw game metadata.
- The site binds `DB` to D1. Apply schema changes through the site's Drizzle migrations. The public API supports no update or delete operations. Avoid request dumps and client tracking.
- The default origin is set in [Dlss5Pilot.csproj](../src/Dlss5Pilot.csproj). Set the build variable `PilotReportOrigin` to another HTTPS origin for staging or `off` for local-only reports. The client declines redirects and uses no cookies or login tokens.

`POST /v1/reports` accepts up to 1,024 bytes of JSON. The handler reconstructs every accepted field and rejects unknown values. A new report returns HTTP 201 and its ID. An identical submission returns HTTP 200 and the existing ID. A shared budget limits new submissions to 30 per minute without client identifiers. `GET /v1/reports` returns up to 25 rows in ascending title order and accepts `game`, `engine`, `api` and `offset`. `GET /v1/reports/{id}` returns one report. The website adds `samples=1` to list requests when **Show samples** is checked. The API merges four in-memory examples before filtering and pagination. Their `sample-` IDs open read-only detail views. They never enter the database or the estimates query. `GET /v1/estimates` returns up to 3,500 matching profile groups with three or more distinct runs. Its cache lifetime is five minutes. Self-reported values can be inaccurate.

Engine and API IDs follow [Scanner.cs](../src/Scanner.cs). Append new enum values to preserve existing reports. OS is 10, 11 or 0 for unspecified Windows. GeForce flags use bits 0–10 for native DLSS, native FG, HSF, Frame Warp, Bridge, before SR, HDR, alternate unlocker, x64, Xbox and MFG. For DLSSNR-AMD, bits 0 and 1 mean Original processing and Silver Aardwold. Bits 8 and 9 retain the x64 and Xbox meanings. A zero output means the run did not include generation.
