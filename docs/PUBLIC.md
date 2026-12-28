# Setup and public staging

[README](../README.md) · [Engine guide](GUIDE.md) · [Build and test](DEVELOPMENT.md#build-and-test)

## Installing prerequisites locally

Use 64-bit Windows with a GeForce RTX 20–50 series GPU or follow the [separate AMD setup](GUIDE.md#amd-radeon). Confirm that the NR runtime supports your GPU before using neural rendering. HSF alone needs no NR runtime. Pilot is an unofficial community tool. The executable is unsigned.

Download the Windows x64 ZIP from [GitHub Releases](https://github.com/itsdinkd/DLSS5-Pilot/releases/latest) and extract it before launching Pilot. The public executable includes NVIDIA DLSS 310.9.16, Streamline 2.14.16 and ReShade 6.8.0. Paid Lecram add-ons are always separate.

To build the self-contained executable from source, install the .NET 10 SDK and run `.\build.ps1 -Restore -Publish` in PowerShell from the project root.

1. Use a writable folder. Keep `DLSS5 Pilot.exe`, `data`, `required files` and `profiles` together. Preserve `profiles` across updates for recovery and calibration.
2. Run Pilot. On GeForce, Pilot prepares the [NVIDIA dependencies](GUIDE.md#nvidia-runtime-files) automatically. RTX 50 uses the embedded signed NR runtime. On RTX 20–40, the first launch downloads the matching unsigned ShortFuse DLL from GitHub if needed. For offline or source builds, place compatible DLLs under `required files/Runtimes` and restart. Keep the original filenames.
3. Obtain the selected engine and its dependencies from their publishers. Match the file paths under `required files` to the keys in `data\components.json`, `data\options.json` and `data\launchpad.json`. These catalogs contain hashes, not binaries. Check the preview for additional shaders or helper files.
4. If you own a supported paid Lecram build, place its original add-on ZIP in `required files` and restart. You can also use the [extracted folders](#paid-lecram). Both paid versions are optional. Leave those cards disabled if you use a free engine.
5. Restart after adding files. Review the selected profile. For a missing file, check the indicated relative path. For a hash mismatch, verify the release version and restore the matching original file. Never edit catalog hashes to accept a different build.

Radeon skips the NVIDIA runtime pack. The AMD setup downloads its separate verified Windows archive only on request. Review [third-party terms](../THIRD-PARTY-NOTICES.md) before any public distribution.

## Paid Lecram

The public package contains empty folders for both [paid Lecram versions](GUIDE.md#paid-lecram-setup). It includes neither paid host. On GeForce, choose **Paid add-on setup → Open folder** and extract your purchase into `required files/Lecram Paid DLSS5 NR v15/` or `required files/Lecram Paid DLSS5 NR v16/`. To update, replace the contents of the matching folder and restart Pilot. Check the first heading in `RELEASE-NOTES.md` for the exact version. Pilot also accepts the original ZIP under `required files/`. Only builds with matching file hashes are recognized.

## Component versions and verification

Pilot searches nested folders under `required files/Runtimes` for original names and reviewed hashes. A matching local copy takes priority over legacy paths. Pilot excludes the older Streamline 2.12 Latewarp plug-in. See [Frame Warp](GUIDE.md#reflex-2-frame-warp-beta) for the separate HSF option.

[NVIDIA’s 310.9.16 release](https://github.com/NVIDIA/DLSS/tree/v310.9.16/lib/Windows_x86_64/rel) provides the signed SR, Ray Reconstruction and FG binaries for `required files/NVIDIA 310.9.16/`. Pilot catalogs Ray Reconstruction and leaves the game's implementation alone. Matching a hash identifies a build. It cannot establish safety or official hardware support.

The reviewed HSF ZIP matched the author’s SHA-256 digest. Chicken's files matched the local 7.0.1 manifest. Turkey's hashes identify the specific copy used to build the catalog. Check the versioned README paths in the [engine table](GUIDE.md#choosing-an-engine).

The component catalog lists [ReShade with add-on support](https://reshade.me/), [Streamline](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16), [Feeder](https://github.com/jlrouzies-fr/DLSS5-Feeder/releases/tag/v2.0.0), a [Feeder-compatible OptiScaler build](https://github.com/jlrouzies-fr/OptiScaler-DLSSNR-PreSR-Multipass/releases/tag/v0.8.93), [LumeniteFX](https://github.com/lumenitefx/LumeniteFX), [dgVoodoo](https://github.com/dege-diosg/dgVoodoo2/releases/tag/v2.87.8) and [DXVK](https://github.com/doitsujin/dxvk/releases/tag/v3.2.1). The preview identifies each selected dependency. Older API paths are experimental.

## Public staging

**Use the [reviewed runtime inputs](DEVELOPMENT.md#runtime-builds) and publish with `-PublicRuntimes`.** Public staging rejects both a plain build and a private `-BundleRuntimes` build.

From the project root, publish the reviewed Pilot build first. Check that the five JSON files contain only public catalog and compatibility data. Inspect the file list before staging.

~~~powershell
.\build.ps1 -PublicRuntimes -Publish
.\tools\stage-public.ps1 -Preview
.\tools\stage-public.ps1
~~~

Each run creates a fresh `public-stage-…` folder. It contains `DLSS5 Pilot.exe`, third-party notices, licenses and five JSON files under `data`. The prerequisite directories start empty. The script never uploads anything. Review the printed directory before packaging it. Keep the development tree, paid add-ons, standalone vendor binaries, profiles, logs and personal exports private.
