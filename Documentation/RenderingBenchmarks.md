# Native rendering benchmarks

Milestone 10E.5 will compare the combined approved turn animation workload on Windows and physical Android, including concurrent placements and automatic camera framing. Comparisons with earlier scripted-turn evidence should record which finite effects ran and the selected presentation speed. Individual feature reviews cover correctness and rendering resource reuse. [Knight placement review](KnightPlacementAnimation.md#verification)

## Android camera runs

10D adds opt-in `cameraZoom` and `cameraMotion` request fields. `cameraZoom` accepts 1–3, including 1 for a measured fitted control. Leave `cameraMotion` absent to set the pose at the start of measurement. A static fixture holds that pose. Resolved turns in dynamic workloads can still trigger automatic framing. Use `pan` for repeated translation and `pinch` for simultaneous translation and zoom changes. These paths drive the actual render transform deterministically and complement the separate injected-input and physical touch checks.

Use `auto-pan` and `auto-zoom` with the `turns` case. These cases move the camera away before submitting real session actions on Great Divide. Capture `camera-reveal-plan` records to confirm whether each turn remained visible, panned, or zoomed out. The benchmark records the result of the framing plan because later legal sets can produce a different outcome for the same requested workload. Use `turns` with zoom 1 as the matched fitted control. All camera cases require Android or an explicit debug harness.

Record frame interval P95/P99, 22 ms and 33.33 ms exceedance counts, draw calls, scene nodes, texture memory, allocations and sprite synchronization. `camera-transform` measures applying the pose, `turn-effect-step` measures active frame work, and `turn-effect-complete` includes final outcome publication. The 350 ms transition is elapsed time, separate from these costs. Use a short isolated `verifyRenderTarget` diagnostic to record pixel readback at fit and zoom. This diagnostic can stall the renderer. Compare the readback and root window rather than interpreting the legacy viewport texture accessor as the framebuffer size.

Milestone 10C.0 started from integrated 10C `3e0fbb66378101bbb7c95a7c5639df932a99e1e6` (PR #29). PR #30 integrated the benchmark runner. All seven native baseline runs are complete. This guide describes how to repeat them and preserves the earlier software-rendered evidence. [Native baseline and review](NativeRenderingBaseline.md) · [10B art verification](BoardArtVerification.md) · [10C interaction verification](InteractionVerification.md)

The benchmark runner keeps knights static during the Stage 1 idle animation experiment to preserve the established workloads. The owner-approved feature comparison will be added to the relevant native workloads in final verification. [Stage 1 scope](KnightIdleAnimation.md#stage-1-verification)

## Start here

Use the integrated code for new runs and record the exact revision.

```powershell
git switch main
git pull --ff-only origin main
$revision = (git rev-parse HEAD).Trim()
```

Use the tested revision in the [native baseline](NativeRenderingBaseline.md) when reproducing that build. Run each native comparison from the same window size or device orientation and keep the request JSON with the results.

### Windows x64

Use Godot 4.7.2 .NET, matching export templates and the pinned .NET SDK. Set `$godot` to the Godot .NET executable on your machine.

```powershell
New-Item -ItemType Directory -Force exports/windows | Out-Null
& $godot --headless --path . --import
& $godot --headless --path . --export-debug "Windows Desktop" exports/windows/CastrumTactics.exe

$userData = Join-Path $env:APPDATA 'Godot\app_userdata\CastrumTactics'
New-Item -ItemType Directory -Force $userData | Out-Null
$request = @{ profile = 'quick'; revision = $revision; deviceNotes = 'Windows, monitor refresh, power mode and driver' }
$request | ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $userData 'render-benchmark.json')
Start-Process -Wait -FilePath (Resolve-Path exports/windows/CastrumTactics.exe) -ArgumentList '--resolution','900x650'
Get-ChildItem (Join-Path $userData 'render-benchmarks') -Directory | Sort-Object LastWriteTime -Descending
```

Start with `quick`. Then set `$request.profile = 'standard'` and repeat the request and launch commands. A second standard run at `--resolution 720x1000` provides a portrait-layout sample. The configured window can be limited by desktop scaling or display size. Check the dimensions recorded in each result. Use the same V-Sync, monitor, renderer and build type when comparing revisions.

### Android ARM64

Use the existing Android export prerequisites, template libraries and owner signing key. In the editor export an Android ARM64 **debug** APK, or use the equivalent command below after configuring the SDK and key. The normal debug build contains the benchmark. Leave `CastrumDeviceTiming` off so the separate milestone 8E logger does not add I/O to these measurements. [Android export prerequisites](PlatformVerification.md#android-export)

```powershell
New-Item -ItemType Directory -Force exports/android | Out-Null
& $godot --headless --path . --export-debug Android exports/android/CastrumTactics-debug.apk
./scripts/Install-AndroidDebug.ps1 -Apk exports/android/CastrumTactics-debug.apk
adb shell run-as com.castrumtactics.prototype ls files

$profile = 'quick'
@{ profile = $profile; revision = $revision; deviceNotes = 'Device, orientation, refresh and charge conditions' } |
    ConvertTo-Json | Set-Content -Encoding ASCII exports/android/render-benchmark.json
adb shell am force-stop com.castrumtactics.prototype
Get-Content -Raw exports/android/render-benchmark.json |
    adb shell -T 'run-as com.castrumtactics.prototype tee files/render-benchmark.json >/dev/null'
adb shell monkey -p com.castrumtactics.prototype -c android.intent.category.LAUNCHER 1
```

Connect the device through the existing USB or wireless ADB workflow first. If the private `files` directory is absent on a fresh install, launch the app once and close it before staging the request. With multiple devices, pass the same serial to the installer and to each ADB invocation. An exported APK signed with a different key cannot update the owner’s existing install. Use a locally signed export for that device.

Set the device orientation before launch. Keep the app foregrounded and the orientation fixed until it exits. Repeat with `$profile = 'standard'` in both orientations. Use `$profile = 'sustained'` for a continuous 20-minute Monster workload. Do the sustained run in the owner’s normal play orientation and start from a known temperature and battery level. Capture the external observations before staging the run and again after it exits.

```powershell
adb shell dumpsys thermalservice > exports/android/thermal-before.txt
adb shell dumpsys battery > exports/android/battery-before.txt
# Run the selected profile here, then wait for the app to exit.
adb shell dumpsys thermalservice > exports/android/thermal-after.txt
adb shell dumpsys battery > exports/android/battery-after.txt
adb shell run-as com.castrumtactics.prototype ls files/render-benchmarks
cmd /c "adb exec-out run-as com.castrumtactics.prototype tar -C files -cf - render-benchmarks > exports\android\render-benchmarks.tar"
tar -tf exports/android/render-benchmarks.tar
```

The archive command uses binary redirection through `cmd` so it works from Windows PowerShell as well. If device `tar` is unavailable, retrieve individual files with `adb exec-out run-as com.castrumtactics.prototype cat files/render-benchmarks/<run>/<file>`. Optional external GPU/system traces depend on the device and toolchain. Prefer battery sampling over a whole interval with known power conditions. Wireless ADB makes an unplugged test possible. Device battery percentage changes and thermal status are coarse observations. USB power, screen brightness, radios and background processes can dominate a short comparison.

Return the complete run folders plus any thermal and battery files. Record the device model and OS version, GPU driver if available, refresh rate, resolution, orientation, power mode, brightness, battery range, charging status and ambient conditions. Note any external tracing that might add overhead. The benchmark requires no network on the test device.

## Profiles and scenarios

| Profile | Warm-up and measurement per case | Cases |
| --- | --- | --- |
| Quick | 2 s + 4 s, once | Small, turns, Monster |
| Standard | 8 s + 20 s, three independent repetitions | The nine non-extended cases, about 13 minutes plus setup and export |
| Sustained | 30 s + 1,200 s, once | Extended |

Quick checks activation and output. Standard repeats the same initial state and settings to expose run-to-run variance and reduce the influence of early asset loading. Sustained records a trend every 15 seconds. Warm-up discards the early frame intervals from steady-state summaries and includes scripted activity for dynamic cases.

| ID | Version 2 workload |
| --- | --- |
| `small` | Demonstration (7 × 5), Classic, fixed row-major draft into a settled board. |
| `large` | Great Divide (12 × 12), Classic, the same fixed draft rule and production sidecar. |
| `castles` | Synthetic 12 × 12, 64 pieces and 80 legal tiles, based on the 10C dense fixture. |
| `damage` | A reachable Classic Great Divide midgame with damage on both factions’ knights and worn ground beneath permanent pieces. Uses authoritative draft and Main resolutions with a fixed replay seed of 163. |
| `damage-extreme` | The version 1 `damage` board, preserved byte-for-byte as a synthetic stress test. Its deliberately extreme health pattern includes zero-health knights and empty cells. |
| `targets` | Synthetic checkerboard knights and shared legal frames, evaluated with the existing Classic rules. |
| `turns` | Demonstration with scripted choices for both sides and repeated authoritative resolutions. |
| `lifecycle` | Fixed opening collisions cause a restart, then replacement alternates Demonstration and Open Meadow. |
| `monster` | Great Divide, Knight Support, asynchronous Monster CPU with a scripted human opponent and the production elapsed guard. |
| `extended` | Sustained repetition of the Monster workload, including normal match restarts. |

Static scenarios finish setup before sampling. For dynamic cases, each scripted step picks from authoritative legal targets in stable order. The CPU uses the saved seed and the production 450 ms elapsed guard. The guard and frame pacing can change how far a match progresses in a fixed wall-clock window. Match identity, events and search metrics make those differences visible. Compare steady scenes for frame-only A/B tests and compare dynamic runs with similar action counts. Synthetic fixtures never enter the production map catalog.

### Request controls

The request is a single JSON object. `schemaVersion` defaults to 1. A request can override `cases` (unique IDs), `seed` (default 42), `warmupSeconds` (0–300), `measureSeconds` (1–1,800) and `repetitions` (1–10). `revision` identifies the build explicitly and `deviceNotes` holds optional owner observations. The assembly version is also recorded when available.

```json
{
  "profile": "quick",
  "cases": ["castles", "targets"],
  "pacing": "normal",
  "showOpponent": true,
  "reduceMotion": false,
  "ambientMotion": false,
  "legalMotion": true,
  "tubeMotion": false,
  "detailedCounters": true,
  "viewportTiming": false,
  "cpuDiagnostics": false
}
```

The three motion overrides are optional and take precedence over `reduceMotion` independently. Opposing targets default to on. The knobs affect the benchmark only. Normal pacing keeps current engine settings. Uncapped pacing requests a zero FPS cap and disabled V-Sync, and the results include the operating values as reported by Godot. A compositor, driver or Android surface may still pace presentation. Match window size, viewport, refresh and recorded engine settings before interpreting an uncapped result.

Use `castleTiling: true` for a dedicated connected-castle run. The default retains the approved singleton appearance and the historical scenario configuration. `verifyRenderTarget: true` requests one root viewport image readback before each repetition begins sampling. This is a separate diagnostic because a readback can cause a GPU synchronization. The run preserves the legacy `renderSize` output and also records screen, window, content scaling, and optional readback dimensions. Frame summaries include the count and share of intervals over 22 ms alongside the historical 16.67 and 33.33 ms thresholds.

`boardTimings: true` records `renderer-board-sync` around snapshot presentation, along with nested `piece-projection`, foliage overlap, lower bridge railing and reflection timings when those paths execute. The piece projection detail counts changed presentation entries. A replacement at a position counts once. Rebuilding the table after a dimension change counts old removals and new placements separately. The historical `sprite-sync` event includes piece and reflection work, and the fixture-specific `board-sync` event also includes fixture preparation. Compare identical event definitions and keep these independent of GPU execution time. Leave the extra timings off for paired primary runs.

## Completed-artwork baseline and foundational optimization

Use the [10C.2 measurement record](FoundationalRenderingOptimization.md) when comparing against the complete static-artwork renderer. The comparisons below remain tied to their original revisions and fixture settings.

Replay the named profiles using the request files in the evidence archives. Launch matching native debug exports with the same window dimensions or physical orientation. Keep seed 42, normal artwork settings and detailed counters on. Keep CPU search diagnostics and viewport timing disabled in the primary runs. The diagnostics profile enables connected castles, nested board timings and the optional root-image readback.

| Profile | Warm-up / measured duration | Repetitions per case |
| --- | ---: | ---: |
| Windows principal paced and uncapped | 5 / 15 seconds | 5 |
| Windows artwork coverage and portrait | 4 / 10 seconds | 2 |
| Windows sustained Monster | 20 / 300 seconds | 1 |
| Xperia portrait and landscape comparison | 5 / 15 seconds | 3 in portrait and 2 in landscape |
| Xperia sustained Monster | 30 / 1,200 seconds | 1 |
| Windows and Xperia optimized diagnostics | 5 / 12 seconds | 2 |

Keep the game foregrounded. Repeat interrupted profiles and use `run.json` to identify accepted results. Compare raw frame intervals and events with the same definitions, and check both board digests before treating a dynamic pair as state-matched. The sustained workloads advance with elapsed time, so include measured CPU decision and restart counts when comparing them.

## Wooden bridge comparisons

Use `water-dry` as the bridge-free control and `water-river` for Great Divide. `bridge-ew` and `bridge-ns` show consecutive east–west and north–south decks. `bridge-wide` shows a five-by-four crossing with mixed ground and internal damage. `bridge-irregular` exercises both railing perspectives and perpendicular segments. `bridge-damage` shows every health stage, and `bridge-updates` alternates bridge health while reusing the same water and railing layouts. `bridgeRailings` defaults to `true`. Set it to `false` for a matched comparison of the same decks, pieces, damage, and water with the exterior overlay hidden. Run both variants with `normal` and `uncapped` pacing. [Bridge review](BoardArtVerification.md#wooden-bridges)

### Native Windows bridge results

This matrix predates the bridge-independent water change. See [the corrected water comparison](#bridge-independent-water-comparisons) for the later measurements.

The Windows x64 debug export used the wooden bridge feature source based on `43cf20be22857fe94a7a29eabf22ccb2be548904`. The system was Windows 10 build 19045, Intel Core i5-7500, GTX 1060 3 GB, and Godot 4.7.2 .NET with native OpenGL Compatibility. The 64 accepted samples cover eight cases, two repetitions, and four railing and pacing combinations. Each used seed 42, 1.5 seconds of warm-up, 2.5 measured seconds, a 900 × 650 client, and disabled detailed GPU and CPU search diagnostics. The renderer reported a 553 × 400 logical viewport and 1465 × 1057 render texture. Framebuffer workload remains unresolved. Normal pacing used 59.973 Hz V-Sync. Uncapped disabled V-Sync and set no engine cap. Both original rails-on runs resized partway through and were replaced at the launch dimensions. Their raw data is retained separately.

Cells show P95 / P99 frame intervals in milliseconds, taking the median of each statistic across the two runs. Draw counts are off → on. Node medians were identical in all pairs.

| Case | Paced off | Paced on | Uncapped off | Uncapped on | Draws | Nodes |
| --- | --- | --- | --- | --- | --- | ---: |
| Dry control | 16.88 / 16.98 | 16.85 / 16.91 | 0.81 / 1.03 | 0.92 / 1.14 | 57 → 57 | 186 |
| Great Divide | 16.94 / 18.15 | 16.85 / 16.92 | 1.31 / 1.54 | 1.41 / 1.67 | 187 → 188 | 193 |
| East–west span | 16.87 / 17.11 | 16.83 / 17.47 | 0.95 / 1.10 | 1.02 / 1.32 | 101 → 102 | 189 |
| North–south span | 16.88 / 17.50 | 16.82 / 17.01 | 0.97 / 1.15 | 1.04 / 1.33 | 107 → 108 | 189 |
| Wide crossing | 16.89 / 17.20 | 16.82 / 16.94 | 1.15 / 1.34 | 1.34 / 1.81 | 150 → 151 | 192 |
| Irregular crossing | 16.83 / 16.90 | 16.82 / 16.98 | 1.09 / 1.32 | 1.26 / 1.61 | 131 → 139 | 192 |
| Dedicated damage | 16.81 / 16.90 | 16.82 / 16.95 | 0.89 / 1.08 | 1.00 / 1.22 | 83 → 85 | 195 |
| Scripted bridge updates | 17.11 / 19.68 | 17.38 / 19.94 | 1.18 / 1.85 | 1.16 / 1.56 | 135 → 136 | 194 |

Paced wet cases averaged 59.96–59.98 FPS. The 20-deck wide case submits ten exterior rail rectangles on the shared canvas, and Godot batches them into one added draw. The irregular case submits 14 rectangles and adds eight draws across both textures and its ordered intersections. Great Divide's process-wide texture estimate rose from 12.92 to 12.99 MiB. The paced wide case rose from 19.51 to 19.62 MiB. Both counters include all textures loaded by prior cases. The bridge-free control stayed at 5.86 MiB. Paced stationary cases allocated 0–4,100 measured managed bytes per case.

The paced update pairs recorded 14 health changes per variant. Board synchronization medians were 0.500 ms off and 0.439 ms on, and sprite synchronization medians were 0.287 and 0.261 ms. Managed allocation totals were approximately 136 and 132 kB per sample. Uncapped the board-sync medians were 0.510 and 0.446 ms, with a 4.780 ms maximum on the rails-on run. The wider stationary case went from about 1,159 to 1,035 FPS uncapped. The bridge-free control also fell from approximately 1,750 to 1,535 FPS. These short tests include run-to-run and scheduling variation and do not isolate GPU execution. The uncapped allocation totals include the growable frame sampler. The layout is reused through damage updates. Physical Android performance remains unmeasured.

## Settlement terrain comparisons

The settlement cases cover the grass control, dense plain bushes, dense berry bushes, multiple ruins, mixed cottages, extensive paving, a village with changing paving damage, and a mixed shoreline with overflow. Use the same seed, window and pacing in both exports for the grass control. Settlement fixtures record construction and appearance resolution, cached reuse and initial board publication. The village also records measured board synchronization for its changing damage stages.

The palette generator bakes the two sets of six roof textures, plus natural thatch. Rendering uses the existing board texture cache and a single texture draw per object. Texture memory depends on the palettes encountered. Paving uses a shared 128 × 128 RGBA image with one texture draw for each intact paved square. When dry-ground overflow is active the existing foreground draws the paving. [Artwork evidence](BoardArtVerification.md#settlement-terrain)

### Native Windows settlement results

These runs predate removing the cut paving stones and fitting cottages and ruins to the grid interior. That revision still uses the same shared paving texture size and object draw path.

The comparison used Windows x64 debug exports of the painted overflow build from `7616d10b4a9f763b4abefe6fad1f8d2ba47f5aa9` and the settlement build based on `dc6f5bada3ed4c9d7b4fa6d8824ff760ff699afc`. Both ran on Windows 10 build 19045 with a Core i5-7500, GTX 1060 3 GB, Godot 4.7.2 .NET and native OpenGL Compatibility. Scenario version 2 ran twice per case and condition with seed 42, one second of warm-up and 2.5 seconds of sampling at 900 × 650. V-Sync operated at 59.973 Hz. Uncapped used zero engine cap with V-Sync disabled. Detailed GPU timing and CPU search diagnostics were disabled. The 553 × 400 logical viewport reported a 1465 × 1057 render texture. Physical framebuffer size remains unverified.

All 36 repetitions completed. Matching controls and repeated pacing conditions had identical starting board digests. None of the 2,685 paced or 47,035 uncapped intervals exceeded 33.33 ms. The two grass rows compare the same unchanged workload before and after the integration. The remaining rows characterize the new fixtures across both pacing modes.

| Case | Paced FPS | Paced P95 / P99 (ms) | Uncapped FPS | Uncapped P95 / P99 (ms) | Draws / nodes | Textures (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Earlier grass control | 59.97 | 16.86 / 16.96 | 1153 | 1.10 / 1.41 | 149 / 190 | 13.95 |
| Current grass control | 60.17 | 16.89 / 17.01 | 1124 | 1.16 / 1.47 | 149 / 190 | 13.95 |
| Plain bushes | 59.97 | 16.89 / 17.08 | 995 | 1.27 / 1.56 | 187 / 190 | 13.50 |
| Berry bushes | 59.97 | 16.93 / 17.07 | 1005 | 1.25 / 1.53 | 187 / 190 | 13.58 |
| Ruins | 59.97 | 16.93 / 17.50 | 998 | 1.31 / 1.56 | 187 / 190 | 13.81 |
| Mixed cottages | 59.97 | 16.95 / 17.05 | 1001 | 1.28 / 1.52 | 187 / 190 | 14.37 |
| Paving | 59.97 | 16.87 / 16.96 | 984 | 1.28 / 1.59 | 195 / 190 | 14.45 |
| Village and damage | 59.97 | 16.95 / 18.32 | 959 | 1.34 / 1.59 | 187 / 193 | 15.10 |
| Mixed shore | 59.97 | 16.83 / 16.90 | 1191 | 1.14 / 1.38 | 128 / 190 | 15.40 |

| Case | Appearance / reuse (ms) | Initial sync (ms) | Paced / uncapped allocations (kB) |
| --- | ---: | ---: | ---: |
| Earlier grass control | — / — | — | 0.0 / 346.0 |
| Current grass control | — / — | — | 0.0 / 346.0 |
| Plain bushes | 2.313 / 0.010 | 0.120 | 0.0 / 346.0 |
| Berry bushes | 0.401 / 0.001 | 0.116 | 4.1 / 346.0 |
| Ruins | 0.373 / 0.002 | 0.114 | 0.0 / 346.0 |
| Mixed cottages | 0.302 / 0.002 | 0.158 | 0.0 / 346.0 |
| Paving | 2.043 / 0.002 | 0.099 | 0.0 / 350.1 |
| Village and damage | 1.508 / 0.007 | 21.977 | 36.9 / 807.2 |
| Mixed shore | 2.247 / 0.001 | 0.671 | 0.0 / 346.0 |

Timing and allocation summaries use the median of two repetitions. The appearance marker includes initial fixture and board construction alongside deterministic visual resolution. Layout creation and cache reuse occur once per case sequence. First publication in the village includes setup for knights and castles. Once sampling began, the village's median board synchronization was 0.192 ms paced and 0.172 ms uncapped. Uncapped managed totals include the frame-sample buffer.

The control had the same draw calls, node count and texture estimate. Its uncapped throughput moved from 1,153 to 1,124 FPS in the short runs. All new fixtures held near the paced display interval, with the highest median P99 at 18.32 ms during the village damage sequence. Texture memory is process-wide and includes resources from earlier cases. The new mixed shore case reached 15.40 MiB in that counter. Raw frames and metadata are retained outside Git in the local export root’s `Benchmarks/settlement-terrain` folder. Physical Android performance remains pending.

## Terrain overflow comparisons

Use the opt-in `overflow-grass-control`, `overflow-snow-control` and `overflow-sand-control` cases for single-family fields. The mixed cases are `overflow-snow-grass`, `overflow-grass-sand`, `overflow-snow-sand`, `overflow-mixed`, `overflow-irregular`, `overflow-checkerboard` and `overflow-water`. `overflow-damage` changes the same source and receivers and restores their original state. Run both `terrainOverflow: false` and `terrainOverflow: true` with normal and uncapped pacing.

The layout caches a mesh with six vertices per potential receiver. The donor lookup uses eight bytes per board square, or 960 bytes on a 12 × 10 fixture. A snapshot scans participating square codes, then updates the affected neighborhoods and uploads the lookup only when they change. Single-family layouts require no overflow canvas or lookup. The painted atlas contains 1,098,240 bytes of RGBA data, replacing the earlier 512-byte profile. The donor base and legacy-object atlases contain 304,200 bytes of RGB and 458,752 bytes of RGBA before driver allocation and storage alignment. Object art loads when a participating legacy object needs it. Shared shoreline weights and static water composites refresh if the wet vertex coverage changes.

The setup markers separate first fixture construction, reuse and overflow binding. The local update marker includes affected neighborhood resolution and lookup upload. Select the same window and pacing options in all comparisons. [Native evidence](BoardArtVerification.md#hierarchical-terrain-overflow)

### Native Windows profile-based baseline

The final feathered Windows x64 debug build used the feature changes on base `c21c526ac90c663ab3c5268f963d9dd593d6f8db`. It ran on Windows 10 build 19045 with a Core i5-7500, GTX 1060 3 GB, Godot 4.7.2 .NET, and native OpenGL Compatibility. Scenario version 2 ran twice per case and condition with seed 42, one second of warm-up and 2.5 seconds of sampling at 900 × 650. Normal pacing used 59.973 Hz V-Sync. Uncapped disabled V-Sync and kept the engine cap at zero. Detailed GPU timing and CPU search diagnostics were disabled. The 553 × 400 logical viewport reported a 1465 × 1057 render texture. Physical framebuffer size remains unverified.

All 88 repetitions completed and matched starting board digests across conditions. Three interrupted pre-feather attempts are excluded. None of the 6,561 paced or 151,493 uncapped frame intervals exceeded 33.33 ms. The tables report medians across the two repetitions, with overflow off followed by on where values differ.

| Case | Paced P95 / P99 (ms) | Uncapped P95 / P99 (ms) | Uncapped FPS | Paced draw calls / nodes | Paced texture estimate (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Grass control | 16.84 / 17.39 → 16.82 / 16.93 | 0.95 / 1.10 → 0.91 / 1.02 | 1206 → 1250 | 149 / 188 → 149 / 190 | 12.16 → 12.55 |
| Snow control | 16.82 / 16.88 → 16.80 / 17.08 | 0.54 / 0.64 → 0.52 / 0.60 | 2269 → 2304 | 27 / 188 → 27 / 190 | 11.63 → 12.02 |
| Sand control | 16.81 / 16.86 → 16.80 / 16.90 | 0.95 / 1.08 → 0.88 / 1.00 | 1231 → 1275 | 139 / 188 → 139 / 190 | 11.95 → 12.34 |
| Snow–grass | 16.80 / 16.88 → 16.78 / 16.82 | 0.85 / 0.97 → 0.95 / 1.09 | 1342 → 1283 | 126 / 188 → 127 / 190 | 12.01 → 12.40 |
| Grass–sand | 16.81 / 16.86 → 16.80 / 16.86 | 0.87 / 1.00 → 0.90 / 1.04 | 1293 → 1282 | 135 / 188 → 136 / 190 | 12.01 → 12.41 |
| Snow–sand | 16.79 / 16.88 → 16.78 / 16.84 | 0.84 / 0.95 → 0.83 / 0.95 | 1385 → 1361 | 119 / 188 → 120 / 190 | 12.01 → 12.41 |
| Three families | 16.80 / 16.87 → 16.80 / 17.01 | 0.88 / 1.01 → 0.84 / 0.97 | 1346 → 1330 | 125 / 188 → 126 / 190 | 12.01 → 12.42 |
| Irregular | 16.80 / 16.84 → 16.80 / 16.88 | 0.92 / 1.06 → 0.92 / 1.04 | 1230 → 1226 | 147 / 188 → 148 / 190 | 12.01 → 12.43 |
| Checkerboard | 16.79 / 16.87 → 16.78 / 16.82 | 0.98 / 1.12 → 0.96 / 1.11 | 1192 → 1189 | 152 / 188 → 153 / 190 | 12.01 → 12.43 |
| Water and bridge | 16.79 / 16.86 → 16.80 / 16.88 | 0.80 / 0.92 → 0.76 / 0.88 | 1498 → 1511 | 91 / 188 → 92 / 190 | 12.25 → 12.68 |
| Damage updates | 16.96 / 17.99 → 16.99 / 17.92 | 1.05 / 1.20 → 1.04 / 1.18 | 1139 → 1161 | 154 / 194 → 152 / 196 | 13.13 → 13.81 |

| Case | Paced layout / cache reuse (ms) | Paced overflow binding (ms) | Paced managed allocations (kB) | Uncapped managed allocations (kB) |
| --- | ---: | ---: | ---: | ---: |
| Grass control | 7.146 / 0.012 → 7.224 / 0.013 | 12.102 (startup) | 0.0 | 346.0 |
| Snow control | 0.484 / 0.010 → 0.485 / 0.009 | — | 0.0 | 807.4 |
| Sand control | 1.520 / 0.001 → 1.218 / 0.001 | — | 0.0 | 343.0 → 343.9 |
| Snow–grass | 0.519 / 0.001 → 0.479 / 0.001 | 0.241 | 0.0 | 346.0 |
| Grass–sand | 0.421 / 0.001 → 0.394 / 0.001 | 0.155 | 0.0 | 346.0 |
| Snow–sand | 0.396 / 0.001 → 0.361 / 0.001 | 0.209 | 0.0 | 346.0 |
| Three families | 0.486 / 0.001 → 0.472 / 0.001 | 0.246 | 0.0 | 346.0 |
| Irregular | 0.391 / 0.001 → 0.389 / 0.001 | 0.161 | 0.0 | 343.2 → 344.6 |
| Checkerboard | 0.353 / 0.001 → 0.352 / 0.001 | 0.182 | 0.0 | 346.0 |
| Water and bridge | 0.667 / 0.001 → 0.693 / 0.001 | 0.161 | 0.0 | 807.4 |
| Damage updates | 1.796 / 0.003 → 1.745 / 0.001 | 0.131 | 83.3 → 83.1 | 561.4 → 578.6 |

Single-family fixtures issued the same draw counts with either setting. The runner opens Great Divide before replacing it with each fixture. Its first overflow bind is attributed to the first grass-control setup. The texture and node counters include those retained resources from earlier boards. The stationary mixed fixtures typically added one draw call and about 0.39–0.43 MiB to the paced process-wide texture estimate. Their paced frame-time distributions stayed near the display interval. Snow–grass uncapped throughput fell by about 4.4% in this short comparison. Several cases varied in the other direction, so the results need longer repeats before attributing individual differences to GPU work.

The damage fixture measured median board synchronization of 0.384 → 0.433 ms paced and 0.362 → 0.442 ms uncapped. The recorded local overflow updates inside those calls took 0.079 ms paced and 0.075 ms uncapped at the median. Stationary paced cases reported zero measured managed allocations. Uncapped totals include the frame-sample buffer. All raw samples and metadata are retained outside Git in the local export root’s `Benchmarks/terrain-overflow` results folder. Physical Android performance remains pending.

### Native Windows painted artwork comparison

The comparison reran the profile-based artwork from `6b9ad18ef7695643a4f749665682b0acdf152eae` and the painted revision based on that commit. Both Windows x64 debug exports ran on the same Core i5-7500 and GTX 1060 3 GB with Godot 4.7.2 .NET and native OpenGL Compatibility. Scenario version 2 ran twice per case and condition with seed 42, one second of warm-up and 2.5 seconds of sampling at 900 × 650. V-Sync held paced rendering near 59.97 Hz. Uncapped disabled V-Sync with the engine cap at zero. Detailed GPU timing and CPU search diagnostics were disabled.

All 56 repetitions completed with matching starting board digests. None of the 4,175 paced or 89,442 uncapped frame intervals exceeded 33.33 ms. The tables report the earlier profile-based renderer followed by the painted renderer. Timing and allocation figures are medians across the two repetitions. The initial layout and reuse markers each appear once per sequence.

| Case | Paced P95 / P99 (ms) | Uncapped P95 / P99 (ms) | Uncapped FPS | Paced draw calls / nodes | Paced textures (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: |
| Grass control | 16.84 / 17.03 → 16.82 / 16.92 | 0.95 / 1.09 → 0.99 / 1.17 | 1204 → 1172 | 149 / 190 | 12.55 → 13.95 |
| Snow–grass | 16.80 / 16.90 → 16.81 / 16.90 | 0.87 / 1.00 → 0.89 / 1.05 | 1304 → 1336 | 127 / 190 | 12.09 → 13.48 |
| Grass–sand | 16.81 / 16.93 → 16.80 / 16.86 | 0.91 / 1.05 → 0.92 / 1.04 | 1257 → 1296 | 136 / 190 | 12.41 → 13.80 |
| Three families | 16.81 / 16.86 → 16.80 / 16.83 | 0.88 / 1.02 → 0.89 / 1.04 | 1299 → 1339 | 126 / 190 | 12.41 → 13.81 |
| Checkerboard | 16.80 / 16.88 → 16.82 / 16.86 | 0.95 / 1.09 → 0.96 / 1.09 | 1185 → 1211 | 153 / 190 | 12.42 → 13.82 |
| Water and bridge | 16.79 / 16.85 → 16.79 / 16.82 | 0.83 / 0.98 → 0.81 / 0.96 | 1466 → 1516 | 92 / 190 | 12.66 → 14.06 |
| Damage updates | 17.15 / 17.87 → 16.95 / 17.90 | 1.02 / 1.21 → 1.04 / 1.26 | 1148 → 1159 | 152 / 196 | 13.80 → 15.20 |

| Case | Paced layout / cache reuse (ms) | Paced overflow binding (ms) | Paced allocations (kB) | Uncapped allocations (kB) |
| --- | ---: | ---: | ---: | ---: |
| Grass control | 7.394 / 0.013 → 7.357 / 0.013 | 12.733 → 18.769 | 0.0 | 346.0 |
| Snow–grass | 0.588 / 0.009 → 0.604 / 0.008 | 0.192 → 0.214 | 0.0 | 346.0 |
| Grass–sand | 1.339 / 0.001 → 1.409 / 0.001 | 0.248 → 0.288 | 0.0 | 346.0 |
| Three families | 0.577 / 0.001 → 0.454 / 0.001 | 0.234 → 0.230 | 0.0 | 346.0 |
| Checkerboard | 0.402 / 0.001 → 0.482 / 0.001 | 0.189 → 0.275 | 0.0 | 345.7 |
| Water and bridge | 0.622 / 0.001 → 0.705 / 0.001 | 0.174 → 0.194 | 0.0 | 807.4 |
| Damage updates | 1.878 / 0.001 → 1.821 / 0.001 | 0.158 → 0.172 | 83.8 | 875.1 → 873.5 |

Draw calls and node counts matched on every fixture. The painted atlas raised the paced process-wide texture estimate by approximately 1.4 MiB. The first grass-control setup includes opening Great Divide and its first overflow bind, so that cold cost also includes atlas loading and graphics initialization. Stationary paced samples recorded zero managed allocation in both versions. Uncapped totals include the frame-sample buffer. Average uncapped throughput varied from a 2.7% decrease to a 3.4% increase across the matched cases. Longer samples would be needed to isolate systematic differences from scheduling and warm-cache variation.

Median board synchronization on the damage fixture was 0.429 → 0.441 ms paced and 0.434 → 0.459 ms uncapped. The local overflow work within those calls took 0.085 → 0.090 ms paced and 0.081 → 0.105 ms uncapped. Raw frames and metadata are retained outside Git in the local export root’s `Benchmarks/terrain-overflow-artwork` folder. Physical Android performance remains pending.

## Desert terrain comparisons

Use the grass-only `water-dry` and `water-lake` controls and the winter `water-snow-shoreline` case in both the two-family and three-family builds. The opt-in cases `desert-dry`, `desert-accents`, `desert-river`, `desert-lake`, `desert-oasis`, `desert-junction` and `desert-pyramids` run the new fixtures. `shoreline-fixture-layout`, `water-mesh-depth-lookup` and `shoreline-fixture-board-sync` record fixture construction, binding and initial board publication. Stationary cases sample rendering between board updates. [Native desert fixtures](BoardArtVerification.md#desert-terrain)

Standard sand adds one shared 128 × 128 RGB source, approximately 48 KiB of pixel data before driver storage and import overhead. The optional lookup plane adds eight bytes per board cell where any sand weight is present, or 640 bytes in a 10 × 8 fixture. Grass and snow-only layouts keep the previous lookup size. The static fallback also retains one 48 KiB decoded sand source. Each demanded RGB composite costs 48 KiB of pixel data and is cached by layout and distinct topology plus weights, with a rebuild when the ground-family or blend-width settings change. Animation continues to use the same water mesh and shader pass.

### Native Windows desert results

The comparison used Windows x64 debug exports from archived `5c09812ed4003001ea10a8449f2b81675ffb0fdf` and the desert feature based on it. Both used Windows 10 build 19045, Core i5-7500, GTX 1060 3 GB and Godot 4.7.2 .NET with native OpenGL Compatibility. Scenario version 2 ran twice per case and mode, seed 42, one second of warm-up and 2.5 seconds of sampling at 900 × 650. V-Sync operated at 59.973 Hz. Uncapped runs disabled it and retained the zero engine cap. Detailed GPU and CPU search diagnostics were disabled. All 60 repetitions completed and the matched scenarios had identical initial board digests. The 553 × 400 logical viewport reported a 1465 × 1057 render texture. Physical framebuffer size remains unverified.

| Matched case | Paced P95 / P99 (ms) | Uncapped P95 / P99 (ms) | Uncapped FPS | Draws / nodes |
| --- | ---: | ---: | ---: | ---: |
| Open Meadow dry grass | 16.82 / 16.89 → 16.83 / 17.02 | 0.95 / 1.13 → 0.97 / 1.15 | 1624 → 1636 | 57 / 186 |
| Blockhouse grass banks | 16.85 / 17.08 → 16.81 / 17.24 | 1.08 / 1.28 → 1.10 / 1.28 | 1390 → 1371 | 77 / 191 |
| Winter bridges | 16.79 / 16.87 → 16.82 / 17.01 | 0.91 / 1.07 → 0.95 / 1.13 | 1776 → 1612 | 40 / 190 |
| Bridge health updates | 17.19 / 20.38 → 17.07 / 21.01 | 1.33 / 1.59 → 1.38 / 1.65 | 1173 → 1090 | 138 / 201 |

Each timing and FPS cell uses the median of two runs. Draw and node counts matched across renderer versions for these cases. The paced lake, winter and bridge cases reported approximately 0.063 MiB more process-wide texture memory in the new build. The dry control remained at 5.86 MiB. Paced bridge health updates measured 0.489 → 0.513 ms median board synchronization and 0.294 → 0.294 ms sprite synchronization. Measured managed allocations were approximately 124 kB per repetition in both builds. Uncapped winter and bridge throughput fell by about 9% and 7% respectively in this sample. The small runs include scheduling, cache and CPU effects, so these changes warrant longer repeats before attributing them to the new shader.

| Desert case | Paced FPS | Paced P95 / P99 (ms) | Uncapped P95 / P99 (ms) | Draws / nodes | Paced texture estimate (MiB) | Layout / water binding / board sync (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Dry sand | 59.97 | 16.79 / 16.85 | 1.07 / 1.25 | 80 / 191 | 18.10 | 0.79 / — / 0.16 |
| Sand and accents | 59.97 | 16.83 / 16.94 | 1.27 / 1.49 | 114 / 194 | 18.42 | 0.27 / — / 0.27 |
| River and damaged bridges | 59.97 | 16.82 / 17.00 | 1.12 / 1.28 | 83 / 191 | 18.57 | 0.45 / 3.82 / 0.21 |
| Sand lake | 59.57 | 16.81 / 17.13 | 1.02 / 1.20 | 68 / 191 | 18.69 | 0.43 / 3.37 / 0.12 |
| Grass and sand oasis | 59.97 | 16.79 / 17.00 | 1.03 / 1.22 | 79 / 191 | 18.81 | 0.41 / 2.57 / 0.15 |
| Three-family lake | 59.97 | 16.79 / 16.97 | 1.01 / 1.18 | 68 / 191 | 17.87 | 0.44 / 2.79 / 0.15 |
| Pyramid terrain | 59.97 | 16.80 / 16.95 | 1.11 / 1.30 | 85 / 193 | 18.00 | 0.42 / 2.59 / 0.34 |

Each desert case recorded zero measured managed allocations during paced stationary sampling. Across the new build's paced cases, one of 3,276 intervals exceeded 33.33 ms, in the sand lake. The uncapped desert cases allocated approximately 344–808 kB per repetition, including growth of the frame-sample buffer. The process-wide texture estimates include assets loaded by prior cases. Layout and initial publication measurements are captured during case setup and exclude native opening and turn simulations. Static fallback correctness was verified on the same fixtures, with a demand-driven cache rather than an exhaustive allocation of possible blends. Physical Android performance remains unmeasured.

## Bridge-independent water comparisons

Compare the original and corrected desktop debug exports with default bridge rails, shader settings and effects. The dry control and Blockhouse lake contain no bridges. Great Divide, consecutive north–south decks, the wide east–west crossing and the irregular mixed crossing exercise the changed topology. The correction selects different shoreline shapes during visual layout creation. The renderer still uses one water mesh and its existing depth, shoreline-mask and ground lookup texture formats. [Visual comparisons and exact depth checks](BoardArtVerification.md#bridge-independent-water)

### Native Windows topology results

These runs predate moving the south railing onto the deck and masking it over pieces.

The before build used archived source at `f426109351955c7b85b25031dbecf458dcf62d49` with the shared development fixtures. Both Windows x64 debug builds ran on Windows 10 build 19045 with a Core i5-7500, a GTX 1060 3 GB and Godot 4.7.2 .NET using OpenGL Compatibility. Scenario version 2 ran twice per case and pacing mode with seed 42, one second of warm-up and 2.5 seconds of measurement. The 900 × 650 client reported a 553 × 400 logical viewport and a 1465 × 1057 render texture. The physical framebuffer workload remains unverified. Normal pacing used 59.973 Hz V-Sync. Uncapped disabled V-Sync and used a zero engine cap. Detailed GPU timing and CPU search diagnostics were disabled.

Each timing cell gives P95 / P99 frame interval in milliseconds, taking the median of two runs per statistic. Texture memory shows the paced process-wide estimate at the start of sampling. The starting board digests matched across all 48 case repetitions.

| Case | Paced before | Paced after | Uncapped before | Uncapped after | Draws / nodes | Paced textures (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Open Meadow dry control | 16.80 / 16.89 | 16.76 / 16.82 | 0.84 / 1.11 | 0.74 / 1.01 | 57 / 186 | 5.86 |
| Great Divide | 16.89 / 17.05 | 16.75 / 16.79 | 1.32 / 1.60 | 1.34 / 1.63 | 188 / 193 | 12.99 |
| Blockhouse lake | 16.83 / 16.92 | 16.77 / 16.80 | 0.90 / 1.22 | 0.93 / 1.18 | 77 / 193 | 18.70 |
| Consecutive north–south decks | 16.83 / 17.07 | 16.77 / 16.81 | 1.06 / 1.30 | 1.05 / 1.32 | 108 / 190 | 17.80 |
| Wide east–west crossing | 16.82 / 16.97 | 16.77 / 16.80 | 1.24 / 1.52 | 1.23 / 1.50 | 151 / 193 | 18.15 |
| Irregular mixed crossing | 16.84 / 16.91 | 16.76 / 16.79 | 1.18 / 1.46 | 1.14 / 1.45 | 139 / 192 | 18.51 |

Every paced case averaged 59.97 FPS, with zero intervals over 33.33 ms across 3,578 samples. Draw calls, nodes, resources and texture memory matched within each pacing mode. Paced cases recorded zero measured managed allocations except Great Divide after the correction, which recorded a median 4,100 bytes. The stationary cases recorded no board synchronization events. Uncapped wide throughput changed from approximately 1,058 to 1,048 FPS, and the irregular crossing from 1,106 to 1,118 FPS. The dry control changed from 1,619 to 1,725 FPS. Short runs include scheduling variation and sampling allocations. They cannot isolate GPU work or establish a change in throughput. Physical Android performance remains unmeasured.

## Modular shoreline comparisons

Run the same Windows debug export twice with `modularShoreline` set to `false` and `true`. The first uses the original baked-grass atlas and disables modular sampling. This holds the board, animation defaults and present-day executable constant. Keep the window and presentation options matched and repeat both passes with `pacing` set to `normal` and `uncapped`.

Use `water-dry`, `water-river`, `water-lake`, `water-corners`, `water-heavy`, `water-snow-shoreline`, `water-mixed-shoreline`, and `reflections-mixed`. The shoreline fixture cases include both bridge axes. `water-heavy` now uses the winter presentation of Twin Basins, with its original topology. Use `reflections-updates` for scripted board and sprite synchronization through piece changes. `setupTimings` records wet descriptor/visual layout creation, synthetic fixture layout creation, and water mesh/depth/lookup binding. Cached map revisits can include only the binding step. [Shoreline implementation and visual review](BoardArtVerification.md#environment-independent-shorelines)

### Native Windows shoreline results

These measurements predate open water at the battlefield boundary. The original and modular paths used the same boundary treatment in these runs.

The Windows x64 debug export used the production integration source based on `5860132d8b2faaf41f875874d13b112f8368791f`. It reported Windows 10 build 19045, Godot 4.7.2 .NET, OpenGL Compatibility and an NVIDIA GeForce GTX 1060 3 GB. Each variant ran twice per case with 1.5 seconds of warm-up and three measured seconds, seed 42, ordinary presentation and no detailed GPU or CPU search diagnostics. The 900 × 650 client reported a 553 × 400 logical viewport and a 1465 × 1057 render texture. The actual framebuffer workload remains unresolved. Normal pacing used 59.973 Hz V-Sync. Uncapped disabled V-Sync and kept the engine cap at zero.

Each cell below gives P95 / P99 frame interval in milliseconds, taking the median of the two runs for each statistic. Draws and nodes are identical between renderer variants in each case. All wet cases averaged 59.97 FPS under normal pacing.

| Case | Normal original | Normal modular | Uncapped original | Uncapped modular | Draws / nodes |
| --- | --- | --- | --- | --- | --- |
| Dry control | 16.83 / 16.89 | 16.83 / 16.90 | 0.83 / 0.98 | 0.81 / 0.95 | 57 / 186 |
| Great Divide river | 16.79 / 16.85 | 16.81 / 16.92 | 1.37 / 1.59 | 1.28 / 1.44 | 187 / 193 |
| Blockhouse lake | 16.80 / 16.86 | 16.83 / 16.92 | 0.86 / 1.01 | 0.85 / 0.98 | 77 / 193 |
| Island Keep corners | 16.78 / 16.83 | 16.84 / 17.08 | 1.05 / 1.22 | 1.04 / 1.18 | 117 / 193 |
| Frostwater Basins | 16.79 / 16.86 | 16.79 / 16.86 | 1.02 / 1.20 | 1.06 / 1.21 | 119 / 195 |
| Snow bridges | 16.80 / 16.93 | 16.77 / 16.87 | 0.71 / 0.85 | 0.73 / 0.86 | 38 / 189 |
| Mixed bridges | 16.82 / 16.97 | 16.81 / 16.89 | 0.79 / 0.95 | 0.74 / 0.87 | 49 / 189 |
| Mixed reflections | 16.79 / 16.85 | 16.77 / 16.87 | 1.18 / 1.38 | 1.22 / 1.37 | 155 / 194 |

Uncapped Frostwater Basins averaged about 1,260 FPS in original mode and 1,178 FPS in modular mode. Other cases moved in both directions, including the dry control. The short runs include CPU and scheduling effects and cannot isolate shader execution. The uncapped frame sampler also grows its buffer and accounts for hundreds of KiB of measured allocations. Paced modular wet cases recorded zero managed allocation deltas during stationary sampling and no board synchronization events.

Native Godot reported the mask as R8, 836,352 bytes without mipmaps. The Great Divide lookup reported RGBA8 and 1,152 bytes, or eight bytes per board cell. The engine's process-wide texture estimate for the paced modular cases ranged from 12.92 MiB at Great Divide to 19.30 MiB at the mixed bridges after earlier cases had run. Original mode in the same executable lazily loaded the original atlas while retaining the new resources, adding about 4.25 MiB to that process counter. Driver allocation and physical GPU memory are outside the precision of those counters.

First wet setup included shader and texture loads and took 76.03 ms for the paced modular Great Divide case. Later first-time catalog layouts took 0.32–0.60 ms to resolve their visuals. Cached mesh, depth and lookup rebinding took 0.03–0.05 ms on the second play of those maps. The two mixed-bridge fixture builds took 0.27–0.28 ms and about 1.76–2.12 ms for water geometry, depth and lookup. The cached map and fallback regressions verify that the layout is not rebuilt in each rendered frame.

Two uncapped `reflections-updates` runs per path recorded 18 scripted synchronization events each. Median board synchronization was 0.887 ms with original shores and 0.906 ms with modular shores. Median sprite synchronization was 0.203 and 0.210 ms respectively. Frame P95/P99 was 1.55/1.79 ms and 1.61/1.84 ms. Both paths recorded 270 median draws and 188 nodes. Allocation totals of about 1.48 MB and 1.19 MB include the growing sampler buffer and scripted piece updates.

The archived `fccc05eeb8a714239236b687025048e6fb431d98` debug export uses the same original water surface code and shader as the integration base. It ran the dry, river, lake and corner cases under matched pacing. Prior uncapped P95/P99 was 0.78/0.89 ms for dry ground, 1.29/1.46 ms for Great Divide, 0.89/1.03 ms for Blockhouse, and 1.02/1.16 ms for Island Keep. The dry texture counter matched exactly. The paced texture estimates in the modular build were about 2.06–2.13 MiB higher in the comparable wet cases. These process totals include other cached art and cannot isolate the mask. Raw results for all 84 runs are retained in the local shoreline-rendering benchmark folder. Physical Android rendering cost remains unmeasured.

## Connected water comparisons

Water review uses opt-in cases with the same version 2 runner. Its original scenarios, default case lists and raw historical results retain their existing definitions. Add `cases` and `waterEffects` to the request for a controlled comparison.

| Case | Battlefield | Water configuration |
| --- | --- | --- |
| `water-dry` | Open Meadow | Dry control |
| `water-river` | Great Divide | Narrow river and two bridges |
| `water-lake` | Blockhouse | Open lake with a deeper center |
| `water-corners` | Island Keep | Inner and outer banks |
| `water-heavy` | Twin Basins | Two channels and a separate pool |

| Preset | `waterEffects` | Effects |
| --- | --- | --- |
| A | `static` | Still water with depth |
| B | `ripples` | Animation and shifting highlights |
| C | `lapping` | B plus lapping |
| D | `refraction` | C plus submerged refraction |
| E | `caustics` | C plus shallow light patterns |
| F | `all` | C plus both optical effects, matching normal animated gameplay with the owner's tuned defaults |

Use identical windows and ordinary presentation settings for each pass. The five cases advance through a Classic opening during setup and leave the Main board stationary through sampling. Compare the raw frame intervals, monitored canvas counts, memory counters and allocation deltas. The ordinary Quick profile still exercises turn resolution and sprite synchronization. Match effective pacing with the recorded display settings. [Water art and animation](BoardArtVerification.md#10c1g--connected-water)

### 10C.1g native Windows verification

This historical run precedes the owner's Blockhouse tuning and uses the shader values from the tested revision below. Repeat the matrix on the tuned build for a performance comparison.

The Windows debug export was built from `e0cd29b679a6e52dc83e828d6b7ad16ec7db7cf3`. It ran on Windows 10 build 19045 with an Intel Core i5-7500 and NVIDIA GeForce GTX 1060 3 GB, using Godot 4.7.2 .NET and OpenGL Compatibility. Each case ran once with 2 seconds of warm-up and 4 seconds of sampling, seed 42, ordinary presentation, detailed counters, and CPU diagnostics and viewport timing disabled. Windows reported a 900 × 650 client, a 553 × 400 logical viewport and a 1465 × 1057 render texture. Those reported texture dimensions leave the physical framebuffer workload unresolved. Normal pacing reported V-Sync enabled at 59.973 Hz.

| Quick case | FPS | Median / P95 / P99 frame ms | Median draws / objects / nodes | Texture estimate MiB | Managed allocation delta | Sprite sync P95 ms |
| --- | ---: | --- | --- | ---: | ---: | ---: |
| Small | 59.97 | 16.68 / 16.82 / 16.94 | 69 / 241 / 188 | 6.53 | 0 B | — |
| Scripted turns | 59.97 | 16.67 / 17.69 / 18.45 | 83 / 267 / 199 | 6.70 | 155,616 B | 9.46 (11 events) |
| Monster | 59.97 | 16.67 / 17.29 / 17.72 | 201 / 446 / 206 | 11.37 | 11,569,400 B | 0.44 (11 events) |

Quick recorded zero intervals over 33.33 ms across 718 samples. The dynamic rows include gameplay and instrumentation and provide short smoke comparisons for sprite synchronization. A four-second sample with 11 synchronization events provides limited precision on tail latency.

#### Water effects at normal pacing

Each terrain entry gives FPS / P95 frame interval in ms. Median intervals across all 30 cases were 16.67–16.68 ms. No interval exceeded 33.33 ms across 7,176 samples.

| Effects | Dry | River | Lake | Complex corners | Water-heavy | Worst P99 ms across cases |
| --- | --- | --- | --- | --- | --- | ---: |
| A · Static | 59.97 / 16.85 | 59.86 / 16.81 | 59.97 / 16.82 | 59.97 / 16.82 | 59.97 / 16.79 | 16.99 |
| B · Ripples | 59.97 / 16.81 | 59.97 / 16.81 | 59.97 / 16.81 | 59.97 / 16.82 | 59.97 / 16.81 | 17.00 |
| C · Lapping | 59.97 / 16.84 | 59.97 / 16.81 | 59.99 / 16.82 | 59.97 / 16.81 | 59.97 / 16.80 | 16.94 |
| D · Refraction | 59.97 / 16.79 | 59.97 / 16.78 | 59.97 / 16.79 | 59.97 / 16.78 | 59.97 / 16.80 | 16.92 |
| E · Caustics | 59.97 / 16.83 | 59.87 / 16.81 | 59.97 / 16.81 | 59.97 / 16.79 | 59.97 / 16.79 | 17.45 |
| F · All effects | 59.97 / 16.85 | 59.97 / 16.79 | 59.97 / 16.78 | 59.97 / 16.79 | 59.97 / 16.78 | 16.95 |

Median counters were identical for each map across all six presets. The engine's texture estimate includes assets cached by earlier cases. Dry Open Meadow has different board dimensions and art, so its total counts cannot isolate the water shader's cost.

| Case | Median draws | Median objects | Median nodes | Texture estimate MiB |
| --- | ---: | ---: | ---: | ---: |
| Dry | 57 | 219 | 186 | 5.86 |
| River | 187 | 395 | 191 | 10.55 |
| Lake | 77 | 257 | 191 | 10.59 |
| Complex corners | 117 | 292 | 191 | 10.66 |
| Water-heavy | 125 | 328 | 193 | 10.87 |

The 24 wet cases recorded zero process-wide managed allocation deltas during sampling. Two dry cases recorded 8,200 B each, and four recorded zero. The start and end board digests matched and no sprite synchronization events occurred in the stationary matrix. The renderer builds terrain geometry and depth during setup, then Godot advances the shader using engine time. These results cover stationary animation and short windows. They leave allocation during terrain replacement and GPU execution times to separate measurements.

#### Uncapped throughput

The runner reported V-Sync disabled and an engine cap of zero, with the same client and viewport dimensions. FPS here counts render callbacks per second. Display refresh and isolated GPU time require separate measurements.

| Case | Static FPS | Static median / P95 / P99 ms | All-effects FPS | All-effects median / P95 / P99 ms |
| --- | ---: | --- | ---: | --- |
| Dry | 1836.44 | 0.53 / 0.64 / 0.74 | 1809.54 | 0.54 / 0.66 / 0.77 |
| River | 1015.62 | 0.96 / 1.15 / 1.29 | 961.98 | 0.99 / 1.28 / 1.41 |
| Lake | 1234.13 | 0.78 / 0.97 / 2.66 | 1457.38 | 0.67 / 0.84 / 0.94 |
| Complex corners | 1308.62 | 0.75 / 0.88 / 1.00 | 1310.18 | 0.75 / 0.87 / 1.00 |
| Water-heavy | 1243.41 | 0.79 / 0.94 / 1.07 | 1254.82 | 0.78 / 0.91 / 1.03 |

Canvas counts, node counts and texture estimates matched the normal-pacing totals. Allocation estimates ranged from 553,392 to 1,299,408 B per case. The uncapped sampler preallocates 1,441 frame records for four seconds and grows its buffer as needed. The common 553,392 B delta matches two capacity increases for the 64-byte frame records, and the runs with more than 5,764 samples needed an additional increase. One short pass per preset leaves GPU cost and small differences, including the faster all-effects lake result, unresolved. Physical Android shader runtime, rendering performance, sustained thermals and battery use remain to be checked on the device.

## Water reflection comparisons

Opt-in cases pair the same water and board with `reflections` set to false and true. Use `waterEffects: "static"` for a third pass with still water and reflections. Keep the window and ordinary presentation settings fixed across each pair. The fixed cases are `water-dry`, `reflections-empty`, `reflections-mixed`, `reflections-wall` and `reflections-heavy`. The reflection fixtures contain zero, ten, ten and nineteen visible sources respectively. `reflections-updates` cycles published board states and measures both `board-sync` and `sprite-sync`. Those events are nested. The existing scenario defaults and historical results retain their recorded configurations.

### Native Windows measurements

Five passes used the clean Windows debug export of `9497cf7b5fc2bef2789d2cc1c675d82d02fc378c` on the Intel Core i5-7500 and NVIDIA GTX 1060 3 GB, with Godot 4.7.2 .NET and OpenGL Compatibility. Each sampled a 900 × 650 client once for four seconds after two seconds of warm-up. Seed 42, ordinary presentation and detailed counters were used, with CPU diagnostics and viewport timing disabled. Normal presentation used V-Sync at 59.973 Hz.

| Case | Off FPS / P95 ms | On FPS / P95 ms | Still on FPS / P95 ms | Median draws / objects / nodes |
| --- | --- | --- | --- | --- |
| Dry | 60.33 / 16.79 | 59.97 / 16.80 | 59.97 / 16.80 | 57 / 219 / 186 |
| Empty shore | 59.97 / 16.79 | 59.97 / 16.83 | 59.97 / 16.80 | 142 / 307 / 185 |
| Mixed shore | 59.97 / 16.81 | 59.97 / 16.81 | 59.97 / 16.81 | 156 / 334 / 191 |
| Connected wall | 59.97 / 16.78 | 59.97 / 16.83 | 59.97 / 16.79 | 272 / 536 / 195 |
| Reflection-heavy | 59.97 / 16.81 | 59.97 / 16.79 | 59.97 / 16.81 | 160 / 377 / 204 |
| Board updates | 59.97 / 16.85 | 59.97 / 16.92 | 59.97 / 17.00 | 270 / 527 / 186 |

V-Sync-limited medians were 16.67–16.68 ms and P99 reached 17.42 ms. Across 4,305 measured intervals, zero exceeded 33.33 ms. Median draw, object and node counts matched for each case across the three passes. The stationary wet cases recorded zero process allocation growth. The paired update case recorded 734,824 B with reflections off and 751,840 B on. P95 board synchronization was 0.581 ms off and 0.694 ms on. The nested sprite synchronization P95 was 0.113 ms off and 0.229 ms on. The update pass includes fixture construction and all ordinary presentation updates.

The engine estimated about 4.26 MiB more texture memory on the wall, heavy and update cases with reflections enabled, and 5.68 MiB more on the mixed case. The dry and empty cases had identical memory estimates. The shared RGBA8 atlas is about 4.25 MiB. The remaining figures include engine resources and assets cached by earlier cases. The lookup updates when a source, artwork or footprint changes. Reflection motion uses shader time without a new frame callback or a geometry rebuild.

#### Uncapped throughput

The runner reported V-Sync disabled and an engine cap of zero. Measured FPS counts render callbacks. Frame intervals include engine and system work.

| Case | Off FPS | Off median / P95 / P99 ms | On FPS | On median / P95 / P99 ms |
| --- | ---: | --- | ---: | --- |
| Dry | 1685.24 | 0.56 / 0.79 / 0.94 | 1682.31 | 0.57 / 0.78 / 0.92 |
| Empty shore | 1142.23 | 0.84 / 1.10 / 1.25 | 1181.48 | 0.82 / 1.04 / 1.17 |
| Mixed shore | 1089.98 | 0.88 / 1.14 / 1.34 | 1093.03 | 0.88 / 1.12 / 1.28 |
| Connected wall | 756.69 | 1.27 / 1.65 / 1.92 | 761.21 | 1.26 / 1.62 / 1.79 |
| Reflection-heavy | 975.96 | 0.99 / 1.29 / 1.66 | 1001.28 | 0.99 / 1.21 / 1.36 |
| Board updates | 838.22 | 1.21 / 1.59 / 1.77 | 921.77 | 1.16 / 1.49 / 1.68 |

The sampled static-board throughput stayed close for the wall and mixed fixtures. Short runs permit scheduling variation, including the faster empty control and update readings in the second pass. Use repeated randomized pairs and GPU timing to estimate small rendering costs. Stationary allocation estimates matched between the corresponding uncapped cases and include benchmark buffer growth. The dynamic uncapped pass also includes per-update fixture and instrumentation costs. Physical Android rendering time and power consumption remain pending.

## Shoreline foam comparisons

Set `shoreFoam` to false and true in paired requests. Use the same seed, display, pacing and water options in each pair. `water-river`, `water-lake` and `water-corners` exercise a narrow crossing, open lake and complex banks. The option also works with the opt-in reflection fixtures. The previous water and reflection measurements record the behavior at their tested revisions.

### Native Windows measurements

The clean Windows debug export of `8342cbc16cc949c3d92c1314e55f14be4b1c5504` ran on the Intel Core i5-7500 and NVIDIA GTX 1060 3 GB in Godot 4.7.2 .NET OpenGL Compatibility. Each case used seed 42 and sampled a 900 × 650 client for four seconds after a two-second warm-up. Detailed counters were on. Viewport timing and CPU diagnostics were off. Normal pacing used a 59.973 Hz V-Sync display. Each cell in the timing columns gives FPS / P95 / P99 frame interval in ms.

| Case | Foam off | Foam on | Median draws / objects / nodes | Texture estimate MiB |
| --- | --- | --- | --- | ---: |
| Dry control | 60.41 / 16.80 / 16.86 | 59.97 / 16.76 / 16.82 | 57 / 219 / 186 | 5.86 |
| Narrow river | 59.97 / 16.81 / 16.89 | 59.97 / 16.77 / 16.80 | 187 / 395 / 191 | 10.55 |
| Open lake | 59.97 / 16.82 / 16.92 | 59.97 / 16.76 / 16.79 | 77 / 257 / 191 | 16.27 |
| Complex corners | 59.97 / 16.81 / 16.89 | 59.97 / 16.77 / 16.79 | 117 / 292 / 191 | 16.34 |
| Water-heavy | 59.97 / 16.78 / 16.84 | 59.97 / 16.77 / 16.79 | 125 / 328 / 193 | 16.55 |

Median intervals were 16.67–16.68 ms. Zero of 2,391 intervals exceeded 33.33 ms. Draw, object, node and texture estimates matched each pair. The wet cases recorded zero process allocation growth during sampling. The dry control recorded 8,200 B in each pass. Each board remained stationary and had zero sprite synchronization events. Foam uses shader time and shared bank coverage, with no per-frame managed update or geometry rebuild.

#### Uncapped throughput

Godot reported V-Sync disabled and an engine cap of zero. The client was still 900 × 650, with a reported render texture of 1465 × 1057. The figures measure render callbacks rather than isolated GPU execution.

| Case | Foam off FPS | Off median / P95 / P99 ms | Foam on FPS | On median / P95 / P99 ms |
| --- | ---: | --- | ---: | --- |
| Dry control | 1639.73 | 0.58 / 0.80 / 0.95 | 1551.87 | 0.62 / 0.83 / 0.96 |
| Narrow river | 921.73 | 1.05 / 1.34 / 1.58 | 942.08 | 1.02 / 1.30 / 1.50 |
| Open lake | 1370.39 | 0.69 / 0.96 / 1.10 | 1507.72 | 0.64 / 0.84 / 0.98 |
| Complex corners | 1141.93 | 0.84 / 1.11 / 1.26 | 1225.06 | 0.79 / 1.00 / 1.13 |
| Water-heavy | 1150.15 | 0.83 / 1.11 / 1.29 | 1168.50 | 0.83 / 1.05 / 1.20 |

The dry control varied by about 5.4% between passes, and the wet cases were faster in the second pass. Short runs in a fixed order leave the isolated shader cost unresolved. The lake's foam-on run crossed the sampler's next buffer threshold at 5,764 records. Other paired allocation estimates matched. Repeat randomized pairs with GPU timing to measure smaller differences. Physical Android performance and battery results remain pending.

## Connected forest comparisons

Use opt-in cases `water-dry`, `forest-isolated`, `forest-small`, `forest-dense`, `forest-disconnected`, `forest-water` and `forest-updates`. Run the same request with `forestRendering` set to `legacy`, `primary` or `connected`. The first shows baked forest tiles, the second shows only center trees, and the third also draws connectors. The synthetic forest cases use a 10 × 8 viewport layout. The update case alternates two precomputed board snapshots with the same terrain and measures nested `board-sync` and `sprite-sync` events. The default scenario list retains its existing definitions.

### Native Windows results

These results record the initial forest build, before the replacement tree PNG, shoreline connector restrictions, foreground piece overlap and cached water visibility fix. The final configuration has no separate performance measurements.

The Windows x64 debug export of `5c3970fda7303af0a26e0b4877b8bb61161affb2` used scenario version 2 and Godot 4.7.2 .NET on an Intel Core i5-7500 and NVIDIA GTX 1060 3 GB. The native Compatibility backend used OpenGL 3.3. The window was 900 × 650 in landscape with a reported render texture of 1465 × 1057. Each repetition used seed 42, two seconds of warm-up and four seconds of measurement with detailed counters on, standard presentation settings, viewport timing off and CPU search diagnostics off.

All 27 repetitions completed. Board digests matched across modes and remained stable within each static case. The dry control uses the 6 × 5 Open Meadow map. The 10 × 8 fixtures include one forest tile, a 2 × 2 block, a dense stand of 24 tiles, 10 tiles in disconnected regions, and seven forest tiles bordering a 6 × 2 body of water. The water and update fixtures include a knight, castle and grave. The update case alternates one additional knight while keeping forest placement and water topology fixed.

The 21 V-Sync repetitions ran at 59.973 Hz and averaged 59.97 FPS, with 60.27 FPS in the legacy dry control. Median frame intervals ranged from 16.67 to 16.68 ms, P95 from 16.79 to 16.95 ms, and P99 from 16.82 to 17.25 ms. None of the 5,023 samples exceeded 33.33 ms. The entries below are ordered legacy / primary / connected. Draws, objects, nodes and engine-reported texture memory are medians.

| Case | P95 ms | P99 ms | Draw calls | Objects | Nodes | Texture MiB |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Dry | 16.80 / 16.79 / 16.81 | 16.87 / 16.86 / 16.85 | 57 / 57 / 57 | 219 / 219 / 219 | 186 / 186 / 186 | 5.86 / 5.86 / 5.86 |
| Isolated | 16.79 / 16.82 / 16.81 | 16.88 / 16.99 / 16.90 | 97 / 97 / 97 | 257 / 258 / 258 | 186 / 186 / 186 | 10.38 / 10.29 / 10.29 |
| 2 × 2 | 16.82 / 16.80 / 16.81 | 16.90 / 16.95 / 16.99 | 96 / 95 / 95 | 256 / 257 / 257 | 186 / 186 / 186 | 10.46 / 10.29 / 10.29 |
| Dense | 16.82 / 16.83 / 16.80 | 16.94 / 16.93 / 16.87 | 103 / 93 / 93 | 254 / 255 / 255 | 186 / 186 / 186 | 10.46 / 10.29 / 10.29 |
| Disconnected | 16.79 / 16.83 / 16.84 | 16.82 / 16.90 / 16.92 | 98 / 94 / 94 | 255 / 256 / 256 | 186 / 186 / 186 | 10.46 / 10.29 / 10.29 |
| Water | 16.82 / 16.80 / 16.82 | 16.88 / 16.88 / 16.87 | 97 / 93 / 93 | 259 / 260 / 260 | 189 / 189 / 189 | 10.61 / 16.12 / 16.12 |
| Updates | 16.95 / 16.88 / 16.83 | 17.18 / 17.07 / 17.25 | 97 / 93 / 93 | 259 / 260 / 260 | 189.5 / 189.5 / 189.5 | 10.67 / 16.18 / 16.18 |

Board-sync P95 in the update case was 0.343 / 0.376 / 0.354 ms. The nested sprite-sync P95 was 0.179 / 0.209 / 0.166 ms. The cumulative process-managed allocation counter rose by 41,000 / 24,600 / 24,600 bytes in the respective update runs and recorded no increase within the settled V-Sync measurement windows. Snapshot changes reuse the forest layout and mesh while the visual terrain and settings stay the same.

| Uncapped case | Average FPS (legacy / connected) | Median ms | P95 ms | P99 ms |
| --- | ---: | ---: | ---: | ---: |
| Dry | 1717.88 / 1712.99 | 0.56 / 0.57 | 0.73 / 0.73 | 0.85 / 0.85 |
| Dense | 1339.00 / 1412.45 | 0.73 / 0.69 | 0.89 / 0.85 | 1.04 / 0.99 |
| Water | 1370.47 / 1387.26 | 0.71 / 0.70 | 0.90 / 0.89 | 1.04 / 1.03 |

The short samples show similar frame pacing and draw counts with connectors on and off. The water fixtures report about 5.5 MiB more engine texture memory with either tree mode. These measurements do not isolate the cause of that difference, and resource caching can affect the totals. The legacy preset uses the same build with the forest canvas hidden on forest boards, so it can retain the canvas and tree texture in the loaded scene. Process allocation includes benchmark instrumentation. These single repetitions on one GPU provide a local comparison. Physical Android appearance, performance, memory, thermals and battery use remain pending.

## Winter terrain comparisons

Use the opt-in `snow-plain`, `snow-field`, `snow-mountains`, `snow-dense`, `snow-mixed`, `snow-updates`, `snow-frostcrag` and `snow-flintmoor` cases. The first six use 12 × 12 controlled boards. The plain control uses the unaccented plain base. The field uses default deterministic mounds and accents. The mixed forest fixture includes foreground overlap and both tree families. The update case alternates two cached snapshots of this board, changing one knight and recording board-sync and nested sprite-sync. The two catalog cases resolve the normal opening to produce a settled board on the actual winter sidecars. The default scenario list and prior measurements are retained.

Snow accents reuse the tile drawing pass and introduce no scene nodes per accent. Both tree families share one forest mesh and one texture atlas. Foreground overlap uses the same atlas and batches by piece texture. Terrain appearances and base forest mesh geometry are cached across snapshot changes. Tuning recomputes the affected visuals using stable samples.

### Native Windows winter results

The Windows x64 debug export of `fccc05eeb8a714239236b687025048e6fb431d98` ran on the Intel Core i5-7500 and NVIDIA GTX 1060 3 GB with Godot 4.7.2 .NET and native OpenGL 3.3 Compatibility. Scenario version 2 used a 900 × 650 window, a reported 1465 × 1057 render texture, seed 42, two seconds of warm-up and four seconds of measurement. Detailed counters were on and viewport timing and CPU diagnostics were off. Each case in the table completed one repetition with V-Sync at 59.973 Hz.

| Case | FPS | Frame P95 / P99 (ms) | Median draws / objects | Median nodes | Texture MiB | Allocated bytes |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Plain | 60.31 | 16.77 / 16.79 | 27 / 309 | 187 | 10.07 | 0 |
| Seeded snow | 59.97 | 16.79 / 16.86 | 150 / 350 | 187 | 10.36 | 0 |
| Snowy mountains | 59.97 | 16.77 / 16.88 | 148 / 348 | 187 | 10.51 | 0 |
| Dense snowy forest | 59.97 | 16.82 / 16.90 | 125 / 343 | 187 | 10.51 | 0 |
| Mixed forest | 59.97 | 16.76 / 16.80 | 159 / 387 | 196 | 10.85 | 0 |
| Mixed forest updates | 59.97 | 16.85 / 18.42 | 159 / 387 | 196.5 | 10.85 | 49,200 |
| Frostcrag Cross | 59.97 | 16.79 / 16.82 | 63 / 215 | 193 | 10.91 | 0 |
| Winter Flintmoor | 59.97 | 16.77 / 16.80 | 187 / 448 | 202 | 10.91 | 0 |

No interval exceeded 33.33 ms across 1,914 V-Sync samples. Static board digests stayed stable. The snow field recorded more draw calls than the plain control with the same scene node count. Texture counters are engine estimates and can include resources cached from earlier cases. Allocation deltas include the sampler.

| Uncapped case | Average FPS | Median / P95 / P99 (ms) | Samples above 33.33 ms |
| --- | ---: | ---: | ---: |
| Plain | 2046.88 | 0.49 / 0.59 / 0.73 | 0 |
| Dense snowy forest | 1268.59 | 0.77 / 0.94 / 1.07 | 0 |
| Mixed forest | 1070.68 | 0.91 / 1.13 / 1.29 | 0 |

The uncapped cases completed with 8,184, 5,074 and 4,282 samples respectively. Process-managed allocation deltas were 1,291,208 bytes on the plain control and 553,392 bytes on both forest cases.

The primary `snow-updates` repeat recorded board-sync and nested sprite-sync P95 of 16.626 / 16.549 ms over 11 updates. A follow-up at the same revision ran the ordinary and mixed snowy update fixtures with both pacing modes.

| Update fixture | V-Sync board / sprite P95 (ms) | Uncapped board / sprite P95 (ms) | V-Sync frame P99 (ms) |
| --- | ---: | ---: | ---: |
| Ordinary forest | 16.646 / 16.559 | 0.902 / 0.796 | 18.19 |
| Mixed snowy forest | 16.583 / 16.510 | 0.974 / 0.894 | 18.43 |

Both update fixtures showed the longer spans with V-Sync and sub-millisecond spans uncapped. The samples correlate the longer timing with pacing. They do not isolate where the rendering thread waited or establish a snow-specific cost. No interval in the follow-up exceeded 33.33 ms. These are short samples on one Windows PC. Physical Android performance remains unmeasured.

## Output and metric definitions

The app consumes `user://render-benchmark.json` once and moves it into `user://render-benchmarks/<run>/request.json`. Normal launches skip the collector when there is no request. The runner writes `run.json` with status, platform, adapter, OS, build, effective request and an index of completed cases. Each completed repetition gets its own JSON file and summary line. `invalid` includes the failure reason. If the process is killed, `running` marks an unfinished run and completed repetition files remain readable. Resize, orientation change or loss of focus during measurement invalidates the active run. The 1,000,000-sample buffer limit also invalidates a run rather than silently truncating it.

- **Frames.** `rawFrames` records monotonic wall-clock intervals between Godot `FramePostDraw` callbacks. `frameSummary` reports FPS as samples divided by the total sampled interval, min, max, median, p95, p99, population standard deviation and counts and percentages strictly above 16.67 and 33.33 ms. Quantiles use linear interpolation. Startup intervals are kept separately. These wall times include scheduling, waits and frame pacing.
- **Renderer.** Detailed mode samples canvas draw calls, reported object/primitive counts, Godot nodes, resources and static memory. Trend rows also contain engine process time. Set `viewportTiming` to true in a separate run to ask the driver for viewport render CPU/GPU timing. The default leaves those timestamp queries off because they can affect rendering. Positive texture/video bytes are engine estimates. A null value denotes disabled or unavailable data, including nonpositive counters from Compatibility backends. Known software adapters report no GPU execution time even if Godot provides a backend timing value. A render interval never stands in for GPU execution time, and static allocations never stand in for video memory.
- **Managed memory.** Start, periodic and end trend samples include estimated managed heap bytes, process-wide cumulative `GC.GetTotalAllocatedBytes(false)`, and collection counts by generation. The delta estimates managed allocations across threads, including instrumentation. No explicit collection runs. Per-decision CPU allocation uses the worker thread counter around the decision.
- **Gameplay events.** Events identify the next raw frame index, starting offset and inclusive duration. A submission can include a nested resolved publication and sprite synchronization. Durations are nested, so adding them would double-count. Compare the tagged interval and nearby intervals with the rest of the distribution. Replacement and restart are recorded separately.
- **Monster work.** The game uses its existing search profile and command path. Worker elapsed time excludes queue wait and main-thread submission. Detailed CPU search diagnostics are off by default. Set `cpuDiagnostics: true` in the request to use the existing diagnostic engine path, which adds resolved pairs, depth and elapsed-limit flags where available. The diagnostics can add work and slightly affect where the same elapsed guard triggers. With it disabled the worker uses ordinary `Decide` and continues to measure elapsed time and allocations. Samples crossing the measured window boundaries are excluded.
- **Thermals and power.** The app exports no inferred thermal or battery statistics. Pair the results with external readings and controlled conditions when comparing sustained behavior.

Detailed sampling buffers records in memory and writes only between repetitions. For an overhead check on the same revision, alternate short settled runs with `detailedCounters` on and off. The lighter mode retains the frame sampler, gameplay event tagging and managed boundary counters. Keep `viewportTiming` off in both runs to isolate the ordinary counter reads. The lighter mode still has a sampler, so this comparison measures the added counters rather than all instrumentation. Compare timestamp queries in their own paired experiment.

## Original cloud verification (scenario version 1)

The benchmark implementation, cloud runs and package exports use source revision `7787ceccfaeb132b2155eeac393c13ff6627a7ea`. The review-only documentation commit follows it. Candidate builds used .NET SDK 10.0.404 and Godot 4.7.2 .NET on Debian 13.7 x86-64.

- Local solution and Release benchmark builds passed with zero warnings. The 437-case xUnit suite and both Godot presentation regressions passed, including the existing seeded CPU outcome. A normal launch under both regressions created no benchmark directory. Release CLI smoke, 96 historic archive hashes, formatting and DocFX local-link checks passed. Domain, AI, maps, sidecars, shaders and artwork are byte-identical to 10C.
- All nine rendered cases wrote raw intervals and summaries. A paired portrait run repeated 12 × 12 cases with opposing targets hidden and Reduce motion on, while leaving ambient motion on. Board hashes matched across repeats. The runner also rejected an invalid scenario request without starting play.
- A shortened 17-second sustained test crossed the periodic memory sampling boundary. This verifies the trend mechanism. A physical 20-minute sample is still outstanding.
- The Windows x64 and Android ARM64 debug packages include the activation logic in their managed assemblies. Android ordinary and device-timing managed builds passed. The APK retained `com.castrumtactics.prototype` and verified with APK Signature Scheme v2 and 16 KiB ZIP alignment. It uses a disposable cloud key. Godot emitted its existing editor-settings teardown diagnostic after export.

The 900 × 650 cloud window reported a 1465 × 1057 render texture. The engine reported a 60 FPS cap and V-Sync disabled. These were short runs in a shared software-rendered host with varied scheduling load. Treat them as instrumentation checks.

| Scenario | Median frame interval | Median draw calls | Diagnostic coverage |
| --- | --- | --- | --- |
| Small | 22.8 ms | 55 | Settled Demonstration opening |
| Large | 23.6 ms | 71 | Great Divide and the production sidecar |
| Castles | 25.5 ms | 176 | 64 pieces |
| Damage | 68.0 ms | 1,443 | Synthetic severe damage and graves |
| Targets | 25.6 ms | 59 | 95 shared targets |
| Turns | 27.5 ms | 59 | 5 authoritative publications |
| Lifecycle | 20.1 ms | 39 | 2 restarts and 2 replacements |
| Monster | 23.8 ms | 96 | 5 completed worker samples |
| Extended | 21.1 ms | 97 | 5 worker samples in the short suite run |

Two alternating uncapped runs per counter mode, with viewport timing off, produced the following ranges of per-run medians. Engine cap was zero and Godot reported V-Sync disabled. Both scenes kept identical start and end board hashes.

| Uncapped scene | Lighter sampler | Detailed counters |
| --- | --- | --- |
| Small | 7.96–9.29 ms | 9.79–10.57 ms |
| Castles | 12.46–12.56 ms | 12.46–12.49 ms |

These short cloud windows establish an overhead comparison procedure. Load varied across windows, so the results do not isolate total instrumentation cost or establish native pacing. The independent viewport-timing probe exercised opt-in CPU render timing and kept physical GPU time null on llvmpipe.

Native Windows and physical Android results were still outstanding at the end of this cloud verification. The later [native baseline](NativeRenderingBaseline.md) records those runs and their comparison settings.

## PR #30 review follow-up (scenario version 2)

Ground-health marks appear only on damaged empty playable squares and damaged knight squares. Both factions and rulesets use the same presentation rule. Grass, sand, snow and bridge wear continue to reflect authoritative health beneath castles and graves. The rendering benchmark now records the visible marker count with each board digest. JSON schema version 1 remains readable and the scenario collection advances to version 2.

Classic resolution never leaves a worn empty square. A collision creates a grave, a surviving capture leaves a knight, and an upgrade produces a castle. The representative fixture therefore exercises damaged knights in a reachable position. The synthetic extreme fixture exercises the worn-empty rendering case and the upper end of the marker workload.

Matched Compatibility runs compared the original PR head `62d6840` to the visibility change (source committed as `a36d80f`) on Mesa llvmpipe. Each workload has four repetitions per revision, collected in before/after/after/before order with two seconds of warm-up and four seconds of measurement. The 900 × 650 window used the same render texture, static presentation settings, and an uncapped engine on both revisions. Board hashes matched across revisions. Before-marker counts are calculated from the version 1 renderer rule and fixture. Each mark uses two antialiased circles.

| Case | Visible markers | Median draw calls | Median interval, ms | p95, ms | p99, ms |
| --- | --- | --- | --- | --- | --- |
| Extreme damage | 288 → 154 | 1,443 → 907 | 21.27–24.64 → 20.06–23.98 | 27.69–34.96 → 26.97–34.98 | 32.80–63.39 → 34.52–48.00 |
| Castles control | 0 → 0 | 176 → 176 | 10.19–10.76 → 9.36–10.78 | 12.35–13.68 → 12.52–15.57 | 14.95–17.13 → 16.65–25.04 |

Frame interval columns show the range of per-repetition statistics. The median and percentile ranges overlap, so the cloud runs establish a draw-call reduction and leave the frame-time benefit inconclusive. The undamaged castle control helps show software-host variation. The reachable damage replay rendered 10 visible marks and 237 median draw calls in a short smoke run. The remaining damage workload still warrants a 10C.2 investigation, with the reachable fixture as the first comparison and the synthetic extreme as an upper bound. Default Monster samples recorded worker time and allocations with null search counts. Opting in added resolved pair counts. [Before and after](assets/10c0/damage-visibility.jpg)

The original 1,443-draw-call damage result remains above as historical evidence. The native review retains both damage fixtures and puts Android turn-resolution work first on the 10C.2 investigation list. [Native baseline](NativeRenderingBaseline.md) · [Visual roadmap](VisualDevelopmentRoadmap.md#10c2--foundational-rendering-optimization)
