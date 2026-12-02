# 10C.2 foundational rendering optimization

The renderer retains piece sprites when their visible appearance is unchanged. The clearest benefit is faster snapshot presentation on the Xperia. Windows paced frame times stayed broadly stable, with lower synchronization costs in several updating workloads. Ten matched native Windows captures produced identical pixels. Foliage overlap and reflection preparation are the main measured follow-up opportunities.

## Completed-artwork baseline

The baseline is integrated settlement revision `a5e48acf289fa9b7f356386ff6de2aae12f5b444` with Godot 4.7.2 .NET debug exports and rendering scenario version 2. The earlier [10C.0 native baseline](NativeRenderingBaseline.md) and [artwork comparisons](RenderingBenchmarks.md) remain historical evidence.

Windows 10 build 19045 used the Intel Core i5-7500 and NVIDIA GTX 1060 3 GB, OpenGL Compatibility with driver 560.94, and .NET 8.0.34. The Windows window was 900 × 650 on a 3440 × 1440 display at 59.973 Hz and the power plan was High performance. The Xperia 1 V (XQ-DQ54) ran Android 15, .NET 9.0.23 and OpenGL ES 3.2 Compatibility on the Adreno 740 with driver V@0676.71. The portrait client was 1096 × 2560 at 60 Hz. Both pilot runs used ordinary visual settings, seed 42, opposing targets visible, two seconds of warm-up and four measured seconds. Viewport timings and detailed CPU search diagnostics were off.

Android's display service reported an active 1096 × 2560 mode and advertised 1644 × 3840 modes. The system was back at 120 Hz outside the app. Use the in-app 60 Hz reading and accepted frame intervals for the pilot's presentation cadence.

| Pilot scenario | Windows FPS / frame P95 / P99 | Xperia portrait FPS / frame P95 / P99 |
| --- | ---: | ---: |
| Demonstration, settled | 59.97 / 16.81 ms / 16.89 ms | 60.07 / 17.20 ms / 17.66 ms |
| Scripted turns | 59.97 / 17.00 ms / 18.83 ms | 60.13 / 18.47 ms / 20.57 ms |
| Great Divide, Monster | 59.97 / 17.49 ms / 17.84 ms | 59.69 / 19.63 ms / 24.22 ms |

The scripted-turn pilot recorded 11 sprite-sync events on each platform. Median and observed maximum were 16.06 and 16.36 ms on Windows, and 1.14 and 5.16 ms on Android. Monster had one interval over 33.33 ms on Android. The existing sprite-sync timer includes rebuilding all piece nodes, updating dependent overlays and collecting and publishing reflections. The duration is wall time on the main thread. Native synchronization and pacing can contribute to it. These pilot measurements establish the workload and measurement range for the longer paired study.

For the principal Windows comparison, each case uses five repetitions with a five-second warm-up and 15 measured seconds. The table pools frame intervals or synchronization events across the repetitions. Approximate texture memory and draw counts come from Godot's counters. A zero process-allocation delta can reflect the resolution of `GC.GetTotalAllocatedBytes(false)`.

| Windows with V-Sync | P95 / P99 frame interval | Over 22 / 33.33 ms | Median draw calls | Sprite-sync P95 | Fixture board-sync P95 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Scripted turns | 17.07 / 18.89 ms | 4 / 2 of 4,494 | 89 | 16.27 ms | — |
| Forest update | 17.23 / 17.98 ms | 0 / 0 of 4,495 | 96 | 16.62 ms | 16.67 ms |
| Reflection update | 16.89 / 17.34 ms | 0 / 0 of 4,495 | 270 | 0.22 ms | 1.06 ms |
| Wide bridge update | 16.91 / 19.17 ms | 0 / 0 of 4,495 | 138 | 0.33 ms | 0.55 ms |
| Reachable damage | 16.79 / 16.87 ms | 0 / 0 of 4,495 | 281 | — | — |

