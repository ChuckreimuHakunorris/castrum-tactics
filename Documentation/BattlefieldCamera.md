# Battlefield camera and turn presentation

Milestone 10D implements Android battlefield navigation and a shared turn presentation coordinator. It awaits owner usability and visual acceptance.

## What the camera moves

Android starts with the entire battlefield fitted. Pinch to zoom from 1× to 3×. The board window expands into the available layout space and stops inside the safe area with room for its frame and Secured Territory banner. The banner stays aligned above the frame as the window grows or shrinks. Moving the midpoint while pinching pans with the pinch, and a one-finger drag moves the board within the current frame. Every square remains reachable. **Fit battlefield** restores the starting view. It is unavailable at fit and during a blocking reveal. The header, buttons, dialogs, background and map picker stay in their own coordinate space. Ordinary desktop play keeps the fitted battlefield and existing mouse controls.

Board geometry remains in fitted logical coordinates. A uniform transform moves the battlefield content, including the grid, water, reflection sampling, bridges, overflow, terrain, pieces, forests and selection overlays. The inverse transform maps a viewport point to the existing square hit test. The current window clips the zoomed content and its hit area. Its axes grow independently to the layout limits while the cells stay square. The frame and score banner use the current window rectangle at their regular drawing scale. The camera draws into the existing root target. Camera movement leaves piece nodes and the existing water, terrain and overlap caches in place. The cached meshes use tile units and supply their fitted draw bounds to canvas culling so a clipped view can still draw the visible portions.

An eligible touch selects on release within its movement threshold. Crossing the threshold, using a second finger, cancellation or interruption suppresses that contact’s tap, including after the other finger lifts. The board consumes touch-emulated mouse events for contacts it owns. A selected square survives navigation. A second tap on the same square confirms it, and **Submit selection** remains available. New Match and restart return to fit. Rotation or resize preserves zoom and relative focus where the new layout allows and suppresses unfinished gestures. Focus loss and suspension clear interrupted touch state.

## Resolved-turn contract

The session publishes an authoritative snapshot and completed turn record. CPU scheduling observes the authoritative snapshot immediately. The scene keeps the prior visible board and score during blocking effects. Local selections, confirmations, submissions and player switching wait until the new snapshot is shown. Provisional and legal overlays are hidden during the reveal. No opponent action is revealed while either submission is pending.

Effects run in groups ordered **Camera**, **Primary**, **Consequences**, and **Feedback**. Applicable effects within a group start together and can complete independently. The next group waits for blocking work in the previous group, and nonblocking work can continue after board publication. Empty groups and immediately completed effects advance without a scheduled delay. The coordinator advances effects on the scene thread. A 3-second blocking-group watchdog or an effect failure cancels unfinished work and publishes the latest valid outcome. Session replacement and restart discard stale effects. Focus loss, suspension and camera reflow can complete current visual work immediately when its authoritative session and round are still current.

Android frames the *actual* selected locations, plus an automatic draft collision and any additional cells changed by Knight Support. Local two-human play considers both choices. Scope is limited to resolved events. If these cells are already visible, the camera stays put. Otherwise it pans at the current zoom if possible, then zooms out as far as necessary within the bounds. The automatic transition has a 350 ms base duration and leaves the view at its exact target. Reduced motion and disabled turn animations apply the same target immediately. Desktop runs the same turn presentation groups with its fitted board.

After publication, the opponent's latest visible piece pulses in their faction color. The tint follows the sprite's silhouette, including a neutral grave resulting from the opponent's move or a square both players selected in Draft or Main. The selected player determines perspective in local two-human play. Automatic draft collisions and targets with no visible opponent piece or grave receive no pulse. Reduced motion and disabled turn animations display a steady tint. The latest result replaces the pulse, and a restart clears it.

## Shared turn animation timing

Register finite animations as `ITurnEffect` instances in the appropriate group. Effects receive the immutable session and round context with both snapshots and resolved choices. Each effect supplies its own base duration, declares applicability, releases temporary visuals on cancellation and supports immediate presentation. Use battlefield-local coordinates and the available authoritative intermediate boards. A future remote session can supply the same turn record.

