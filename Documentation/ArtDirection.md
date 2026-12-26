# Castrum Tactics — Art Direction Reference

The board uses smooth medieval fantasy art with dark outlines, soft shading and beveled surfaces on a square, non-isometric grid. The active board asset bank is `Assets/Sprites/Board`. The 10C.1a–10C.1d artwork adds cool gray stone, silver armor and gold lion heraldry in place of the 10B military emblem. [Visual roadmap](VisualDevelopmentRoadmap.md)

## 1. Visual reference

All three original PNGs were supplied through the cloud as `Files.rar` and inspected at native resolution. The displayed Crescent Quarry layout was an illustration. Production gameplay maps derive from the existing catalog.

| Original | Native size | Reference motifs |
| --- | --- | --- |
| ChatGPT Image 27 Nov 2026, 00_05_41-1.png | 1448 × 1086 | Winding river, gray peaks and boulders, grass tufts, tree clusters and exposed ground. |
| ChatGPT Image 27 Nov 2026, 00_05_59-2.png | 1448 × 1086 | Mountain ridge, forest, waterfall, mossy arch, cattails, shrubs and flowers. |
| Crescent Quarry with Blocky Graves.png | 1476 × 1065 | Clean source tiles for the singleton castle, knight and neutral headstone. |

The older [pixel-art concept](assets/art-direction-concept-v0.1.png) remains a historical reference.

## 2. Art direction

Keep bold silhouettes, cohesive edges, recognizable territory and strong faction contrast. Use the review and integration workflow agreed for 10C.1 with each new source family. Use the owner's original isolated pieces where clean separation is possible. Independently authored terrain carries the reference palette and shape language into composable tiles. [Art evidence and provenance](BoardArtVerification.md)

## 3. Faction-color system

The default colors remain `#f06c68` and `#69a4ff`. Knights, singleton castles and wall shapes pair a selectively neutralized RGBA base with an aligned grayscale mask derived from the same approved source. Tint applies to the knight’s plume, cape, cloth panels and shield face, the castle banners and foundation strips, and the inset gemstone on paved castle tiles. Armor, weapons, stone, wooden doors, gold trim and lion heraldry retain their source colors. The shader uses base alpha and caches one material per distinct base and owner.

## 4. Production asset requirements

