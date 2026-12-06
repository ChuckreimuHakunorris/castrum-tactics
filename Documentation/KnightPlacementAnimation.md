# Knight placement animation

Milestone 10E.2.1 stages successful ordinary knight placements after automatic camera movement. In local or Versus CPU play, a Main turn can animate both factions at once. The coordinator uses the resolved choices and the authoritative before and pre-support boards. It stages only knights placed on empty cells. A knight subsequently removed by Knight Support can materialize before final publication shows the resolved grave. Draft, capture, castle conversion, collision, ordinary sprite synchronization and match setup retain their existing reveals.

## Playtest

1. Start a match and finish the draft. Place a knight on an empty marked square during Main. On **Blockhouse**, try a legal placement just north of the lake and inspect the reflection and touchdown. On **Great Divide**, check placements next to forest. Local Multiplayer lets you choose two distinct placements in the same round.
2. Try **Settings → Turn animations** and the **Animation speed** slider at 1.0×, 1.7× and 3.0×. Confirm the value survives toggling and restarting the app. Disable animations and check that the board is playable immediately after resolution.
3. On Android, zoom in before the last submission so a resolved action is outside the visible area. The camera should frame the actions first and retain its resulting pose. Review both orientations and the stationary ground cue at high zoom.
4. On Windows, open **F12 → Knight Placement Animation**. Try zero elevation for a pure fade, adjust star size and emission, or reset the section. The next placement uses the updated tuning without restarting the match. **Turn Animation Timing** controls the same saved preference as Settings. There is no isolated preview panel.

For a reproducible two-human Classic turn on Blockhouse, draft A1/H1, D2/E6 and A7/H7, with Player One choosing the first coordinate in each pair. In Main, choose E2/G1. The red knight at E2 reflects into the water and the blue knight at G1 settles simultaneously.

## Provisional defaults

| Component | Starting value |
| --- | --- |
| Base duration at 1.0× | 400 ms |
| Fade-in | 300 ms, smoothstep |
| Touchdown | 400 ms, quadratic ease-out from 3% of tile height |
| Ground cue | A fixed destination shadow with a peak opacity of 19%, returning to the usual artwork at touchdown |
| Sparkles | Five four-pointed pale yellow stars (`#FFF0AD`) per placement |
| Star size and peak intensity | 6% of a tile, with up to 30% size variation and 90% peak intensity |
| Star timing and travel | 300 ms lifetime, up to 100 ms of stagger, up to 12% of a tile outward and 9% upward |

The F12 component durations are authored against the 400 ms base. Changing the base stretches or compresses that timeline, while the component controls adjust it independently. The longest enabled visual component determines completion. The supported debug ranges keep a placement under the 3-second watchdog at 1.0×. The [shared turn clock](BattlefieldCamera.md#shared-turn-animation-timing) applies player speed once to the whole timeline.

## Rendering and lifecycle

The primary group stages the two affected cells using the existing retained sprite projection and faction materials. A surviving sprite keeps its ordinary idle phase and lands at the same center, scale and opacity as a standing knight. Reduced motion keeps the original static material and uses the immediate reveal path. Turning off finite animations does not change idle animation speed. The brief shadow is grounded and fades as the knight approaches its final position. It is separate from the knight texture.

The camera transform and clip carry sprites, shadow and particles together. The two procedurally generated textures are cached, and at most two reusable canvas nodes draw the particles and shadows. Star variation derives from cell coordinates and particle index. Frames update sprite transforms and up to two reflection uniforms. The water lookup updates at the projection boundaries. The normal reflection approximates the idle silhouette, and the foreground forest and bridge masks use the grounded piece footprint during the small descent. Existing opponent feedback and scores appear on final publication.

## Verification

`Tests/Presentation/KnightPlacementReview.gd` runs the real scene with controllable presentation steps and a native renderer. Set `CASTRUM_PLACEMENT_SCREENSHOTS` to an existing directory to collect fitted and zoomed captures. The review checks retained sprite identity and reflection textures, live speed and settings, reflection opacity, camera ordering and interrupted cleanup. Managed tests cover the 21 legal speeds, saved preferences, the unscaled watchdog and selection of authoritative placements.

The Windows GTX 1060 Compatibility run passed the placement, camera, idle animation, retained pieces, forest overlap and bridge reviews. The local and seeded CPU presentation regressions passed, and the x64 debug export launched on Blockhouse. Physical Android usability and the artistic defaults await owner playtesting. Comprehensive native benchmarks and broader verification are deferred to 10E.5.
