# Visual development roadmap

Milestone 10 prepares Castrum Tactics for broader playtesting before the map editor and online multiplayer. Each stage has a separate branch and review. The current [art direction](ArtDirection.md) describes the shipped baseline. See [visual architecture](VisualArchitecture.md), [map format](MapFormat.md), [session architecture](SessionArchitecture.md), and [engineering verification](EngineeringVerification.md) for shared boundaries and checks.

## 10A · Visual architecture foundation

Integrated through PR #27. Introduced optional visual sidecars with stable variants, a resource lookup and documented draw order, one fit geometry, and a resolved-turn contract. Preserve recognizable default art, rules, the production map catalog, and current mouse and touch input. Acceptance requires an end-to-end sidecar fixture, deterministic gameplay comparisons, and regression checks. The [10A verification record](VisualFoundationVerification.md) lists the evidence.

## 10B · Board art and tile rendering

Integrated through PR #28. The owner supplied the three native PNGs in a cloud file archive. The [art verification](BoardArtVerification.md) distinguishes reference pixels, alpha isolation, livery normalization and newly authored terrain and walls.

Fixed terrain roles validate against existing gameplay. Playable grass, sand, snow and bridges have damage art and damage-only marks. Rocks, forest, shrubs, mountains, water, settlements and ruins are inaccessible. Same-faction castles join only in four cardinal directions. All maps receive the new default art and two compatible sidecars demonstrate authored geography. The full composition pass remains 10F.

## 10C · Interaction indicators and UI polish

Uses the integrated 10B rendering and art as the review baseline. Both authoritative Main target sets are visible by default. Shared frames use the active faction on top and left and the opposing faction on bottom and right. Opening starts use gold shields. The static pale cyan frame identifies the provisional square. Pending choices stay private.

The secured-territory tube uses a dynamic denominator of secured plus contested cells. The board has a pale-blue frame outside its logical cells. Persistent preferences control opposing targets, reduced motion and future turn-resolution animations independently. [10C verification](InteractionVerification.md)

## 10C.0 · Native rendering performance baseline

Completed. All seven native Windows and Android runs passed at scenario version 2, including the 20-minute Xperia run. The current renderer performs satisfactorily on the tested hardware. Artwork refinement can proceed. Android turn-resolution efficiency is the principal optimization opportunity. [Native baseline and review](NativeRenderingBaseline.md) · [Benchmark procedures and historical results](RenderingBenchmarks.md)

## 10C.1 · Artwork refinement and terrain autotiling

The owner tested 10B on Windows and accepted its rendering and asset architecture. The artwork needs substantial refinement. The owner and ChatGPT review individual source graphics, and the owner supplies approved originals to Codex. Codex performs the required isolation, alignment, import, faction masking and verification. Review each asset family in-game before proceeding. Ask the owner before redrawing or distorting approved art beyond necessary technical processing. The owner will supply the larger JRPG-inspired battlefield reference and the forest and mountain connection diagrams during the appropriate refinement tasks.

