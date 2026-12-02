# Schematic map preview

New Match shows where players can move and start, where obstacles lie, and how crossings connect. The preview fits the selected battlefield in the existing picker, preserves its orientation and square logical tiles, and updates when a different map is selected. Landscape places the preview beside the list and portrait places it below the list.

## Terrain reference

The settlement preview uses a single house icon for cottages and legacy towns. The roof color reflects the selected palette where applicable. Playable paved squares layer a simple pattern of gray stones over the underlying terrain color. The village comparison shows the geometry alongside the gameplay artwork. [Village and schematic preview](assets/settlement-terrain/native-village.jpg)

![Every schematic symbol and the gold starting position shield](assets/map-preview/terrain-icons.png)

| Terrain | Canvas drawing |
| --- | --- |
| Grass | Green square `#8CBA58`. |
| River and lake | Blue square `#419FCE` for both families, including all shoreline variants. |
| Forest | One tree with a rectangular trunk and three overlapping canopy circles. |
| Mountain | Two gray triangular peaks. |
| Snow-covered mountain | Gray peaks with white caps on pale gray-white `#E0E9ED`. |
| Rock | Gray irregular boulder with a lighter facet. |
| East-west and north-south bridges | Full wood deck `#B68B53`, plank divisions `#896438` and rails `#795732`. |
| Snow and sand | Solid `#E0E9ED` and `#DCC18A` squares. |
| Bush and berry bush | Low shrub made from overlapping circles, with red berries on the berry variant. |
| House and legacy town | One cottage with beige walls, a dark door and the resolved roof color. |
| Ruin | Gray broken wall with a stepped top. |
| Unsupported or absent terrain descriptor | Plain grass for playable ground and a boulder for inaccessible ground. |
| Starting position | Gold shield with a dark outline and inset diamond, drawn over the terrain at each starting coordinate. |

The darker green `#6E914F` under most land obstacles distinguishes them from playable grass. Water and snowy peaks use their own fill colors and remain recognizable by their family or icon. The historical reference sheet shows grass, forest, mountain, rock and snowy peak in its first row. The second shows water, both bridges, sand and snow. The third shows bush, berry bush, house, the former town symbol and ruin. The gold shield is on the fourth row.

The descriptor loader validates both supported versions. Legacy grass and rock attributes collapse to their mechanical terrain's symbol. Decorative and seeded artwork variants share a family symbol. The schematic preserves berry and bridge variants because they change the visible symbol. A malformed sidecar falls back to the mechanical layout.

To support a new terrain family, add its descriptor mapping and a normalized color or drawing in `MapPreviewIcons`. Keep ordinary symbols within the tile, define any reusable polygon vertices once, and add the new family to the mapping tests and renderer fixture. Production art revisions are independent of this schematic.

