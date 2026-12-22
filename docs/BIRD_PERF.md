# Bird performance: baseline and level of detail

Repeat with `tools/perf/bird_perf.sh [BirdGame.dll]` (needs a net8.0 build and Xvfb; all nine runs took 2 min 9 s on the busy machine described below, the six Medium and High runs 45 s). Views, all on `forest_valley`, player = eagle, 640×360:
**spawn** = the first view of a new game, **flock** = 40 NPCs of all species 4–34 m in front of the player (`--set npcdemo=flock`),
**match** = local 5v5 6 s after the start (`--set mode=ranked5v5 --set matchseed=1`).
`--set perf=1` renders alternate frames without birds; "birds only" is the exact difference and covers all passes, including the player's bird and the shadow cascades.

**What the numbers mean.** Draw calls and triangles are exact. In repeated runs of one build only the match varied, by about 40 triangles at most. The time columns come from software OpenGL (llvmpipe) on a 4-core machine that was running
other jobs (load 10–13); identical work varied by a factor of two and more, so they say nothing about real GPUs and **cannot** verify the plan's 10 % limit. That needs an idle machine with a real GPU.

## Baseline (commit 3931e4b, before the realistic birds)

| Preset | View | Draws | of which shadow | Triangles | Birds: draws | Birds: shadow draws | Birds: triangles | NPCs drawn / far model | ms with / without birds (relative only) |
|---|---|---|---|---|---|---|---|---|---|
| Medium | spawn | 231 | 100 | 577,612 | 35 | 16 | 14,864 | 4 / 4 | 343 / 262 |
| Medium | flock | 844 | 407 | 725,044 | 648 | 323 | 162,296 | 42 / 22 | 342 / 250 |
| Medium | match | 470 | 223 | 665,964 | 272 | 137 | 106,560 | 2 / 2 | 332 / 265 |
| High | spawn | 395 | 227 | 1,306,984 | 58 | 37 | 44,844 | 6 / 6 | 513 / 636 |
| High | flock | 1,935 | 1,254 | 2,143,206 | 1,598 | 1,064 | 881,066 | 45 / 13 | 818 / 835 |
| High | match | 782 | 485 | 1,608,216 | 437 | 293 | 333,844 | 5 / 5 | 538 / 546 |
| Extreme | spawn | 764 | 578 | 8,989,345 | 99 | 78 | 90,656 | 10 / 10 | 10,419 / 9,734 |
| Extreme | flock | 3,960 | 3,135 | 10,962,467 | 3,295 | 2,635 | 2,063,778 | 46 / 6 | 9,867 / 6,907 |
| Extreme | match | 1,614 | 1,220 | 12,244,949 | 724 | 588 | 612,584 | 9 / 9 | 3,343 / 7,529 |

The baseline build is that commit plus the measurement hooks only (`GameScene.Perf.cs`, `npcdemo=flock`, `matchseed`).

- A near bird costs about 15 draw calls **per pass**: on High (2 cascades) that is about 45, on Extreme (4 cascades) about 75. In a flock the birds cause about four fifths of all draw calls; the shadow share of those is 50 % on Medium, 67 % on High and 80 % on Extreme.
- In the spawn and match views the birds are 1–21 % of the triangles, but the realistic models are allowed 6–35k triangles each (before: NPCs up to 2.5k, or 8k on High and above; playable birds 6k / 16k).

## How birds were culled and switched before

- Frustum: every NPC, fighter and remote player is tested with a 2 m sphere before it is submitted. A bird that is off screen is therefore in neither the main nor the shadow pass (its shadow disappears with it). The player's bird is always drawn.
- NPCs used the full model up to 40 m (Low, Medium), 50 m (High, Ultra) or 60 m (Super, Extreme), at most 12 / 20 / 32 / 44 / 44 of them; beyond that the 600-triangle model, instanced, up to 200 m (260 m Super and Extreme), or half the view distance if shorter.
- The switch ignored the size of the bird: at 40 m on a 1080p screen an eagle covers about 20 pixels, a robin about 4.
- Match fighters and other players always used the full model, at any distance.

## The scheme now (`Rendering/BirdLod.cs`)

Species with an intermediate model (`BirdModels.Build(id, look, BirdModels.MidLod)`: same parts, pivots and wing variants, about 3k triangles) choose by **size on screen**:

| | Low | Medium | High, Ultra | Super | Extreme |
|---|---|---|---|---|---|
| (effects quality) | 0 | 1 | 2 | 3 | 4 |
| Full model from (pixels) | 120 | 100 | 90 | 75 | 65 |
| Mid model from (pixels), below: distant model | 14 | 12 | 11 | 10 | 9 |
| Triangle budget for full models, one pass, without the player's bird | 24k | 60k | 140k | 280k | 350k |
| Full + mid NPCs at most | 12 | 20 | 32 | 44 | 44 |

- Size = max(height, length, half wingspan). The screen height is clamped to 720–1440 lines. A 1 m eagle at 1080p on Medium is full up to 7.7 m and mid up to 64 m; a 20 cm robin 1.5 m and 13 m.
- Hysteresis 15 % on both thresholds, and newcomers may only use 85 % of the budget, so birds at a border do not flicker.
- Match fighters and other players are served first, never use the distant model (it has no combat poses), and are always full when very close.
- Species **without** a usable mid model keep the old rule exactly. Checked: on Medium and High all three views had the same draw calls and triangles as the baseline (match: within that noise). Extreme was not compared.

### Worst case tried: every bird is the new eagle (work in progress on 2026-12-22)

| Preset, view | Bird triangles, old rule | Bird triangles, new scheme | Bird draws, old → new |
|---|---|---|---|
| Medium flock | 535,760 | 191,708 (−64 %) | 676 → 676 |
| Medium match | 202,440 | 72,362 (−64 %) | 283 → 285 |
| High flock | 1,972,200 | 378,024 (−81 %) | 1,590 → 1,590 |
| High match | 510,592 | 137,730 (−73 %) | 428 → 430 |

With the scheme the birds cost fewer triangles than the baseline birds on High (881k and 334k) and in the Medium match (107k); the Medium flock is 18 % higher (162k → 192k). The scheme does not reduce draw calls.

## Open: draw calls and shadows

Draw calls are the remaining cost, and two thirds of them on High are shadow draws of bird parts. The fix needs one flag in the renderer (Graphic Agent): `Material.ShadowOnly` = skip the main pass, draw in `RenderShadowPass`.
Then all birds except the player's and the few nearest can cast with the instanced distant model (`BirdModelCache.DrawLod`) while their visible parts use `CastShadows = false`. Estimated for the High flock: about 1,000 of 1,064 bird shadow draws saved.
The distant pose set has no combat poses, so match fighters in the foreground should keep their own shadow.

## Final numbers after the realistic birds (all species converted, 2026-12-22)

Same script and views as the baseline. Frame times are software rendering on a busy machine: ignore them.

```
                           whole frame         |      birds only (+)       |
preset   view    draws  shadow      tris |  draws  shadow      tris |  npcs  far       ms  ms-bare
medium   spawn     233     101    587018 |     37      17     24246 |     4    4      213      176
medium   flock     346     116    653433 |    150      32     90661 |    41   32      228      199
medium   match     336     130    612678 |    138      44     53274 |     2    2      239      244
high     spawn     391     225   1325234 |     54      35     64528 |     7    7      563      441
high     flock     608     255   1433914 |    271      65    173208 |    42   24      568      646
high     match     528     280   1375162 |    183      88    100652 |     4    4      644      358
```