The scripted turn publication, which includes the renderer and other scene work, had a 16.39 ms P95 across 205 events. The nested overflow updates measured 0.12 ms P95 across 40 events. A separate count of 215 sprite-sync events includes synchronization during scripted restarts. The forest timer's proximity to one refresh interval makes matching uncapped timings important. The large difference between forest and reflection scenarios also shows that no single sprite-sync figure describes all workloads.

| Windows with V-Sync disabled | FPS | P95 / P99 frame interval | Sprite-sync P95 | Fixture board-sync P95 |
| --- | ---: | ---: | ---: | ---: |
| Scripted turns | 1,389 | 0.92 / 1.08 ms | 0.63 ms | — |
| Forest update | 1,401 | 0.89 / 1.06 ms | 0.85 ms | 0.89 ms |
| Reflection update | 934 | 1.43 / 1.64 ms | 0.21 ms | 1.12 ms |
| Wide bridge update | 1,264 | 1.00 / 1.19 ms | 0.30 ms | 0.46 ms |
| Reachable damage | 681 | 1.77 / 1.94 ms | — | — |

Uncapped scripted turns and forest updates show much shorter sprite-sync wall times. Presentation settings and the scripted update interval stayed the same. V-Sync and scheduling therefore matter when interpreting the 16 ms desktop timings. The different timing paths cannot isolate how much time was spent waiting for graphics work.

The broader Windows profile used two repetitions with a four-second warm-up and ten measured seconds. All 38 repetitions completed and no measured interval exceeded 33.33 ms. The two static artwork repeats were near 59.97 FPS. The mixed shoreline and castle rows use synthetic presentation fixtures. Great Divide is the actual 12 × 12 map. Extreme damage is a synthetic stress fixture, and the reachable case above is an authoritative replay.

| Windows coverage baseline | Draw calls | Scene nodes | Texture estimate | P95 frame interval |
| --- | ---: | ---: | ---: | ---: |
| Small board | 72 | 192 | 8.84 MB | 16.83 ms |
| Great Divide | 190 | 196 | 15.87 MB | 16.80 ms |
| Dense targets | 205 | 226 | 15.87 MB | 16.80 ms |
| Dense castles | 258 | 255 | 15.90 MB | 16.79 ms |
| Dense forest | 93 | 191 | 15.90 MB | 16.80 ms |
| Water-heavy Twin Basins | 119 | 199 | 15.79 MB | 16.80 ms |
| Reflection-heavy | 156 | 210 | 21.36 MB | 16.80 ms |
| Wide damaged bridge | 153 | 198 | 21.75 MB | 16.80 ms |
| Grass and snow shore | 52 | 194 | 21.97 MB | 16.80 ms |
| Grass, snow and sand shore | 69 | 193 | 22.37 MB | 16.80 ms |
| Winter Flintmoor | 187 | 205 | 22.40 MB | 16.80 ms |
| Checkerboard overflow | 153 | 193 | 22.40 MB | 16.80 ms |
| Overflow with damage updates | 155 | 198 | 22.92 MB | 17.02 ms |
| Settlement village | 187 | 195 | 23.67 MB | 16.96 ms |
| Mixed settlement and water | 128 | 193 | 23.77 MB | 16.80 ms |
| Extreme damage | 883 | 278 | 23.78 MB | 16.86 ms |
| Repeated restarts and map revisits | 66 | 194 | 24.30 MB | 17.52 ms |
| Great Divide, Monster | 236 | 246 | 23.80 MB | 17.51 ms |

Texture estimates are whole-renderer snapshots with previously visited scenes already cached. They describe the progression through this request, including shared atlases and viewport textures. Treat each value as a reading at that point in the run.

The portrait Xperia baseline used three repetitions per case, five seconds of warm-up and 15 measured seconds. The static dry and environmental cases held about 60.1 FPS. The dense castle benchmark uses the approved default singleton artwork. The connected mode has a separate diagnostic request because it changes presentation settings.