The pyramid icon has four gold facets around a centered apex 30% from the top of its square. It is recognized on inaccessible tiles. [Desert picker fixture](BoardArtVerification.md#desert-terrain)

## Bridge continuity

![Isolated, paired and four-tile crossings in both directions](assets/map-preview/bridge-fixtures.png)

The deck covers every pixel of each bridge cell beneath the shared grid. Three plank divisions lie at one-quarter, half and three-quarters of the tile span. The rails run along the north and south edges of east-west decks and the west and east edges of north-south decks. They extend to the tile ends, so neighboring bridges share aligned rails and uniformly spaced planks. The ordinary grid supplies the sole separator at the join.

The controlled board shows isolated, paired and four-tile crossings running across the left side and down the right side. Each connects playable grass banks. These arrangements are restricted to the verification fixture.

## Grid diagnosis and correction

The original preview painted a dark backing rectangle and inset each dry terrain tile by 3.5% of the logical tile pitch on all sides. Two insets exposed a nominal 7% gap at each shared edge. Only one inset contributed to the outside border. The rendered pitch could be fractional because the fitted cells were projected through both canvas layout and the embedded dialog's render scale. Rasterization quantized the two independently positioned edges of each gap. Water and bridge layers also bypassed the usual per-cell inset, so some borders disappeared in wet sections.

The replacement fills all tiles to a shared boundary, then draws terrain symbols, starting shields, internal grid and exterior border in that order. Each axis uses the same fitted square pitch projected through the relevant canvas and viewport scale. Godot rounds GUI Control origins when it submits transforms to the renderer, which the logical Control transform omits. An embedded ConfirmationDialog also renders at the embedder's oversampling scale, which is separate from the dialog's logical stretch transform. The preview accounts for both before rounding each boundary to the nearest target pixel. An opaque `#526749` strip one rendered pixel wide draws each internal edge, and the four outside strips sit within the board footprint.

The two axes share one logical pitch. At fractional pitches the rasterized cell widths can differ by one pixel to keep the map proportionate. When the pitch falls below two rendered pixels on an axis, the preview skips that axis's internal lines so the fill remains visible. Icons lose detail as the rendered pitch approaches a few pixels. Pixel checks describe the game's render targets. Operating system magnification can resample the entire window.

![Original and schematic grid comparisons with enlarged intersections and borders](assets/map-preview/grid-comparison.png)

## Native screenshots

![Original and schematic New Match in portrait and landscape](assets/map-preview/layout-comparison.png)

![Open Meadow, Great Divide, Demonstration, Island Keep, Granite Orchard and the dense forest and mountain fixture](assets/map-preview/map-gallery.png)

The gallery includes intact plains, the river and snow of Great Divide, the sand of Demonstration, Island Keep's water and two rectangular 7 × 5 and 12 × 10 battlefields. The dense terrain fixture groups forest, mountains and snowy peaks on a 15 × 8 rectangle. The images use Godot 4.7.2 .NET Compatibility rendering with Mesa llvmpipe. Captured crops and layouts use the game render textures. The enlarged comparisons use nearest-neighbor magnification.

## Verification

Run the native regression in a graphical session after importing the project. The opt-in build compiles the controlled fixture into the game assembly for this check. Ordinary builds and exports omit it.

```sh
dotnet build CastrumTactics.csproj -warnaserror -p:CastrumPreviewReview=true
godot --path . --audio-driver Dummy --script Tests/Presentation/MapPreviewReview.gd
```

Set `CASTRUM_PREVIEW_SCREENSHOTS` to an existing directory to save captures. To compare the original, copy the review script into a disposable checkout at `e6ca831` and run with `CASTRUM_PREVIEW_BASELINE=1`. Baseline mode measures the previous dark gap and skips the new fixture and schematic assertions.

The native test walks the actual picker at 900 × 650, 461 × 789 and 1013 × 521 with UI scale factors 1.0, 0.9 and 1.25. It checks all canonical start markers and accessibility cells against their map layouts, confirms that water and forest selections create no child rendering nodes or idle redraws, and compares the grid's exact color and pixel coordinates against the expected boundaries. The bridge fixture repeats the check at 0.8, 1.0 and 1.25. It verifies full deck coverage, regularly spaced planks, single-pixel joins, and exterior railings only over water adjacent to the eligible sides of both bridge orientations. [Wide and mixed bridge fixtures](BoardArtVerification.md#wooden-bridges)

| Native sample | Rendered pitch | Original dark runs | Corrected |
| --- | ---: | --- | --- |
| Open Meadow, 900 × 650 | 63.336 px | Interior 4–5 px, exterior 2–3 px | 1 px interior and exterior |
| Open Meadow, 461 × 789 | 38.171 px | Interior 2–3 px, exterior 1–2 px | 1 px interior and exterior |
| Demonstration, 1013 × 521 | 38.450 px | Interior 2–3 px, exterior 1–2 px | 1 px interior and exterior |
| Great Divide, 461 × 789 | 15.904 px | 1–2 px where the gap is visible, with missing lines around wet terrain | 1 px interior and exterior |

The preview has one Control and caches its icon identities when the map changes. It redraws on selection, Control transform or size changes, and relevant viewport resizing. Geometry and fixed drawing arrays are reused during redraws. No production tile textures, water or forest layouts are required for the picker. The native water review exercises the real gameplay shader and verifies that gameplay retains its cached water resources through map changes. The render comparison uses stationary gameplay water to compare the same frame reliably. The Great Divide gameplay crop is pixel-identical between the original and updated builds, and before and after opening New Match.

The warnings-as-errors Debug solution, ExportRelease game, Android managed target and Release benchmark builds passed. All 528 xUnit tests passed. The Classic and Knight Support headless runs, native forest, water, foam and reflection reviews, benchmark smoke replay, formatting checks, DocFX build and all 96 protected archive digests passed.

The Windows x64 debug export produced a PE32+ executable, its game pack and the managed sidecar files. The Android debug export produced a signed ARM64-only APK for `com.castrumtactics.prototype` with minimum API 24 and target API 36. APK Signature Scheme v2 and 16 KiB alignment passed. The package used a disposable debug signing key.

Physical Android rotation and native Windows launch are device follow-ups. See the [platform procedures](PlatformVerification.md).
