# Board art verification

The foundational renderer review compares approved artwork on ten matched native Windows fixtures, including water, bridges, forests, terrain overflow and settlements. [10C.2 visual equivalence](FoundationalRenderingOptimization.md#native-visual-and-gameplay-verification)

## Settlement terrain

The nine approved originals are 1254 × 1254 RGBA PNGs. The table gives half-open crop bounds in source pixels and the production dimensions. The berry output shares the bush canvas. [Approved source contact sheet](assets/settlement-terrain/approved-sources.jpg)

| Approved source | Crop bounds | Production size | SHA-256 |
| --- | --- | ---: | --- |
| `bush_base_01.png` | `(48, 73, 1201, 1190)` | 128 × 124 | `0c36764cc3a77dd541fa2a4007f47d6d7e642704fbc55233b2800e654200b223` |
| `ruin_base_01.png` | `(47, 94, 1198, 1153)` | 128 × 118 | `2858a96b0630c4f57a5e6174758f746c4c84e0cdc214ca81fa6308fdbb1a664b` |
| `ruin_base_02.png` | `(18, 99, 1228, 1162)` | 128 × 112 | `35a5a23b2f9ae4d4f10972519c1ce609141dbb551c6505f88e0fed4c055d1a0a` |
| `ruin_base_03.png` | `(71, 64, 1183, 1200)` | 125 × 128 | `305eca98126192979c943159b234798af3d79b36b6b9dec6bd9653efa3485be7` |
| `house_timber_01.png` | `(71, 62, 1219, 1226)` | 126 × 128 | `70ba69c37fea376ab6ac8517f954868462ed7bd291b216ae16888d3c051cd118` |
| `house_stone_01.png` | `(95, 64, 1189, 1223)` | 121 × 128 | `0d0790e55f5dde225ae2bd8ad01a235cf937d8ae6db8bd0bc473c86ccd48a014` |
| `house_thatched_01.png` | `(91, 86, 1172, 1218)` | 122 × 128 | `e21c979831e45bba55b02100816413c4c1a8d6502fe232869b43d372d33ab81c` |
| `accent_berries.png` | `(196, 267, 1043, 870)` | 128 × 124 | `9758f928c66fcf5f5e41b551a18507e9b08b48c332034127cdd10ab421976686` |
| `accent_cobblestone.png` | `(0, 0, 1254, 1254)` | 128 × 128 | `dbd4647b1450aab3370d3493f9f72ceee3be2d57005d78bed9dbf16ff7bb561d` |

Run `python scripts/art/build-settlements.py <approved-assets> --output <artwork-folder>` to generate the textures and diagnostics. With `--check`, the script verifies source hashes, decoded production bytes and Godot imports. Sprites discard alpha below 10 before cropping and below 4 after Lanczos resizing. The longest dimension is 128 pixels and resizing preserves proportions. Bushes occupy 84% of a tile. Cottages and ruins fill the available tile interior along their limiting dimension, with the bottom aligned to the inside of the grid. The arch opening is checked for genuine transparency. Production imports use lossless compression, linear filtering and disabled mipmaps.

The berry artwork is registered as a 78-pixel-wide pattern centered horizontally and offset 26 pixels from the top of the production bush. The three groups retain their relative positions and proportions. Every visible berry pixel lies over foliage. The registered overlay is baked into the berry variant and both variants draw once. [Bushes, ruins and all cottage appearances in Godot](assets/settlement-terrain/native-palettes-and-objects.jpg)

Timber and stone roof masks use the traced source roof boundaries and chroma to exclude the chimney, wall, timber supports, windows, door and ground. Each mask follows its sprite's crop and scale. The pipeline uses source luminance relative to the median masked roof luminance to preserve tile highlights and shadows. Unmasked RGBA pixels remain byte-for-byte identical. The red timber and blue stone originals are used for their respective palette slots. The palette contains terracotta, slate, green, ochre, brown and purple. The thatched cottage uses its natural roof. Each baked variant has one texture and no runtime recoloring material. [Roof masks, berry registration and arch alpha](assets/settlement-terrain/roof-masks-and-isolation.jpg)

Paving keeps the full 128 × 128 coordinate system. The extractor isolates 42 connected neutral stone faces on a 418 × 418 working image and expands each mask to retain its darker outline. The revised packing removes the nine stones that crossed the earlier tile perimeter. The large stones sit in staggered rows closer to the edges, and placement of the smaller stones accounts for spacing across adjoining copies of the tile. Each of the 33 retained stones fits inside the tile, with a transparent outer texel. The final pass removes excess green from filtered edge pixels. The repeat remains visible over large courtyards. [Original and extracted alpha](assets/settlement-terrain/paving-extraction.jpg) · [Paving on grass and both snow and sand bases](assets/settlement-terrain/paving-on-ground.jpg)

The native fixtures show horizontal and vertical pairs, a 2 × 2 area, a courtyard, connected streets, a turn and an intersection. The village uses entire squares for buildings and playable streets. The paving fixture demonstrates shared damage and restoration. Terrain remains visible through the gaps, including the painted overflow near shores. [Grid-on and grid-free paving](assets/settlement-terrain/native-paving-layouts.jpg) · [Village, damage and schematic preview](assets/settlement-terrain/native-village.jpg) · [Mixed terrain and water](assets/settlement-terrain/native-mixed-environment.jpg)

Open **Demonstration** to review the newly rendered bush and ruin. On desktop choose **F12 → Settlements** to compare variants, and use **F12 → Terrain overflow → Show gameplay grid** for grid-free inspection. For the controlled village, all palettes and paved maps, run `godot --path . --script Tests/Presentation/SettlementReview.gd` with `CASTRUM_SETTLEMENT_SCREENSHOTS` pointing to an existing output folder. The settlement artwork awaits owner visual acceptance. [Native benchmarks](RenderingBenchmarks.md#settlement-terrain-comparisons)

## Hierarchical terrain overflow

The owner supplied the two visual references and authorized substantial technical editing to produce seamless attachment. The originals are preserved externally.

| Approved source | Dimensions | SHA-256 |
| --- | ---: | --- |
| `snow_overflow.png` | 1774 × 887 | `883879eeb45d2317703e7bf20cb2a52d795a48d535bd756aa9d5cd9674931d3c` |
| `grass_overflow.png` | 1254 × 1254 | `96903adad48dda1f744a7bedbfa6d58e1ad02808700eb74d8aad58c55f8ecc9a` |

### Painted artwork extraction

The initial shader used one grayscale contour per family and filled it with the unrotated base tiles. That approach lost the outer snow shading, disconnected fragments and blade shapes. The revised pipeline isolates the painted RGB and alpha from each approved image. It uses blue minus green for snow and green minus red for grass, and estimates the receiving color from the nearest clean sample along each source scan. It subtracts that color from translucent pixels before resampling. The grass paint receives a small red and blue correction to match the production grass palette. The snow scan starts at source x 953 and moves left, while grass starts at x 368 and moves right. The explicit scan ranges and opposite tangential shears for north and south are in the extraction script. East snow and west grass include full-height scans in their native direction. [Approved sources, alpha isolation and attachment](assets/terrain-overflow-painted/source-and-extraction.jpg)

Run `python scripts/art/build-terrain-overflow.py <approved-assets> --output <artwork-folder>` to generate the assets. The `--check` mode compares decoded production bytes, validates the import, checks every approved base pairing and verifies that the native snow direction retains detached paint. Each oriented crop is 128 × 64 with an opaque attachment row and a transparent far row. Grass and snow each have four crops per direction. A 16-texel cosine taper aligns the main lip depth at both ends of each crop before a shorter color and transparency blend. All endpoints within a family meet the same painted RGBA profile. One duplicated guard texel surrounds each crop in the 1040 × 264 atlas. It is imported losslessly with linear shader filtering and mipmaps disabled. Godot preserves the stored premultiplied pixels. The separate 780 × 130 RGB donor atlas provides the exact border colors for all four grass and both snow bases.

The renderer blends from the production floor to the painting within the inner 8.5% of a tile at default depth. Convex turns wrap a short span of the painted endpoint around the donor vertex. Concave turns guide both meeting strips toward their shared endpoint and round one continuous edge. Near the outer contour, the paint alpha keeps the naturally translucent tips and detached snow. The gallery labels directions by the receiving tile edge. [All directions on grass and sand](assets/terrain-overflow-painted/painted-directions.jpg) · [Corners and assembled components](assets/terrain-overflow-painted/painted-components.jpg)

### Matched native comparison

The before and after captures use the same boards, scale and seed. The grid-free comparisons include the long runs, 90-degree turns, islands, holes, checkerboard and mixed terrain. At close zoom a repeating source motif or the existing base-tile pattern can still be visible. Very thin blade tips and small snow fragments naturally lose detail as tile size decreases. [Gameplay-scale comparisons](assets/terrain-overflow-painted/painted-before-after.jpg) · [Horizontal close-ups](assets/terrain-overflow-painted/painted-closeups.jpg) · [Vertical edge and turn](assets/terrain-overflow-painted/painted-vertical-closeup.jpg)

The unchanged foreground atlas isolates legacy forest, shrub, house, town and ruin artwork from its baked floor gradient. Connected trees and rocks retain their separate foregrounds. The matched fixtures show knights, castles, graves, terrain objects and damaged squares, plus the same mixed river, lake and bridge in animated and static water modes. The dry-ground pass ends at wet tiles. At shared vertices the existing shoreline consumes the overflow family to color its modular bank. [Water, foregrounds and ground damage](assets/terrain-overflow-painted/painted-interactions.jpg)

On desktop, open **Demonstration** for grass–sand or **Great Divide** for snow–grass and press **F12 → Terrain overflow**. Turn off **Show gameplay grid** and use the snow, grass, diagonal and coverage toggles for comparison. The native regression checks the imported guard texels and shared endpoints, all cardinal orientations for the three allowed family pairs, damage and restoration, and the unchanged shoreline depth texture. The painted revision awaits owner visual acceptance. [Architecture and controls](VisualArchitecture.md#hierarchical-terrain-overflow) · [Performance comparison](RenderingBenchmarks.md#terrain-overflow-comparisons) · [Earlier grayscale extraction](assets/terrain-overflow/source-and-coverage.jpg)

## Desert terrain

The approved source images are retained externally. `scripts/art/build-desert.py` validates their dimensions and SHA-256 digests, extracts their pixels, and checks the production images and import settings. The desert artwork awaits owner visual acceptance.

| Approved source | Dimensions | SHA-256 |
| --- | ---: | --- |
| `sand_base_sheet.png` | 1774 × 887 | `7a8352cd141ba1434c438ac123e435a3c537a2bd3ce3c1ad17c6cb1c42d1745d` |
| `accent_sandstone_pebbles.png` | 1312 × 1199 | `89dc6177f4f7735810fca20a6fb7edb619d91605f200bfde9259bf91a6cde9a0` |
| `accent_cacti.png` | 1254 × 1254 | `8c4275be3bf3a72e52dc8511431ab1ad299d513c75b22de893d0702c294533a3` |
| `accent_weathered_bones.png` | 1536 × 1024 | `789fec39505aa58f778843a3ffd9a19d1df2d1d6855f9f57ede5da18064d20fd` |
| `accent_dry_grass_desert.png` | 1536 × 1024 | `0c443c070b0a493521be3ec530756ae3080c2a10bdd3ad002d383675e349af3b` |
| `pyramid_base_02.png` | 1254 × 1254 | `4d6e294334bd01bc862f01c765a8aa8acf8d7f78e7e84ac1d52cbf15b8950877` |

Both sand cutouts are 779 × 779 at `(63, 23)` and `(933, 23)` in source pixels. The square crops exclude the dark surround and captions. Lanczos downsampling produces opaque 128 × 128 tiles. The existing snow edge harmonization shares each axis's boundary profile across both tiles, feathering over six texels with a cosine taper. The interior pixels match the uncorrected 128 × 128 versions. All ordered horizontal and vertical pairings share their outermost texels. [Tiling pairs and mixed field](assets/desert/sand-tiling.jpg)

The extraction clears source alpha values below 8, crops to the remaining alpha bounds, downsamples the longest dimension to 128 and clears resampling residue below 4. Sandstone, cactus and bones use the source rectangles `(358,390,949,789)`, `(319,394,935,974)` and `(351,244,1204,831)` with right and bottom exclusive. Production dimensions are 128 × 86, 128 × 121 and 128 × 88. Inspection found 13,759 bone-source pixels at alpha 1–7. The alpha-8 to alpha-128 bounds differ by one source pixel at each end. This supports a low-alpha fringe removal while retaining the opaque outlines and individual gaps. The cactus retains its small sandy base. All production textures use lossless imports without mipmaps. [Bone before and after comparisons](assets/desert/desert-accent-review.jpg)

| Accent | Default chance | Maximum footprint |
| --- | ---: | ---: |
| None | 75% | — |
| Sandstone pebbles | 10% | 38% |
| Desert dry grass | 7% | 30% |
| Flowering cacti | 6% | 40% |
| Weathered bones | 2% | 48% |

Unaccented automatic sand is evenly split between standard and dunes. Standard sand underlays accents. The seed fixes accent selection, size, bounded offset and horizontal mirroring without consuming gameplay randomness. Health stages replace the full tile with the existing shared damage pictures and suppress accents. The native fixtures show the accents beside a knight and castle, along with all damage stages. On desktop debug builds, open **F12 → Sand terrain** to select a base, adjust accent density or disable individual kinds. **Shoreline** adds a Sand override and an ochre diagnostic contribution alongside green for grass and violet for snow. Both sections reset independently. [Native sand and tuning views](assets/desert/native-desert-terrain.jpg)

The revised pyramid uses the entire opaque `pyramid_base_02.png` source at 128 × 128 with its original orientation, under the existing production texture path `pyramid_base_01.png`. The desert dry grass uses the same alpha thresholds as the other accents. Its source rectangle is `(453,250,1058,705)` with right and bottom exclusive, reduced to 128 × 96. Snow draws its own dry-grass artwork. The earlier accent and terrain comparisons above show the original shared accent.

The original course study projects four shared normalized distances from the apex to the corners. The first pyramid source used differing course counts and spacing across the faces, so aligning all of its seams would have moved or merged distinct joints. The guide and first in-game captures preserve that earlier comparison. [Original pyramid registration guide](assets/desert/pyramid-registration.jpg) · [Original native pyramid and schematic views](assets/desert/native-desert-pyramids.jpg)

Sandy shorelines use the approved replacement mask and sample standard sand with independent grass, snow and sand contributions. The native comparisons include a sand river, lake, oasis, three-family junction, damaged and destroyed bridge decks, neighboring pyramids, and animated and shader-free rendering. The bridge topology review still compares actual R8 depth bytes against ordinary water. The biome descriptors are visual metadata, with the original canonical maps and starts. [Native sandy shoreline views](assets/desert/native-desert-water.jpg) · [Performance verification](RenderingBenchmarks.md#desert-terrain-comparisons)

## Wooden bridges

The approved `bridge_asset_sheet.png` is 1774 × 887 RGBA with SHA-256 `92f4e8c8e368f8464c498a4e360f62bb44a84ab9c13522cef9281defc423e194`. It contains two rail perspectives and four vertical-plank deck stages. The black-looking background, railing openings and deck holes have actual transparent pixels. The source is retained outside the repository. Bridge artwork awaits owner visual acceptance.

`build-bridges.py` uses 418 × 418 source windows at `(17,348)`, `(459,348)`, `(899,348)` and `(1340,348)`, in intact-to-destroyed order. Top and bottom bolt centers register to within three source pixels of the shared positions. The destroyed deck uses the same window as the full deck. Railing search windows are `(0,28,887,295)` and `(887,28,1774,295)` in left/top/right/bottom order. The cleaned rail bounds are `(18,99,872,271)` and `(910,138,1750,239)` in sheet coordinates. Alpha values at or below 8 become transparent. Values from 8 to 248 ramp onto the full range, and sub-four resampling residue is cleared. The script resamples with premultiplied alpha and keeps the wood artwork and original hole placement.

Decks are 128 × 128. East–west uses the source orientation, and north–south is a clockwise quarter turn. The front-facing rail is 256 × 52. The overhead rail is 31 × 256 after its quarter turn. Imports are lossless, use linear filtering on the bridge canvas, and have no mipmaps. Set `BRIDGE_SHEET` to the approved file and run `python scripts/art/build-bridges.py $env:BRIDGE_SHEET` from the repository root. Add `--check` to compare decoded pixels and verify import settings. The water generator continues to own the water atlases. The prior bridges moved into documentation so the original review evidence can still regenerate.

| Health | Deck | Transparent texels inside the five-pixel inset |
| --- | --- | ---: |
| 3 | Intact | 0 |
| 2 | Light damage | 627 |
| 1 | Heavy damage | 2,284 |
| 0 | Destroyed | 9,214 |

East–west rails attach outside the north edge and inside the south edge. North–south rails attach outside west and east. Both sides use the same artwork orientation. An eligible rail needs an in-board river or lake neighbor. Land, forests, mountains and all bridge neighbors suppress it. Crossing ends are clear. A rectangular crossing of length `L` and width `W` has `L × W` decks and `2 × L` rails when both exterior sides border water. Irregular and mixed crossings use the same rule per tile. The photographed irregular fixture has 14 eligible rails. Shaft and end-post seams remain visible at high zoom where the approved segments repeat.

Health changes select the deck texture and keep the same rail positions. Holes expose the running water and still fallback. The lower rail draws over knights, castles and visible graves with half its original alpha over the piece silhouette, preserving the rail's original alpha outside that silhouette. A zero-health bridge grave stays in game state and continues to block placement. Its sprite and reflection are omitted, so it leaves the lower rail at its original opacity. Ordinary graves and positive-health bridge graves retain their art. The schematic picker uses the same rail positions and geometric full-square planks.

**Wide bridge water review.** Water now connects in all four directions beneath both deck orientations. This removes the old internal banks and shallow strips exposed by bridge damage. Genuine banks at the surrounding land still shape the water. [Before-and-after and depth verification](#bridge-independent-water)

In a desktop debug build, open **Great Divide**, press **F12**, and expand **Bridges**. Railings are on, horizontal height is 20%, overhead width is 31/256 of a tile (about 12.11%), and placement markers are off. Thickness controls hold the boundary attachment fixed. Cyan marks eligible rails and amber marks bridge-to-bridge edges. The section reset and global reset restore the defaults. [Renderer and schematic behavior](VisualArchitecture.md#wooden-bridges) · [Benchmark comparisons](RenderingBenchmarks.md#wooden-bridge-comparisons)

The original bridge and water comparison images below were captured before the lower rail moved inside the deck. The native bridge regression now checks the lower rail at 50% opacity over a knight, castle and surviving grave, plus its full opacity over a deck with a suppressed grave. It also checks that the reflected railing stays directly below the deck, covers the reflected castle at opaque texels and reveals the castle through the rail gaps. The railing reflection keeps its opacity across the full mirrored height when Reflection fade changes.

| Review evidence | What to inspect |
| --- | --- |
| [Extracted art and transparency](assets/wooden-bridges/bridge-extraction.jpg) | Registered deck stages in both orientations and the two approved railing perspectives over a checkerboard. |
| [Widths 1–4 at matching tile scale](assets/wooden-bridges/width-and-orientation.jpg) | Each three-tile span has six exterior rails and clear room for adjacent knights and castles. |
| [Single, long and irregular crossings](assets/wooden-bridges/crossing-arrangements.jpg) | Great Divide and grass, snow and mixed fixtures. |
| [All four damage stages and static fallback](assets/wooden-bridges/animated-and-static.jpg) · [Larger damage view](assets/wooden-bridges/damage-close-up.jpg) | Intact rails, animated water through deck damage, and no grave at zero health. |
| [Original wide bridge captures](assets/wooden-bridges/interior-water-topology.jpg) · [Original destroyed interior close-up](assets/wooden-bridges/interior-close-up.jpg) | Historical evidence of the internal banks before the correction. |
| [F12 bridge controls](assets/wooden-bridges/bridge-controls.jpg) · [Schematic bridge fixtures](assets/wooden-bridges/schematic-bridges.jpg) | Independent thickness adjustments, placement markers and exterior-only schematic rails. |

The automated bridge matrix covered all 32 combinations of orientation, width (1–4), and crossing length (1, 2, 3, 5). All 551 automated tests passed, including bridge health, irregular eligibility, and water and gameplay regressions. The native Windows suites verified the new deck holes, reflection cleanup, schematic rails, F12 reset and layout persistence. The water atlas generator and the historical shoreline experiment still reproduce their committed pixels. All 96 protected historical files passed their integrity check.

The Windows x64 debug export launched on the native GTX 1060 Compatibility renderer. The signed Android ARM64 debug export kept `com.castrumtactics.prototype` and the previous signing certificate. Signature Scheme v2, 16 KiB ZIP alignment, and ELF load-segment alignment for all 11 ARM64 libraries passed. Physical Android playtesting and performance remain pending.

## Bridge-independent water

River, lake and bridge tiles now share one wet topology. The 47 shoreline shapes and the 24-sample-per-tile distance transform use the same genuine dry borders, including open water at the outer edge of the battlefield. Deck direction, health, pieces and railing settings do not enter the depth calculation. Railing eligibility still requires an adjacent river or lake, so other decks do not acquire rails between them.

The before-and-after review uses identical fixture data, 1100 × 760 view size, Compatibility rendering, and the same approved art and shader settings. The still shader uses phase zero for the primary comparison. The separate comparison covers enabled water animation and the shader-free fallback. The old renderer was built from `f426109351955c7b85b25031dbecf458dcf62d49` with just the shared review harness and fixtures added. [Great Divide, wide rivers, lake and irregular crossing](assets/bridge-independent-water/phase-zero-before-after.jpg) · [Animated water and static fallback](assets/bridge-independent-water/animated-and-fallback.jpg)

The diagnostic reads the actual R8 depth texture, with black at zero and white at the deepest encoded value. Each fixture was drawn with intact bridges, damaged bridges including destroyed deck tiles, and ordinary water under an otherwise identical wet mask. The corrected bridge depth bytes match the ordinary-water bytes, including when comparing against the prior renderer's ordinary-water reference. [Depth texture comparison](assets/bridge-independent-water/depth-texture-diagnostics.png)

| Fixture | R8 dimensions | Samples changed from the old bridge field | Differences from ordinary water |
| --- | --- | ---: | ---: |
| Mixed east–west river, five tiles long and four wide | 192 × 192 | 15,497 | 0 |
| Snowy north–south river, five tiles long and four wide | 192 × 192 | 15,497 | 0 |
| Lake with interior bridges in both orientations | 240 × 240 | 18,213 | 0 |
| Irregular crossing in grass | 240 × 192 | 14,120 | 0 |

Automated tests compare exact normalized shapes, shoreline family weights and generated depth bytes for single, consecutive, wide, mixed, irregular, lake-interior, land-facing and boundary cases. Both orientations are also checked in intact and destroyed states with their gameplay snapshots. The native review confirms that real shoreline gradients and the exterior rails remain visible. [Performance comparison](RenderingBenchmarks.md#bridge-independent-water-comparisons)

All 562 automated tests and the native Windows presentation regressions passed. The Windows x64 export launched on the native GTX 1060 Compatibility renderer. The signed Android ARM64 export kept the standard package ID and the existing signing certificate. Signature Scheme v2, 16 KiB package alignment, and ELF load-segment alignment passed. Android device rendering remains pending.

## Environment-independent shorelines

The owner accepted the bank extraction in PR #40, including the remaining tan edge details. Production uses the same masks and retained artwork. The integration awaits in-game visual acceptance. [Historical extraction and inputs](ShorelineExtraction.md)

Regenerate with `python scripts/art/build-water.py $env:APPROVED_ASSETS` and verify with the same command plus `--check`. This uses the four approved water originals, validates their SHA-256 checksums, and shares the extraction code with the historical review. The generated `water-shore-color.png` stores premultiplied retained bank color plus the original bed scaled by `(1 − coverage) × (1 − ground weight)`. Where weight is zero, RGB comes directly from the original animated atlas. The independent `water-shore-weight.png` stores weight. Both preserve the original index order, 47 tile cores of 128 × 128, and two texels of padding on all sides in a 1056 × 792 atlas. The original coverage alpha matches across the entire padded image. Both imports are lossless without mipmaps and disable alpha-border correction. The shader linearly samples the weight and ground.

The shader adds `ground RGB × ground weight` to the retained color, then applies the existing coverage-driven water effects. Refraction reconstructs the shifted sample from both atlases at the same offset. Ground uses the full unrotated tile coordinates, and fully replaced ground receives no water effect. Grass and snow use the shared plain ground textures. To add approved sand later, register its production base in the palette, extend the lookup weights and shader/CPU palette sampling, and repeat boundary checks. Topology, extraction and atlas generation stay the same. [Resolution and override precedence](VisualArchitecture.md#connected-water)

The shader-free path retains the original static water tint and caches one composite per distinct topology and ground-weight combination in each visited layout. The CPU visits 16,384 texels per unique composite. Changing family or transition width rebuilds that layout's cached set on demand. Each unique tile is 48 KiB of RGB pixel data before driver overhead. The first fallback also retains about 6.47 MiB of decoded source bytes for compositing, including the original static atlas pixels. Missing modular assets fall back to the original artwork, and missing static art falls back to a plain water color. A scratch copy with the ground mask removed verified both the original animated and original static paths.

In a desktop debug build, press **F12** and expand **Shoreline**. It defaults to enabled, Automatic, Artwork, and a 23% corner blend. Toggle **Environment-independent ground** to compare with the original baked grass. **Ground replacement mask** shows the extracted area in grayscale. **Water coverage mask** shows the original coverage in blue and cyan. **Ground family** shows grass in green, snow in violet and blends at local transitions. The section reset and global reset restore the same defaults. Settings apply immediately and stay in the current play session as you switch maps. The Debug Menu stays unavailable in release builds, on mobile, and while benchmarking.

Frostwater Basins is the winter presentation of Twin Basins (`twin-basins`, 10 × 10, visual seed `103`). Its 20 water squares, eight starting positions and canonical map hash match Twin Basins. Only its visual sidecar changed. Its rivers and lake stay open where they meet the map edge, and the banks next to land still resolve to snow. Both bridge orientations appear in the separate native review fixtures.

| Native Windows review | What to inspect |
| --- | --- |
| [Original and modular grass banks](assets/shoreline-rendering/grass-before-after.jpg) | Matched scale and phase-zero shots of Great Divide, Blockhouse, River Bend and Island Keep. |
| [Mixed and snowy shorelines](assets/shoreline-rendering/mixed-and-snow.jpg) | Straight river, bend, lake reflection, inner and outer corners, four-tile junction, snowy board boundary and both bridge axes. |
| [Still shader and CPU fallback](assets/shoreline-rendering/static-fallback.jpg) | Matching grass, mixed and snow ground families under both render paths. The fallback uses the original baked tint. |
| [Shoreline controls and overrides](assets/shoreline-rendering/shoreline-controls.jpg) | F12 defaults, separate diagnostic masks, automatic family colors, a forced palette and an authored tile override. |
| [Frostwater Basins draft](assets/shoreline-rendering/frostwater-draft-landscape.jpg), [landscape play](assets/shoreline-rendering/frostwater-play-landscape.jpg), [portrait play](assets/shoreline-rendering/frostwater-play-portrait.jpg), [New Match schematic](assets/shoreline-rendering/frostwater-picker.jpg) | The real catalog map with unchanged starts and accessibility, including the snowy forests, mountains and water beside pieces. |
| [Large snowy shoreline](assets/shoreline-rendering/snow-boundary-large.jpg), [ordinary grass bridge axes](assets/shoreline-rendering/grass-bridges.jpg) | Closer inspection of the accepted bank edge and both crossing orientations in grass. |

The production generator verifies all 256 topology neighborhoods, complete alpha preservation, padding, full-tile ground alignment with all four grass and both snow bases, and 1,024 four-tile junction samples per ground texture. The C# suite verifies the 6,561 wet/grass/snow arrangements around a central water tile with discrete edge samples and shared corner values. Dedicated cases cover bridges, board limits, tile and map override precedence, legacy descriptors, invalid overrides, and damaged ground. Native tests cover dry-to-wet reuse, grass-to-snow map switching, both reset paths, reflection presence, still/fallback modes, and stable bank pixels next to animated water. [Windows performance](RenderingBenchmarks.md#modular-shoreline-comparisons)

The SHA-256 of the padded coverage bytes is `62268e3ce200f4cfea235b23853f507d0e9f3aaff987d24883d15edfa6dafaee` in both color atlases. The SHA-256 of the ground-weight bytes is `238bb0a1ab371551495457122b6765141f780f5df1677d68a7276d100cdb2115` in both the approved experiment and production. All 546 automated tests and the native Windows regressions passed. The Windows x64 debug export launched on the native renderer. The ARM64 Android debug export retained `com.castrumtactics.prototype` and the previous signing certificate. Signature Scheme v2, 16 KiB ZIP alignment and 16 KiB ELF load-segment alignment passed. Android device playtesting remains pending.

## 10C.1h · Snow terrain and winter battlefields

The winter artwork awaits owner visual acceptance. The approved originals were read from the owner’s asset collection and remain unchanged. The game uses the following lossless, non-mipmapped imports.

| Approved source | Original dimensions | SHA-256 | Production dimensions |
| --- | --- | --- | --- |
| `snow_base_01.png` | 1254 × 1254 | `fa2239e7e28ae8df0002df9eb6f7664c3246627a6815fa96221f3806c33e1719` | 128 × 128 |
| `snow_base_02.png` | 1254 × 1254 | `f8fe6f7b176f9d4f1c1e2496362b583831a5b0980ff40de595923cd9ddb06b51` | 128 × 128 |
| `accent_snow_pebbles.png` | 1536 × 1024 | `62d0936e3e0a0db35014fed5138ec6493480f5e5b9a5eccf48b048bb253f1e9d` | 128 × 79 |
| `accent_dry_grass.png` | 1536 × 1024 | `0567ab358766358cb1c7cb5c3594370ef4cec8e84a20627279221da0ef5f2ad0` | 126 × 128 |
| `accent_ice.png` | 1254 × 1254 | `8f47f2194c63a5c6c7495feca0e5b356f929ebf185dfdb9609eb773155c5b60c` | 128 × 85 |
| `accent_snow_branch.png` | 1254 × 1254 | `1c6d436934de47103b3fd96a4e4415bbaea60aac310f5441b6c8d599d1900840` | 128 × 66 |
| `mountain_snow_01.png` | 1254 × 1254 | `f0b9587472833bdfc5e245ce6ac5160e05e333cf6e86f0f8cc95ea86447fe16c` | 128 × 128 |
| `tree_snow_01.png` | 1254 × 1254 | `09b0e3c4844fa6418e1a46a849d661290e6c18ccf08772a878273d7d7b370b` | 126 × 128 |

The processing script downsamples all inputs with Lanczos. Ground tile edges converge to one horizontal and one vertical profile over a six-texel cosine blend derived from the grass workflow. It verifies every ordered join and the identical four-corner value, with byte equality outside the blend against the resized source. The mound shapes remain in the unaltered interior. The mountain keeps the full square. The tree and accents trim transparent margins after clearing alpha below 8, then discard resampled alpha below 4.

```sh
python scripts/art/build-snow.py "$APPROVED_ASSETS" --check
```

Unaccented snow selects plain and mounds at equal weights. At defaults, the accent probabilities are 70% none, 10% pebbles, 10% dry grass, 5% frozen puddle and 5% twig. Accents select plain snow and have nominal widths of 38%, 30%, 48% and 45% respectively with deterministic 65–100% scaling. Independent channels displace each axis up to 20% from center before clamping to the tile and select optional horizontal mirroring. Health 2, 1 and 0 use the existing three grass damage images and suppress snow and accents. Sand can adopt this convention later. Bridges keep their existing deck damage rendering while dedicated bridge artwork is developed.

| Canonical map | In-game name | Visual seed | Size | Playable / inaccessible | Draft starts |
| --- | --- | ---: | --- | ---: | ---: |
| Crag Cross (`crag-cross`) | Frostcrag Cross | 27 | 5 × 7 | 27 / 8 | 3 |
| Pale Flintmoor (`pale-flintmoor`) | Winter Flintmoor | 71 | 12 × 12 | 128 / 16 | 12 |

Both maps use visual sidecars. Their mechanical files, orientations, ground health defaults and starts are identical to `main`. The map list, its filter and caption, and the match title use the in-game names. The schematic picker draws a pale cap on the existing tree symbol over the snow tile background. It resolves metadata without production visuals.

Both seeds produce all four accent types at startup. Frostcrag Cross has 8 unaccented plain and 10 mound tiles, with 1 pebble, 5 dry grass, 2 puddle and 1 twig decorations. Winter Flintmoor has 42 unaccented plain and 44 mound tiles, with 11 pebble, 16 dry grass, 7 puddle and 8 twig decorations.

Open **F12 → Snow terrain** in a desktop debug build. The snow accent and mound toggles start enabled. Mound and accent chances start at 50% and 30%. Individual accent weights start at 10 / 10 / 5 / 5. Chance and weight controls allow 0–100. Accent size starts at 100% (50–150%) and position variation at 20% (0–50%). Horizontal accent mirroring starts enabled. Section reset restores these values independently. The existing **Forests** controls apply to both tree families. A shared atlas supplies the base and 50% foreground foliage meshes, and the reflection atlas uses the original isolated tree artwork, with capacity for 21 of 32 slots.

The winter branch also includes the revised regular mountain artwork for both `plain` and `ridge` tiles, including Great Divide. The mixed-mountain capture, performance results and platform exports below predate that update. [Regular mountain source and processing](ArtDirection.md#4-production-asset-requirements)

| Native Windows captures | Coverage |
| --- | --- |
| [Snow ground and damage](assets/10c1h/snow-ground.png) | Repeated plain and mounds, mixed joins, all four accents, a seeded field and shared damage under pieces. |
| [Forests and mountains](assets/10c1h/snow-forests-and-mountains.png) | Isolated and grouped terrain, mixed forest depth, foreground silhouettes and both primary tree reflections. |
| [Frostcrag Cross](assets/10c1h/frostcrag-cross.png) · [Winter Flintmoor](assets/10c1h/winter-flintmoor.png) | Draft, gameplay, territory, wear and schematic previews in landscape and portrait. |
| [Snow terrain Debug Menu](assets/10c1h/snow-debug-menu.png) | Session-local controls and reset. |

The warnings-as-errors Debug and ExportRelease game builds and the Release benchmark build passed. The automated suites passed 175 Domain, 230 presentation and 131 AI cases. Native Windows snow, forest, water, foam, reflection and schematic picker reviews passed, along with the headless local and seeded CPU match regressions. The rendering review checks the snowy tree atlas coordinates in the knight, castle and grave overlap batches, both tree sizes in the reflection lookup and independent snow reset behavior. DocFX, formatting and all 96 protected archive checks passed.

Clean Windows x64 and Android ARM64 debug exports were built from `fccc05eeb8a714239236b687025048e6fb431d98`. The Windows build launched Winter Flintmoor on the native Compatibility renderer. The APK retains `com.castrumtactics.prototype` and the previous signing certificate, passes Signature Scheme v2 and 16 KiB ZIP alignment, and contains all eight winter texture imports. The Godot editor reported its known Android settings shutdown diagnostic after completing the exports. Physical Android visual review and performance remain pending. [Winter rendering measurements](RenderingBenchmarks.md#winter-terrain-comparisons)

## 10C.1f · Connected forest artwork

The updated approved source is `tree_base_01.png`, 1254 × 1254 RGBA, with SHA-256 `f64f7df2f07b04db495cdf0f88bc2cdd01a39179ae834ab09ac134d69253f7ab`. The processor trims transparent margins after clearing source alpha below 8 and uses aspect-ratio-preserving Lanczos reduction to 128 × 126. It clears resampled alpha below 4. The production texture uses lossless import and linear sampling with mipmaps disabled. [Source and crop](assets/10c1f/tree-source.png)

```sh
python scripts/art/build-tree.py "$APPROVED_TREE_PNG"
python scripts/art/build-tree.py "$APPROVED_TREE_PNG" --check
```

The renderer adds one center tree per forest tile and tests both corners along each shared cardinal edge. Each of the other two squares at a corner must be playable terrain or forest. Water, other impassable terrain and the board perimeter block that side. In playable surroundings, expected primary / connector counts are 1 / 0 for an isolated tile, 2 / 2 for either cardinal pair, 2 / 0 for the diagonal pair, 3 / 4 for a straight line, 3 / 3 for an L, 4 / 5 for 2 × 2 and 9 / 12 for 3 × 3. At zero offset each eligible pair yields one midpoint. At 0.25 or 0.375, the eight eligible candidates in 2 × 2 are distinct. Global trunk-contact ordering includes both placement types. [Placement geometry](VisualArchitecture.md#connected-forests)

| Forest control | Default | Range or behavior |
| --- | --- | --- |
| Forest artwork | On | Off shows the legacy preview artwork |
| Connecting trees | On | Off leaves only the primary tree on each tile |
| Primary size | 95% | 50–150% of a tile |
| Connector size | 95% | 25–150% of a tile |
| Connector offset | 0.50 | 0–0.50 tiles in steps of 0.025 |
| Size variation | 0% | 0–25% per stable placement |
| Horizontal mirroring | Off | Stable mirror choice with an anchored trunk |
| Placement markers | Off | White for primary, amber for connector |
| Forest tile boundaries | Off | Highlight the forest tile footprint |

In a desktop debug build, select Demonstration or Great Divide and press **F12**. Open **Forests** and toggle the markers or connectors. Each section resets independently, and **Reset all to defaults** restores the shipped tuning across all four sections. The wet-scene comparison shows primary trees reflecting with their actual size and orientation. Foreground connectors blend at 50% opacity where they cover the visible pixels of a knight, castle or grave. Indicators stay above the trees, and the board frame clips any exterior overhang. The forest artwork awaits owner visual acceptance. [Debug Menu architecture](VisualArchitecture.md#debug-menu)

[Canonical placement patterns and markers](assets/10c1f/forest-placements.png) · [Size, offset and connector comparisons](assets/10c1f/forest-tuning.png) · [Board rim, reflections and gameplay readability](assets/10c1f/forest-context.png) · [Debug Menu section states](assets/10c1f/debug-menu.png)

The native forest regression checks the eight placement counts, dry-map F12 access, independent collapsible sections, session state across map changes and close/reopen, and both types of reset. It checks the source texture dimensions, primary-only reflection count, mirrored orientation and adjusted reflection footprint on a wet fixture. The review covers the real Demonstration and Great Divide sidecars. The native water regression switches from Great Divide to Open Meadow and back in both gameplay and the map picker. It verifies that the water layer becomes visible again and retains its cached depth texture. [Forest performance procedure](RenderingBenchmarks.md#connected-forest-comparisons)

For the initial forest revision, Debug and Release builds passed with warnings treated as errors. All 495 automated tests, DocFX links, formatting and 96 protected archive checks passed. The Windows x64 debug export launched on the native Compatibility renderer. The signed Android ARM64 debug export retained the standard package ID and previous signing certificate and passed Signature Scheme v2 and 16 KiB ZIP alignment. The updated art and connector rule were checked in the native Windows forest review. Its shoreline fixture has seven primary trees and five eligible connectors. Physical Android testing remains pending. [Android playtesting](PlatformVerification.md#android-export)

## 10C.1g · Animated shoreline foam

The thin foam strip follows the half-coverage contour of the existing lapping mask. The shader converts the signed alpha difference to tile distance using the local mask gradient. Two shared battlefield-space waves vary brightness, and a third gently varies thickness. The soft cyan fringe is composited under the white core, above the existing surface and mirrored artwork. The water mask covers the land-facing edge. The existing rim and water math remain available when foam is disabled. [Visual architecture](VisualArchitecture.md#connected-water)

| Shader parameter | Default |
| --- | --- |
| `shore_foam_enabled` | true |
| `shore_foam_strength` | 0.75 |
| `shore_foam_width` | 2 texels in a 128-texel tile |
| `shore_foam_core` / `shore_foam_fringe` | `#F8FFFC` / `#D5F8F9` |
| `shore_foam_fringe_width` / `shore_foam_fringe_opacity` | 2.7 × width / 0.16 × opacity |
| `shore_foam_thickness_variation` | 0.33 |
| `shore_foam_brightness_variation` / `shore_foam_speed` | 1.0 / 1.0 |

Press **F12** on a wet battlefield in a desktop debug build and scroll to **Shoreline foam**. **Foam thickness** ranges from 0.5 to 6 texels in steps of 0.5. **Foam strength** ranges from 0 to 1 in steps of 0.05. **Reset to defaults** restores the settings above. Reduced motion holds the shape and variation stationary. The baked fallback displays still water without foam. The integrated effect awaits owner visual acceptance. [Performance procedure](RenderingBenchmarks.md#shoreline-foam-comparisons)

The native review compares the disabled effect, uniform core, varied core and finished fringe on Blockhouse. Pixel checks cover banks on either side of tile joins, an interior grid edge, open water, dry grass, Island Keep's inner and outer corners, and an exposed river bank and covered bridge deck on Great Divide. With foam disabled, the still-water capture matched the pre-foam shader pixel for pixel. Run `Tests/Presentation/WaterFoamReview.gd` under the native renderer to repeat the review.

[Foam profile](assets/10c1g/foam-profile-review.png) · [Width and strength comparisons](assets/10c1g/foam-tuning-review.png) · [Landscape maps and foam over reflections](assets/10c1g/foam-layout-review.png) · [Portrait layouts](assets/10c1g/foam-portrait-review.png) · [Island Keep motion](assets/10c1g/foam-island-keep-motion.gif) · [Great Divide bridge motion](assets/10c1g/foam-great-divide-motion.gif)

All 473 automated tests passed, along with the existing Godot presentation regressions and the native reflection and foam reviews. The clean Windows x64 export uses the native Compatibility renderer. The clean Android ARM64 APK contains the exact shader and retains package ID `com.castrumtactics.prototype`, the existing signing certificate, Signature Scheme v2 and 16 KiB alignment. Physical Android foam appearance, performance and battery use remain pending. [Android playtesting procedure](PlatformVerification.md#android-export)

## 10C.1g · Water surface reflections

Reflections are implemented and await owner visual acceptance. They use the accepted water shader and the exact artwork and color inputs for knights, singleton castles, connected castle variants, graves and rock foregrounds. Each water tile reflects only the source immediately north. At the default scale the reflection uses the same footprint as its source, flipped vertically within the receiving tile. The source's bottom margin becomes the reflection's top margin. A shared atlas supplies the production artwork and masks. The water pass clips reflections using the animated shore coverage and draws surface highlights over them. [Visual architecture](VisualArchitecture.md#connected-water)

| Parameter | Default | Effect |
| --- | --- | --- |
| `object_reflections_enabled` | true | Reflect eligible north-neighbor artwork |
| `object_reflection_strength` | 0.80 | Maximum opacity before silhouette, fade and coverage |
| `object_reflection_scale` | 1.00 | Vertical scale, with 0.85 and 0.78 available for comparison |
| `object_reflection_fade` | 1.8 | Distance exponent |
| `object_reflection_displacement` | 0.029 | Combined horizontal ripple amplitude as a fraction of a tile |
| `object_reflection_speed` | 1.05 | Shared time multiplier |
| `object_reflection_tint` | 0.31 | Blend toward the local water tint |

Press **F12** on a wet battlefield in a desktop debug build and scroll to **Object reflections**. Set **Reflection ripple** to zero for an exact horizontal alignment and vary **Reflection height** to compare the mirrored proportions. Reduced motion keeps stationary reflections. The artwork toggle removes the reflections alone. Existing water settings apply to both comparisons.

The native review uses a shoreline fixture with both factions, six pieces, all four rock formations and irregular banks, plus a real draft placement on Blockhouse. The fixture also publishes placement, faction change, joined castles, a grave and an empty restart through the ordinary board renderer. Replay the review from the Godot project with `--script Tests/Presentation/WaterReflectionReview.gd`. [Performance procedure](RenderingBenchmarks.md#water-reflection-comparisons)

Original review captures use the initial reflection settings, including a default opacity of 0.50, and the original north-bank offset. [Composition steps](assets/10c1g/reflection-composition.png) · [Opacity and vertical scale comparisons](assets/10c1g/reflection-tuning.png) · [Portrait, landscape and map comparisons](assets/10c1g/reflection-layouts.png) · [Board updates](assets/10c1g/reflection-updates.png) · [Native animation](assets/10c1g/reflection-motion.gif)

The warnings-as-errors solution, release export and Release benchmark builds passed. All 473 automated tests, both existing Godot presentation regressions, both native water reviews and the Release benchmark replay smoke passed. The native review also exercised the reflection switch, opacity slider and reset through F12. It compared the static water pixels before and after applying and disabling a reflection.

The Windows x64 and Android ARM64 exports use the committed source and clean scene. The Android debug APK contains the exact Compatibility shader and uses package ID `com.castrumtactics.prototype`, the previous milestone's signer, APK Signature Scheme v2 and 16 KiB alignment. For phone playtesting, use the standard debug updater and open Blockhouse or Great Divide. Physical Android shader behavior, performance and battery use remain pending. [Android deployment](PlatformVerification.md#android-export)

## 10C.1g · Connected water

The owner accepted the terrain and water animation after playtesting. Rivers, lakes and ponds use the same approved dry bed and shoreline components. The visible contour follows the artwork with a nominal 15% opaque bank and a narrow feather. Straight one-tile channels leave approximately 70% of the tile between their banks. [Visual architecture](VisualArchitecture.md#connected-water)

### Approved source inventory and preparation

| Original | Dimensions | SHA-256 |
| --- | --- | --- |
| `waterbed_base.png` | 1254 × 1254 | `75addd885a33d903b111894ce4abbbdb3ca02e4e8dbda8164ccf95403377a944` |
| `shore_edge.png` | 812 × 812 | `c150e25b8c1f99c7d1608c4b8e00079bf770106e560850749a1655a1aa701530` |
| `shore_corner_outer_NE.png` | 810 × 810 | `bd3d2f11f1021b2e9d04bff347fdff69657d6ac38f33d29a0ef19bd218474d43` |
| `shore_corner_inner_NE.png` | 1254 × 1254 | `7a1771ac7ed2de3311462d06a176da2602b9327248a42deea5eea1e988f67fc2` |

Resample the bed to 128 × 128 and match the opposite edges with six-texel cosine feathers. Keep the resampled interior pixel-for-pixel. Trim the north strip to its usable 812 × 233 region and resample it to 128 × 27 including its feather. Normalize the northeast bend crop to a 64 × 64 quadrant, extend its short east run with the rotated approved straight strip and feather adjoining segments. Isolate the inner corner as a 24 × 24 insert and align its first four texels to the neighboring edge profiles. Rotation supplies the remaining orientations. Disjoint quadrants and premultiplied-alpha assembly keep the joined contours consistent. The generator checks the full adjoining atlas edge on all 256 neighborhoods. The straight strip's median width at 90% opacity is 19 texels, or 14.8% of a tile. The original files remain with the owner. [Source and corrected components](assets/10c1g/water-source-comparison.png) · [3 × 3 dry bed repeat](assets/10c1g/waterbed-repeat.png) · [All 47 shoreline shapes](assets/10c1g/water-topology.png)

`Assets/Sprites/Board/Water` contains the 1056 × 792 `water-atlas.png` and `water-static.png`. The first packs bed and bank in RGB and the bank coverage in alpha. Two replicated texels separate each 128 × 128 slot from adjacent artwork. The second bakes a still water tint with the same shore geometry. Imports are lossless, with linear filtering and mipmaps disabled. Disable transparent-RGB repair for the shader atlas to preserve the bed stored beneath zero bank alpha. The eight 128 × 128 `bridge-{ew,ns}[-{1,2,3}].png` textures keep the existing decks and damage markings. Extraction trims only the baked background outside the board-facing timber area at pixels 29 through 98 on the narrow axis.

The processor shifts yellow-green grass on the assembled banks toward the hue of the regular grass tiles. A hue, saturation and coverage mask limits the adjustment to the grassy shoreline. The color transform preserves value and saturation, and both atlases use the same adjusted grass.

```sh
python scripts/art/build-water.py "$APPROVED_ASSET_DIRECTORY"
python scripts/art/build-water.py "$APPROVED_ASSET_DIRECTORY" --check
python scripts/art/build-water.py "$APPROVED_ASSET_DIRECTORY" --check --previews
```

The checked production assets were generated with Pillow 10.3.0 and NumPy 1.26.4.

### Shader controls

The active renderer uses a shared board-space phase and a precomputed distance field. The defaults below follow the owner's Blockhouse tuning. Reduced motion and the map preview use a stationary shader with depth and transparency intact. The baked fallback retains the shoreline and visible bed with a fixed tint. The linked captures show the original review settings. [Effects comparison](assets/10c1g/water-review-effects.png) · [Dry bed, still water, depth and fallback](assets/10c1g/water-review-modes.png)

| Parameter | Default | Role |
| --- | --- | --- |
| `shallow_color` / `deep_color` | `#12C2F0` / `#0E3F76` | Shore and interior colors shown as 8-bit RGB |
| `min_opacity` / `max_opacity` / `depth_falloff` | 0.57 / 1.0 / 3.5 | Tint blend and depth curve |
| `ripple_scale` / `ripple_amplitude` / `ripple_speed` | 5.8 / 0.019 / 0.55 | Gentle variation in board units |
| `reflection_intensity` | 0.032 | Moving surface highlights |
| `lapping_amplitude` / `lapping_speed` / `wet_bank_width` | 0.075 / 0.84 / 0.24 | Feathered contour coverage and light rim |
| `refraction_intensity` | 0.014 | Submerged texture offset, tapered at tile boundaries |
| `caustic_intensity` | 0.2 | Shallow submerged light patterns |
| `animation_enabled` / `water_enabled` | true / true | Stationary preference and diagnostic dry-bed switch |

On a wet battlefield in a desktop debug build, press **F12** to open the live water tuning window. Choose a color, drag a slider or enter a numeric value and confirm it to see the board update during the match. Close the window to keep the preview settings for the running game. **Reset to defaults** restores the values above. Set refraction or caustics to zero to disable that effect during tuning. Reduced motion continues to suppress animation, and the tuning window is unavailable during rendering benchmarks.

### In-game review

Coordinates below are zero-based. Only entries in the visual sidecars changed. Tests pin the full mechanical terrain and starts, compare legal moves from identical sessions and exercise unchanged grass and rock choices across descriptor reloads.

| Battlefield | Water cells | Visual selection |
| --- | ---: | --- |
| Great Divide | 12 | Existing river in column 5 and its two east–west crossings. |
| Blockhouse | 12 | Columns 2–5, rows 2–4 form a broad uninterrupted lake. |
| Island Keep | 14 | Outer ring of columns 3–6 and rows 2–6 wraps the island and exercises inner and outer bends. |
| Twin Basins | 20 | Columns 4–5 in rows 0–3 and 6–9 plus the pond in columns 0–1, rows 4–5. The other rocky group remains visible. |
| River Bend | 5 | Existing cluster from (2, 1) through the elbow at (3, 2) to (3, 4). |
| Crownfall Basin | 13 | Existing winding channel across columns 5–7 in rows 3–6, a western pool and the isolated pond at (2, 8). |

The native Compatibility captures cover all six boards at 900 × 650, three boards at 460 × 820, the same geometry in the picker, and optional effects at a fixed viewport. The animations are captured from the running renderer. Sampled pixels on the Great Divide bridge deck and neighboring land stayed identical across both recordings while the channel changed. [River comparisons](assets/10c1g/water-review-rivers.png) · [Basin comparisons](assets/10c1g/water-review-basins.png) · [Portrait layouts](assets/10c1g/water-review-portrait.png) · [Default animation](assets/10c1g/water-motion-default.gif) · [All effects animation](assets/10c1g/water-motion-all-effects.gif)

### Engineering verification

- All 471 automated tests passed, including the normalized shoreline masks, bridge axes, visual depth, and map and visual-seed parity. Both existing Godot presentation regressions passed. The seeded Classic CPU match ended 11–12 after 30 Main turns.
- The native Windows Compatibility smoke drew the shader, stationary water, dry bed and baked fallback. It also confirmed identical map-picker shore selection and independent optical toggles. The Windows debug export completed all nine performance runs on the GTX 1060.
- The Android ARM64 debug export contains the same Compatibility shader and all five new sidecars. The APK verifies with Signature Scheme v2, 16 KiB ZIP alignment, package ID `com.castrumtactics.prototype` and the same signer as the preceding artwork APK. Gradle completed and the Godot console wrapper stalled during shutdown after the APK was written. Physical Android shader and animation checks remain pending.
- Asset regeneration reproduced all ten production PNGs, and all 96 protected historical files passed checksum verification. The canonical map files, gameplay code, CPU code and previously approved production artwork matched the base revision.

On Windows, launch the debug export and choose Great Divide in New Match to inspect the two crossings. Check Island Keep for inner corners and Blockhouse for the depth change toward the center. The signed ARM64 Android debug build uses the same maps, material and package ID. Use the [existing update script](PlatformVerification.md) and repeat those maps in portrait and landscape for owner review. [Water performance procedure](RenderingBenchmarks.md#connected-water-comparisons)

## 10C.1 · Approved grass damage and rock artwork

Grass damage and inaccessible rocks are implemented and await owner in-game acceptance. The asset processor checks all seven approved originals before processing them.

| Source | Pixels | SHA-256 |
| --- | --- | --- |
| `grass_damage_1.png` | 1254 × 1254 | `456e1f54a852c0bb4473dfc2b5b3db3783e57da93fb1286dfaccf13881592569` |
| `grass_damage_2.png` | 1254 × 1254 | `d1b35fb8c60787e924de142b2fcc14d8eaaa481d5ce7c2eba5aa3220806a0917` |
| `grass_damage_3.png` | 1254 × 1254 | `b8ed3ff6ea6b02df6ef43eb69c197e64f8d4a92e8e90310b17845e7c2008fd27` |
| `rock_01.png` | 1536 × 1024 | `a644d8d7c1dd73051de09352047bae4a6ed39e7311cd678dfaec2639096b31c6` |
| `rock_02.png` | 1536 × 1024 | `3387cfdce687bb003fce2b2e1b55a34507e8387e26c63702280e831858d2045a` |
| `rock_03.png` | 1536 × 1024 | `fcbc10d68c152dfd5da93446ed889ded259a19b28bedb3e5bc430f21fad935cb` |
| `rock_04.png` | 1536 × 1024 | `bcd9e185b2c85212c7914c76c7e821eec9a47ffca74599ad8c2938341c5d9396` |

Intact grass uses the seeded healthy base. Health 2, 1 and 0 select the corresponding complete `grass_damage_1.png`, `grass_damage_2.png` and `grass_damage_3.png` tile. Lanczos reduces the opaque art to 128 × 128. Removal of an eight-source-pixel frame on damage 3 keeps the illustration flush to the tile. Independent cosine feathers match opposite borders across five texels for levels 1 and 2, and three texels for level 3. The resized interiors and the skull and bone details remain visible. Each stage tiles against itself. Adjacent stages retain their distinct colors and detail.

The rock originals contain faint disconnected alpha outside the formations. The processor clears alpha below 8 before trimming, then clears alpha below 4 after resampling. The cropped `rock_01-formation.png` through `rock_04-formation.png` textures retain the dark outlines and use a longest side of 128 pixels. The renderer fits the separate foreground inside the grid over the unchanged `grass_base_01.png`. The [isolated review formations](assets/10c1-damage-rocks/isolated/rock_01.png) are centered on 128 × 128 canvases, and the generator compares the preview grass outside each silhouette with the approved texture. Production textures use lossless, linear filtering without mipmaps.

```powershell
python -m pip install Pillow==10.3.0 numpy==1.26.4
$sources = 'D:\Game Projects\Files\Assets'
python scripts/art/build-damage-rocks.py $sources --previews
# Import in Godot before validating new import settings.
python scripts/art/build-damage-rocks.py $sources --check
```

[Damage stages with each occupant](assets/10c1-damage-rocks/damage-stages.png) · [Rock assembly and pebble comparison](assets/10c1-damage-rocks/rock-assemblies.png) · [Presentation rules and legacy mapping](VisualArchitecture.md#deterministic-terrain-variation)

| Native Windows capture | Review coverage |
| --- | --- |
| [Twelve Towers portrait draft](assets/10c1-damage-rocks/twelve-towers-portrait.png) | A 360 × 640 layout with 20 seeded rock formations and much smaller decorative pebbles. |
| [Twelve Towers landscape Main](assets/10c1-damage-rocks/twelve-towers-landscape.png) | Existing Main indicators above the rock and grass textures at full board size. |
| [Open Meadow portrait](assets/10c1-damage-rocks/open-meadow-portrait.png) | Damage beneath a knight and graves after live Knight Support turns. |
| [Demonstration landscape](assets/10c1-damage-rocks/demonstration-collision.png) | A live Classic collision on mixed terrain with a singleton castle, knights and graves. |
| [Extreme damage fixture](assets/10c1-damage-rocks/extreme-damage-native.png) | All three stages in the native renderer, with knights, graves, connected castles and pips. This is synthetic stress coverage. |

Use Twelve Towers on Windows or Android to review terrain scale and rock consistency across the map picker, draft and Main. Play Open Meadow for Knight Support wear and Demonstration for mixed terrain. Restart a match to compare the original healthy tiles. On Android use the standard signed package and the existing [in-place installer](PlatformVerification.md#android-export). Check both orientations and the distinction between decorative pebbles and inaccessible rocks at gameplay scale.

### Damage and rock rendering measurements

These measurements predate the follow-up fit-to-grid change. The tested artwork revision used fixed pre-composed rock tiles. The current renderer draws the grass and transparent formation separately to adapt to the available tile area.

The integrated baseline `154e46f9e443d02c16e00255fa36bd3a05d95658` and artwork revision `e2de920d950ad27e143b5140d24e8b566d5cae88` ran as Windows x64 debug exports on an NVIDIA GTX 1060 3 GB using Godot 4.7.2 .NET and OpenGL Compatibility. Both used a 900 × 650 window, a reported render texture of 1465 × 1057, and normal V-Sync at 59.973 Hz. Version 2 cases ran at seed 42 with two seconds of warm-up and four seconds of measurement. CPU search diagnostics and viewport timing were off. Every paired start and end board digest matched. A temporary benchmark-only map override outside the tracked files repeated the stationary Large case on Twelve Towers with 20 ordinary rocks. The screenshot hook ran separately from measurement. An interrupted rock run was excluded after a window resize.

Values show baseline → candidate. Objects and draw calls are frame medians. Nodes and texture memory are medians of sampled engine counters. Allocated MB is managed process allocation during the sample, including instrumentation overhead.

| Scenario | Nodes | Objects | Draw calls | Texture MiB | Allocated MB | Sprite sync median ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Small | 188 → 188 | 241 → 241 | 69 → 69 | 6.46 → 6.53 | 0.13 → 0.12 | — |
| Scripted turns | 199 → 199 | 267 → 267 | 83 → 83 | 6.64 → 6.70 | 0.30 → 0.28 | 0.332 → 0.315 |
| Monster | 204 → 204 | 455 → 455 | 209 → 211 | 7.03 → 7.10 | 11.87 → 12.26 | 0.344 → 0.318 |
| Large | 189 → 189 | 404 → 404 | 197 → 197 | 7.03 → 7.10 | 0.09 → 0.10 | — |
| Castle clusters | 247 → 247 | 602 → 602 | 282 → 282 | 7.93 → 7.99 | 0.10 → 0.09 | — |
| Reachable damage | 268 → 268 | 633 → 631 | 328 → 329 | 8.10 → 8.28 | 0.09 → 0.08 | — |
| Extreme damage | 267 → 267 | 1223 → 1191 | 917 → 907 | 8.10 → 8.28 | 0.07 → 0.10 | — |
| Twelve Towers | 195 → 195 | 430 → 430 | 181 → 189 | 5.83 → 5.99 | 0.12 → 0.12 | — |

| Scenario | Average FPS | Median ms | P95 ms | P99 ms | Intervals >33.33 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Small | 60.29 → 60.38 | 16.67 → 16.68 | 16.82 → 16.89 | 16.87 → 16.96 | 0 → 0 |
| Scripted turns | 59.97 → 59.97 | 16.67 → 16.68 | 17.05 → 17.05 | 18.77 → 18.51 | 1 → 0 |
| Monster | 59.97 → 60.03 | 16.68 → 16.67 | 17.18 → 17.25 | 17.83 → 17.64 | 0 → 0 |
| Large | 59.97 → 59.98 | 16.69 → 16.67 | 16.82 → 16.84 | 16.88 → 16.91 | 0 → 0 |
| Castle clusters | 59.97 → 59.97 | 16.67 → 16.67 | 16.81 → 16.90 | 16.91 → 16.98 | 0 → 0 |
| Reachable damage | 59.97 → 59.97 | 16.68 → 16.67 | 16.84 → 16.89 | 16.92 → 16.95 | 0 → 0 |
| Extreme damage | 59.97 → 59.97 | 16.67 → 16.67 | 16.90 → 16.91 | 17.08 → 17.04 | 0 → 0 |
| Twelve Towers | 58.72 → 59.97 | 16.67 → 16.68 | 17.12 → 16.92 | 19.21 → 17.00 | 1 → 0 |

The rock-heavy case added eight median draw calls with unchanged nodes and objects. Extreme damage reduced median draw calls by ten and objects by 32. Texture estimates increased by up to 0.18 MiB. Frame pacing stayed near 60 FPS on this hardware. The initial rock baseline included one 126 ms interval. In a paired repeat, both builds recorded 59.97 FPS with zero intervals above 33.33 ms, P95 of 16.82 → 16.88 ms, and the same 181 → 189 median draw counts. These short V-Sync-limited samples leave uncapped headroom and physical Android performance pending. Raw runs and export logs are retained locally in the ignored `exports/10c1-damage-rocks/` directory. [Benchmark procedure](RenderingBenchmarks.md)

The warnings-as-errors solution build, Windows ExportRelease, Release Benchmarks and Android managed build passed. All 463 automated tests, both Godot presentation regressions, the native capture walkthrough and archive checks passed. The Windows export ran the benchmark on the native renderer. The ARM64 Android debug export passed APK signature, 16 KiB alignment and standard package identity checks. Physical Android play remains pending.

## 10C.1e.1 · Approved grass artwork

Grass variation is implemented and awaits owner in-game acceptance. Sand, snow and the final ground damage art remain future work. The generator verifies the approved source bytes before reading the artwork.

| Approved source | Source pixels | SHA-256 | Production texture |
| --- | --- | --- | --- |
| `grass_base_01.png` | 1254 × 1254 | `b39ccb4246f771151ecd89641c35af4c790b092b6138dd8593047cd848d97a1b` | `grass_base_01.png`, 128 × 128 |
| `grass_base_02.png` | 1254 × 1254 | `351ae89a1c441fab04c5f301fa724446bf558a815912eb6ffaf11e834d94972a` | `grass_base_02.png`, 128 × 128 |
| `grass_base_03.png` | 1254 × 1254 | `df4e16a2fc2e33813562d7cffa01023194786f5408b5f5340bf4ffbc9064f1f3` | `grass_base_03.png`, 128 × 128 |
| `grass_base_04.png` | 1254 × 1254 | `b033b628606cc8279d1588ce17ce4ee1b271cfbc37795e6d43dcc5510dc7f0b3` | `grass_base_04.png`, 128 × 128 |
| `accent_flowers.png` | 447 × 329 | `cabf9b7133e8de75d360a19294b22a619f30b57cfdc0c7af243ac6f3347c9b65` | `grass-accent-flowers.png`, 128 × 91 |
| `accent_pebbles.png` | 358 × 271 | `a6884dcb7d74468aacca99acafc27a61d49e621e31063b76de755211dcbd20c0` | `grass-accent-pebbles.png`, 128 × 94 |

The bases use Lanczos downsampling. The generator averages opposite borders across the four variants and reconciles the corner pixels. It fades each edge’s color correction into its own texture over six texels with a cosine taper. It compares every ordered pair in both axes and confirms that each resized interior remains pixel-identical. For the isolated accents, it crops fully transparent margins, preserves the aspect ratio up to pixel rounding and retains soft alpha. Production imports use lossless compression, linear filtering and no mipmaps.

```powershell
python -m pip install Pillow==10.3.0 numpy==1.26.4
$sources = 'D:\Game Projects\Files\Assets'
python scripts/art/build-grass.py $sources --previews Documentation/assets/10c1e1
# Import in Godot before checking new texture import settings.
python scripts/art/build-grass.py $sources --check
```

The [mixed-seam sheet](assets/10c1e1/grass-assets.png) shows all four bases and both accents at their scale limits with different offsets and mirroring. The [seed comparison](assets/10c1e1/grass-seeds.png) shows a 12 × 10 field at two seeds. The two renders at seed 0 match pixel for pixel. They contain 89 bare, 20 flower and 11 pebble tiles. Seed 29 contains 96 bare, 17 flower and 7 pebble tiles. [Selection and map compatibility](VisualArchitecture.md#deterministic-terrain-variation)

| Native Windows capture | Review coverage |
| --- | --- |
| [Demonstration draft](assets/10c1e1/mixed-draft.png) | Mixed grass, sand and inaccessible terrain. Check the authored flower at A1, tuft at B1 and contrast with the gold draft shields. |
| [Demonstration Main](assets/10c1e1/mixed-main.png) | Landscape play with knights, standalone castles, graves and tinted damage beneath collision sites. |
| [Open Meadow portrait](assets/10c1e1/small-portrait.png) and [Open Meadow landscape](assets/10c1e1/connected-castles.png) | A 6 × 5 grass-heavy map with Knight Support pieces. Full-tile castles cover their underlying terrain. |
| [Twelve Towers portrait draft](assets/10c1e1/large-portrait.png) | A 12 × 12 board at 360 × 640. The decorative pebbles are visibly smaller than the inaccessible rock tiles. |

For Windows playtesting, choose Open Meadow and Twelve Towers in New Match. Use Demonstration for mixed terrain and the [Classic walkthrough](PlatformVerification.md#windows-and-android-walkthrough) for damage. On Android export the standard signed APK and update with the [repository installer](PlatformVerification.md#android-export). Review both orientations, restart the same map, and check that accents and base choices stay put when pieces and damage change.

### Grass rendering measurements

Windows x64 debug exports of baseline `c0452d28042c606448f160c31d0dcd0c360e5902` and candidate `56f5de4c4ef354bfc343022ffe9dcf1be723e8e9` both completed the version 2 Quick cases and three additional grass-heavy cases. Both ran on the native GTX 1060 3 GB with Godot 4.7.2 .NET, OpenGL Compatibility, a 900 × 650 window, a reported render texture of 1465 × 1057 and V-Sync at 59.973 Hz. Each case warmed up for two seconds and measured four seconds once at seed 42. Detailed CPU search and viewport timings were off. All start and end board digests matched between builds.

Cells show baseline → candidate. Scene nodes and texture memory are medians of the sampled counters. Objects and draw calls are frame medians. Allocated MB is cumulative process-managed allocation over the measured interval, including benchmark overhead.

| Case | Nodes | Objects | Draw calls | Texture MiB | Allocated MB | Sprite sync median ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Small | 188 → 188 | 234 → 241 | 51 → 69 | 6.43 → 6.46 | 0.21 → 0.20 | — |
| Scripted turns | 199 → 199 | 260 → 267 | 67 → 83 | 6.60 → 6.64 | 0.29 → 0.30 | 0.341 → 0.300 |
| Monster | 204 → 204 | 415 → 455 | 94 → 209 | 7.00 → 7.03 | 11.74 → 11.75 | 0.363 → 0.293 |
| Large | 189 → 189 | 364 → 404 | 71 → 197 | 7.00 → 7.03 | 0.16 → 0.17 | — |
| Castle clusters | 247 → 247 | 570 → 602 | 176 → 282 | 7.89 → 7.93 | 0.17 → 0.18 | — |
| Extreme damage | 267 → 267 | 1191 → 1223 | 907 → 917 | 8.06 → 7.93 | 0.17 → 0.35 | — |

| Case | Average FPS | Median ms | P95 ms | P99 ms | Intervals >33.33 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Small | 59.97 → 60.31 | 16.67 → 16.67 | 16.87 → 16.83 | 16.98 → 16.93 | 0 → 0 |
| Scripted turns | 59.97 → 59.97 | 16.68 → 16.66 | 17.22 → 17.01 | 18.95 → 18.27 | 0 → 1 |
| Monster | 59.97 → 59.97 | 16.67 → 16.69 | 17.30 → 17.32 | 17.80 → 17.56 | 0 → 0 |
| Large | 59.97 → 59.97 | 16.68 → 16.67 | 16.95 → 16.85 | 17.36 → 16.97 | 0 → 0 |
| Castle clusters | 59.97 → 59.97 | 16.68 → 16.68 | 16.90 → 16.88 | 17.14 → 16.95 | 0 → 0 |
| Extreme damage | 59.97 → 59.97 | 16.69 → 16.67 | 16.95 → 16.90 | 17.10 → 16.97 | 0 → 0 |

The large case added 126 median draw calls. The scene node counts stayed level, and engine texture estimates moved by at most 0.13 MiB. Frame pacing stayed near 60 FPS in these short samples, with one candidate interval above 33.33 ms. The tests did not isolate the costs of extra accent draws from the effect of changing base textures. Uncapped headroom and physical Android performance remain unmeasured. Raw results and package logs are in the local ignored `exports/10c1e1/` directory. Follow the [benchmark procedure](RenderingBenchmarks.md) to repeat with the same settings.

The warnings-as-errors solution build, ExportRelease and Release Benchmarks builds, all 458 automated tests and both Godot presentation regressions passed. The Windows export launched on the native renderer. The Android ARM64 debug export passed signature, 16 KiB alignment and `com.castrumtactics.prototype` package checks. Physical Android play and owner in-game acceptance remain pending.

## 10C.1a–10C.1d · Approved game piece artwork

The knight, singleton castle, connected castles and gravestone are implemented and await owner in-game acceptance. The integrated baseline is `0f0ca87`. The approved high-resolution originals remain in the owner’s external `D:\Game Projects\Files\Assets` directory. All ten files sit directly in that directory.

| Source | Dimensions | SHA-256 |
| --- | --- | --- |
| `knight_original.png` | 1254 × 1254 | `bfdc428fa31b422f8b9c9ef0d8a19dd5b35dab58871b78db05c54944b69899bc` |
| `knight_base.png` | 1254 × 1254 | `0cb86e1ad6b8f0ff40e783d455d68d24e51ffa1558ba0c7b5291ddaac2d1db46` |
| `knight_mask.png` | 1254 × 1254 | `e114e180fa5cfa9a47600aed7071790cc53bf44effb3a237ae71b951e504d7b5` |
| `castle_asset_sheet.png` | 1312 × 1199 | `2090ce173f0922dc9b52a4080ceac6170f42dbbad9050a5fb587805aeb090b14` |
| `wall_ew_original.png` | 1254 × 1254 | `7613e39bff018f852115c96979efe77475e33d05a606c18fd19ba92718fa7b90` |
| `wall_gate_original.png` | 1254 × 1254 | `f7cd5560c196fbcf284c08534d647d36d659d01277b48469daa2773904c37518` |
| `wall_rampart_block.png` | 313 × 313 | `0f0293b360ec8e565285822c2a821665080054f1155c8470614aa8384c934500` |
| `wall_floor.png` | 1254 × 1254 | `0cfd77a67687983ec8a975677d47c85acaedf08481c610d798ab3e223ef4fb43` |
| `wall_crystal_original.png` | 1254 × 1254 | `22d1e42192af7e06d93d1a58509e2c847f8916e92c8b104341223e2a24fe23ec` |
| `grave.png` | 1254 × 1254 | `9323113ec280cfbee2f374d8b559b85f093d5d8b74208200d1f60dc9d0a6f847` |

### Isolation and faction tint

At an alpha threshold of 32, the knight master, neutral reference and mask reference respectively have bounds `(190, 17, 1069, 1178)`, `(186, 16, 1070, 1180)` and `(188, 17, 1066, 1179)`. The silhouette and color variants differ, so the new knight pair comes from the full-color master. The singleton comes from sheet bounds `(380, 0, 925, 530)` around the full-color castle. Crop bounds exclude the right and bottom coordinates. The illustrated neutral and mask variants on the sheet serve as references.

Isolation clears alpha below 8 and crops to the surviving silhouette before sizing. Lanczos resamples base and mask to the same size and offset. The knight, singleton and grave fit within 100, 98 and 96 px respectively on 104 × 104 canvases. The grave retains the entire headstone and dirt silhouette. Neutralization uses red dominance and hue with soft thresholds, plus region limits around the castle entrance. It lifts tintable midtones for the multiplicative shader and preserves source colors outside the mask. The shared façade mask covers fabric and the foundation strip. The gold lion, gold edging, armor, wood and masonry keep their original colors. All active imports remain lossless, linear-sampled and without mipmaps.

### Connected castle assembly

The application defaults to the standalone castle artwork. To review the connected variants below, press **F12** in a desktop debug build and enable **Castles → Connected castle artwork**. The listed assembly captures show the connected configuration.

`CastleTopology` uses north, east, south and west bits 1, 2, 4 and 8. The output names use the mask of a representative base, with separate shared tint IDs. The following entries resolve to `wall-<base>_base.png` and `wall-<tint>_mask.png` under `Assets/Sprites/Board`. Mask zero uses the 104 × 104 `castle_base.png` and `castle_mask.png` pair.

| Artwork mask | Base | Tint | Ramparts |
| --- | --- | --- | --- |
| N (1) | 1, gated, both ends finished | 1 | Façade row |
| E (2), NE (3) | 2, gated, left end finished | 2 | Façade row |
| W (8), NW (9) | 8, gated, right end finished | 8 | Façade row |
| EW (10), NEW (11) | 10, uninterrupted | 10 | Façade row |
| S (4) | 4 | 15 | N, E, W · 10 blocks |
| NS (5) | 5 | 15 | E, W · 8 blocks |
| ES (6) | 6 | 15 | N, W · 7 blocks |
| NES (7) | 7 | 15 | W · 4 blocks |
| SW (12) | 12 | 15 | N, E · 7 blocks |
| NSW (13) | 13 | 15 | E · 4 blocks |
| ESW (14) | 14 | 15 | N · 4 blocks |
| NESW (15) | 15 | 15 | Open interior · 0 blocks |

Roofs evaluate their east and west edges independently. A side gets a rampart if there is no friendly castle on that side or the friendly neighbor has no southward castle connection and therefore displays a façade. For artwork lookup, clear that side bit on the roof. The north edge still uses the roof’s northward connection. The existing pre-composed bases already cover every resulting combination, including two side ramparts. They reuse the same crystal mask, so the cache needs no extra textures, layers or draw calls. The renderer re-evaluates the layout on each new board snapshot, including when a diagonal castle changes a neighboring façade into a roof.

The seamless base uses the uninterrupted source for all four upper blocks, masonry, banner and foundation. Processing narrows the lower façade crop to columns `[3, 125)` at 128 px, refits it to the full width, and feathers the horizontal edges over three texels. A traced arch from the gate source at `(142, 266, 356, 435)` in the script’s 500 × 500 working image is resampled to 54 × 41 and overlaid at `(37, 70)`.

The endcaps restore the original artwork’s outer bevels to the exposed sides of the production gate. The outer five source columns expand to an eight-texel blend band, with matching treatment on the tint mask. This preserves the banner, doorway, masonry courses, rampart grid and connected edges. The façade continues only toward friendly castles, so opposing factions meeting along a horizontal wall show two finished edges. The owner approved the endcaps after reviewing the preview sheet.

Pavement’s raw mean absolute edge jumps were 20.25 RGB levels north–south and 13.77 east–west at 128 px, compared with 16.06 and 8.98 between average interior neighbors. The script feathers both sides toward the mean of their border pixels over five texels with a cosine taper. The opposite border rows and columns match exactly after correction. Interior cobblestones retain their pattern. The nonrotated 32 × 32 rampart block fills one cell of the 4 × 4 grid. Corners shared by two exposed edges receive a single block. The 32 × 32 crystal, including its gold frame, is isolated from source alpha, centered at `(48, 48)` and baked into all eight otherwise opaque compositions. Its shared mask affects the gemstone.

### Regenerate and verify

Use Python 3 with Pillow 10.3.0 and NumPy 1.26.4. The path argument is supplied locally. The PNGs under the production board directory are generated separately from the approved originals.

```powershell
python -m pip install Pillow==10.3.0 numpy==1.26.4
$sources = 'D:\Game Projects\Files\Assets'
python scripts/art/build-game-pieces.py $sources
python scripts/art/build-game-pieces.py $sources --check --previews exports/10c1/previews
```

The check validates source checksums, output dimensions and alpha, mask coverage within the sprite silhouette, all 15 cardinal configurations, rampart counts, and matching pavement borders. It also checks that the façade variants preserve their shared continuing edges and that differences are confined to the doorway and terminal bands. It regenerates PNGs in a temporary directory and compares bytes with production. The generated previews cover both default faction colors and representative green and violet tints.

### Review images

| Evidence | Coverage |
| --- | --- |
| [Faction colors](assets/10c1/faction-colors.png) and [connectivity](assets/10c1/connectivity.png) | Base and mask alignment, four color samples, all 15 connected configurations and the singleton. |
| [Horizontal façade endcaps](assets/10c1/assemblies-facades.png) | Individual façade variants, a continuous six-tile wall, and directly adjacent red and blue fortresses at native texel size. |
| [Vertical and rectangular fortresses](assets/10c1/assemblies-fortresses.png) | S–NS–N, 2 × 2, 3 × 3 and 5 × 4. The 3 × 3 upper, middle and lower rows are ES–ESW–SW, NES–NESW–NSW and NE–NEW–NW. |
| [Irregular formations](assets/10c1/assemblies-irregular.png) and [façade transitions](assets/10c1/assemblies-facade-transitions.png) | L, T, cross, irregular cluster and adjacent opposing factions. The focused sheet shows left, right and bilateral ramparts in red and blue at native texel size. |
| [Godot fortifications](assets/10c1/fortifications.png) and [alternate shader colors](assets/10c1/fortifications-alternate.png) | A temporary review fixture applied all 16 castle masks through the production board renderer and checked the bound base and tint resources. Both default shader colors and `#59ca87` / `#b48af5` were rendered. |
| [Landscape live castle join](assets/10c1/connected-castles.png) and [portrait mixed pieces](assets/10c1/knight-support-mixed-portrait.png) | Real Knight Support submissions on Open Meadow. Includes both factions, a connected façade, singleton castles, knights, graves, territory and legal frames. |
| [Classic shared targets](assets/10c1/10c-red-shared.png) and [collision and damage](assets/10c1/10c-after-grave.png) | Landscape Demonstration during Main. |
| [Compact 12 × 12 Draft](assets/10c1/10c-large-portrait.png), [compact Main](assets/10c1/10c1-compact-main.png) and [Banner Plain opening result](assets/10c1/banner-plain-portrait-resolved.png) | Twelve Towers at 360 × 640, with 28 px tiles, and Banner Plain at 720 × 1000. |

The pavement-to-façade junction and the two faction borders are visible in the assembly and Godot fixture images. Adjacent opposing castles join only to their own faction. At shared boundaries, the floor-edge correction trades exact edge color continuity for a small softening in the border cobblestones. Check the junctions and sprite readability on the owner’s phone.

### Rendering workload

Paired Windows development runs used Godot 4.7.2 .NET, OpenGL Compatibility on a GTX 1060 3 GB, a 900 × 650 window and a reported 1465 × 1057 render size with V-Sync at 59.973 Hz. Each case sampled four seconds following two seconds of warm-up. Quick covered Small, Turns and Monster. A second request used the same timing for Castles, Damage and Lifecycle. These are native desktop measurements. The [10C.0 native report](NativeRenderingBaseline.md) remains the broader Windows and physical Android baseline.

Each cell reports baseline → candidate. Draws and objects are frame medians. Memory estimates and resource and node counts are the end samples. Frame columns use milliseconds.

| Case | Draws | Objects | Nodes | Resources | Texture / video MiB | Frame median / p95 / p99 |
| --- | --- | --- | --- | --- | --- | --- |
| Small | 51 → 51 | 234 → 234 | 188 → 188 | 63 → 63 | 6.43 / 12.66 → 6.43 / 12.66 | 16.67 / 16.79 / 16.80 → 16.68 / 16.72 / 16.73 |
| Turns | 67 → 67 | 260 → 260 | 204 → 204 | 70 → 68 | 6.75 / 12.99 → 6.64 / 12.89 | 16.68 / 16.78 / 16.85 → 16.68 / 16.72 / 16.74 |
| Monster | 94 → 94 | 415 → 415 | 214 → 214 | 73 → 71 | 7.00 / 13.23 → 6.89 / 13.13 | 16.68 / 16.76 / 16.79 → 16.67 / 16.72 / 16.75 |
| Castles | 176 → 175 | 570 → 570 | 247 → 247 | 73 → 62 | 6.56 / 12.80 → 6.21 / 12.44 | 16.68 / 16.78 / 16.80 → 16.67 / 17.31 / 18.46 |
| Damage | 237 → 235 | 593 → 593 | 268 → 268 | 91 → 74 | 7.75 / 14.07 → 7.08 / 13.40 | 16.68 / 16.78 / 16.82 → 16.67 / 16.72 / 16.74 |
| Lifecycle | 44 → 44 | 216 → 216 | 188 → 188 | 100 → 83 | 9.00 / 15.22 → 8.33 / 14.56 | 16.67 / 16.76 / 16.80 → 16.68 / 16.79 / 18.25 |

Median sprite synchronization was 0.490 → 0.459 ms for Turns, 0.453 → 0.481 ms for Monster and 0.101 → 0.083 ms for Lifecycle. The Turns baseline recorded a 160 ms maximum sprite-sync event and two frames above 33.33 ms. The candidate maximum sprite-sync event was 3.63 ms and no candidate case had a frame above 33.33 ms. Castles and Lifecycle had higher p99 in the first candidate run. A repeat after the builds and tests finished recorded 16.82 ms and 16.79 ms respectively, close to the original baseline. The short sample, V-Sync and development-host scheduling limit attribution. The stable node and object counts agree with one sprite per occupied cell and the shared artwork reduced texture memory in the denser scenarios.

### Engineering and export checks

- The warnings-as-errors solution build, Windows `ExportRelease` managed build and Release Benchmarks build passed. All 448 xUnit tests passed, including the castle resource mapping test. The benchmark CLI help, schedule dry-run, fixture generation and a saved match replay also passed.
- Both Godot regressions passed. The Classic CPU match again ended 11–12 after 30 Main turns. The local regression covered resizing, touch and mouse input, draft and match restarts, map replacement, territory and legal frames, and marker suppression under castles and graves.
- Regenerated all 17 art PNGs byte for byte and checked lossless imports without mipmaps. The whitespace and DocFX checks passed. The archive verifier confirmed all 96 protected files.
- The Windows x64 debug package launched on the development machine. The Android ARM64 debug APK passed v2 signature and 16 KiB alignment checks, with package ID `com.castrumtactics.prototype`, minimum API 24 and target API 36. Both packages contain all 17 production artwork imports. The Android APK was validated as a package and awaits physical-device testing.

### Owner acceptance

On Windows, check out `feat/m10c1-game-piece-artwork` and run the Godot .NET project. Use the [Classic walkthrough](PlatformVerification.md#windows-and-android-walkthrough), then run Knight Support and upgrade a knight adjacent to a friendly castle. Check both faction colors, the full-tile join, a portrait-oriented window and a compact 12 × 12 board. Restart and start a New Match on another battlefield.

On Android, export a locally signed debug APK and deploy it with [the standard installer and package ID](PlatformVerification.md#android-export). Use the same signing key as the installed copy for an in-place update. Follow the [rotation checks](PlatformVerification.md#android-rotation-checks) and inspect the approved piece art in both orientations. Physical Android play, sustained timing and owner acceptance are pending.

## 10B historical verification

Milestone 10B starts from integrated 10A commit `3ef9383d9015d7d24c7ca7f9db16e9a631a7c542` (PR #27). The asset, renderer and test changes are in `ff470192dc86619bfae6772a973e9b79a7d614dd`. The later review commit records the evidence. [Art direction](ArtDirection.md) · [Visual architecture](VisualArchitecture.md) · [Roadmap](VisualDevelopmentRoadmap.md)

## Source and extraction

The owner provided three original PNGs in `Files.rar`. The two numbered reference images were compared at 1448 × 1086. The cleanest blue knight, blue singleton castle and neutral gravestone were in the 1476 × 1065 `Crescent Quarry with Blocky Graves.png`. This is the actual archive filename. SHA-256 of the selected original is `51ded5437ab7a11ad63a4ea64c108e2fce912c3ae6b1f36686f478be0902a74c`. Original files remain with the owner.

| Native crop | Bounds (left, top, right, bottom), exclusive right and bottom |
| --- | --- |
| Blue knight | `(228, 927, 329, 1027)` |
| Blue castle | `(132, 927, 230, 1027)` |
| Gravestone | `(132, 240, 230, 341)` |

The base images preserve the reference silhouette, spear, armor, gold details, heraldry, gate and gravel-gray headstone. Hand-traced alpha isolates the native pixels at their original scale. Cleanup removes the green tile and orange ground, including some background-blended edge pixels. The two colored pieces use luminance-matched neutral pixels and a grayscale coverage mask in originally blue regions. Thin source-edge antialiasing remains the main visible compromise. Fully transparent pixels use neutral padding. Faction colors are applied at render time.

The 15 connected castles retain the upright singleton front and add new stone and faction-tinted trim at the appropriate cardinal edges. The terrain bank and decorations were drawn for the game at 128 × 128. Optional waterfall and cattail studies from the reference remain open for 10F. Distribution and reuse rights outside the prototype remain unverified.

To reproduce the 10B artwork and comparison sheets, use Python with Pillow and the three original files in a local directory. Run from the root of a 10B checkout.

```sh
python3 scripts/art/extract-pieces.py "$REFERENCE_DIRECTORY/Crescent Quarry with Blocky Graves.png"
python3 scripts/art/build-terrain.py
python3 scripts/art/build-walls.py
python3 scripts/art/make-sheets.py "$REFERENCE_DIRECTORY/Crescent Quarry with Blocky Graves.png"
```

## Asset sheets

- Native source tiles, alpha isolation, neutral bases, masks and four colors. [Piece extraction sheet](assets/10b/reference-pieces.png)
- Intact playable surfaces, blocked terrain, accents, variant names and river, lake and bridge seam samples. [Terrain bank](assets/10b/terrain-bank.png)
- Grass, sand, snow and both bridge directions at all four health stages, with occupied examples. Healthy land has no marks. Pips count health lost, regardless of which piece occupies or blocks the cell. [Damage matrix](assets/10b/ground-damage.png)
- All 16 masks in both default faction colors plus green and violet. Testing verifies enemy, knight, grave and diagonal neighbors cannot authorize a join. [Castle topology and faction colors](assets/10b/castle-masks.png)

## In-engine captures

The two comparison sheets use the same Classic local opening positions on each revision. Source viewports were 1080 × 720 and 720 × 1000. The representative maps are Demonstration (7 × 5), Wrenfield (8 × 9), and Great Divide (12 × 12). The capture ran with a static background on Godot’s Compatibility renderer. No gameplay map entries changed. [Landscape comparison](assets/10b/board-comparison-landscape.jpg) · [Portrait comparison](assets/10b/board-comparison-portrait.jpg)

The play sheet shows draft dots, a provisional Main target, a resolved Knight Support castle join, and a terrain preview. Demonstration shows the new mountain, forest, ruins and sand families. Great Divide uses existing crossings for the explicit east–west bridge motif within the illustrated north–south river. New Match reads the same terrain and accent assets. [Play and preview](assets/10b/play-and-preview.jpg)

Two synthetic boards render isolated castles, pairs, corners, straight lines, T and cross joins, a 2 × 2 group, mixed factions, diagonal neighbors and dense castle clusters through the production renderer. Damaged ground beneath knights and graves appears in the bottom row. [Fortifications in-engine](assets/10b/fortifications-in-engine.jpg)

## Rendering observations

All six map and orientation combinations preserved their grid bounds and piece sprite counts. The candidate added one damage-layer node and loaded 9–13 more resource objects in the capture process. Godot's static memory counter increased by about 65–85 KiB. This is an engine allocation counter. A 104 × 104 base/mask pair takes at most 84.5 KiB for uncompressed texels at RGBA8. A 128 × 128 pair takes 128 KiB. The assets use lossless import and no mipmaps. The engine shares textures and uses one faction material per owner and shape.

Each synthetic board ran at 900 × 690 on Mesa llvmpipe. Each cell in the timing columns shows the range of medians from two 72-frame windows. Active windows alternated between two provisional targets using mouse input. Timings measure frame intervals, including the software renderer and OS scheduling. The largest observed 95th percentile was 14.5 ms. Godot reported that the display driver could not change V-Sync.

| 12 × 12 fixture | Settled baseline → candidate | Active baseline → candidate | Scene changes |
| --- | --- | --- | --- |
| 34 sprites with representative joins | 5.5–6.5 → 6.0–7.0 ms | 6.1–6.4 → 6.6–7.4 ms | +22 resources, +1 node, +130 KiB static, 27–28 → 63–64 draw calls |
| 64 sprites with dense clusters | 5.8–6.8 → 7.9–9.0 ms | 6.0–6.2 → 7.7 ms | +28 resources, +1 node, +175 KiB static, 31–32 → 89–90 draw calls |

Different wall textures and materials increase draw calls even with shared resources. The dense synthetic layout exposes that cost on this renderer. Android cost remains a device check.

## Verification and exports

- Debian 13.7 x86-64, Godot 4.7.2 .NET, .NET SDK 10.0.404, and DocFX 2.81.0. Warnings-as-errors solution and Release builds, all 400 xUnit tests and both Godot presentation regressions passed. Local checks exercised map switching, restarts, rotation-size layouts, touch/mouse center and edge selection, damage art, and a castle join created through actual match resolution.
- Baseline and candidate matched in all 32 completed histories across Classic and Knight Support, with natural and fixed openings (728 Classic fixed, 718 Classic natural, 496 Knight Support fixed and 629 Knight Support natural rounds). The comparison included deterministic match histories and pair counts. A saved 9A match replayed with an identical report. Archive validation covered all 96 protected entries. All 100 production map files, active and frozen AI source and export presets were unchanged.
- Exported Windows x64 and Android ARM64 debug packages. Both contain the managed game and 110 new or revised image imports. The two packaged Android sidecars match the source bytes and both appear in the Windows pack. The APK retained `com.castrumtactics.prototype`, passed APK Signature Scheme v2 and 16 KiB ZIP alignment checks, and was signed with a disposable cloud debug key. An existing installation signed with a different key requires a build signed with the owner's key for an in-place update. The Android managed build and the optional device-timing build compiled. Godot logged an EditorSettings message while shutting down after the exports completed.
- Windows execution and physical Android installation, rotation, touch responsiveness, sustained rendering and battery behavior still need device verification. The cloud timings use software rendering and describe only these captures.

Use the commands in [Engineering verification](EngineeringVerification.md) and [Platform verification](PlatformVerification.md) to reproduce the builds, platform export, local and CPU presentation checks. The parity runs used `Benchmarks/Examples/9a/natural.json` and `fixed.json` with `tournament run --max-matches 8` per ruleset and opening type at each revision, followed by the existing comparator.

## Owner device checklist

1. Start Demonstration and Great Divide, and check that the New Match preview matches their intact board art. Open another map to check default grass and rock.
2. Compare the knight, singleton castle and grave with the supplied references. Check red and blue trim and the readability of the neutral materials.
3. In the [Classic walkthrough](PlatformVerification.md#windows-and-android-walkthrough), check the ground beneath the captured piece at E1 and the collision grave at C3. Look for marks on damaged land and empty corners on intact ground.
4. In Knight Support, form adjacent friendly castles. Check that orthogonal joins line up and that opposing or diagonal castles stay separate.
5. On a 12 × 12 match, make and revise a provisional selection, switch orientation with the selection active, then submit. Restart and replace the battlefield. Check the board bounds, previews, restored ground, fresh draft targets and consistent tap behavior.

The damage sheets and captures in this historical section reflect 10B. The later [10C.0 review](RenderingBenchmarks.md#pr-30-review-follow-up-scenario-version-2) shows the updated marker visibility and matched rendering evidence.