| Xperia portrait, paced | FPS | P95 / P99 frame interval | Over 22 / 33.33 ms | Median draw calls | Sprite-sync P95 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Dry control | 60.15 | 19.50 / 21.24 ms | 12 / 0 of 2,705 | 57 | — |
| Great Divide opening | 60.14 | 21.35 / 23.71 ms | 98 / 0 of 2,705 | 190 | — |
| Dense castles | 60.11 | 21.96 / 24.60 ms | 134 / 0 of 2,702 | 258 | — |
| Dense forest | 60.15 | 19.98 / 21.60 ms | 17 / 0 of 2,705 | 93 | — |
| Water-heavy Twin Basins | 60.13 | 20.81 / 22.37 ms | 51 / 0 of 2,703 | 119 | — |
| Mixed settlement and water | 60.15 | 20.84 / 22.46 ms | 44 / 0 of 2,705 | 128 | — |
| Checkerboard overflow | 60.12 | 21.04 / 22.95 ms | 62 / 0 of 2,705 | 153 | — |
| Scripted turns | 58.93 | 24.55 / 36.03 ms | 175 / 38 of 2,651 | 89 | 10.66 ms |
| Forest update | 59.60 | 22.90 / 30.37 ms | 148 / 2 of 2,680 | 96 | 8.15 ms |
| Great Divide, Monster | 59.93 | 20.54 / 27.57 ms | 113 / 3 of 2,694 | 254 | 7.58 ms |

The scripted turns miss the provisional Android pacing targets. The forest update also exceeds the 3 ms board-sync guideline at 8.89 ms P95. Both observations are stronger evidence for investigating publication than the four-second pilot alone. The tests associate long wall-time updates with those workloads and leave the contribution of the driver, garbage collector, scheduler and visual subsystems open.

## Xperia portrait before and after

The optimized ARM64 debug export used `312355bcfa8c7e541b41ebe68b4cdd65faf4d3cd`, the same Adreno driver and the same 1096 × 2560 native client at 60 Hz. All 30 pairs matched the start and end board digests, including the sampled Monster cases. The updating cases were measured over 123 sprite-sync events each. The same seven static cases retained their median draw calls, scene nodes and texture counters. Optimized static P95s ranged from 19.55 to 21.48 ms, and there were no intervals above 33.33 ms.

| Workload | FPS | Frame P95 / P99 | Intervals over 33.33 ms | Sprite-sync P95 | Wider publication or fixture sync P95 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Scripted turns | 58.93 → 59.08 | 24.55 → 23.29 / 36.03 → 32.63 ms | 38 → 23 | 10.66 → 4.48 ms | 12.54 → 5.92 ms publication |
| Forest update | 59.60 → 59.80 | 22.90 → 21.75 / 30.37 → 30.01 ms | 2 → 1 | 8.15 → 6.80 ms | 8.89 → 7.52 ms fixture sync |
| Great Divide, Monster | 59.93 → 60.09 | 20.54 → 18.97 / 27.57 → 22.75 ms | 3 → 1 | 7.58 → 1.21 ms | 9.64 → 2.27 ms publication |

Scripted turn sprite-sync P95 fell 58%. Monster's fell 84%, and that workload met the provisional frame-time thresholds in both versions. Scripted turns still exceed the 22 ms P95 and 30 ms P99 frame targets, and 23 of 2,655 optimized intervals exceeded 33.33 ms. The forest fixture's wider synchronization remains above the 3 ms guideline even though its frame P95 reached the 22 ms target. Median draw calls increased by two in scripted turns, one in the forest fixture and four in Monster, with the same median scene node counts. Sprite savings and pacing gains therefore occurred with slightly higher draw counts in those cases.

The optimized Monster process allocation estimate moved from 3.36 to 3.19 MB/s across the three repetitions. CPU worker and instrumentation allocations are included. The two shorter updating cases were below the resolution of the process-wide allocation endpoints on Android. Compare dedicated allocations and GC traces before attributing specific pauses or savings to one subsystem.

