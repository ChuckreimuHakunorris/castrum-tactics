# Development roadmap

## Completed

| Work | Outcome |
| --- | --- |
| Project and domain foundation | Godot .NET and Compatibility renderer, engine-independent C# rules and xUnit, configurable boards and terrain, Unlimited Draft, simultaneous Main and final scoring. [Architecture decisions](architecture.md#milestone-4-decisions) |
| Local match and battlefield selection | Shared-device play, board input and presentation, responsive layout, and the 100-map production catalog. [Session architecture](SessionArchitecture.md) · [Map catalog](MapFormat.md) |
| 8A–8B | Engine-independent CPU proposals and asynchronous Versus CPU integration. Startup defaults to Normal on a randomly selected battlefield. [8A decisions](architecture.md#milestone-8a-decisions) · [8B decisions](architecture.md#milestone-8b-decisions) |
| 8B.1–8B.2 | Knight Support starting castles and whole-board support resolution, followed by ruleset selection within the local application and diagnostics. [Knight Support decisions](architecture.md#milestone-8b1-decisions) · [Ruleset decisions](architecture.md#milestone-8b2-decisions) |
| 8C | Simultaneous tactical search for Knight Support, with preserved Classic static play. [8C decisions](architecture.md#milestone-8c-decisions) |
| 8D.1–8D.4 | Reproducible tournaments and exact small-board solver, then search optimization, strategic evaluation and Monster's advanced draft policy. [Tournament guide](CpuTournaments.md) · [Solver](SmallBoardSolver.md) · [Search optimization](CpuSearchOptimization.md) · [Strategic evaluation](CpuStrategicEvaluation.md) · [Opening strategy](CpuOpeningStrategy.md) |
| 8E | Initial empirical ladder calibration and battlefield studies. The selected configuration is the stopping point for initial CPU development. [Calibration](CpuDifficultyCalibration.md) · [Battlefield balance](BattlefieldBalance.md) |
| 9A | Behavior-preserving ownership changes across Domain, AI, Godot and Benchmarks, checked against frozen 8E and independent domain histories. [9A refactoring](ArchitectureRefactoring.md) |

| 9B | Reconciled documentation and comments with post-9A code and verified the historical evidence. [9B audit](DocumentationAudit.md) |

| 9C | Integrated compiler, formatting, documentation, archive and platform verification checks. [Engineering verification](EngineeringVerification.md) |

| 10A | Integrated visual sidecars, board layers, fit geometry and resolved-turn records. [Visual foundation](VisualFoundationVerification.md) |
| 10B | Integrated board art, terrain registry, damage cues and cardinal fortifications through PR #28. The owner accepted the architecture and requested a separate artwork refinement pass. [Board art verification](BoardArtVerification.md) |
| 10C | Integrated interaction indicators, territory and presentation preferences through PR #29. [Interaction verification](InteractionVerification.md) |
| 10C.0 | Integrated the native rendering benchmark through PR #30 and collected all seven Windows and Android baseline runs. Rendering is satisfactory on tested hardware. Android turn-resolution efficiency is the main optimization opportunity. [Native baseline](NativeRenderingBaseline.md) |
| 10C.2 | Integrated incremental piece synchronization and verified the finished static artwork on Windows and Xperia. [Native comparisons](FoundationalRenderingOptimization.md) |

## Current

The F12 reflection opacity control supports the full 0.00–1.00 range and defaults to 0.80. [Debug Menu](VisualArchitecture.md#debug-menu)

**10C.1a–10C.1d**, **10C.1e.1**, grass damage and inaccessible rocks are implemented and await owner in-game acceptance. The owner accepted **10C.1g** water, reflections and shoreline foam. **10C.1f** implements connected forests and the general F12 Debug Menu. **10C.1h** adds winter terrain and two winter battlefield presentations. Forest and winter artwork await owner visual acceptance. [Winter review](BoardArtVerification.md#10c1h--snow-terrain-and-winter-battlefields) · [Artwork priority](VisualDevelopmentRoadmap.md#environmental-artwork-priority)

Environment-independent shorelines integrate the accepted extraction and add the Frostwater Basins winter presentation. The production rendering awaits owner playtesting and visual acceptance. [Shoreline review](BoardArtVerification.md#environment-independent-shorelines)

Wooden bridges integrate full-tile decks, exterior railings and dedicated damage stages. East–west crossings place their lower rail on the deck and fade it over visible pieces. The water beneath crossings has the same topology and depth as ordinary water. The art awaits owner visual acceptance. [Bridge review](BoardArtVerification.md#wooden-bridges)

Desert terrain adds two seeded bases, four small accents, shared damage, sandy shorelines and the inaccessible pyramid descriptor. The approved art awaits owner visual acceptance. [Desert review](BoardArtVerification.md#desert-terrain)

Hierarchical terrain overflow extends healthy snow onto grass and sand, and healthy grass onto sand. Hybrid riverbanks reuse the existing shoreline family weights. The revision uses directional paint from the approved artwork and awaits owner visual acceptance. [Visual review](BoardArtVerification.md#hierarchical-terrain-overflow)

The integrated 10C.1 artwork includes bushes, ruins, full-sized cottages and playable paving. [Settlement review](BoardArtVerification.md#settlement-terrain)

**10D** implements Android camera navigation and automatic turn framing, with shared effect coordination on both platforms. The owner accepted the Android zoom. The opponent-only last-move pulse awaits visual review. [Camera and presentation contract](BattlefieldCamera.md)

**10E.1** implements experimental procedural knight idle motion and is ready for Stage 1 owner playtesting. Breathing, plume and cape weights deform the existing sprite in the shader. [Playtest guide and implementation](KnightIdleAnimation.md)

**10E.2.1** implements blocking Main-phase knight placement and persistent turn animation speed on Windows and Android. The placement defaults await owner playtesting. **10E.5** will verify native performance and broader regressions for the approved animation features together. [Knight placement and timing](KnightPlacementAnimation.md)

## Planned

- 10E adds gameplay animations and effects using the 10D coordinator. 10F composes curated JRPG-style battlefields. 10G measures and optimizes the finished visual workload. [Visual roadmap](VisualDevelopmentRoadmap.md)
- A basic map editor and online multiplayer remain planned. The map data format for user-created maps, backend and hosting, remote authority and restart policy, competitive eligibility, accounts and ranked features are decisions still to be made. [Open design decisions](GameDesign.md#12-open-decisions-and-questions)

## Deferred research

- Human playtesting and further Easy/Normal calibration. Fixed openings can reverse their ordering in selected schedules.
- Compact tactical weaknesses, including Monster on retired Pocket Meadow, and broader candidate coverage and evaluation on large boards. Explicit multi-front planning is a hypothesis to investigate. The size study found stronger-policy separation on some intermediate maps and mixed results elsewhere.
- Mobile latency, allocation, thermal and battery measurements. Catalog structural flags warrant competitive review before any proposed changes to maps or starts.
- Explore optional initial ground health in a later map-format and editor design review. [Deferred map idea](MapFormat.md#deferred-initial-ground-health)
- Explore the owner’s Swamp, Magma Field and Poison Swamp concepts and a composable terrain property model during future map-format, terrain-mechanics and map-editor work. Use ordinary terrain as the initial competitive standard and trial special terrain in experimental or casual maps first. [Terrain proposals and open questions](GameDesign.md#deferred-special-terrain-mechanics) · [Editor planning](MapFormat.md#deferred-special-terrain)

[CPU calibration and limitations](CpuDifficultyCalibration.md) · [Battlefield study](BattlefieldBalance.md)

## Platform verification

9A verified Windows x64 and signed Android ARM64 package contents. The [9C verification record](EngineeringVerification.md#verification-record) tracks that milestone’s packaging and managed build results. 10C.0 verified native rendering on Windows and physical Android, including both phone orientations and a sustained portrait run. Full manual rotation and gameplay walkthroughs remain separate checks. The 8E report records earlier instrumentation and subjective observations on their own revisions. [Native baseline](NativeRenderingBaseline.md) · [Platform walkthroughs](PlatformVerification.md) · [8E device evidence](CpuDifficultyCalibration.md)
