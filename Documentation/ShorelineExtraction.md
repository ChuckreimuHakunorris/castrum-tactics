# Environment-independent shoreline extraction

The owner accepted the extracted bank and its documented edge details in PR #40. The original images and experiment below record that review. See the [production representation and verification](BoardArtVerification.md#environment-independent-shorelines) for the integrated renderer.

This offline experiment separates the baked grass from the illustrated bank. In the static previews, the approved production grass and snow fill the extracted area at the same tile size and coordinates as neighboring ground. The dirt, stones, channel contour and open waterbed remain recognizable. The experiment awaits owner visual review. Production water rendering still uses its existing assets.

## Review images

| Sheet | Coverage |
| --- | --- |
| [Components and close-ups](assets/shoreline-extraction/components.png) | Approved crop, grayscale mask, transparent bank, current assembly, grass replacement and snow replacement for the straight, outer and inner components. |
| [Rivers](assets/shoreline-extraction/rivers.png) | Straight river, bend, narrow river and wider river. |
| [Lakes](assets/shoreline-extraction/lakes.png) | Small lake, larger lake with an inlet and irregular shoreline. |
| [Bridge, forest and mountain borders](assets/shoreline-extraction/crossings.png) | Existing bridge deck over water and both terrain environments beside the river. |
| [47-shape ground mask atlas](assets/shoreline-extraction/shore-ground-mask-atlas.png) | Ground replacement weight in production index order. |
| [Experimental bank data atlas](assets/shoreline-extraction/shore-bank-atlas.png) | Premultiplied retained bank RGB with the exact existing coverage in alpha. |

All board comparisons use the existing baked static water tint. They isolate the artwork change and give no evidence about the effect in motion. View the snow column and the enlarged corner details before accepting the extraction. The new border no longer shows the continuous baked grass strip on snow. Dark leaf shadows and ochre soil overlap in hue, so a few pointed tan silhouettes remain on the dry side of the straight bank and outer bend. The zoomed inner insert also shows the softness of the existing 24-texel production crop. The extraction preserves the original dirt and stones. A smoother bank at close zoom could require a manually prepared grass-free source.

## Approved sources

| File | Dimensions | SHA-256 |
| --- | --- | --- |
| `shore_edge.png` | 812 × 812 | `c150e25b8c1f99c7d1608c4b8e00079bf770106e560850749a1655a1aa701530` |
| `shore_corner_outer_NE.png` | 810 × 810 | `bd3d2f11f1021b2e9d04bff347fdff69657d6ac38f33d29a0ef19bd218474d43` |
| `shore_corner_inner_NE.png` | 1254 × 1254 | `7a1771ac7ed2de3311462d06a176da2602b9327248a42deea5eea1e988f67fc2` |
| `waterbed_base.png` | 1254 × 1254 | `75addd885a33d903b111894ce4abbbdb3ca02e4e8dbda8164ccf95403377a944` |
| `grass_base_01.png` | 1254 × 1254 | `b39ccb4246f771151ecd89641c35af4c790b092b6138dd8593047cd848d97a1b` |
| `snow_base_01.png` | 1254 × 1254 | `fa2239e7e28ae8df0002df9eb6f7664c3246627a6815fa96221f3806c33e1719` |

The local approved collection names the waterbed `.png`. The script accepts that alias only if the dimensions and checksum match. Source files remain unchanged. Verification and all rendered ground samples use the harmonized 128 × 128 production textures.

## Mask and boundary processing

The straight strip has vegetation on its north side. The outer northeast component carries it along the north and east sides. The inner northeast insert has a small patch at the dry corner. All three put bright stones and ochre soil between that vegetation and the softer wet edge. The early part of the straight strip is near opaque at roughly alpha 252–253. The feathered water edge goes to zero. Classifying vegetation from hue alone would catch some yellow rock highlights and edge pixels in the shallow band.

The script uses smooth hue and saturation gates over 30–41 and 78–141 on Pillow’s 0–255 HSV scale. The spatial gate fades at 120–156 source pixels from the straight component’s top edge, 123–174 from the nearer of the outer component’s top or right edges, and 106–150 from the farther of the inner component’s two dry edges. A separate coverage gate ramps from alpha 220 to 246. A four-connected flood from the dry edges evaluates candidates above 0.13 after a 9-pixel maximum filter, and a score of at least 0.84 retains vivid detached leaf tips inside the same spatial gate. A 1.6-pixel Gaussian softens the selected mask, which is then clamped to the coverage and spatial gates.