In a separate optimized Xperia diagnostic profile, connected castles and the fine-grained timing hooks were enabled. The two static dense connected-castle repeats held 60.14 and 60.17 FPS. The following update results use two 12-second measurements per case and 66 sampled renderer updates. The nested timings overlap the renderer total. They can identify where the remaining work occurs.

| Diagnostic fixture | Renderer sync P95 | Piece projection P95 | Foliage overlap P95 | Reflection sync P95 |
| --- | ---: | ---: | ---: | ---: |
| Scripted turns | 5.35 ms | 1.99 ms | 3.05 ms | — |
| Forest updates | 6.42 ms | 0.91 ms | 4.73 ms | 0.51 ms |
| Reflection updates | 3.41 ms | 1.27 ms | 0.04 ms | 1.71 ms |
| Wide bridge updates | 5.49 ms | 2.46 ms | 0.04 ms | 2.88 ms |

The forest fixture changed one visible entry per update. Its overlap rebuild remains larger than the piece projection. The bridge overlay itself measured 0.32 ms P95 in the wide bridge fixture. These measurements identify foliage and reflection preparation as candidates for more selective updates, particularly if completed effects increase pressure on publication.

## Xperia landscape before and after

Both builds completed 14 landscape repetitions at 2560 × 1096 and 60 Hz. Each of seven cases used a five-second warm-up and two 15-second measurements. All 14 pairs matched their start and end board digests. The stationary cases held about 60.1 FPS and recorded no intervals over 33.33 ms. The table shows baseline → optimized values for the updating cases.

| Workload | FPS | Frame P95 / P99 | Intervals over 33.33 ms | Sprite-sync P95 | Wider publication or fixture sync P95 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Forest update | 59.79 → 60.08 | 22.60 → 22.01 / 29.26 → 28.87 ms | 1 → 0 | 7.24 → 5.96 ms | 7.92 → 6.72 ms fixture sync |
| Reflection update | 59.07 → 59.08 | 24.20 → 24.01 / 35.27 → 33.71 ms | 21 → 20 | 3.35 → 2.96 ms | 16.56 → 15.38 ms fixture sync |
| Great Divide, Monster | 60.06 → 60.13 | 19.90 → 19.53 / 25.96 → 22.95 ms | 0 → 0 | 6.57 → 1.35 ms | 7.61 → 2.26 ms publication |

Monster sprite-sync P95 fell about 79%. The reflection fixture still exceeded the provisional frame-time thresholds and its total includes fixture preparation. Median draw calls increased by one for the forest fixture and four for Monster. The remaining landscape case medians matched.

## Sustained baseline

The 20-minute Xperia Monster baseline averaged 59.88 FPS. The first and last minute averaged 59.78 and 59.86 FPS. Frame P95 and P99 were 20.38 and 28.49 ms, with 152 of 71,856 intervals over 33.33 ms. The run measured 3,249 completed CPU decisions and 48 match restarts. Worker durations were 63.86 ms median, 90.69 ms P95, 153.08 ms P99 and 245.77 ms maximum. Detailed CPU search diagnostics were off.

The process allocated 3.673 GB cumulatively (3.061 MB/s). The measured managed heap ended at 21.3 MB after starting at 24.3 MB. Godot's estimated texture memory moved from 38.67 MB to 39.19 MB. The run advanced many CPU turns and repeatedly reused the same visual layout. Use cumulative allocation and live resource snapshots as separate measurements.

The Xperia remained unplugged. The charge gauge moved from 93% to 88%, the battery sensor from 28 to 30 °C and the changing skin reading from 30.92 to 33.12 °C. Both external thermal observations reported status 0. The charge counter decreased by 216.987 mAh. With the mean endpoint voltage of 4.136 V and roughly 1,233 seconds between observations, this gives an estimated 2.62 W whole-device average. Screen, operating system and radio activity contribute to that figure.

The five-minute Windows Monster baseline averaged 59.97 FPS over 17,991 intervals, with a 17.14 ms P95 and 19.98 ms P99.

## Sustained Xperia comparison

