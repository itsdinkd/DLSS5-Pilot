# Third-party software and credits

[DLSS5 Pilot](README.md) prepares profiles for independently maintained projects. The tables identify the projects, authors and sources used by Pilot. Each component retains its own license and notices. A listing here does not grant redistribution rights or imply endorsement.

## Neural rendering and game integration

| Project | Contributors and use |
| --- | --- |
| [ReShade](https://github.com/crosire/reshade) | Patrick Mours (crosire) and contributors. Add-on host, Vulkan layer and shader framework. [6.8.0 license](https://github.com/crosire/reshade/blob/v6.8.0/LICENSE.md). |
| [RenoDX](https://github.com/clshortfuse/renodx) | Carlos Lopez (ShortFuse) and contributors. Add-on framework, shader utilities, ShortFuse neural rendering add-on and the separate unsigned compatibility runtime with hashes documented by [OpenNR](https://github.com/clshortfuse/openNR) and shared via [RenoDX Discord](https://discord.com/invite/renodx). |
| [DLSS5 NR by Lecram](https://dlss5nr.pages.dev/) | Lecram. Free 10.8 and separately purchased v15 and v16 builds. The paid add-ons and their hosts are supplied by their owners. Keep the author's THIRD-PARTY-NOTICES.txt with the purchase. |
| [OptiScaler](https://github.com/optiscaler/OptiScaler) and [F5](https://github.com/janblade/OptiScaler-F5-DLSSNR-Multipass) | The OptiScaler team, contributors and janblade. Upscaler integration, multiple NR passes and frame generation. See also [janblade’s runtime archive](https://github.com/janblade/dlssnr-runtimes) for the NVIDIA NR build. |
| [DLSS5-Feeder](https://github.com/jlrouzies-fr/DLSS5-Feeder), [OptiScaler NR host](https://github.com/jlrouzies-fr/OptiScaler-DLSSNR-PreSR-Multipass) and [DLSS5 Bridge](https://github.com/NIGos/dlss5-bridge) | jlrouzies-fr, NIGos and contributors. Rendering inputs, helper processes and API bridging. |
| Deep Fried Chicken | Alexander. The 7.0.1 package supplies the ReShade add-on, motion inputs, interpolation and 32-bit bridge. See the package README and notices. |
| Stuffed Turkey | Stuffed Turkey maintainers. Scaling, neural rendering, generation, TurkeyVK and native proxy. The package README credits Kaido, Shodan and Stan80 for motion work. |
| [DLSSNR-AMD](https://github.com/TheAutomatic/DLSSNR-AMD) | TheAutomatic, [mochizuki0323](https://gitlab.com/mochizuki0323/DLSSNR-AMD), wilsjo2 and contributors. Windows Vulkan and Direct3D processing, ReShade feeder, model reader and AMD kernels. TheAutomatic’s release is noncommercial. Keep its full LICENSE and NOTICE, including every required notice. Pilot copies those originals to the AMD installation. |

## Graphics APIs, drivers and tools

| Project | Contributors and use |
| --- | --- |
| [DLSS SDK 310.9.16](https://github.com/NVIDIA/DLSS/tree/v310.9.16) and [Streamline 2.14.16](https://github.com/NVIDIA-RTX/Streamline/tree/v2.14.16) | NVIDIA Corporation and Streamline contributors. Super Resolution, DLAA, Ray Reconstruction, Frame Generation, Reflex, NGX, Image Scaling, CUDA and related interfaces. [RTX SDK terms](https://github.com/NVIDIA/DLSS/blob/v310.9.16/LICENSE.txt), [Streamline license](https://github.com/NVIDIA-RTX/Streamline/blob/v2.14.16/license.txt) and [additional notices](https://github.com/NVIDIA-RTX/Streamline/blob/v2.14.16/3rd-party-licenses.md). The optional Latewarp 310.7.0 runtime from THE FINALS is supplied for HSF Reflex 2. |
| [ANR FG V.B20](https://github.com/apex-compute/ANR/releases/tag/FG-V.B20) | Apex Compute and contributors. Neural frame generation provider for HSF 0.14. |
| [HSF](https://github.com/Capt-Hunter/HSF) | Capt-Hunter and contributors. Frame generation, monitor and optional Reflex 2. Preserve HSF's noncommercial license and its licenses directory. Its credits include kibblerz (DLSS5 ReShade AIO), JeanueOW (Reflex2Warp), [chasmlol](https://github.com/chasmlol/reflex2-framewarp-reshade), BarbatosAWLS, Tsuda Kageyu (MinHook), Omar Cornut (Dear ImGui) and the Barlow Project authors. |
| [MFG Unlock](https://github.com/mavismmg/MFGAdaUnlock-RenoDx) and [MFG Unlocker](https://github.com/dashdogy/MFG-Unlocker) | ImDreamt, mavismmg, Michael Robles (dashdogy), nefh and contributors to the associated generation paths. |
| [LumeniteFX](https://github.com/lumenitefx/LumeniteFX), [iMMERSE](https://github.com/martymcmodding/iMMERSE) and VORT | Afzaal, Pascal Gilcher (Marty McFly), Vortigern and shader contributors. Motion, depth and optical-flow inputs. |
| [DXVK](https://github.com/doitsujin/dxvk), [dgVoodoo2](https://github.com/dege-diosg/dgVoodoo2), [Vulkan](https://www.vulkan.org/) | Philip Rebohle (doitsujin) and DXVK contributors, Dege and the Khronos Group. Translation layers, legacy API support and Vulkan headers and loader. |
| [Windows and .NET](https://github.com/dotnet/wpf), [DirectX](https://github.com/microsoft/DirectX-Headers), AMD and Intel | Microsoft and .NET contributors for WPF, Direct3D and DXGI. Advanced Micro Devices, Mesa and ACO contributors for Radeon computing and shader compilation. Intel for XeSS, XeFG and [PresentMon](https://github.com/GameTechDev/PresentMon) capture. |
| [Community compatibility reports](https://dlss5-compat.pages.dev/) | Compatibility database maintainers and players who contributed observations. Reports are advisory. [Performance notes](docs/PERFORMANCE.md) identify the reference observations. |
| OpenAI Sites, [Cloudflare Workers](https://developers.cloudflare.com/workers/), [D1](https://developers.cloudflare.com/d1/), [Vinext](https://github.com/cloudflare/vinext), React and Drizzle contributors | Hosting, storage, web interface and database migrations for Pilot Benchmarks. |

The Windows ZIP includes engine files and their accompanying license texts for noncommercial use. Keep the included notices and licenses with the files. Source for [OptiScaler F5 0.1.43](https://github.com/janblade/OptiScaler-F5-DLSSNR-Multipass/tree/v0.1.43) and [OptiScaler NR 0.8.93](https://github.com/jlrouzies-fr/OptiScaler-DLSSNR-PreSR-Multipass/tree/v0.8.93) is available from their respective projects. Pilot fetches LumeniteFX and iMMERSE directly from their authors. [RankFTW](https://github.com/RankFTW/rhi-repo/releases) hosts the pinned free RenoDX downloads. The [ReShade shader header](https://github.com/crosire/reshade-shaders) is CC0. Alexander’s Deep Fried Chicken is for personal, noncommercial use. Use the author’s original package. Neither it nor Stuffed Turkey is mirrored in the public release.

## Keeping notices with the files

The Windows release incorporates NVIDIA DLSS SDK 310.9.16, Streamline 2.14.16 production components and ReShade 6.8.0. The NVIDIA components are provided for use with Pilot under the accompanying NVIDIA terms. Preserve all proprietary notices. Do not redistribute the SDK separately. NVIDIA does not sponsor or endorse Pilot.

The release includes the NVIDIA, Streamline and ReShade terms in `required/Runtimes/Pilot/notices`. Component-specific licenses also remain under `required/Components/Streamline` and in the original packages. Keep those files and the corresponding source and license references when preparing a distribution. Check the terms of each specific release, especially the unofficial compatibility runtime, paid add-ons, shader collections and noncommercial packages. Do not treat this index as a substitute for the full license texts.
