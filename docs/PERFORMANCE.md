# But Will It Run?

[Panel preview](../tools/performance.png) · [Developer guide](DEVELOPMENT.md)

Use the link beside the engine tiles or scroll below the in-game guide. Pilot starts with an example of 90 FPS at 2560 × 1440. Selecting a game checks the installation plan and available generation options. It does **not** measure that game's FPS. The calculator never changes the install plan.

## Capture in-game FPS

Pilot fetches PresentMon automatically on first launch. For manual setup, use the official [PresentMon 2.6.1 x64 console executable](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1) at `required files/PresentMon/PresentMon-2.6.1-x64.exe`. Pilot verifies its SHA-256 before each launch. The desktop overlay and a system-wide installation are unnecessary.

1. Select the actual game executable, API, engine, resolution and generation settings in Pilot. Start the game yourself and load a repeatable scene. Close other benchmarking tools.
2. Leave Pilot open or minimized. With NR and FG off, press **Ctrl+Shift+F8** while playing. After three seconds, one beep marks the start of a 20-second trace. Stay in the same scene until the end cue.
3. Two beeps mean the step succeeded. Enable NR with generation still off, close the settings menu and press **Ctrl+Shift+F8** again. HSF alone skips the NR step and goes straight to generation.
4. If you hear two beeps again, enable the selected generation multiplier and repeat. Three beeps confirm that Pilot saved the run. The next press starts a fresh baseline, so turn NR and FG off first.

A low tone means the capture failed or was cancelled. Retry the same step with the game focused. Check Pilot’s status if it happens again. Extra presses during recording are ignored. Use **Cancel Capture** to interrupt a step or **Start Over** to discard unfinished readings.

The shortcut and audio cues default to on each launch. Uncheck either in **In-Game Calibration** to disable it. Windows reserves the shortcut while Pilot has an eligible selection. Only the selected foreground executable can start a capture. If another app has reserved the shortcut, Pilot shows a warning. You can always click **Run Benchmark** and return to the game within 60 seconds for each step.

