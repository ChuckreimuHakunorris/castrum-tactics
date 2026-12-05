# Procedural knight idle animation

Milestone 10E.1 is an experiment for owner playtesting. The existing knight breathes gently, its plume sways, and the exposed cape hem moves beside the spear. Both factions use their approved artwork and faction mask.

![Existing red and blue knights during an animated fitted view](assets/knight-idle/knight-idle-fitted.png)

![Animated red and blue knights beside water at 2.8× battlefield zoom](assets/knight-idle/knight-idle-water-zoom.png)

## Owner playtest

- **Windows x64.** Extract the full debug package and run `CastrumTactics.exe` from its extracted directory. In a match press **F12** and expand **Knight Idle Animation**. Switch **Animate knights** off and on to compare the original and deformed artwork. Solo Breathing, Plume or Cape by turning off the other two. Tune amplitude, period and intensity, and use **Reset to defaults** to return to the starting values.
- **Android ARM64.** Put knights on Great Divide, play at fit, then pinch to zoom. Pan, rotate and submit a pair of actions that triggers an automatic camera reveal. Compare the motion at fit and close up and look at knights beside forests and water. In the existing presentation preferences turn on **Reduce motion** for the original static knight.
- **Both platforms.** Compare both factions and several adjacent knights. Look at plume attachments, shield rims, spear contact and the lower cape while watching the tiles at normal size. With reduced motion off, switching off **Play turn-resolution animations** still leaves knights idle-animated. The Windows debug controls stay in effect when opening another match during the same app session.

For a quick two-player Windows comparison, launch the console executable with `-- --mode local --ruleset classic --map great-divide`. Classic places knights during Draft. A standard Knight Support match places them during Main.

### Defaults and tuning

| Control | Default | Debug range |
| --- | --- | --- |
| Breathing | 0.75 px every 3.2 s | 0–2.5 px |
| Plume | 2.5 px every 1.8 s | 0–6 px |
| Cape | 1.1 px every 2.5 s | 0–4 px |
| Cycle duration | Independent for each effect | 0.5–8 s |
| Overall intensity | 1× | 0–2× |
| Animate knights and vary timing | Both on | Independent toggles |

Amplitudes use a notional 128-pixel artwork scale. The sprite has 104 × 104 source texels, so 2.5 artwork px corresponds to about 2 source texels before weighting. Maximal debug settings exaggerate the silhouette and are useful for detecting distortions. Tuning is session-local and desktop-debug only. Reduced motion takes precedence over the menu. Setting every component amplitude or overall intensity to zero also selects the static material.

## Weights and shader

`Assets/Sprites/Board/knight_idle_weights.png` is a lossless, linear-sampled 104 × 104 RGB data map. Black holds the source position. The asset uses the same canvas and pixel origin as the approved knight. To reproduce it, run `python3 scripts/art/build-knight-idle-mask.py` from the checkout with Pillow installed. The generator leaves the original source, processed sprite and faction mask intact.

- **Red** follows the plume. The weight increases with distance from its gold attachment and recedes at the helmet boundary. Motion is primarily lateral.
- **Green** lifts the upper armor, including the helmet, the upper shield and the plume attached to it. The weight drops toward the weapon and boots and reaches zero above the bottom contact pixels.
- **Blue** follows only the small exposed cape hem beside the spear. The weight fades at the spear and towards the hidden shoulder attachment.

The field includes transparent space around the plume and cape so fragments outside the original silhouette can sample displaced visible texels. The shader inverse-samples the base and faction mask at identical UVs. It fades displacement near the texture edges with an interior texel clamp, keeping it inside the existing padded quad even when tuning is exaggerated. The shared fitted board geometry continues to determine placement, scale and clipping.

Three oscillators use the shader's presentation clock and evaluate once per quad vertex. A stable hash of cell and faction supplies a phase in the sprite's self-modulation red channel, which the idle shader reads at the vertex and does not apply as a visible tint. All knights share the shader and mask. One cached animated material per faction holds the tuning, and the original recolor materials handle the static path without sampling the weight texture. The board updates a sprite's phase only when assigning its knight material. Retained sprites keep their phases through ordinary board updates and camera changes. The implementation uses no authoritative RNG, per-knight update callbacks, new draw nodes, render targets or generated animation frames. It registers no turn effects.

### Secondary silhouettes and limits

Water reflections, foreground tree and bridge overlap, and the opponent's last-move pulse continue using the original silhouette. Water retains the matching faction color and reflection textures. At normal zoom the static approximations are small. Very close zoom or exaggerated tuning can expose a few pixels of mismatch around the moving plume or hem. The visible cape motion is deliberately confined to a narrow strip where the design leaves room beside the spear.

The animated fragment adds one weight lookup on the knight quad and shares the existing base and faction lookups. The sprite count and reflection bindings held steady during native time steps and live tuning. The native screenshots use software OpenGL Compatibility. They establish the rendering and resource behavior on this host. Hardware cost on the owner's Windows and Android devices is a Stage 3 measurement.

## Stage 1 verification

The feature tests check component defaults, static fallback and phase stability. `Tests/Presentation/KnightIdleReview.gd` runs the real scene on a native renderer. It compares fixed-time frames for both factions and each solo effect and checks the stationary feet, silver armor, faction tint, exact static fallback, live tuning, reflection cache, retained phase, resize, camera zoom, ordinary draft submission and piece replacement. It uses the original artwork and the production shader in the existing reflection fixture. The bridge and forest reviews freeze idle time so successive pixel comparisons isolate railing and canopy changes.

```sh
godot --path . --audio-driver Dummy --script Tests/Presentation/KnightIdleReview.gd
```

Set `CASTRUM_KNIGHT_SCREENSHOTS` to an existing directory to save the fitted and zoomed captures and a 60-frame time sweep. Local targeted verification includes the camera and automatic reveal, retained-piece synchronization, water reflections, and forest overlap. The Windows package contains the x64 debug executable, game pack and .NET sidecars. The Android package passed v2 signature and 16 KiB alignment checks and contains only ARM64 native code for `com.castrumtactics.prototype` (minimum API 24, target API 36). It uses the Cloud workspace debug key. Native Windows launch and physical Android installation and rotation still need testing. [Platform export and Android installation instructions](PlatformVerification.md)

Comprehensive regressions, baseline-relative hardware benchmarking, final installation and device verification, and the acceptance record follow explicit owner approval.