Both unplugged runs used 30 seconds of warm-up and 20 measured minutes of the Great Divide Monster workload. Both restarted 48 matches. They completed 3,249 and 3,247 measured CPU decisions respectively. The workload is wall-clock driven and the number of measured decisions can differ.

| Sustained metric | Baseline | Optimized |
| --- | ---: | ---: |
| Average FPS | 59.88 | 60.05 |
| First / last minute FPS | 59.78 / 59.86 | 60.03 / 60.03 |
| Frame P95 / P99 | 20.38 / 28.49 ms | 19.50 / 24.06 ms |
| Maximum interval | 49.18 ms | 44.99 ms |
| Intervals over 22 ms | 3,005 | 1,534 |
| Intervals over 33.33 ms | 152 / 71,856 | 53 / 72,060 |
| Sprite-sync P95 | 7.77 ms | 1.43 ms |
| CPU worker median / P95 / P99 / max | 63.86 / 90.69 / 153.08 / 245.77 ms | 64.54 / 90.79 / 155.98 / 222.77 ms |
| Cumulative managed allocations | 3.673 GB | 3.656 GB |
| Average allocation rate | 3.061 MB/s | 3.047 MB/s |
| GC collection counts by generation | 914 / 68 / 68 | 911 / 68 / 68 |
| Managed heap start → end | 24.3 → 21.3 MB | 23.4 → 17.7 MB |
| Texture estimate start → end | 38.67 → 39.19 MB | 38.67 → 39.19 MB |

Frame throughput stayed stable across both sessions. The optimized workload reduced the number of intervals above 33.33 ms by 65% with almost identical CPU decision counts. The CPU duration distributions and cumulative process allocations remain similar. The runs show small renderer resource increases compatible with caches warming, and managed heap snapshots return to a lower range after collections. They cover one repeated map and one device. GC pause durations and a longer mixed-map process memory trace remain open.

The optimized battery gauge moved from 82% to 77%. The battery sensor stayed near 30 °C and the changing skin reading moved from 33.57 to 33.45 °C. Both external observations recorded thermal status 0. The charge counter decreased by 188.851 mAh. Mean endpoint voltage and the 1,233-second observation interval give an estimated 2.23 W whole-device average. The optimized session started warmer and at lower charge. One sample per build under these conditions supports recording the estimates, with any application-specific energy change still unresolved.

## Rendering paths and resource ownership

| Area | Finding |
| --- | --- |
| Snapshot publication | Ordinary one-sided submission changes only controls. A resolved round publishes terrain, territory and legal targets, and the renderer used to remove and recreate every occupied sprite. Position and scale were reassigned to all sprites even when the board bounds stayed fixed. |
| Water and shoreline | The shader animates independently of board publication. Water mesh, depth image and shoreline textures are cached by layout. The lookup already compares the ordered reflection source records before any texture upload. Scene-time timings include collection of those records as well as uploads when they change. |
| Terrain and settlement | Ground and settlement textures load on demand and share a path-keyed cache. Paving remains a single transparent tile draw over its environment. Overflow meshes are keyed by layout, and health updates touch local sources and recipients. The foreground includes paving, props and territory. |
| Forest and railings | Primary trees and connectors share the cached placement and texture atlas. The foreground overlap still depends on the visible sprites and can rebuild a mesh after a visible change. The lower rail uses artwork-and-size batches. Exterior segment eligibility is cached independently of deck damage. |
| Lifetime | The built-in maps bound the catalog's strong per-match-host cache of connected visuals. Water and overflow caches use weak layout keys. Shared terrain, faction and reflection art resources are intentionally long-lived. The monitor reports renderer estimates and lifetime counters, which can increase when an earlier case first loads a resource. |
| Ground marks and batching | Damage pips use two antialiased circles per visible pip. Existing draw-call totals include terrain, marks, territory, and interaction layers together. These totals establish the stress workload but do not attribute GPU time to one layer. |