1. 10C.1a implements the knight with tintable red livery and gold lion heraldry.
2. 10C.1b implements the singleton castle with a source-derived mask for the banner and foundation.
3. 10C.1c implements full-tile connected castles assembled offline from façade art, a rampart block, pavement and a faction crystal. The owner chose to display standalone castles by default after playtesting. The connected variants, including roof ramparts and façade endcaps, remain available in the F12 Debug Menu.
4. 10C.1d implements the neutral grave with surrounding dirt and no vegetation.
5. 10C.1e.1 integrates the approved grass artwork and deterministic terrain variation. Implemented and awaiting owner in-game acceptance. Grass damage and inaccessible rock artwork are also implemented and awaiting owner in-game acceptance. Sand retains its existing artwork. [Grass verification](BoardArtVerification.md#10c1e1--approved-grass-artwork) · [Damage and rock review](BoardArtVerification.md#10c1--approved-grass-damage-and-rock-artwork)
6. 10C.1f implements connected forest artwork and the general F12 Debug Menu. The trees await owner visual acceptance. Mountains remain a future artwork family. [Forest verification](BoardArtVerification.md#10c1f--connected-forest-artwork)
7. 10C.1g integrates the owner-approved river, lake and pond family, continuous water under existing bridges and water-specific ambient animation. North-neighbor reflections and animated shoreline foam are implemented and await owner visual acceptance. [Connected water review](BoardArtVerification.md#10c1g--connected-water) · [Reflection review](BoardArtVerification.md#10c1g--water-surface-reflections) · [Foam review](BoardArtVerification.md#10c1g--animated-shoreline-foam)
8. 10C.1h implements snow ground, snowy vegetation and mountains, and converts two maps through visual sidecars. Snow artwork awaits owner visual acceptance. The bridge artwork and damage pass follows. [Winter review](BoardArtVerification.md#10c1h--snow-terrain-and-winter-battlefields)

The owner accepted the offline shoreline extraction. The production renderer integrates it into the shared water geometry with a separate ground mask, local grass and snow selection, and the new Frostwater Basins winter presentation. The wooden bridge pass integrates full-square decks, exterior rails and transparent damage art. Both production integrations await owner visual acceptance. [Production shoreline verification](BoardArtVerification.md#environment-independent-shorelines) · [Bridge review](BoardArtVerification.md#wooden-bridges)

### Environmental artwork priority

Prioritize current battlefield representation and gameplay visibility. Keep the original phase identifiers for reference and preserve dependencies such as connected water and bridge orientation where needed.

1. Grass damage · implemented, awaiting in-game acceptance.
2. Rocks and rock clusters · implemented, awaiting in-game acceptance.
3. Rivers and lakes. Implemented as one artwork family, awaiting owner visual acceptance.
4. Forests.
5. Mountains.
6. Snow, accents and shared damage · implemented, awaiting owner acceptance.
7. Bridges and damage.
8. Sand variation, shared damage, sandy shorelines and pyramids · implemented, awaiting owner visual acceptance. [Desert verification](BoardArtVerification.md#desert-terrain)
9. Bushes and berry bushes · integrated, awaiting owner visual acceptance.
10. Ruins · integrated, awaiting owner visual acceptance.
11. Snow-covered mountains · implemented with the snow terrain update.

The painted terrain overflow revision awaits owner visual acceptance. Snow extends onto grass and sand, and grass extends onto sand. Directional artwork retains the painted edges from the supplied references and attaches to the approved bases. The curated battlefield pass can compose these environmental regions through existing terrain descriptors. [Grid-free terrain overflow review](BoardArtVerification.md#hierarchical-terrain-overflow)
13. Houses · three approved designs and six roof palettes for timber and stone.
14. Settlements · individual cottages with playable paved squares. Legacy town descriptors display a single full-size cottage. The final static terrain artwork awaits visual acceptance. Once accepted, 10C.1 closes and 10C.2 follows. [Settlement review](BoardArtVerification.md#settlement-terrain)

Connected forests use one approved tree over existing grass, with primary trees at tile centers and deduplicated connectors offset from shared cardinal edges. Connector corners require both surrounding squares outside the forest pair to be playable or forest. Evaluate canopy overhang and readability with the [Debug Menu](VisualArchitecture.md#debug-menu). For mountains, begin with cardinal connection masks and compatible edges, scale, lighting and perspective. Consider diagonal-sensitive corners during assembly review if the mountain layouts need them. Future follow-up includes default terrain variation and batching efficiency. [Game piece verification](BoardArtVerification.md#10c1a10c1d--approved-game-piece-artwork)

## 10C.2 · Foundational rendering optimization

Native Windows and Xperia comparisons are complete. Incremental piece synchronization reduced turn publication costs on the Xperia. Windows paced frame times were broadly stable. Foliage overlap and reflection preparation remain candidates for investigation under later visual workloads. [10C.2 results](FoundationalRenderingOptimization.md)

Benchmark the complete 10C.1 artwork and address measured synchronization, invalidation and resource costs before camera movement and effects. Compare against the [historical native baseline](NativeRenderingBaseline.md) for context. Include uncapped throughput and isolated visual-effect comparisons where practical. Use the reachable damage replay for ordinary play and the extreme fixture for stress comparison. Confirm the actual framebuffer and render-target dimensions before estimating pixel workload.

| Investigation | Priority |
| --- | --- |
| Incremental piece sprite synchronization | Highest |
| Ground damage marker batching | Medium–high |
| Actual framebuffer and render resolution verification | Medium–high |
| Texture atlases and material batching | Medium |
| Managed allocation reduction | Medium |
| Fixed-action-sequence benchmarking | Medium |
| Animated background optimization | Medium–low |
| Frame-rate and battery-saving preferences | Medium–low |
| Reflection-free synthetic fixture construction | Low |
| Texture memory management | Low |
| Mipmap evaluation | Low |

These priorities guide investigation. Select changes according to measured costs and benefits. The frame tags and timing evidence make sprite synchronization a plausible improvement, with causality and savings to be established in isolated comparisons.

### Provisional performance targets

Use these engineering targets for future regression comparisons on the tested i5-7500 and GTX 1060 PC and Xperia 1 V. They guide investigation. Device-wide requirements and release acceptance criteria are outside this baseline.

| Metric | Windows | Android |
| --- | ---: | ---: |
| Normal gameplay FPS | ≥59 | ≥59 |
| Normal gameplay P95 | ≤18 ms | ≤22 ms |
| Normal gameplay P99 | ≤22 ms | ≤30 ms |
| Frame intervals exceeding 33.33 ms | <0.1% | <0.5% |
| Board synchronization P95 | ≤2 ms | ≤3 ms |
| Sustained frame-rate degradation | <5% | <5% |
| Stationary managed allocations | Minimal | Minimal |
| Persistent unexplained memory growth | None | None |

## 10D · Android battlefield camera and cross-platform turn presentation

Implemented with owner acceptance of Android zoom. Android has pinch zoom from fit to 3×, pan, a fit control and interruption-safe touch selection. An automatic reveal brings important off-screen resolved actions into view before the new pieces and scores appear. Desktop retains its fitted board and mouse input. The opponent-only last-move pulse awaits visual review.

Both platforms use the same post-resolution coordinator for effect ordering, input gating, authoritative outcome publication and recovery. The Android camera supplies its first animated effect. [Camera and presentation contract](BattlefieldCamera.md) · [Device walkthrough](PlatformVerification.md#android-battlefield-camera-checks)

## 10E · Animation and feedback

10E.1 tests procedural breathing, plume sway and an exposed cape hem on the existing knight sprite. [Knight idle experiment](KnightIdleAnimation.md)

10E.2.1 adds the first blocking primary-action animation, with concurrent ordinary knight placements and a player-local timing control that also scales Android automatic framing. The placement defaults await owner review. Subsequent finite effects use the same presentation clock and immediate-reveal path. [Knight placement and timing](KnightPlacementAnimation.md)

10E.5 combines broader regression verification and native Windows and Android performance measurements for the approved animation features. Include multiple concurrent effects, zoomed views, ordinary and dense battlefields, and sustained play.

Build on the 10A turn record, 10B art, 10C indicators and the 10D transform and effect coordinator. Focus on the individual visuals for knight idle motion, placements, captures, upgrades, collisions, graves and support eliminations. Group scheduling, authoritative publication, input gating, cancellation and reduced-motion coordination are available from 10D.

Build richer reveal effects around the existing perspective-aware opponent pulse. Identify events by session and round, and cancel obsolete effects on replacement and restart. Respect the independent turn-resolution animation preference. Use restrained feedback when reduced motion is on and show the authoritative result immediately when resolution animations are off. Check timing and large-board performance on both platforms.

## 10F · Curated battlefield beautification

Depends on the art bank, overlays, zoom and feedback. Compose coherent landscapes reminiscent of classic JRPG overworlds. Use purposeful rivers, lakes, bridges, mountains, vegetation clusters, settlements, sparse ruins, biome transitions and restrained variants. Prefer authored geography or reviewed deterministic tools. Preserve existing layouts and start order by default through visual metadata. Develop a curated set of candidate maps. The owner decides the number and any production additions or retirements.

Decorations preserve visibility of indicators, starts, territory, damage and pieces. A bridge's image does not confer traversal. Verify structural validity, previews, multiple board sizes and both orientations, and provide representative images for review. Validate gameplay and balance for any proposed new layouts. Competitive eligibility remains a separate decision, and historical fixtures stay intact.

## 10G · Final visual performance optimization

Evaluate the combined workload after Android camera controls, animations, effects and curated battlefields are in use. Measure both native platforms with the actual mix of static and dynamic scenes. Test sustained Android sessions across representative devices with controlled brightness, refresh, thermal and charging conditions.

- Measure shader work, transparency, overdraw and the interaction of zoom level with 2D pixel cost before choosing GPU changes.
- Revisit foliage overlap and reflection source updates under final workloads. In 10C.2's optimized Xperia forest fixture, foliage overlap remained the largest measured nested update cost. [10C.2 measurements](FoundationalRenderingOptimization.md#xperia-portrait-before-and-after)
- Set budgets for simultaneous animations and particles. Evaluate temporary-effect reuse when measurements identify allocation or lifecycle costs.
- Compare texture memory, filtering, compression and optional quality settings against approved visual quality. Measure the actual memory costs of curated maps and their artwork.
- Establish final PC and Android performance targets after the combined workload is measurable. Keep device energy estimates separate from application timing.

## Shared constraints

Domain owns rules and authoritative outcomes. Presentation keeps map visuals deterministic, preserves pending-selection privacy and uses consistent faction colors. Validate readability, Android safe areas, and representative performance. Record sources and rights for art and distinguish headless checks, package inspection and physical-device evidence. Update this roadmap and the relevant documentation and tests at each stage. The map editor, online multiplayer, ranked systems and new CPU research remain deferred pending this phase or an owner decision.