On partially retained edges the cleanup reduces excess green above `B + 0.64 × (R − B)`. Strength ramps from mask weight 0.02 to 0.32. This preserves the red and blue shading and the original RGB outside the transition. Source masks use white for full replacement, black for retained source pixels and gray for an intermediate blend. Their companion RGBA previews multiply source alpha by one minus the replacement weight for viewing over a checkerboard. The previews and masks retain the original image dimensions and coordinates. Preview transparency serves a different purpose from water coverage.

The experiment projects retained bank color and replacement coverage through the unmodified production crops, resampling, rotations, quadrant assembly and seam profile. During projection both fields use source alpha as their support, so the inner crop and wet contour stay aligned. The projected mask divides replacement coverage by the original bank coverage and stores the resulting fraction separately. Replacement ground is sampled from the unrotated full tile. Masked portions of the preview combine the premultiplied bank, the original bed's unreplaced contribution and the weighted ground. The preview reuses shipped static RGB exactly wherever the mask is zero.

## Verification and reproduction

Both experimental atlases are 1056 × 792, with 128-texel cores and two replicated texels on each side in production order. All 47 normalized configurations regenerate the existing RGBA and static fallback core pixels from the untouched source artwork. The experimental bank atlas reproduces the production alpha byte-for-byte across the entire padded image. The crossing sheet keeps the bridge artwork used in the original review. The later wooden bridge production assets have their own generator. [Wooden bridges](BoardArtVerification.md#wooden-bridges)

The extraction tool checked all 256 surrounding neighborhoods for exact matches across wet joins in the replacement mask, the retained bank and each of six composited ground textures. The test covers straight, inner and outer transitions using the original topology ordering. All 6,656 land-facing edge texels are fully replaced and reuse the same local ground texels. Production ground edges match between all four grass variants and both snow variants. Each ground texture passed 1,024 four-tile junction samples. The tool checks both rows of replicated margins and diagonal padding, which keep base-level bilinear samples within each atlas slot. Open-water pixels match the static production atlas. These checks cover offline color and sampling at the tested texel boundaries. GPU filtering and moving shoreline effects remain for the integration review.

Use Python 3.12, Pillow 10.3 and NumPy 1.26 from the repository root. Set `APPROVED_ASSETS` to the approved source folder and `SHORELINE_REVIEW_DIR` to the experiment folder on the export drive.

```powershell
python scripts/art/extract-shoreline.py $env:APPROVED_ASSETS $env:SHORELINE_REVIEW_DIR
python scripts/art/extract-shoreline.py $env:APPROVED_ASSETS Documentation/assets/shoreline-extraction --check
```

The checker regenerates every image, compares decoded bytes, and verifies the committed parameter and pixel-hash manifest.

## Original integration proposal

1. Extend `build-water.py` to bake the retained bank RGB together with the unreplaced bed contribution in the existing color atlas. Keep its A channel byte-identical and bake the ground weight into a separate R8 atlas in the same order. Use identical padding and filtering. This representation keeps the processed edges in linear-interpolation space and avoids unstable division by a small alpha in the shader. Preserve the current terrain and water art until this change is approved.
2. Keep `WaterLayout` topology and `WaterDepth` input unchanged. Have the presentation layer resolve a ground-family choice for each exposed side and a deterministic blend at shared corners. Use the adjacent ground family's plain base for an unambiguous side. Where grass, snow or eventual sand meet, derive weights from the same side distances and shared corner data for both adjoining wet tiles. Use a documented stable default where there is no land sample. An optional visual sidecar override could select a family where a blend or the automatic choice would look wrong. A bridge's directional water axes still govern bank connectivity.
3. Have `WaterSurface` bind the mask and a compact tile/edge lookup along with a small ground palette. Keep one shared mesh. `BoardRenderer` already uses the production origin and scale for ordinary ground and can supply the resolved ground families without consuming gameplay randomness. `connected_water.gdshader` would add the weighted ground sample at unrotated tile-local UVs before applying the existing coverage-driven water, foam and reflection effects. If more than one family has weight, blend the ground samples with the same corner weights used across cells.
4. Keep the extracted bank and mask shared across environments. A fallback can cache a single static composite for the current layout, with the same plain ground samples and existing static tint. Keep the shipped static atlas as a safe fallback if the experimental resources are missing. A future Debug Menu section could preview forced ground families, show the ground mask versus coverage and reset the overrides.

An uncompressed R8 mask of this size costs 836,352 bytes (about 0.80 MiB) without mipmaps. Reusing the current RGBA color atlas avoids a second 3.19 MiB color allocation. The ordinary case would add one mask sample and a ground sample where the mask is nonzero, plus any per-tile lookup. A mixed-family corner can require additional ground samples. Those costs and filtering behavior still need measurement on native Windows and Android. No separate 47-tile atlas is required for each environment.