The focused renderer change retains a sprite until its visible presentation changes. The dependency table and resize behavior are documented in [visual architecture](VisualArchitecture.md#piece-synchronization). The first comparison keeps the existing reflection, terrain, draw order and batching paths so the effect of replacing unnecessary node churn can be evaluated directly.

## Windows before and after

The paired 900 × 650 runs used the same five repetitions, seed, measurement window and visual options. All 25 resulting V-Sync pairs matched both start and end board digests. The four updating scenarios also matched the number of captured sprite-sync events. Windows remained near 59.97 FPS. The table shows baseline → optimized values.

| Workload | Frame P95 / P99 | Sprite-sync P95 | Fixture board-sync P95 | Median allocation estimate per second |
| --- | ---: | ---: | ---: | ---: |
| Scripted turns | 17.07 → 17.17 / 18.89 → 18.79 ms | 16.27 → 16.26 ms | — | 30.15 → 25.77 kB/s |
| Forest updates | 17.23 → 17.20 / 17.98 → 17.96 ms | 16.62 → 16.62 ms | 16.67 → 16.67 ms | 9.83 → 8.74 kB/s |
| Reflection updates | 16.89 → 16.96 / 17.34 → 17.34 ms | 0.22 → 0.23 ms | 1.06 → 1.10 ms | 221.40 → 221.41 kB/s |
| Wide bridge updates | 16.91 → 16.99 / 19.17 → 19.17 ms | 0.33 → 0.26 ms | 0.55 → 0.48 ms | 51.72 → 50.19 kB/s |
| Reachable damage | 16.79 → 16.79 / 16.87 → 16.88 ms | — | — | Below counter resolution |

The median process allocation rate fell 14.5% for scripted turns and about 11.1% for forest updates. This process-wide counter also includes fixture and capture work. For reflection updates the fixture preparation dominates allocations and little changed. The wide bridge case shortened both measured synchronization P95s. The paced scripted-turn and forest P95s remain near one display period. The scripted turn publication timer, which includes wider scene work, was 16.39 → 16.41 ms at P95. The frame pacing distributions show no material improvement in these paced Windows workloads.

Scripted turns had two intervals above 33.33 ms on each version. The candidate recorded one additional 63.37 ms bridge-update interval. Its fixture board-sync event measured 62.24 ms and its cause remains unresolved. Median draw calls rose from 89 to 91 in scripted turns and from 96 to 97 in forest updates. Retained nodes can change sibling batching order while the relative visual layers remain fixed. The other three medians and the five scene node medians matched.

All 25 uncapped pairs also matched both board digests. Throughput was within 2% of baseline in every case. The largest sprite-sync P95 reductions were in scripted turns, forest updates and wide bridges. The reflection-only fixture was effectively flat for throughput, and its sprite-sync P95 increased by 0.03 ms. These measurements include application scheduling and graphics submission. They establish observed desktop throughput for these workloads.

| Workload, uncapped at 900 × 650 | FPS | Frame P95 / P99 | Sprite-sync P95 | Fixture board-sync P95 |
| --- | ---: | ---: | ---: | ---: |
| Scripted turns | 1,389 → 1,394 | 0.92 → 0.89 / 1.08 → 1.06 ms | 0.63 → 0.51 ms | — |
| Forest updates | 1,401 → 1,399 | 0.89 → 0.81 / 1.06 → 0.96 ms | 0.85 → 0.73 ms | 0.89 → 0.77 ms |
| Reflection updates | 934 → 931 | 1.43 → 1.44 / 1.64 → 1.62 ms | 0.21 → 0.24 ms | 1.12 → 1.01 ms |
| Wide bridge updates | 1,264 → 1,289 | 1.00 → 1.00 / 1.19 → 1.20 ms | 0.30 → 0.25 ms | 0.46 → 0.41 ms |
| Reachable damage | 681 → 688 | 1.77 → 1.72 / 1.94 → 1.88 ms | — | — |

Across the 38 artwork coverage pairs, pooled case P95s ranged from 16.79–17.52 ms before and 16.80–17.57 ms after. Both builds recorded zero intervals over 33.33 ms in that profile. All five portrait cases at 720 × 1000 matched both before-and-after board digests in both repetitions. Case P95s ranged from 16.78–17.28 ms before and 16.81–17.32 ms after. Portrait recorded one interval over 33.33 ms before and zero after. One coverage lifecycle start and one quick scripted-turn endpoint differed across builds in these wall-clock-driven samples. The evidence index records both differences. Static coverage draw counts matched, while the dynamic Monster case rose from 236 to 245 median draw calls in both Windows layouts. In the repeated restart and map revisit coverage case, fixture map replacement P95 was 16.89 → 16.84 ms and the median texture estimate was 24.30 MB on both builds.

The paired five-minute Monster runs each averaged 59.97 FPS, completed 844 CPU decisions and restarted 12 matches. Frame P95/P99 changed from 17.14/19.98 to 17.27/19.59 ms, with zero and one intervals over 33.33 ms respectively. Sprite-sync P95 fell from 1.21 to 0.28 ms and the wider publication P95 fell from 1.48 to 0.43 ms. Average allocation estimates were 3.12 and 3.10 MB/s. The texture estimate ranged from 19.33 to 19.85 MB on both builds. Managed heap samples ranged from 4.85–8.81 MB before and 4.72–9.61 MB after. The first and last minute averaged 59.97 FPS in both runs.

The separate optimized Windows diagnostics enabled connected castles and the fine-grained timing hooks. Dense connected castles held near 60 FPS. Piece projection P95 was 0.14 ms for scripted turns, 0.08 ms for forest updates, and 0.13 ms in the reflection and bridge fixtures. Foliage overlap wall time in the first two cases was near one refresh period, which is consistent with the paced totals. The hooks do not isolate graphics-driver waits from mesh work. Desktop and Xperia measurements together support keeping the sprite change and investigating foliage and reflections independently before changing their rendering paths.

## Native visual and gameplay verification

The Windows GTX 1060 rendered ten matched 900 × 650 scenes from the baseline source and candidate `312355bcfa8c7e541b41ebe68b4cdd65faf4d3cd`. Each full-window RGB comparison found zero changed pixels. The fixtures covered grassland, Winter Flintmoor, desert shore, painted overflow, dense forest, Great Divide, connected castles with reflections, wide damaged bridges, a paved village and the mixed settlement shore. Water used its existing phase-zero mode, and both versions used the same temporary reduced-motion preferences. Raw before and after PNGs are kept outside the repository. [Native review sheet](assets/rendering-optimization/visual-equivalence.jpg)

The incremental regression confirms stable sprite identity for an equivalent new board, applies appearance changes and removals, resizes and returns to the original dimensions, and compares the resulting board pixels with direct construction of the final board. The existing native suite also exercises live Classic and Knight Support play, the seeded CPU outcome, restored damage, grave suppression and reflections, debug tuning, cached wet–dry–wet transitions and schematic previews.

## Root viewport dimensions

The project uses `canvas_items`, aspect `expand` and a nominal logical content size of 480 × 400. The Windows pilot reported a 553 × 400 visible rect and a 1465 × 1057 `ViewportTexture` size. Xperia portrait reported a 480 × 1121 visible rect and a 2503 × 5847 `ViewportTexture` size. On Godot 4.7.2, the root `ViewportTexture.GetSize()` accessor multiplies the viewport size by the stretch transform again. The reported numbers follow `ceil(client size × client size / logical size)` component by component. In the native `canvas_items` path, `Window` sends the screen dimensions to the rendering server via `Viewport::_set_size`, and retains the logical dimensions as a size override. The embedded-window branch applies its own oversampling and does not apply to these native root windows. [Viewport texture accessor](https://github.com/godotengine/godot/blob/ed1daf0bf001b61586d9930840f2f1394092c079/scene/main/viewport.cpp#L142-L171) · [Window sizing and screen attachment](https://github.com/godotengine/godot/blob/ed1daf0bf001b61586d9930840f2f1394092c079/scene/main/window.cpp#L1315-L1354)

Ten native visual captures from the baseline Windows source independently read back a 900 × 650 root image while the accessor reported 1465 × 1057. The optimized Xperia portrait diagnostics read back 1096 × 2560 while the accessor reported 2503 × 5847. In landscape the logical viewport was 934 × 400, the accessor reported 7017 × 3004, and the readback matched the 2560 × 1096 client. The size discrepancy is in the diagnostic accessor. Keep client size, logical size and this historical field distinct in comparisons. Use an explicit readback when validating the actual root image and a GPU tool when measuring other render surfaces or execution cost.

## Animation readiness and investigation budget

The renderer retains node identity for an unchanged visible piece at a position. The identity belongs to the presentation of that square. An upgrade, owner change, or disappearance may replace or remove the node. Use the existing resolved-turn record and its session and round identity to describe transitions, and let temporary visual effects keep any presentation they need after authoritative removal. The existing canvas layer ordering and one board coordinate transform remain usable for these effects. [Resolved-turn contract](VisualArchitecture.md#legal-targets-and-resolved-turns)

Use a provisional increment of at most 1 ms P95 of main-thread presentation work per active frame for initial 10E prototypes on the tested hardware. Treat this as a trial budget and measure the actual effect profile against the same board with effects disabled. The Windows uncapped cases provide throughput evidence. Android scripted turns already exceed the 22 ms frame P95 target in the completed-artwork baseline, so Android effects need their own pacing comparison. The present runs do not establish an independent GPU frame-time budget. Evaluate overdraw, temporary resource peaks and simultaneous effect counts on both platforms before choosing production limits.

Prioritize remaining work according to the final visual workload. The expensive damage stress fixture warrants isolated indicator batching measurements. Shader work, zoom-dependent overdraw, compression, battery preferences and effect pooling are [10G investigations](VisualDevelopmentRoadmap.md#10g--final-visual-performance-optimization). Ordinary ground, shoreline, forest, settlement and piece appearances retain the established quality settings.

## Verification

The warnings-as-errors Debug solution, ExportRelease game and Release benchmark builds completed. All 599 xUnit cases passed on the final full run. An earlier CPU worker-start timeout passed in isolation and on the final run. All 15 Godot presentation regressions passed, as did formatting and the check of 96 protected archive files. The optimized Windows export has an x64 PE header and launched natively. The standard Android ARM64 package passed signature and 16 KiB alignment verification and installed over the existing application.

Windows accepted all 102 baseline repetitions and 112 optimized repetitions, including the ten additional diagnostic repetitions. The first Windows baseline pilot lost focus and was repeated. The optimized uncapped profile was interrupted after eight completed repetitions at the owner's request and restarted in full. The archive retains both interrupted profiles outside the accepted comparisons.

## Evidence retention

The external archive `m10c2-windows-a5e48ac-to-312355b.zip` preserves the Windows samples, summary files, screenshot pairs and verification index. Its SHA-256 is `3397f3915be4d1865a7590bacd34f6f1de0717c9b5d7b4bc8315bd44c124c9b7`. The index records build identity, effective presentation and every pair of board digests. See the [benchmark procedure](RenderingBenchmarks.md#completed-artwork-baseline-and-foundational-optimization) to repeat the runs.

The external archive `m10c2-xperia-a5e48ac-to-312355b.zip` preserves the raw samples, summaries and device observations from both orientations, including the two sustained runs and the two interrupted optimized pilots. Its SHA-256 is `0f4a8a2a912dbe0cbf63b112dfae19343e82c5b53edfc8a8779e973fbbb205e1`. The verification index checks run completion, revision, scenario version, seed, native renderer, orientation, presentation settings and sample counts. The earlier portrait-only archive `m10c2-xperia-portrait-a5e48ac-to-312355b.zip` has SHA-256 `7d07a9c9f80a0baa2dc8b585add524fabd1cf1116cd8216fb16236ede6de0c94`.
