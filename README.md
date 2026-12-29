<p align="center">
  <img src="tools/dlss5-pilot.png" alt="DLSS5 Pilot" width="560">
</p>

**DLSS5 Pilot** helps you set up neural rendering (NR) and frame generation (FG) in offline single-player games on Windows. Compare compatible engines, preview every file before installation, and measure the result in the same scene. Pilot keeps a record of each installation so you can restore the original files.

[Setup](docs/PUBLIC.md) · [Choosing an engine](#choosing-an-engine) · [Game Pass](docs/GUIDE.md#xbox-game-pass) · [Performance](docs/PERFORMANCE.md) · [Developer guide](docs/DEVELOPMENT.md)

> [!WARNING]
> Use Pilot only with offline single-player games that have no anti-cheat. Pilot blocks known protected titles, but it cannot detect every restriction. Check that your game allows mods before installing.

## Getting started

You’ll need **64-bit Windows**, a **GeForce RTX 20–50 series** or [supported AMD Radeon](docs/GUIDE.md#amd-radeon) GPU and the components for your chosen engine. For neural rendering, check that your NR runtime supports your GPU. HSF can run frame generation on its own.

1. **Download the Windows x64 ZIP** from [GitHub Releases](https://github.com/itsdinkd/DLSS5-Pilot/releases/latest) and extract the entire archive to a writable folder. Launch `DLSS5 Pilot.exe` from there. The executable is self-contained and unsigned.

   To build it yourself, install the .NET 10 SDK and run this command in PowerShell from the repository root.

   ```powershell
   .\build.ps1 -Restore -Publish
   ```

2. **Add your components.** Launch Pilot with internet access. It [prepares engine files](#engine-setup) in the background. Wait for setup to finish before reviewing a game.
3. **Keep the folders together.** Leave `data`, `required` and `profiles` beside the executable. **Keep `profiles` across updates.** It holds your installation receipts, archived files and calibration history.

## First installation on NVIDIA

1. Close the game and drop its rendering executable onto Pilot. For [Xbox Game Pass](docs/GUIDE.md#xbox-game-pass), select the game folder instead.
2. Confirm **Graphics API**, **Native DLSS** and **Native FG** against the settings you use in the game. Pilot’s recommendation draws on detected files and community reports.
3. Choose one engine. For a first NR test, leave **Add FG** and **MFG** off. Check **View files**, then confirm the plan in **Review installation**.
4. Launch the game normally, or use **Launch Vulkan** when offered. In a 3D scene, compare the effect on and off. **Check installation** shows file and log evidence.

## Choosing an engine

The table shows the NVIDIA profiles. Radeon systems use the separate [DLSSNR-AMD setup](docs/GUIDE.md#amd-radeon) for DX9, DX10, DX11, DX12 and Vulkan.

Select a graphics API to preview the choices before opening a game. **HELPER** means the engine and helper are documented together. Hover over **EXPERIMENTAL** to see what still needs testing.

| Engine | When to try it | In-game controls |
| --- | --- | --- |
| OptiScaler F5 | Start here for a modern 64-bit DX12 game. Try Balanced first. | Insert |
| RenoDX ShortFuse | Try presets A and B on DX12 with native DLSS. | Home |
| RenoDX Lecram 10.8 | Use ReShade with an optional Bridge for DX11 or Vulkan. | Home<br>Alt+C for Feeder |
| Deep Fried Chicken | Start here for older games without DLSS, especially DX10 or 32-bit games. | Home |
| Stuffed Turkey | Adjust scaling, NR and FG together. Enable NR each time you launch. | Home → Stuffed Turkey |
| HSF only | Add frame generation without an NR runtime. | Home → HSF |
| [DLSS5 NR by Lecram v15](https://dlss5nr.pages.dev/) **(Paid, Optional)** | Like ShortFuse, the stable v15 release uses ReShade. It works with or without native FG on DX12 and Vulkan and includes a host for older APIs and 32-bit games. On supported RTX 40 setups, Pilot can request up to 6× MFG with a compatible unlocker.<br><br>See [paid Lecram setup](#paid-lecram-setup). | Home for NR<br>Shift+Home for ReShade |
| [DLSS5 NR by Lecram v16](https://dlss5nr.pages.dev/) **(Paid, Optional)** | The v16 beta includes the v15 features and adds Reflex 2 (Frame Warp) with native FG on DX12 and Vulkan.<br><br>See [paid Lecram setup](#paid-lecram-setup). | Home for NR<br>Shift+Home for ReShade |

The [engine guide](docs/GUIDE.md#choosing-an-engine) covers presets, supported versions, multi-frame generation (MFG) and Frame Warp.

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

Keep each release’s `dlss5-nr.build.json` and `dlss5-nr-host/` together at the top of its folder. You can also put the original add-on ZIP directly in `required/`. Restart Pilot after adding files. For later releases, replace the entire extracted folder. Pilot checks the version, manifest and both copies of the add-on at startup. It flags unrecognized builds for review because a matching manifest cannot authenticate the host. ZIP imports require a known release. See the [setup guide](docs/GUIDE.md#paid-lecram-setup) if the engine stays disabled.

## NVIDIA runtime files

Pilot installs **ReShade 6.8.0 with add-on support** on NVIDIA profiles that use ReShade. It installs the files and settings required by the selected engine after you review the plan. Install only one engine at a time. Paid add-ons are separate.

Keep `required/` next to Pilot. Starting with v1.5.11, the executable reads the runtime files there. To repair missing files offline, keep the matching `DLSS5-Pilot-v1.5.11-win-x64.zip` beside the executable or one folder above. Otherwise Pilot requests the missing parts of the same release from GitHub. It checks each recovered file against its built-in SHA-256 digest and leaves existing files untouched. If an existing file is damaged, move it aside and restart Pilot.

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

## Measure performance

Open **But Will It Run?** to estimate rendered FPS and compare NR passes. For actual measurements, [set up PresentMon](docs/PERFORMANCE.md#capture-in-game-fps) and use **Run Benchmark** or press **Ctrl+Shift+F8** in the game for each step. Return to the same scene between steps so the comparison reflects your settings.

After a complete in-game benchmark, choose **Export to Pilot Benchmarks** to review and publish your results, or **Save report** to keep a local JSON file. [Pilot Benchmarks](https://dlss5-pilot-benchmarks.choicebatch16.chatgpt.site) accepts saved reports and lets you compare runs by game, engine and graphics API. **But Will It Run?** uses median FPS from at least three distinct matching runs. [See what’s shared](docs/PERFORMANCE.md#community-benchmarks).

## Restore or switch engines

Close the game and select **Installations → Open profile → Restore original files** before changing engines or packages. Pilot archives changed managed files in `profiles\saved`. See [verification and recovery](docs/GUIDE.md#verification-and-recovery) if a game update changed files or the effect never appeared.

## Development

See the [developer guide](docs/DEVELOPMENT.md) for build instructions and test coverage, [architecture](docs/ARCHITECTURE.md) for how Pilot selects and installs files, and the [roadmap](docs/ROADMAP.md) for proposed work.

## Third-party software

Pilot brings together independent rendering engines, graphics libraries, shaders and performance tools. The [third-party notices](THIRD-PARTY-NOTICES.md) credit their authors, link to the projects and explain which files and licenses belong with each package.

## Cache and storage

Pilot keeps its files beside `DLSS5 Pilot.exe` in a writable folder. Paths below start at that folder.

| Location | Contents |
| --- | --- |
| `data/compatibility.json` | Local game compatibility cache. **Refresh list** replaces it. |
| `required/` | Engine packages, ReShade, NVIDIA 310.9.16 and `Components/Streamline`. |
| `required/Runtimes/Pilot/` | GPU-specific NR runtime and bundled license texts. |
| `required/AMD/0.1.2m1/` | Radeon archives, extracted dependencies and locally prepared model data. |
| `profiles/` | Installation receipts, tour state and optional `errors.log`. |
| `profiles/performance/` | Private local calibration and completed benchmark runs. |
| `profiles/saved/` and `profiles/exports/` | Archived managed files and manually exported packages. |

**Keep the entire `profiles` folder when updating.** Receipts and diagnostic logs can contain local paths. Share only the JSON produced by **Save report**. Community estimates stay in memory.
