# Visual architecture and map sidecars

```text
Gameplay map -> LocalGameSession -> immutable snapshots -> Main -> BoardRenderer
                                     resolved turn -----^       -> score banner
Visual sidecar -> BoardVisuals (validated per map) -------------> terrain drawing
```

The application loads an optional embedded resource from `VisualMaps/<map-id>.json` when Main composes the selected map. A separate sidecar preserves the original catalog files, archived fixtures and benchmark fingerprints. A future map editor can save both documents together. Domain, Benchmarks and AI continue to consume the gameplay map independently. [Gameplay map format](MapFormat.md)

## Sidecar format

Version 2 uses fixed terrain IDs. The `TerrainCatalog` registry owns accessibility, variants, accents and resource roles. Domain and AI read only the gameplay data. A future editor can derive accessibility when saving both files. In 10B, sidecars validate against existing cells.

```json
{
  "version": 2,
  "width": 12,
  "height": 12,
  "seed": 29,
  "tiles": [
    { "x": 5, "y": 4, "terrain": "river", "variant": "ns" },
    { "x": 5, "y": 5, "terrain": "bridge", "variant": "ew" },
    { "x": 4, "y": 9, "terrain": "snow", "prop": "pebbles" }
  ]
}
```

This example fits Great Divide. Grass, sand, snow and bridge require a playable source cell. Rock, bush, forest, mountain, snow-mountain, river, lake, house, town and ruin require inaccessible terrain. Decorative `flowers` and `grass-tuft` fit grass. Small `pebbles` also fit sand and snow. A bridge variant names the direction you walk and is required. Existing river and lake variants remain accepted for compatibility. Adjacency determines their shoreline geometry, and new water entries can omit the variant. See the [art sheets](BoardArtVerification.md#asset-sheets) for the authored vocabulary.

An explicit variant takes precedence for the other terrain families. Otherwise the 32-bit FNV-1a hash over the UTF-8 map ID followed by seed, x and y as little-endian 32-bit values chooses among compatible variants. Missing entries or files use grass or rock defaults. Version 1 still accepts compatible `surface`, `original` and `weathered`, `north-rock-edge` and `stone-accent`. Resize, restart and rotation preserve visual choices and consume no match RNG.

Version 2 accepts `"shorelineGround": "grass"`, `"snow"` or `"sand"` on a river, lake or bridge tile. The same field at map level is the default for ambiguous water boundaries. Existing descriptors may omit both fields. Unknown identifiers and overrides on other tile types produce the usual warning and whole-map fallback. The picker validates the same metadata and uses schematic terrain icons.

Unknown fields, duplicate entries, invalid dimensions, out-of-range cells, and incompatible types or variants produce a warning and whole-map fallback. Tests validate the embedded descriptors across the catalog.

## Deterministic terrain variation

`BoardVisuals` assembles the authored sidecar and automatic variations once when configuring a battlefield. Match and picker draw the same resolved grass and rock art through `BoardTerrainArt`. A board with no map identity uses a deterministic size-based fallback. Occupancy, ownership and health never enter variant selection. Grass uses the seeded base at full health. When damaged, it draws the approved full-tile replacement for its current health and skips the ordinary decoration pass, including authored props and legacy marks. This reusable replacement rule keeps the original healthy selection available for restart or restoration. Ground-health markers retain their visibility rules. Other playable families still use their existing texture and damage paths.

Pool 1 is the permanent default for sidecars without `visualPool`. Additional artwork can register a new version with independent weights and compatibility. A map adopts it only through a deliberate `visualPool` change. An unknown pool logs a sidecar warning and falls back to default map visuals. `seed` is an optional signed integer salt that defaults to zero and continues to drive existing sidecar variants. The map ID and salt together form the visual seed. No gameplay random stream is involved.

Hash the UTF-8 map ID with FNV-1a 32-bit and append the salt, X, Y, and the FNV-1a hash of the terrain ID as little-endian 32-bit values. Append one channel ID per sample and apply MurmurHash3 `fmix32`. Channels 1–6 respectively choose accent, base, scale, X, Y and horizontal mirror. Weighted choices multiply the 32-bit sample by total weight and take the high 32 bits. Transforms use the high 24 bits divided by 2²⁴. Fixed test vectors pin the calculation across platforms and traversal order.

Grass pool 1 gives none, flowers and pebbles weights 75, 15 and 10. All four bases have weight 1. Select the accent first, then restrict the base candidates by the accent’s compatible IDs and the bases’ accent flag. Both accents use `grass_base_01`, the tuft-free base. The nominal widths are 48% for flowers and 38% for pebbles. Uniform scale ranges from 65% to 100% of nominal size. Independent centered offsets range up to 20% on each axis and clamp against the trimmed texture’s actual aspect ratio. Eligible textures mirror horizontally 50% of the time. The draw pass uses shared texture references without adding accent nodes.

Rock pool 1 uses the existing base channel with terrain ID `rock` and four equal weights. An authored v2 `plain` chooses `rock_01` and `cluster` chooses `rock_04`. Ordinary rocks select by map seed and coordinate, with fixed orientation and centering inside the available area. The renderer draws the cached tuft-free grass and fits the cached transparent formation inside the grid. The fit accounts for the proportional stroke, the minimum pixel width, and antialiasing. The board still reads the tile as inaccessible, and the rock pass draws neither grass damage nor decorative accents.

Existing authored grass `plain` and `tufts` select bases 01 and 02. `flowers` and `pebbles` select the corresponding accent on base 01. An explicit prop takes precedence over an implied accent. The older explicit `grass-tuft` prop still uses its existing art with base 01. Legacy weathering and transition marks still render. Authored variant or legacy mark entries suppress extra automatic accents. Automatic choices apply to other grass tiles even when a sidecar supplies mixed terrain. Future editor choices can use the same presentation boundary for seed, pool, density and per-tile overrides. [Grass artwork and verification](BoardArtVerification.md#10c1e1--approved-grass-artwork)

## Connected forests

Both authored forest variants resolve to the shared tree layout over seeded grass bases. The forest floor omits ordinary accent placement. Each forest tile gets one primary tree at its center. For every east or south adjacency, test each end of the shared edge. A connector can occupy that corner when the two other squares are each playable or forest. Water, other impassable terrain and off-board space exclude that corner. Cache the eligible sides before applying the perpendicular offset from the edge midpoint. At the default half-tile offset they land on intersections. Diagonal neighbors alone contribute no connectors. Integer coordinates in thousandths of a tile keep placements deduplicated at any offset. Visual seed, placement identity and separately tagged hash channels determine optional scale variation and horizontal mirroring. The drawn trunk contact stays anchored during either adjustment.

Gameplay draws both tree families from a shared, edge-padded atlas in one mesh. The triangles follow a board-wide sort by trunk contact Y, then X and stable identity, so snowy and ordinary canopies can cross in depth order. Only equal families generate a connector. Either family can support the other two squares at a corner. When two eligible pairs share a connector coordinate, the first pair in row-major order owns it. Forests use seeded grass under ordinary trees and plain snow under snowy trees. The triangles clip at the board bounds and transform from tile units at draw time. The forest layout is cached by descriptor and seed and the mesh updates when that layout or its tuning changes. The match puts territory tint, bridge decks, grid, pieces and legal indicators above the base tree layer. [Forest samples and controls](BoardArtVerification.md#10c1f--connected-forest-artwork)

In matches, a connecting tree whose trunk contact is below the bottom of a knight, castle or grave sprite can also draw over that piece. The overlay samples the piece's texture alpha, so the foreground canopy blends at 50% opacity only over the visible silhouette. Overlay meshes use the same family-specific atlas coordinates, batch by piece artwork and update when the occupied squares, piece artwork or tree placements change. They share the board's tile transform and draw below ground damage and selection indicators.

## Snow terrain

A resolved terrain appearance supplies its entire decorative accent state, including an empty accent. Unresolved terrain can still draw legacy props. The grass resolver retains authored grass tufts as full-tile accent placements.

Snow uses the existing terrain hash and separate accent, base, scale, displacement and mirror channels. Its default accent chance is 30%. Within that chance the relative weights are 10 / 10 / 5 / 5 for snow pebbles, dry grass, a frozen puddle and a fallen twig. Setting every weight to zero disables automatic accents. An accent selects plain snow, and unaccented snow chooses equally between plain and the two-mound tile. The authored variants `plain`, `pebbles` and `mounds` select an explicit treatment. Legacy `pebbles` resolves to the snow pebble texture, including when specified as a prop. Snow-specific props are `snow-pebbles`, `dry-grass`, `ice` and `snow-branch`. Damage replaces the base and suppresses all accents. The playable ice accent has no water layout.

Both `snow-mountain` descriptor variants point to one opaque square texture. The new `snow-forest` descriptor accepts `single` and `cluster`, with gameplay forest assembly choosing the snowy art family. Both types must sit on mechanically inaccessible squares. [Winter review](BoardArtVerification.md#10c1h--snow-terrain-and-winter-battlefields)

## Desert terrain

On playable squares, `sand` supports `plain`, `dunes` and the legacy `pebbles` variant. Debug tuning can force either base, hide decorations, change their density or disable any accent. Dunes-only uses the dune base without decorations. Unaccented automatic sand chooses equally between the bases. Variant and prop overrides use the same deterministic channels as grass and snow under a separate sand seed tag. Health selects the existing shared damage pictures and skips all ordinary accents. `pyramid/plain` describes a whole-square, mechanically inaccessible obstacle with a fixed artwork orientation. [Desert terrain verification](BoardArtVerification.md#desert-terrain)

## Hierarchical terrain overflow

The gameplay board resolves dry-ground priority as snow, grass, then sand. A healthy tile may receive higher-priority ground from its eight authored neighbors. The layout never reads its own rendered pixels. Water, bridges, pyramids and both mountain families provide neither sources nor receivers for ordinary overflow. Rock formations and ordinary forest floors belong to grass. Snow forests belong to snow. Shrubs, houses, towns and ruins use a separated foreground over grass when involved in a transition. Their legacy baked artwork supplies the foreground and shade.

The layout caches potentially receiving squares with the visual map. One mesh contains their quads. A two-texel RGBA8 lookup carries the four cardinal donor texture codes followed by the four diagonals. Mutable state checks health against the current snapshot and rewrites only the changed square and its eight neighboring candidates before uploading the small lookup. Disabled terrain and layouts without receivers use the ordinary draw path. Source selection follows the actual healthy floor variant. The shader uses a padded atlas of extracted painted borders and a separate atlas of the original unrotated donor bases. It matches the donor's border pixels at the join and blends into the painting as it extends outward.

Each quadrant examines its two nearest edges and the touching diagonal. A single edge reads its oriented painted strip. Two meeting edges ease toward a common RGBA endpoint and round the inside turn in one premultiplied composite. A diagonal with neither edge present wraps the same endpoint around the outside turn. Adjacent receivers share the endpoint profile across their edges, even when board position and seed select different crops. The depth controls rescale the span away from the seam. The paint fades to zero before the tile center at maximum depth, so opposite strips retain exposed ground between them.

The source paint supplies the silhouettes, highlights, shading and translucent tips. Grass composites over the receiving tile first and snow follows. Ground accents precede overflow, so higher-priority coverage hides their covered pixels. Rocks, opaque legacy foregrounds, assembled trees, territory, the grid and game pieces draw above it. Texture sampling and the cached mesh keep artwork composition off the CPU.

Ground damage suppresses both incoming and outgoing contributions until the tile returns to normal health. Where overflow reaches a vertex shared with a wet tile, the highest active family supplies that vertex's shoreline ground weight. The existing corner blend transitions it back into the neighboring bank. Authored wet overrides and the Debug Menu ground-family override retain precedence. Matching vertex assignments reuse the lookup. Both water paths use the adjusted family weights, while water geometry, coverage, depth and all water effects use their original inputs. [Native evidence and artwork processing](BoardArtVerification.md#hierarchical-terrain-overflow)

## Settlement terrain

Visual sidecars resolve bushes, ruins and cottages through independent seeded appearance and roof channels. The existing grass, snow, rock and sand choices retain their random channels. Generic ruins and cottages select among three equal-weight designs, and eligible roofs select among six equal-weight palettes. Version 2 supports explicit designs, a roof override on eligible houses, and authored full-square paving on playable grass, snow or sand. Legacy towns resolve to one full-sized cottage.

The renderer draws the ground beneath transparent object art. It draws paved stones over the healthy base, and uses the existing overflow foreground when a transition is active. The paving's alpha reveals both the original ground and any overflow. Settlement objects use the same foreground pass wherever they meet overflow. The cottage and ruin sprites fill the same pixel-adjusted grid interior used for rocks, preserving their aspect ratio and aligning to its bottom edge. The shared damage stages suppress paving. Images and baked palettes use the board texture cache and draw once per tile. The schematic preview uses geometric objects and stone patterns. [Source processing and visual review](BoardArtVerification.md#settlement-terrain)

## Debug Menu

In **Object reflections**, **Reflection opacity** ranges from 0.00 to 1.00 in steps of 0.01 and defaults to 0.80.

Press **F12** on a wet or dry board in a desktop debug build. The menu opens with collapsed sections for Water surface, Object reflections, Shoreline foam, Shoreline, Bridges, Forests, Castles, Snow terrain and Sand terrain. Sections own their controls and default values. Collapse and close preserve the user's values and expansion state. Section reset reapplies that section, and global reset restores all shipped tuning. Settings live for the current match scene across map replacement and restart. Released builds, mobile builds and benchmark sessions keep the menu disabled.

**Terrain overflow** starts collapsed. Overflow, snow, grass, diagonals and the gameplay grid start on. Snow and grass depths default to 20% and range from 0% to 35%. Coverage mode shows violet for snow and green for grass. Source boundaries and coverage mode start hidden. The grid toggle also works on single-family boards.

**Settlements** starts collapsed. Bushes, ruins, cottages and roof palettes default to **Automatic**, which uses the resolved map appearance. Cobblestone visibility defaults to on. The section and global reset restore those defaults.

**Knight Idle Animation** is an independent section for the ambient knight shader. It owns live material parameters for breathing, plume and cape and can return both factions to the original static material. [Defaults and playtest instructions](KnightIdleAnimation.md)

**Knight Placement Animation** tunes the next placement in the current scene, including the base duration, fade, touchdown and star burst. **Turn Animation Timing** shares the player's persistent Settings controls. Resetting that section restores the speed to 1.0×. The global artwork reset leaves the player's saved timing preferences intact. [Placement defaults and controls](KnightPlacementAnimation.md)

**Opponent last move** starts collapsed. Peak opacity defaults to 60% and the pulse period defaults to 1.25 seconds. The reduced-motion treatment uses a steady tint at 60% of the selected peak.

**Snow terrain** controls both base and accent enablement, unaccented mound chance, overall accent chance, relative accent weights, size, displacement and horizontal mirroring. Changes recompute the current snow appearances from the same samples. **Forests** adjusts both tree families together.

Castles use standalone artwork by default. **Castles → Connected castle artwork** enables the retained tiling rules and refreshes the current sprites, water reflections and foreground forest overlap from the same board snapshot.

Use this menu for future development controls for environmental rendering, artwork placement and scale, shader values, animation, UI layout, camera and zoom, rendering diagnostics, and performance switches. Bind each section to its owning renderer or presentation coordinator and apply changes on input events.

## Connected water

The renderer uses the owner-approved [shoreline extraction](ShorelineExtraction.md). The shared color atlas holds the retained bank and unreplaced bed contribution. Its original alpha still defines water coverage. A separate R8 mask provides the replacement ground weight. Grass, snow and sand sample their plain production bases at unrotated tile-local coordinates. The shader reconstructs the ground before any water effects, including during refraction. Fully replaced ground stays outside the water effects. The original atlas is loaded on demand for comparison or recovery.

Water continues past the battlefield boundary for visual tiling and depth. Out-of-board neighbors do not create shores, inner corners or shallow water. An in-board bank can extend to the edge where it borders land.

Each board edge and vertex owns one ground sample shared by its incident water tiles. Contacting tile overrides win first and are averaged if they disagree. Then directly adjacent healthy visual terrain supplies the family. Snow, snow forest and snow mountain select snow. Sand and pyramids select the standard sand texture. Grass, ordinary forest, rock, mountain and other land use grass. A vertex without incident land searches only the next surrounding ring. Edges without direct land use their two vertices. Without local evidence, resolution uses the map default, then uniform snow if all land is snowy or uniform sand if sand accounts for more than half of the land. Other maps fall back to grass. The Debug Menu override takes precedence for inspection.

The visual layout caches geometry and lookup across restarts and map revisits. The first lookup plane keeps the existing two RGBA8 texels per cell for four snow edge and four snow corner weights. Layouts with sand append the same two texels per cell in a sand plane. Grass contributes the remaining weight. Pure families are exact and mixtures follow the same edge and vertex interpolation in both rendering paths. Neither lookup nor family resolution reads current health or consumes gameplay randomness.

`WaterLayout` treats river, lake and bridge tiles as equally wet in all four directions. For each corner, two dry cardinal neighbors select an outer bank, one dry neighbor selects a straight bank, and two wet neighbors select an inner bank only when the diagonal is dry. The same 47 atlas shapes drive animated water, modular shorelines and the static fallback. Only dry terrain and genuine bank coverage seed distance-to-shore. Replacing water with a bridge leaves the depth field identical, independent of orientation, health and pieces.

`WaterSurface` caches one mesh and one R8 distance texture per visual layout. The distance field samples the approved bank contour at 24 texels per tile and follows adjacent cells across each body from shore to interior. Shader inputs separate atlas UVs for artwork from normalized battlefield coordinates for time-dependent effects and depth. The single Compatibility canvas pass shades the underwater bed and feathered bank. It takes no screen texture and needs no per-frame script update.

Reduced motion keeps ground selection, water color, bed visibility and depth. When the shader is unavailable, the renderer caches tinted CPU composites by layout, topology and resolved ground weights. The original baked static atlas covers missing or invalid new resources. The water remains mechanically inaccessible and a bridge remains playable under the existing rules. [Production verification](BoardArtVerification.md#environment-independent-shorelines) · [Original atlas review and water defaults](BoardArtVerification.md#10c1g--connected-water)

The board collects reflection sources from resolved pieces, isolated rock foregrounds and either family of primary tree immediately north of water. It uses the actual artwork, drawn footprint, tint mask, faction color and horizontal orientation. The water pass reads one per-board lookup with these inputs for each receiving tile. The shared atlas has 32 slots of up to 128 × 128 texels and caches neutral artwork and masks. The snowy tree adds one slot to the previous bound of 20. Oversized artwork or a full atlas produces a warning. The board updates the lookup when source data changes during snapshot publication or layout, and shader time drives the per-frame motion. Connecting trees are outside the north-neighbor model.

The south bridge railing reflects into the river or lake tile directly below it. A board-sized R8 mask marks those receiving tiles. The shader samples the approved full-resolution rail texture and composites it over existing object reflections, with the original gaps exposing whatever is underneath. The mirrored strip follows the horizontal railing height setting and uses the same ripple, tint, overall opacity and shoreline clipping throughout its full height. The Reflection fade control applies only to pieces, rock foregrounds and trees. The existing Bridges and Object reflections toggles control rail reflection visibility. The same water draw renders both layers.

Visible bridge graves start their reflection at the waterline by trimming the sprite's transparent bottom margin from the mirrored placement. Graves on land use the normal centered placement.

The water pass samples vertically mirrored artwork within the water tile, blends it over the shaded bed and applies existing ripples, highlights and shoreline lapping above it. The same animated coverage clips the bank. A narrow horizontal ripple taper at tile edges preserves joined castle sections. Future environmental art can opt in by supplying its isolated texture and actual drawn footprint at the board source selection boundary. [Reflection parameters and verification](BoardArtVerification.md#10c1g--water-surface-reflections)

Shoreline foam uses the half-coverage contour of that same animated bank mask. Shader derivatives express distance from this contour in tile units. The shader blends a pale fringe and a white core over the surface, and the existing water coverage clips both. Battlefield-space waves vary brightness and width around corners and across tiles. Reduced motion uses deterministic phase zero. The foam shares the existing shader pass, with no extra geometry or texture. [Foam settings and review](BoardArtVerification.md#10c1g--animated-shoreline-foam)

## Wooden bridges

`BridgeLayout` caches decks and exterior railing segments with the visual map. East–west decks use the original vertical planks and the front-facing rail on north and south edges. North–south decks use the deck rotated clockwise by 90° and the independently drawn overhead rail rotated clockwise by 90° along west and east edges. Every eligible segment requires an adjacent in-board river or lake. North, west and east rails draw in that neighboring water square, where they use row-major bridge order at intersections. The south rail lies inside the deck along its bottom edge. The picker uses the same eligible edges and bounds with geometric planks and rails.

The water foreground canvas draws full-square decks, north, west and east rails, territory and debug markers beneath the grid and pieces. South rails draw above pieces and below foreground foliage and interaction indicators. Their overlap shader uses the actual piece texture alpha and centered footprint to halve the railing opacity on opaque piece pixels. Transparent piece pixels leave the railing at full opacity. Lower rails share draw batches by piece artwork, with the layout cached across health changes. Health selects a registered deck texture. Transparent damage exposes animated or still water from the same mesh or fallback. At zero health the renderer skips a bridge grave before creating piece sprites. Reflections, lower-rail masking and foreground foliage consequently use the same visible piece list. The underlying neutral grave remains in the snapshot and continues to block placement. [Artwork, review fixtures and debug settings](BoardArtVerification.md#wooden-bridges)

## Layers and transforms

| Order | Owner |
| --- | --- |
| Backing and chrome | The scene background, pale-blue battlefield frame and score banner. The board reserves space for the frame, shadow and banner outside the clipped content. |
| Base, transition, prop, then territory tint | BoardRenderer's tile pass and BoardTerrainArt's cached terrain lookups. Optional decorations stay within the tile. Territory and damage remain visible. |
| Grid and pieces | Existing TileGrid overlay and piece sprites. FactionPieceArt caches materials by owner and fits artwork into the shared cell geometry. |
| Damage cues | A shared layer above pieces and tint and below legal indicators. Authoritative health selects terrain wear beneath every occupant. The damage layer shows corner marks only on damaged empty playable cells and knight cells. |
| Legal and provisional overlays | LegalTargets draws shared gold shield art in Draft and faction-colored frames in Main. ProvisionalSelection draws a static pale cyan frame above both. |
| Resolved effects | The latest opponent piece carries a faction-colored overlay after outcome publication. The pulse follows that sprite beneath foreground railings and foliage on both platforms. |

BoardGeometry defines shared square cells, bounds, margins, sprite fitting and the right/bottom shared-edge convention. Input converts a viewport point through Godot's inverse canvas transform before testing these cells.

Android applies one transform to the battlefield content and its inverse to input. The camera window grows within the safe layout and clips the content. The border and score banner follow the window geometry at their regular drawing scale. [Camera architecture](BattlefieldCamera.md#what-the-camera-moves)

CastleTopology derives N/E/S/W bits 0–3 from orthogonally adjacent same-owner castles on the final board. Mask zero uses the padded singleton. Nonzero masks occupy the full square, with one of four façade bases or one of eight pavement bases selected by the presentation lookup. A façade terminates wherever it lacks a friendly horizontal connection. A pavement tile also selects a side rampart where it meets a friendly façade. Façades have matching tint masks and all pavement bases share the centered crystal tint. Offline composition keeps each occupied cell at one sprite using the existing faction shader. [Assembly mapping](BoardArtVerification.md#connected-castle-assembly)

Assets stay in their existing `Assets/Sprites` and `Shaders` paths. Keep sidecar IDs independent of filenames. Introduce cached resources for new art by role (terrain, edges, props, pieces, chrome, effects) and preserve their Godot UIDs. Faction textures and alpha masks remain paired. The terrain cache loads on demand, with shared linear sampling for the new terrain and aligned base/mask pairs. [Art direction and provenance](ArtDirection.md)

## Piece synchronization

On board publication the renderer compares the visible piece at each position with its last presentation. The key is piece type, owner and resolved texture variant. A destroyed bridge grave has no visible entry. The scan uses the whole final board for castle artwork because a change to an adjacent castle or the roof behind it can change an otherwise identical piece. Board resizing repositions the existing sprites. A dimension change clears the old table and reconstructs it from the supplied board. A same-size replacement is also projected from the full supplied board and can retain visually identical entries.

A visible change updates the ordered sprite list used by foliage overlap, lower bridge railing masks and reflections. A bridge layout change also refreshes railing eligibility. Forest settings or layout changes rebuild their own overlay. The water surface keeps its existing cache and compares complete reflection sources, including rocks and trees. Terrain, territory, indicators and ground damage continue to use authoritative snapshots through their existing draw paths. The table contains presentation state only. It gives an unchanged piece a stable node during ordinary updates and leaves resolved-turn records responsible for gameplay event identity. [10C.2 measurements](FoundationalRenderingOptimization.md)

## Schematic map preview

New Match uses the same square-cell fit calculation in a separate preview rectangle. `BoardVisuals.LoadPreview` validates embedded sidecar metadata through the normal descriptor reader and supplies the terrain families and bridge directions. The map definition supplies accessibility and starting positions. The preview uses geometric drawing commands on a single Control. Gameplay separately resolves artwork, forest topology and water effects when composing a match.

`MapPreviewIcons` maps terrain identities to colors and normalized symbols. `MapPreview` draws solid cell backgrounds, symbols and gold starting shields. Then `MapPreviewGrid` draws each shared edge once and traces the outside border. Grid boundaries derive from a common origin and pitch, then snap in the render target's pixel space using the canvas scale, the rendered Control placement and the embedded dialog's oversampling scale. The selector invalidates the drawing on map, size or placement changes. [Palette, grid measurements and screenshots](MapPreviewVerification.md)

## Legal targets and resolved turns

The renderer receives both public legal sets from the current perspective. During Draft both sides share the eligible starts. During Main the active human or selected local faction determines the first set. Terminal and restart states have empty sets. The board colors shared targets with the active faction on top and left and the opposing faction on bottom and right. The single legal material uses per-quad category encoding, with a time-independent variant for reduced motion. Opposing-only frames never enter the input set. One-sided publications do not change the provisional selection because neither board nor legal set has changed. The existing submit action still clears the submitted highlight.

`IGameSession.LatestResolution` publishes both selected positions and the completed snapshot together. A live record retains the pre-resolution snapshot, the submitted round ID and phase, and any forced draft collision at the next round ID. Main also retains the existing ordinary-action board before the support pass. A future effect can classify a capture or upgrade with the two ordinary outcomes and distinguish a direct grave from support removal by comparing that board with the final board. Territory and scores come from the before and after snapshots. The record uses immutable Domain values and is separate from snapshot serialization and hypothetical search results.

One-sided updates retain the previous record without exposing new coordinates. Restart clears it. Main observes only the current snapshot of the composed session and uses its originating round for deduplication. The shared coordinator runs applicable effects before displaying the final board, scores and legal sets. A session replacement discards old effects, the observer and the retired CPU worker. A future remote session can supply the same outcome metadata. [Resolved-turn contract](BattlefieldCamera.md#resolved-turn-contract)

## Presentation preferences and score fills

`PresentationSettings.Application` owns the local `user://presentation.json` file. Defaults show opponent targets, allow ambient motion and enable turn animations at 1.0×. **Settings** exposes the animation toggle and 1.0×–3.0× slider with a one-decimal readout on Windows and Android. The slider retains its value and becomes read-only while the toggle is off. Existing files without a speed load at 1.0×. The store rounds valid numeric values to tenths and uses 1.0× for invalid or out-of-range values. The scene and its controls observe the same store. File writes replace the configuration after serialization. Tests can inject a pathless store. [Turn timing and recovery](BattlefieldCamera.md#shared-turn-animation-timing)

The banner uses the already classified territory on a new authoritative round. It adds the two secured counts and every contested cell to determine claimable area. Neutral components have no piece of either faction and no adjacent castle. Main's legal selection generation uses contested control, so neutral components, graves and inaccessible ground are excluded. A contested tile beyond either player's current legal reach still counts. Draft and an empty denominator show no fill. Main and Finished use the same calculation. Numeric scores update before a fill tween begins. A newer result retargets from the current display, and reducing motion snaps to the latest target.

The opt-in [rendering benchmark](RenderingBenchmarks.md) drives the same board and match scene, with temporary presentation settings and versioned synthetic snapshots. The normal scene creates no frame collector.