The coordinator multiplies frame delta by the player's speed exactly once, then passes that scaled delta to each finite effect. Use the same accumulated time for interpolation, easing, particle emission and lifetime. At 2.0× the 350 ms camera transition takes about 175 ms and a 400 ms placement takes about 200 ms. A change to speed applies on the next frame and preserves accumulated progress. The recovery watchdog counts unscaled seconds. Keep each supported debug timeline within that budget at 1.0×.

Disabling turn animations or enabling reduced motion cancels active visual work, applies any essential camera positioning immediately, settles the authoritative board and releases local input. Manual gestures, engine time, ambient shaders, the persistent opponent pulse and CPU scheduling keep their own clocks. Persistent effects can opt out of scaling if registered with the coordinator. [Knight placement implementation and playtest](KnightPlacementAnimation.md)

## Verification

`BattlefieldCameraReview.gd` runs the real scene on a native desktop renderer with an explicit debug opt-in and injected touch events. It covers pinch and pan, fit reset, pre-resolution board and score, a release spanning the input gate, both routes through automatic framing, and a resize. It samples rendered water, all four edges of the expanded frame and the territory banner during zooming and panning. It also checks that a regular desktop scene has no camera controls. Unit tests cover the window bounds, transform, targeting, gesture transitions, effect ordering, concurrency, failures and cancellation.

![Before, during and after automatic zoom-out in a wide view and pan-only reveal in a tall view](assets/10d/automatic-camera-reveal.jpg)

Ten matched 900 × 650 native Windows captures produced identical pixels on 10C.2 and 10D with ordinary desktop controls. The comparisons covered grass, snow, desert, overflow, forest, river, connected castles, bridges, settlements and a mixed fixture. The enlarged frames use the explicit camera harness.

[Fitted Windows capture](assets/10d/desktop-fitted.jpg) · [Enlarged terrain and piece fixtures](assets/10d/zoomed-artwork.jpg)

[Physical Xperia portrait captures of the fitted board and both automatic reveals](assets/10d/xperia-final-review.jpg)

