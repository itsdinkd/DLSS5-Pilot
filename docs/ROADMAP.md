# Suggested improvements after 1.1

## But Will It Run? • calibration

1.3 adds the [calculator and optional hardware probe](PERFORMANCE.md). 1.3.1 saves paired measurements separately for each game and engine. Collect repeatable frame times with NR off, one pass and multiple passes by engine, GPU, API and resolution. Measure generation overhead separately. Validate on held-out games before introducing engine rankings or tighter ranges.

## Public release review

1.2 implements [allowlisted staging](PUBLIC.md), runtime discovery and direct report links. Remaining work covers release review.

- Review redistribution terms separately for each NVIDIA DLL, Streamline plug-in, community runtime and third-party add-on. Public download availability does not establish redistribution rights. Keep a record of the license, release and required notices. Exclude paid Lecram builds, customer ZIPs, unsigned personal runtimes, receipts, screenshots and local paths from every public artifact.
- Review the runtime directory and file checks with fresh installations. Show missing prerequisites and the original provider. Only ship permitted dependencies, their required folder structure and notices. Build from a clean allowlist. Test a fresh account with no personal library and then with a user-provided package. Confirm both paid cards start disabled.

[README](../README.md) · [Architecture](ARCHITECTURE.md) · [Developer guide](DEVELOPMENT.md)

These are proposals for future work. The [verification history](DEVELOPMENT.md#verification-history) records what has actually been verified. The priority order favors reproducible tests, reliable recovery and evidence from games before adding more combinations.

## Start with two independent tasks

### Make the self-test independent of the public report cache

**Current issue.** [Testing.Run](../src/Testing.cs) expects at least 500 reports and particular rows in the user's refreshable cache. A legitimate update can change the fixture's native feature flags or remove a title and fail the build.

**Suggested first change**

1. Give [Compatibility](../src/Scanner.cs) an injectable cache path for tests. Keep `Local.Data` as the production default. Ensure the rescan in `Install.Apply` and the test window use the same test data.
2. Create a small synthetic dataset under `Testing.Scratch`. Include a native DX12 game, multiple APIs for one filename, a protected title, a game without native DLSS and an unrelated record. Include at least five usable rows to exercise the current parser.
3. Test missing, malformed and incomplete downloads against a known good cache. Move the real snapshot size and title checks to an optional library validation step.

**Done when** the fixture suite works offline with the public cache missing, refreshed or reordered. A rejected update preserves the last good data. A protected fixture stays blocked even if another row for the same executable reports success.

### Measure the first in-game result

**Current issue.** The [synthetic HSF results](DEVELOPMENT.md#verification-history) confirm that Streamline received motion and depth. The recorded status was still waiting for extra displayed frames. Start with the [game trial template](DEVELOPMENT.md#record-a-game-trial).

| Order | Controlled comparison | What to establish |
| --- | --- | --- |
| 1 | Eligible DX12 title with native DLSS, clean baseline versus OptiScaler Balanced, FG off | A current NR evaluation, visible on/off difference, GPU cost and HUD behavior. Subnautica 2 is a candidate for offline testing. |
| 2 | Eligible title without native FG, baseline versus HSF only at 2× | Whether extra frames reach the display after the requested restart. Record real and displayed FPS in the same scene. |
| 3 | Same title and scene, add Lecram or ShortFuse with HSF at 2× | Whether NR and displayed FG work together. Try the second RenoDX engine separately. Test 3× only after 2× is understood. |
| 4 | Older x86 DX9 game, Chicken versus TurkeyVK in separate installs | Helper startup, depth, window behavior, Vulkan launch and clean recovery. Test DX10 with Chicken as a separate case. |

**Done when** each tested combination has a dated record including game build, driver, settings, measurements, visible issues and restore outcome. Record failed and inconclusive trials too. Keep all conclusions scoped to the measured combination.

## Reliability work

### Strengthen recovery after interruptions

[Install.Apply and Undo](../src/Install.cs) currently persist the intended file list before writing. A process interruption can leave a receipt that does not distinguish every planned destination from every completed write. A changed file skipped during incomplete recovery may also need manual review.

- Add a receipt format version and a durable record of each file's placement. Preserve compatibility with 1.1 receipts. Validate every path before recovery and flag files whose ownership is unclear.
- Test interruption before the first write, after staging a file, after a move, before final receipt commit and during restore. Include a previously absent destination that another process creates and a DLL changed by a game update.
- **Done when** repeated recovery preserves unrelated files, handles missing files, archives verified edits and keeps a visible recovery record for unresolved cases.

### Make diagnostics specific to the current session

[Install.Diagnostics](../src/Install.cs) examines recent log tails. An older success can remain in a file that was appended to during a later failed launch.

- Report file integrity, NR creation, NR evaluation, FG input delivery, displayed generation and Frame Warp as separate observations. Show the source log and time for each.
- Add test excerpts for an old success followed by a failure, a restart request, a missing helper, a log with no evaluation and HSF receiving inputs while generation is pending.
- **Done when** the UI distinguishes a requested multiplier from measured output, and can report an unknown result without promoting an earlier success.

### Keep preview and installation in sync

Eligibility rules currently live in [the window](../src/MainWindow.xaml.cs), [the shared planner](../src/Packages.cs) and [the additional engine routes](../src/MoreEngines.cs). Some controls depend on the order in which options were selected.

- Extract a shared function that returns allowed options and a reason for each restriction. Reuse it for controls and plan validation. Keep destination checks and the final anti-cheat rescan at installation time.
- Cover changing HSF 6× to Chicken, switching DX12 to DX10 with Frame Warp selected, moving from a 64-bit game to x86, and reopening an existing receipt.
- **Done when** equivalent final choices produce the same files and settings regardless of click order. Incompatible hidden options cannot add files. A new conflict after preview still stops installation.

## Later enhancements

| Improvement | Useful first increment | Acceptance check |
| --- | --- | --- |
| Per-game preferences | Save a separate draft keyed by executable and game build. Keep installation receipts reserved for recovery. | Restoring a package leaves the optional draft usable. Loading a draft reruns detection and cannot silently install. |
| Component maintenance | Show the version, origin, expected digest and verification result per component. Add a comparison view for a proposed update. | A changed or missing file is identified by name. The previous catalog and binaries remain usable until an update is reviewed. |
| Compatibility reporting | Separate community reports from local observations. Explain which file, import or report suggested each feature. | Conflicting API reports are visible. No local executable path is sent during a refresh. |
| Frame Warp | Validate the positive path when a matching local runtime is available. Track whether HSF created an additional copy. | Pre-existing game DLLs survive restore. Uncertain extra copies are reported for review. ReLimiter and unsupported routes remain blocked. |
| UI responsiveness | Measure plan creation when sliders move or a large optional file is selected. Cache verified data with a final write-time check. | The preview always describes the latest selection. A source changed after preview still fails verification. |

For each completed item, add a regression case, run [the release checks](DEVELOPMENT.md#build-and-test), update the user guide for visible changes and record verified outcomes in the developer guide.
