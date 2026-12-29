# Game setup and engine guide

[README](../README.md) · [Prerequisites](PUBLIC.md) · [Engine comparison](#choosing-an-engine) · [Frame generation](#fg-and-mfg) · [Performance](PERFORMANCE.md) · [Recovery](#verification-and-recovery)

On GeForce, follow the first-run steps below. For Radeon, see [AMD setup](#amd-radeon).

## First run

Use Pilot only for offline single-player games without anti-cheat. Check the game's mod rules before installing. To revisit the first-launch walkthrough, open **Tour**. Use the arrow keys to move between cards and Escape to exit.

[Welcome screen](../tools/welcome.png) · [Tour preview](../tools/tour.png)

1. Close the game. Select an offline single-player title with no anti-cheat. Drop the rendering executable on the window or use the executable picker. A unique Unreal shipping executable can be selected automatically.
2. Confirm **Graphics API**, **Native DLSS** and **Native FG**. Native FG means the game already offers DLSS Frame Generation. An installed DLL can be unused, and some games support multiple launch modes. Pilot checks executable imports, nearby runtime files and [community reports](https://dlss5-compat.pages.dev/). The lookup is local. **Refresh list** downloads the public data file without sending a game path.
3. Choose one engine. For a first neural rendering test leave **Add FG** and **MFG** off. Use **View files** to inspect exact destinations, file origins and hashes. **Review installation** gives a final summary and requires confirmation.
4. Launch the game normally. When Pilot offers **Launch Vulkan**, use that button for the session-local ReShade layer. A launcher that restarts the game may drop that layer. Pilot does not install a global Vulkan layer.
5. Enter an actual 3D scene. Look for active neural passes and compare the scene with the effect off. Use **Check installation** to verify files and inspect recent logs. File presence alone cannot establish whether neural rendering or FG is active.

### How to read the recommendation

Select **Graphics API** before opening a game to preview engine support. **HELPER** identifies a documented pairing of this engine and its helper. **EXPERIMENTAL** routes remain selectable. Hover to see what is unverified. Unsupported engines are disabled. Selecting a game refines the preview using its architecture and DLSS inputs.

The gold recommendation uses the detected API and native features. Pilot crosses out unsupported APIs from the selected report. When no API is reported, clicking the search link sends the game name and graphics keywords to Google. The report lists known coexisting mods and links to the original entry. Paid profiles show input details for the reported build. A report for another configuration cannot guarantee compatibility.

[API preview](../tools/api-preview.png) · [Lecram MFG preview](../tools/paid-unlock.png) · [Turkey scaling guide](../tools/turkey-guide.png) · [Helper tooltip](../tools/tooltip.png)

**Subnautica 2** is an example based on a community report. Select `Subnautica2-Win64-Shipping.exe`, DX12 and OptiScaler Balanced. Confirm native DLSS and FG in the game. Use Insert to check NR. Try native FG next, then MFG 3× if desired. This example has not been tested in the game.

**Modern Warfare 4** is blocked as protected. Pilot also blocks the unverified GTA VI Windows targets. The detection list cannot establish that an arbitrary title is safe for mods. Do not use any of these profiles for online or protected play.

## Xbox Game Pass

If Windows denies access to the shipping EXE, use the folder picker to select the game's installation folder, its `Content` directory or `Binaries\WinGDK`. You can also drag the folder into Pilot. For example, select `D:\XboxGames\Subnautica 2`. Pilot reads the two matching x64 Xbox manifests and scans nearby files without opening the protected executable. Leave WindowsApps permissions unchanged. Launch the game through Xbox after installation.

The Win64 community report is only a related reference for the WinGDK build. Verify the API and native settings. A successful preview does not guarantee plug-in loading. Turkey native MFG can try an unverified free name when Xbox hides imports. Check **Proxy names and folder** or `NAME_AVAILABLE.txt`. Never overwrite another file. Restore the original proxy name before **Check installation** or **Restore original files**. See [Microsoft's Xbox installation overview](https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/packaging/packaging-flatfileinstall) for the difference between loose game files and protected executables.

## Choosing an engine

| Profile | When to use it | Where to adjust it |
| --- | --- | --- |
| [OptiScaler F5 0.1.43](https://github.com/janblade/OptiScaler-F5-DLSSNR-Multipass/releases/tag/v0.1.43) | First choice for a modern x64 DX12 game. DX11, Vulkan and older titles depend on the selected input path. | Pilot presets, then Insert. Balanced uses 60% strength, 75% working resolution and one pass before SR. |
| RenoDX ShortFuse | Preset A/B build for x64 DX12 with native DLSS. Other paths use a separate experimental D3D12 host. | Home for ReShade. Tune the add-on in its host when using a helper. |
| RenoDX Lecram 10.8 | A ReShade alternative with optional [Bridge](https://github.com/NIGos/dlss5-bridge/releases/tag/v1.4.12) for native DX11/Vulkan. | Home. The Feeder menu uses Alt+C where available. |
| Deep Fried Chicken 7.0.1 (`required/DFC/README.txt`) | First choice for old games without DLSS, particularly DX10 or 32-bit. Provides motion inputs, its own 32-bit bridge and FG. | Home. Check DFC_Universal_Feed for x86. Use borderless or windowed for FG. |
| Stuffed Turkey 0.700.75 (`required/Turkey/README.txt`) | Separate ReShade engine for SR, downscale, NR and FG. DX9 uses TurkeyVK and the local Vulkan layer. The folder name differs from the embedded file version. DX10 and OpenGL are unverified and disabled here. | Open Home → Stuffed Turkey and arm NR **each launch**. Start with Before FrameGen. The StuffedTurkey effect shows the HUD. Choose the multiplier manually and check BASE / GEN / TOTAL. |
| [HSF only 0.14](https://github.com/Capt-Hunter/HSF/releases/tag/v0.14) | Test added frame generation independently, without an NR runtime. | Home → HSF. Verify FRAME GEN, motion, depth and actual FPS. |
| [DLSS5 NR by Lecram v15](https://dlss5nr.pages.dev/) **(Paid, Optional)** | Like ShortFuse, the stable v15 release (15.6.84) uses ReShade. It works with or without native FG on DX12 and Vulkan and includes a host for older APIs and 32-bit games. On supported RTX 40 setups, Pilot can request up to 6× MFG with a compatible unlocker.<br><br>See [paid Lecram setup](#paid-lecram-setup). | Home for NR<br>Shift+Home for ReShade |
| [DLSS5 NR by Lecram v16](https://dlss5nr.pages.dev/) **(Paid, Optional)** | The v16 beta (16.0.0-beta.13) includes the v15 features and adds Reflex 2 (Frame Warp) with native FG on DX12 and Vulkan. Lecram manages setup under **Home → Frame gen**.<br><br>See [paid Lecram setup](#paid-lecram-setup). | Home for NR<br>Shift+Home for ReShade |

The ShortFuse and Lecram builds supply NR. A game-specific RenoDX HDR add-on is a separate optional file for those x64 DX12 profiles. Install only a trusted add-on for the exact game. Use the game’s own settings or ReShade for non-OptiScaler profiles.

- **ShortFuse** supports presets A and B. Select **Compare Presets A and B** to enlarge the AI-generated example. Compare the hood and puddle reflections. Start with B for smoother motion or try A for more reflection detail. Check shadow stability in the game while moving the camera.
- **Turkey** writes the first-pass slider value as an experimental preference. Confirm the selection under **Home → Stuffed Turkey → Neural Rendering** on each launch.
- **Paid Lecram** requires a [matching package](#paid-lecram-setup). See [RTX 40 settings](#paid-lecram-and-rtx-40) for multiplier controls.

## Engine setup

**One download** includes Pilot, OptiScaler F5 and its legacy host, RenoDX ShortFuse, free Lecram 10.8, HSF, Feeder, Bridge, MFG helpers, DXVK, dgVoodoo, PresentMon and both Radeon Windows packages. Extract the entire ZIP. Pilot selects the files for your hardware and game.

**Inside `required/`** you’ll find `ShortFuse/`, `HSF/official/`, `Components/Feeder/`, both RTX runtime variants and the other engine files. On GeForce, Pilot downloads LumeniteFX and iMMERSE from their authors and can retrieve missing components. Leave Pilot open until setup finishes.

**Upgrading** — Keep `profiles/`. Update the executable, bundled metadata and entire `required/HSF/` folder for HSF 0.14. Keep your other existing packages. Pilot moves older packages from `required files/` into empty engine folders and fills missing shared dependencies. Conflicts stay in the old folder.

**Deep Fried Chicken and Stuffed Turkey** use the author's Discord. Select the engine, then **Download from Authors Discord** to open the [Chicken release](https://discord.com/channels/1543931653976498207/1543936250657120366/1569410856607817810) or [Turkey release](https://discord.com/channels/1543931653976498207/1543936250657120366/1576527513423708261). Server membership is required. Drop the downloaded archive onto Pilot or save it in `required/` and restart.

| Engine | Original archive |
| --- | --- |
| Deep Fried Chicken 7.0.1 | `Deep-Fried-Chicken-v7.0.1.7z` |
| Stuffed Turkey 0.700.75 | `Stuffed-Turkey_v0.700.75.7z` |

Pilot keeps existing files. When upgrading HSF, replace the entire `required/HSF/` folder from the new ZIP, including HSF.ini. Keep your purchased packages and profiles. No game files change until you approve an installation. Paid Lecram packages are never fetched.

## Paid Lecram setup

Pilot does not include or download Lecram’s paid add-ons or their `nr-host64.exe` files. [Lecram’s website](https://dlss5nr.pages.dev/) explains both versions. Visit [Buy Me a Coffee](https://buymeacoffee.com/lecram) for support and download details. If you own a supported version, select **Lecram v15/v16 Setup → Open folder** on the GeForce screen. Extract the complete add-on into the matching folder beside `DLSS5 Pilot.exe`.

| Purchased version | Folder |
| --- | --- |
| Lecram v15.6.84 | `required/Lecram15/` |
| Lecram v16.0.0-beta.13 | `required/Lecram16/` |

Keep each release’s `dlss5-nr.build.json` and `dlss5-nr-host/` together at the top of its folder. You can also put the original add-on ZIP directly in `required/`. Restart Pilot after adding files. For later releases, replace the entire extracted folder. Pilot checks the version, manifest and both copies of the add-on at startup. It flags unrecognized builds for review because a matching manifest cannot authenticate the host. ZIP imports require a known release.

**Lecram v15/v16 Setup** and **Library** show the full paths and whether Pilot recognized each release. A disabled card can mean the package is missing, incomplete or from a different build. Check the version in `RELEASE-NOTES.md`. Keep the host supplied with that exact version. If security software blocks a file, leave it quarantined and contact the author. No paid files need to be uploaded to Pilot or GitHub.

## NVIDIA runtime files

Pilot installs **ReShade 6.8.0 with add-on support** on NVIDIA profiles that use ReShade. It installs the files and settings required by the selected engine after you review the plan. Install only one engine at a time. Paid add-ons are separate.

Keep `required/` next to Pilot. Starting with v1.5.11, the executable reads the runtime files there. To repair missing files offline, keep the matching release ZIP beside the executable or one folder above. Otherwise Pilot requests the missing parts of the same release from GitHub. It checks each recovered file against its built-in SHA-256 digest and leaves existing files untouched. If an existing file is damaged, move it aside and restart Pilot.

- **RTX 50** uses the local NVIDIA-signed neural rendering runtime offline.
- **RTX 20, 30 and 40** use the bundled unsigned ShortFuse compatibility build. Pilot downloads the unsigned ShortFuse compatibility build from [janblade’s release](https://github.com/janblade/dlssnr-runtimes/releases/tag/310.9.16) if a matching local copy is missing. Pilot checks the 198 MB ZIP and the extracted DLL against pinned SHA-256 hashes before storing it. Restart to retry a failed download or use the manual sources below.
- **Radeon** skips NVIDIA setup. The bundled Latewarp DLL is used only for compatible HSF profiles.

| File | What it does | Where to get it if missing |
| --- | --- | --- |
| `nvngx_dlssnr.dll` | Neural rendering. HSF alone does not need it. | **RTX 20, 30, 40** — ShortFuse’s pinned compatibility build in the [RenoDX Discord](https://discord.com/invite/renodx). It is unsigned. **RTX 50** — the NVIDIA build in [janblade’s 310.9.16 archive](https://github.com/janblade/dlssnr-runtimes/releases/tag/310.9.16). |
| `nvngx_dlss.dll` | DLSS Super Resolution and DLAA on profiles that supply an upscaler | [NVIDIA DLSS 310.9.16](https://github.com/NVIDIA/DLSS/tree/v310.9.16/lib/Windows_x86_64/rel) |
| `nvngx_dlssg.dll` (Optional) | DLSS Frame Generation and Multi Frame Generation | [NVIDIA DLSS 310.9.16](https://github.com/NVIDIA/DLSS/tree/v310.9.16/lib/Windows_x86_64/rel) |
| `nvngx_dlssd.dll` (Optional) | Ray Reconstruction. Pilot keeps this in the library and leaves the game’s copy alone. | [NVIDIA DLSS 310.9.16](https://github.com/NVIDIA/DLSS/tree/v310.9.16/lib/Windows_x86_64/rel) |
| `sl.interposer.dll`, `sl.common.dll` (Optional) | Streamline loader and shared services | [NVIDIA Streamline 2.14.16](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16), `bin/x64` |
| `sl.dlss.dll`, `sl.dlss_g.dll`, `sl.dlss_d.dll` (Optional) | Streamline plug-ins for Super Resolution, Frame Generation and Ray Reconstruction | [Streamline 2.14.16](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |
| `sl.reflex.dll`, `sl.pcl.dll`, `NvLowLatencyVk.dll` (Optional) | Reflex latency controls, latency markers and Vulkan support | [Streamline 2.14.16](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |
| `sl.deepdvc.dll`, `nvngx_deepdvc.dll`, `sl.directsr.dll`, `sl.nis.dll`, `sl.nvperf.dll` (Optional) | Digital Vibrance, DirectSR, Image Scaling and performance services | [Streamline 2.14.16](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16) |
| `nvngx_latewarp.dll` (Optional) | Reflex 2 Frame Warp for HSF. | Pilot includes the NVIDIA 310.7.0 file and verifies it before use. |

For manual setup, put matching DLLs in `required/Runtimes` and restart Pilot. A matching hash identifies the expected build. It does not establish safety or guarantee compatibility.

## AMD Radeon

On a supported Radeon system, Pilot shows **DLSSNR-AMD** in the main window and hides GeForce controls. The first Radeon launch offers a 20-step walkthrough. Replay it with **Tour**. On a mixed system Pilot prefers a supported GeForce RTX card. RDNA 4 is supported by the upstream package. RDNA 3 and 3.5 are experimental.

| Game API | 64-bit | 32-bit |
| --- | --- | --- |
| DX9 | DXVK and local Vulkan layer | DXVK and local Vulkan layer |
| DX10, DX11 | Native Direct3D with ReShade | Native Direct3D with ReShade |
| DX12 | Native Direct3D with ReShade | No native support |
| Vulkan | Local Vulkan layer | Local Vulkan layer |

1. Choose the API the game uses under **Graphics API**. Pilot can suggest an API from local game files. GeForce compatibility reports do not limit Radeon choices. OpenGL and native 32-bit DX12 are unavailable. For an existing 32-bit vkd3d-proton setup, use the Vulkan path only if the game already presents through Vulkan.
2. Choose **RenoDX** for RenoDX-style processing or **Original** for DLSSNR-AMD’s own processing. Both use the same ReShade feeder. Start with **Small FP8** and one full-resolution pass. To compare **Silver Aardwold**, keep the scene and other settings the same.
3. **Balanced** uses 75% model resolution and 80% strength. **Performance** uses 50% resolution and 70% strength. For a custom profile, choose 33–100% resolution, 0–100% strength and 1–3 passes. Lower model resolution first if the game slows down.
4. Select **View Files** for a preview or **Review installation** to prepare and confirm the package. The release reads the verified model source from `required/Runtimes/Pilot/RTX50/nvngx_dlssnr.dll`. If missing, Pilot restores only that source before extracting models. A source build without the file prompts for the original 310.9.16 DLL. Pilot uses the matching [TheAutomatic Windows preview](https://github.com/TheAutomatic/DLSSNR-AMD/releases/tag/v0.1.2m1) in `required/AMD/0.1.2m1`, downloads it if missing, verifies the archive, then runs its model reader. The reader extracts model data without installing the source DLL in the game.
5. Check the file list and confirm installation. This integration uses the upstream ReShade 6.9.1 feeder, the standard CC_SMALL_FP8 and CC_SILVER_AARDWOLD networks and the packaged motion shaders. Optimized delta models and the alternate OptiScaler installer are outside this profile. Press **Home** in game and open **Add-ons**. **Ctrl+F11** switches networks. In RenoDX mode, **F6** toggles NR for the current session.
6. In **But Will It Run?**, choose your output resolution and target FPS. Use [Run Benchmark](PERFORMANCE.md#capture-in-game-fps) or **Ctrl+Shift+F8** to capture the same scene before and after enabling NR, keeping frame generation off. If the game offers its own generation, choose the matching 2×, 3× or 4× setting in Pilot and turn it on in game for the third reading. This choice only changes estimates and capture steps. Pilot installs no generator for Radeon.
7. Close the game and use **Installations** to check or restore managed files. Restore before switching Pilot profiles. Keep `profiles` for recovery. This package is for noncommercial use. Its original LICENSE and NOTICE accompany the AMD files.

## FG and MFG

- **Native FG** keeps the game's normal control. **Add FG** requests a 2× provider for games lacking it. **MFG** requests a higher multiplier and includes a provider when needed. Check the actual FPS counter. A requested multiplier can be unavailable or capped.
- F5 uses its integrated path. Other ReShade profiles can use [MFG Unlock 2.1.1](https://github.com/mavismmg/MFGAdaUnlock-RenoDx/releases/tag/2.1.1), usually Ctrl+Home. The x86 DX9/DX11 alternative with DXVK and its own helper is experimental. HSF uses its own MFG support on the 4090.
- Chicken offers DLSS-G 2× and its own interpolator for 3× or 4× on the 4090. Confirm the correct engine in ReShade. Supply the optional AMD FSR runtime separately if needed. For native FG with MFG requested, Pilot keeps Chicken's FG off.
- Turkey puts its private bridge and 64-bit runtimes in DLLs-SideDish or the flat x86 host64 directory. For native MFG only, the optional native proxy is offered on x64 DX12 using a free supported import. Xbox fallback tries version.dll then winmm.dll and lists free alternatives. Turkey can retain the game's limits on unsupported Streamline builds.
- **Use HSF 0.14** is optional with ShortFuse or free Lecram even when the game offers FG. Turn off in-game FG before using HSF. Pilot excludes the separate MFG unlocker and optional Bridge. The [HSF guide](https://github.com/Capt-Hunter/HSF/blob/main/docs/user-guide.md) flags OptiScaler as a conflict. Combining HSF with Chicken or Turkey is disabled as a conservative choice because those engines have their own FG paths. HSF support alongside a RenoDX HDR mod does not guarantee compatibility with every neural add-on.
- HSF supports DX9, DX11, DX12, Vulkan and experimental OpenGL. There is no HSF DX10 path. HSF locks generation on. Start at 3× for RTX 40 or 2× on other supported series. OpenGL is limited to 2× FG. With optical flow, 5× and 6× can reduce base FPS. For the helper paths use windowed or borderless. Keep Generic Depth active. HSF prefers iMMERSE LaunchPad for flow. The generated preset enables it or falls back to Lumenite Kernel. For DX12, restart once when prompted. Direct DX9 uses HSF only. The RenoDX DX9 combination uses a DX11 translation layer.

## Paid Lecram and RTX 40

For 64-bit DX11, DX12 and Vulkan, **MFG Unlocked** supports requests from 3× through 6× for paid Lecram v15 and v16. Pilot hides the multiplier when it must be set entirely in game. Pilot looks for successful mod entries for the selected API. It prefers MFG Unlock 2.1.1 (ReShade add-on), including for untested games. Only a report listing MFG Unlocker without MFG Unlock selects [MFG Unlocker 1.8.2](https://github.com/dashdogy/MFG-Unlocker/releases/tag/v1.8.2). Pilot fetches the original ZIP into `required/MFG`. Use Backspace to set the multiplier with this alternative. An amber notice indicates no successful entry for the selected API. A related Win64 report retains its mod result with a separate Game Pass caveat. A community report cannot confirm the exact GPU, mod version or combination.

If the game offers native FG, enable it in the game's graphics settings. Leave NR Frame Generation off. Pilot prioritizes native FG and keeps the RTX 40 unlocker available on supported routes. A related Win64 report triggers the same precaution with a Game Pass reminder. Without native FG, NR can supply generation on DX12 and the external provider handles DX11 or Vulkan. HSF is a separate option with its own MFG unlock and Monitor. It can add FG where absent.

## Reflex 2 Frame Warp beta

**Paid Lecram v16** manages its own setup. The checked, disabled indicator means Pilot leaves the Frame Warp setting and Latewarp DLL alone. Check **Home → Frame gen** for availability. With native FG, v16 supports Frame Warp on DX12 and Vulkan.

**HSF 0.14** supports Reflex 2 on x64 DX12 games with active DLSS. Keep ReLimiter off. Select **Prepare Reflex 2 Frame Warp**, then use **Home → HSF → REFLEX 2 BETA** in game. It starts off. Use **PROTECT GAME HUD** if the interface moves with the camera.

Under **FG ENGINE**, switch between DLSS-G, XeMFG and experimental [Apex Compute ANR](https://github.com/apex-compute/ANR/releases/tag/FG-V.B20). Start at 2× and compare motion before trying up to 6×. Pilot puts the ANR provider in `HSF_anr/` next to `HSF.ini` and excludes installer scripts. Restart only if HSF prompts you. Never use HSF in games with online anti-cheat.

HSF starts with Reflex 2 off. Restart the game if prompted and enable **REFLEX 2 BETA** in HSF. Watch for HUD movement and smearing at the edges. As described in the [HSF installer guide](https://github.com/Capt-Hunter/HSF/blob/main/docs/installers.md), HSF may make a second copy in a game runtime folder. Its log identifies that location. Pilot does not remove this extra copy automatically. Preserve any file originally supplied by the game.

## Verification and recovery

If an engine preview fails, select the engine again. Pilot saves diagnostic details locally in `profiles/errors.log` when writable. Review it for private paths before sharing.

Check the game’s own FPS counter or [capture a run](PERFORMANCE.md#capture-in-game-fps) to confirm the requested multiplier. **Test Hardware** runs a synthetic workload. **Calibrate** also accepts manual readings.

To change the engine or package, close the game and use **Installations → Open profile → Restore original files** first. Pilot refuses to overwrite existing files. It removes its own files, archives changed managed copies in `profiles\saved` and leaves unrelated files and game-created logs alone. Keep the profiles folder for recovery. If a store update has changed files, review the archive before resuming play.

**Export**, when available, stages files outside the game without registering a restorable installation. Use direct installation for a profile you want Pilot to restore. Keep third-party binaries private.