- Terrain and connected castle textures use 128 × 128 canvases. Knights, singleton castles and graves use padded 104 × 104 canvases. Connected castles fill the square. Other pieces center within it.
- The new terrain and base/mask pairs use linear sampling. Imports use lossless compression with mipmaps disabled.
- Grass uses four approved base textures with matching borders and optional flower or pebble clusters on the tuft-free base. The smaller decorative pebbles sit within playable squares. Check them against the full-tile inaccessible rocks and review contrast against legal and damage cues at board scale. [Grass artwork and previews](BoardArtVerification.md#10c1e1--approved-grass-artwork)
- Rivers, lakes and ponds share one shoreline family assembled from the approved artwork. Banks are nominally 15% of a tile, with joined cardinal and diagonal corners. Shallow turquoise water and deeper blue leave the illustrated bed visible. Restrained ripples and lapping follow the board and its banks. Explicit bridge orientations carry the existing decks across continuous water. Props, buildings and ruins stay inside one cell. [Source and in-game review](BoardArtVerification.md#10c1g--connected-water)
- Build forests from the approved single deciduous tree. Center a tree on each forest square and tuck connecting trees into shared-edge corners where the other two squares are playable or forest. Let the canopies overlap in north-to-south order. Keep pieces, grid lines and gameplay indicators legible. [Forest review](BoardArtVerification.md#10c1f--connected-forest-artwork)
- Regular mountain variants use the same owner-supplied `mountain_base_01.png`. The 1254 × 1254 source (SHA-256 `bc58cc6d81f782df068383a3c13c7adde2116045e2a5d335067066fca5bf23ca`) is resampled to a 128 × 128 tile with Lanczos filtering. Demonstration shows both regular mountain variants together, and Great Divide shows a longer ridge.
- Winter fields use two opaque snow surfaces, four optional accents and full-tile snowy mountains. Snow-covered trees share the forest assembly over plain snow. The frozen puddle is a small decoration on playable ground. Grass and snow share the existing exposed-earth damage art. Bridges keep their dedicated deck stages. [Winter artwork and provenance](BoardArtVerification.md#10c1h--snow-terrain-and-winter-battlefields)
- Reflect pieces, primary trees and isolated rock formations from the square immediately north of water. Keep their upside-down silhouettes and faction colors readable, with a light water tint, horizontal ripple distortion and a fade toward the far end. The assembled bank covers the reflection where it meets dry ground. [Reflection review](BoardArtVerification.md#10c1g--water-surface-reflections)
- Add a thin, mostly continuous off-white foam core at the waterline, with a faint cyan-white fringe. Let it advance with the existing lapping and vary gently in strength and width around irregular banks. [Foam review](BoardArtVerification.md#10c1g--animated-shoreline-foam)
- Use the approved retained dirt bank beside healthy grass, snow or sand. Keep the shoreline free of scattered accents and retain local blends where the three families meet. [Shoreline review](BoardArtVerification.md#environment-independent-shorelines)
- Desert terrain uses warm rippled sand, a two-dune variant and small, rooted accents. Use fixed, full-square golden pyramids for inaccessible terrain. The approved desert artwork awaits owner visual acceptance. [Desert source and in-game review](BoardArtVerification.md#desert-terrain)
- Continue snow onto grass and sand, and grass onto sand, using the supplied painted borders and the source terrain's existing texture scale and lighting. Inspect the joins with the gameplay grid hidden. Preserve the shaded snow lobes, detached fragments and grass blades while matching the approved production bases at the attachment. [Overflow review](BoardArtVerification.md#hierarchical-terrain-overflow)
- Build settlements from full-sized single-tile cottages beside playable cobblestone streets and courtyards. Use transparent paving with natural stone gaps. Keep bush silhouettes rounded and ruins large enough to signal inaccessible terrain, including the ruined arch. [Settlement artwork](BoardArtVerification.md#settlement-terrain)
- Wooden decks fill the square. Railings sit outside it over nearby water. Edge-focused damage holes reveal the actual water and a destroyed bridge keeps its wooden remnants and railings. A zero-health bridge shows the water opening without a gravestone. [Wooden bridges](BoardArtVerification.md#wooden-bridges)
- Preserve visible damage, territory, starts and legal indicators by drawing their cues in independent layers.

## 5. Production asset validation

Review the [terrain bank, damage matrix, tint tests and rendered boards](BoardArtVerification.md). Include small Android-size tiles and mixed-faction neighbors when introducing a new asset. Reuse and distribution conditions outside this project remain unresolved. Confirm rights before a public art release.

## 6. Decisions still open

- Future palette accessibility options beyond the current pair and heraldry.
- Additional shore compositions and optional waterfall and cattail assets for 10F.
- Physical-device readability, frame pacing and whether mipmaps would help dense boards.

## 7. Implemented faction sprites

Knights, singleton castles and gravestones use the owner’s approved full-color artwork. The gravestone retains its engraved cross, side stones and dirt mounds. Its silhouette contains no vegetation. The source set uses flat filenames under the owner’s external `D:\Game Projects\Files\Assets` directory. [Source inventory and processing](BoardArtVerification.md#10c1a10c1d--approved-game-piece-artwork)

Standalone castle artwork is the application default. The optional connected style uses five approved graphics. Seven configurations share two south-facing façades, with gates identifying terminal walls and the uninterrupted façade serving horizontal middle sections. Eight configurations with a south connection use dark pavement, a centered crystal and ramparts on exposed north, east and west edges. Upright rampart blocks occupy a 4 × 4 subdivision grid. Each composition is baked offline and rendered with one piece sprite. [Assembly mapping and previews](BoardArtVerification.md#connected-castle-assembly)

Ordinary Main-phase knight placements use the approved faction-tinted sprite. The knight materializes just above its destination, settles gently, and is framed by a brief burst of pale yellow stars. The standard sprite has no separate contact shadow, so the transient ground cue disappears into the usual standing artwork. [Placement defaults and playtest](KnightPlacementAnimation.md)

## 8. Ground art and earlier placeholders

The 10E.1 knight idle experiment uses the existing production knight and faction mask. An additional data texture describes how much the upper plate, plume and exposed cape hem can flex. The material leaves the ground contact still. [Animation weights and playtest evidence](KnightIdleAnimation.md)

Grass damage uses complete replacement textures. Warm dirt gives way to dark cracked dirt, then purple broken ground with skull and bones. Damaged grass hides ordinary accents and retains its healthy appearance for restoration. Sand, snow and bridges keep their existing four display tiers. One, two or three outlined pale marks indicate damage on empty playable cells or beneath knights. Intact and inaccessible cells, castles and graves have no marks. Damage shows wherever occupying artwork leaves terrain exposed. [Damage and rock review](BoardArtVerification.md#10c1--approved-grass-damage-and-rock-artwork)

Ordinary inaccessible rocks use four centered formations on the same tuft-free grass used by playable ground. Each formation fills the available space inside the grid while keeping its original proportions. The grass backdrop has no effect on whether the cell is playable.

The earlier ImageGen artwork under `Assets/Sprites/Terrain`, `Assets/Sprites/Units` and `Assets/Sprites/Objects` remains available as historical material. The old 32 × 32 and nearest-neighbor targets describe that era.

## 9. Interface and typography

The interface pairs smooth, rounded controls with the smooth medieval board art. Pale blue panels, navy text, soft shadows, and a blue gradient frame the battlefield. A compact header identifies the phase and round or turn. The selection panel shows instructions or waiting feedback, with faction state on player toggles in Local Multiplayer and passive **You** and **CPU** cards in Versus CPU. Interactive match controls keep a minimum target of 48 × 48 dp on Android. [Android accessibility guidance](https://developer.android.com/guide/topics/ui/accessibility/views/apps-views#touch-targets)

Assign `Themes/castrum_theme.tres` to the root `Control` of a screen so its descendants inherit the styles. Use the default `Button` for secondary actions and `PrimaryButton` for submit, revise, and restart. Use `PlayerButton` for faction cards. Explicit status text and position identify factions independently of the palette. The base buttons provide distinct hover, pressed, focused, disabled, and hover-while-pressed states. Use `Heading`, `SecondaryLabel`, and `RejectionLabel` to distinguish instructions, supporting text, and feedback.

The **Secured Territory** banner uses the themed score surface and bold numerals. One undecorated shield silhouette is tinted with each faction's palette color. Player One always appears on the left and Player Two on the right. The banner sits above the tiles with the exact grid width. A pale-blue tube carries muted liquid tints from the two faction ends. A thin pale-blue battlefield frame and soft shadow sit outside the square tiles. Tight layouts may omit the center label and scale the score groups. The banner stays visible on the final board while the selection panel shows the winner or draw.

The compact match panel places actions in one row beneath the board in portrait and stacks them in the landscape sidebar. The header shows the active battlefield, dimensions, ruleset, and phase. New Match keeps confirmation controls below the filterable map list and preview. Tall layouts stack those sections and use up to 660 canvas units of height within the safe area. Wide or short layouts place the preview and CPU difficulty beside the list so rows can extend down to the confirmation controls. The dialog uses the shared pale-blue surface, navy title bar and difficulty menu, and a blue scrollbar. The preview uses flat terrain colors, geometric symbols, gold starting shields and a subdued shared grid. Wooden bridge rails and planks run continuously along the crossing. Square tiles fit the available space in both layouts. [Schematic preview palette and reference sheet](MapPreviewVerification.md#terrain-reference) Knight Support uses the same castle art for draft placements and the neutral grave art for unsupported knights. The banner and rendered pieces update from the same resolved snapshot.

The theme uses the regular variable face of Nunito at weights 600 and 800. The font is bundled for offline use under the SIL Open Font License 1.1. The binary and license come from the same [Nunito upstream revision](https://github.com/googlefonts/nunito/tree/8c6a9bb9732545b9ed53f29ec5e1ab0ff53c4e6f). The license is stored at `Assets/Fonts/Nunito/OFL.txt` and included by the Windows and Android export presets.

## 10. Blue background

Instance `Scenes/UI/AnimatedBackground.tscn` as the first child of a viewport-filling screen control. Its full-rectangle anchors follow the parent and its mouse filter lets clicks and taps pass through. It uses one Compatibility canvas draw with a gradient and five diffuse lights. The lights vary between circles and rounded diamonds and use smooth distance falloff.

| Shader parameter | Effect |
| --- | --- |
| `deep_blue`, `royal_blue`, `bright_blue` | Set the navy base, royal midtone, and luminous blue. These colors have shared defaults for both materials. |
| `shape_color` | Tints the drifting lights. |
| `animation_speed` | Sets the rate of the drift and base gradient. The default is 1.0. |
| `shape_opacity` | Scales the lights' contribution. The default is 0.21 and overlap is capped at a 0.27 blend. |

Each light has a separate phase and a lifetime of roughly 8–15 seconds at the default speed. It fades in over about the first quarter of the cycle and fades out in the final third. It gets a new origin, drift, and size while transparent. Four lights start near different edges, where their fades remain visible around the board, and the fifth can start anywhere. Whole cycle counts and wrapped seeds join the animation across Godot's default 3,600-second shader clock rollover. The higher-contrast base glow sweeps horizontally and vertically on slower cycles of about 45 and 58 seconds.

Turn off **Motion Enabled** on a background instance in the Inspector or set `MotionEnabled` to `false` in C#. The background then uses a static gradient shader with no clock or shape pass. It still fills the viewport and is selected by the Reduce motion preference. Main-phase frames and the territory tube also use time-independent shaders under this preference.

---

**Reference provenance:** The image in `assets/art-direction-concept-v0.1.png` is an AI-generated concept selected during visual exploration. It is **not** a source of gameplay rules or a production-ready asset sheet.