See the [physical Android walkthrough](PlatformVerification.md#android-battlefield-camera-checks) and [camera benchmark procedure](RenderingBenchmarks.md#android-camera-runs) for device testing. Real touch ergonomics, interrupted gestures at OS edges and readability at enlarged scales require device review.

## Native performance

The main measurement matrix uses application revision `fa0ae7f`, Godot .NET 4.7.2, scenario version 2 and the Compatibility renderer. The tests use V-Sync near 60 Hz with ordinary visual settings, a three-second warm-up and two six-second measurements per main case. They leave detailed GPU timing and CPU search diagnostics disabled. Frame quantiles pool raw intervals across each pair of measurements. Physical recordings from the main matrix exposed scoreboard occlusion on tall Android displays. The follow-up benchmark revision `1e2ae5e` used the banner's lower edge as the top of the clip. Both sets of measurements predate the expanding frame.

### Windows x64

The matching 10C.2 control is `312355b`, the application revision integrated by PR #46. Both 900 × 650 exports used an Intel Core i5-7500 and NVIDIA GTX 1060 3 GB.

| Workload | 10C.2 P95 / P99 (ms) | 10D P95 / P99 (ms) | 10D over 22 / 33.33 ms | Median draw calls / nodes |
| --- | ---: | ---: | ---: | ---: |
| Scripted turns | 17.20 / 19.05 | 17.50 / 18.97 | 2 / 1 | 86 / 201 |
| Monster | 17.30 / 18.66 | 17.42 / 18.60 | 1 / 0 | 214 / 218 |
| Water-heavy | 16.82 / 16.96 | 16.81 / 16.87 | 0 / 0 | 119 / 200 |
| Dense forest | 16.84 / 16.96 | 16.79 / 16.86 | 0 / 0 | 93 / 192 |
| Mixed settlement | 16.80 / 16.90 | 16.80 / 16.88 | 0 / 0 | 128 / 192 |

Median draw calls and node counts matched across all five workloads. Scripted turn outcome publication was 16.39 ms P95 in both builds, including board and UI work. Managed allocation estimates were about 3.32 MB/s during Monster in each build. These short captures did not isolate coordinator-only cost on desktop or measure rendering headroom above the display cap.

### Xperia 1 V

The signed ARM64 debug export ran on an XQ-DQ54 with Adreno 740 and OpenGL ES 3.2. The portrait client was 1096 × 2560. Camera motion came from deterministic transform drivers and resolved session actions. The physical-device runs measure rendering on the handset. The synthetic touch regression separately covers press, drag, pinch, cancellation and release handling.

| Portrait workload | FPS | P95 / P99 (ms) | Over 22 / 33.33 ms | Median draw calls / nodes |
| --- | ---: | ---: | ---: | ---: |
| Fitted scripted turns | 59.70 | 19.63 / 27.68 | 20 / 3 | 219 / 225 |
| Monster at fit | 60.00 | 18.98 / 23.34 | 10 / 2 | 216.5 / 221 |
| Monster starting at 1.5× | 60.09 | 18.95 / 22.12 | 9 / 1 | 211 / 221 |
| Monster starting at 2× | 59.88 | 18.83 / 24.42 | 17 / 2 | 211 / 221 |
| Monster starting at 3× | 60.08 | 19.21 / 23.44 | 10 / 1 | 211 / 221 |
| Water-heavy at fit | 60.18 | 20.92 / 22.85 | 12 / 0 | 122 / 203 |
| Water-heavy at 3× | 60.12 | 20.13 / 22.02 | 8 / 0 | 114 / 203 |
| Continuous pan, dense forest | 60.11 | 20.23 / 21.56 | 4 / 0 | 95 / 195 |
| Continuous pinch, mixed settlement | 60.17 | 20.81 / 22.91 | 20 / 0 | 130 / 195 |
| Automatic framing, nearby targets | 59.80 | 19.79 / 28.22 | 16 / 1 | 185 / 194.5 |
| Automatic framing, distant targets | 59.67 | 20.21 / 27.68 | 23 / 1 | 192 / 216 |

Monster allocated an estimated 2.86–2.96 MB/s across the four starting poses, including the CPU worker and instrumentation. A zero estimate in a short static case can reflect the resolution of the process-wide GC counter. The water-heavy case retained 203 median nodes at both stationary poses. These measurements complement the [longer 10C.2 native baseline](FoundationalRenderingOptimization.md). Differences in scripted maps, duration and dynamic board progression limit direct comparisons with that baseline.

The nearby-target test recorded 21 pans and six zoom-outs across its measured turns. The distant-target test recorded 33 zoom-outs. The respective P95 active-effect frame costs were 0.055 ms and 0.061 ms, below the provisional 1 ms CPU-work budget. These measurements exclude the 350 ms elapsed transition and final board publication. Render-target readback was 1096 × 2560 at both fit and 3×. The camera adds no secondary render target.

The earlier build with the clipped-mesh issue and two interrupted portrait attempts were excluded. The latter reported window-size changes during measurement. Both affected profiles passed when repeated.

The final scoreboard-clip build completed eight landscape measurements on the Xperia. Across the four workloads, average FPS ranged from 60.05 to 60.20 and frame P95 ranged from 19.54 to 20.95 ms. Monster recorded one interval above 33.33 ms. The landscape camera transform cost was at most 0.053 ms P95 across those workloads.

The final build also completed eleven targeted portrait measurements. The short nearby-target and distant-target reruns measured 0.017 ms and 0.018 ms P95 active-effect frame work, respectively. All 17 measured distant-target plans zoomed out. The 1× and 3× readbacks both remained 1096 × 2560. The single fitted Monster rerun recorded a 32.53 ms P99 and three intervals above 33.33 ms. Its sprite synchronization reached 10.57 ms P95 while the longer main matrix's fitted Monster measured 5.31 ms P95. The fitted run involved no camera movement. The short rerun cannot attribute the variability to the renderer, the CPU workload or the system scheduler.

The external `native-10d-1e2ae5e.zip` contains both revisions' accepted raw frame samples, per-case summaries, hardware metadata, verification logs and the Xperia recordings. The committed review images are a compact subset of that evidence. The runs measure V-Sync-paced performance on one physical Android model and predate the opponent pulse and expanding board window.