Pilot cannot reliably identify active game settings. You switch modes and confirm the same scene each time. A changed profile cancels unfinished work. Focus loss invalidates the current step. If Windows denies tracing, see the [PresentMon console requirements](https://github.com/GameTechDev/PresentMon/blob/v2.6.1/README-ConsoleApplication.md) or use manual calibration. Pilot does not request elevation.

Pilot measures presentation cadence for the baseline and engine runs. Output uses observed display changes, which can be limited by refresh rate, dropped frames or driver reporting. PresentMon may not see every generated frame. A captured rate cannot prove that a particular generator or multiplier was active. Raw CSV stays in memory. Saved profiles contain aggregate readings.

## Get a useful estimate

1. Choose the engine and output resolution. Pick a target output rate your display can show.
2. In a repeatable scene, switch off neural rendering (NR) and all frame generation. Keep the same graphics settings and upscaler. Let shaders finish compiling. Enter the average as **Base FPS**. Use the arrow keys for single FPS steps.
3. Optionally choose **Test Hardware**. It runs in the background and updates the hardware estimate. Close other heavy apps first.
4. Read **Est. Average FPS** for estimated rendered frames with NR. **Output Ceiling** multiplies the unrounded rate by the selected generation factor. Generation takes time too, so actual output can be lower. A game with native FG gets no multiplier in the estimate until one is modeled by the selected options.
5. Open **Advanced** to compare one, two and three passes at the same cost per pass. This comparison does not enable unsupported passes. OptiScaler and DLSSNR-AMD use the selected pass count and model resolution. Other NR engines assume one full-resolution pass. HSF alone skips NR and hides this comparison. Different engines with equivalent settings share the same reference cost.
6. For better accuracy, repeat the scene with one NR pass and FG still off. Subtract the original frame time from the new frame time. For example, 100 FPS off and 80 FPS on means 12.5 − 10 = **2.5 ms**. Enter this under **Measured cost per NR pass**. A zero value restores automatic estimation. If the difference is negative, check for a frame cap or inconsistent scene and repeat.

A manual cost overrides the benchmark for this session. Use **Calibrate** to save actual runs.

## Calibrate a game and engine

1. Select a game, engine, API and output resolution. Choose the same settings you used in game. Open [Calibrate](../tools/calibration.png).
2. Record average FPS over the same camera path twice, first with NR and generation off and then with the selected engine active and generation off. Keep graphics quality, resolution, upscaling, caps and background apps consistent. The difference includes the engine's whole rendering path.
3. Optionally enable generation at the selected multiplier and record displayed FPS. HSF alone takes just the baseline and generated output. If the multiplier is controlled entirely in game, Pilot omits generated output.
4. Select **Save Run**. Repeat at least three times. Pilot displays median rendered FPS, the observed range and the median paired change in frame time. Output measurements apply only to the matching generation route and factor. Other factors retain their theoretical ceilings.
5. Adjusting the base FPS projects each run's time difference onto the new baseline. For faster-than-baseline runs Pilot scales by the measured speed ratio. Calibrated output uses the observed output-to-rendered ratio. **Use Saved Runs** returns to the measured values. Adjust the manual pass cost for hypothetical pass comparisons.

Each local profile keeps up to 64 recent runs in `profiles/performance`. Pilot matches the executable path, GPU model, engine, API, resolution and relevant Pilot options such as OptiScaler scale, strength, placement and passes. On Radeon, the key includes the DLSSNR-AMD release, processing style, network, pass count, resolution scale and strength. The default RenoDX and Small FP8 settings retain earlier full-resolution results. Re-select that setup to restore its results after restart. Moving a game creates a new profile. Pilot cannot see game patches, driver changes, scene differences or in-game options. Use **Clear Profile** and confirm before calibrating a changed setup. This affects all generation factors in the current profile.

Without matching measurements, the shared reference below still applies. The synthetic benchmark cannot measure differences between add-ons.

## Read the guidance

Pilot uses 55 rendered FPS as a starting preference. Below that it suggests reducing the workload. Where eligible, HSF alone can provide generation without NR. Above that threshold Pilot suggests a factor using rendered FPS and target output, up to 6× for paid Lecram and 4× for other recommendations. A selected HSF 5× or 6× can still appear in the ceiling. Verify support, motion quality and pacing in game. An output multiplier does not multiply input responsiveness.

The amber **BELOW TARGET** badge compares the visible output FPS with **Target Output**. For example, a 193 FPS baseline and about 2.6 ms of extra frame time can give about 128 FPS. With generation off and a 144 FPS target, the gap is 16 FPS. Lowering Base FPS further still shows the warning. Changing the slider adjusts a scenario only. It cannot diagnose a CPU or GPU bottleneck.

When generation is on, Pilot uses measured or projected output if available. An ideal output ceiling above target does not guarantee actual performance. Pilot hides the warning for the initial example and unknown multipliers. The separate memory warning appears when available physical RAM is below both 2 GiB and 5% of total. Test Hardware refreshes this snapshot.

## Model and uncertainty

The rough reference line uses two [community RTX 4090 observations](https://www.reddit.com/r/nvidia/comments/1w3g1lo/interesting_dlss_5_finding_on_rtx_4090/) with added times of 2.13 ms at 2560 × 1080 and 3.24 ms at 3440 × 1440. Treating those deltas as one pass and extrapolating across engines, cards and resolutions are assumptions. This is especially uncertain for laptops, old APIs, multiple passes, extreme resolutions and CPU-limited scenes.

- Working pixels = output width × height × working scale².
- Reference cost in ms = 0.73 + 0.507 × working megapixels.
- With a successful GeForce GPU test, scale by (128 × 2,520,000) / (GPU multiprocessor count × reported clock in kHz). Add one hypothetical 8-byte-per-pixel copy at the observed copy rate. This proxy ignores architectural differences, inference hardware, clock throttling and actual engine transfer patterns.
- Estimated rendered FPS = 1000 / (1000 / base FPS + passes × cost in ms). Sensitivity varies the cost from 60% to 160% of the estimate. These endpoints are scenarios, not statistical confidence limits.

The CPU test sums four million square roots. The RAM test copies 16 MiB 24 times. The GeForce GPU test uses the NVIDIA system CUDA driver, two 32 MiB buffers and 32 device copies after warm-up. Throughput counts payload bytes and may include cache effects. CPU and RAM scores are diagnostics. The GPU test does not run neural inference. If CUDA is unavailable, the panel keeps the 4090 reference and permits manual calibration. No games, add-ons, paid binaries or runtime DLLs from the component library are required for these workloads.

Radeon uses the same pixel-based example until matching measurements are available. The example does not predict the relative speed of the two networks. **Test Hardware** uses Windows Direct3D 11 on a matching AMD adapter to time 24 copies between two 16 MiB buffers after warm-up. It adds the estimated time for one 8-byte-per-pixel copy and leaves the compute multiplier at 1. If the adapter or test is unavailable, the copy adjustment is skipped. For a useful estimate on your own card, run the in-game benchmark or enter measurements under **Calibrate**.

## Community benchmarks

Radeon and GeForce use the same capture controls. For DLSSNR-AMD, confirm the network and other settings in the ReShade overlay match Pilot before recording. The optional third reading measures the game’s own frame generation.

After a complete in-game run, use **Save report** to keep the JSON on your PC or **Export to Pilot Benchmarks** to review the exact fields and publish the report. Synthetic hardware tests, partial captures and manual calibration do not unlock export. Switching profiles clears the previous offer.

[Browse Pilot Benchmarks](https://dlss5-pilot-benchmarks.choicebatch16.chatgpt.site) to filter by game, rendering engine and graphics API. Select a title to open the run’s hardware, settings and measured FPS. The list sorts A–Z by game. Choose **Import report** to review a saved Pilot JSON file before publishing it. A duplicate opens the existing report. Clear **Show samples** to see only submitted reports. Entries marked **Sample** contain fictional numbers and never affect FPS estimates.

- Pilot maps the game executable to a [fixed game ID](../data/benchmark-games.json). Unrecognized games or GPU categories stay local. The report excludes paths, executable names, account and computer names, IP addresses, timestamps, device identifiers, logs and traces.
- Reports include the GPU model, CPU tier, thread and RAM ranges, Windows major version, game bitness, engine, API, resolution, rendering settings and rounded baseline, rendered and output FPS. A zero output means no generation step. Older exports show Windows without a version. Uncommon hardware combinations may stand out.
- On startup, Pilot requests one common estimates feed without sending your selected game or hardware. Only confirming publication sends a run. The hosting provider processes network addresses to handle requests. The report database stores no address or account information.
- Pilot uses the median of at least three distinct matching runs. Results are self-reported and can come from the same system. Manual input, saved calibration and an adjusted baseline take priority. Without a match, Pilot uses its local model.

See [benchmark service development](DEVELOPMENT.md#benchmark-service).
