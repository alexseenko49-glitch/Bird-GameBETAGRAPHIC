# Realistic birds: analysis, plan, contract

Goal: anatomically believable birds. The bald eagle is the quality reference; other species follow only after it is accepted.

## Why the old birds look like plastic balls (measured in the code)
1. `BirdBuilder.MakeHeadShape`: every species' head is one superellipse loft (an ellipsoid). There is no skull, brow, orbit, lore or cheek.
2. The bill is a separate mesh pushed onto that ellipsoid, narrower than the head; there is no skull-to-bill transition and no gape.
3. The eye is a whole sphere plus a torus ring on the surface: a bead. No socket, no lids, no brow shadow.
4. Eye, bill, skin and plumage share one material and one tiled `feather_detail` texture, which gives the "fish scale" grid.
5. About 60 opaque 2-triangle tufts on the whole head. No feather has an alpha edge, so nothing looks like plumage.
6. `BirdQuality.Hi` (Low/Medium presets, Medium = default!) has `FaceDetail = false`: most players never saw the detailed face.

## Architecture
**Geometry (3D Agent, `Content/Models`)**
- `BirdHeadProfile`: per-species curves along the head axis (dorsal line, ventral line, half width, height of widest point, section
  squareness), written per species from side/top photos, plus sculpt features: brow ledge, orbit pit, lore hollow, cheek/auricular
  bulge, chin, gape.
- The head runs continuously into the bill: at the feather line head and bill sections match (C0, near C1). The bill is defined by
  culmen, tomium (cutting edge) and gonys curves + width curve; cere, nostril, gape flange reaching back below the eye.
- Eye: a cornea cap seated INSIDE an orbit; upper and lower lid geometry covers part of it; raptors have the brow ledge over it.
- Plumage: layered alpha-tested feather cards in rows, following a per-species flow field (short on lores/forehead, longer on
  crown/cheek, lanceolate hackles on nape/neck), clustered so they break the silhouette. A card is 2-6 triangles, slightly curved.
- All near-LOD birds in EVERY preset use the new head; presets only change card count and segment count.

**Surface id contract (vertex colour alpha; `MaterialKind.Bird`)** - one material, one draw per part as before:

| alpha | region | UV meaning |
|---|---|---|
| 1.00 | under-plumage / solid body surface | u along feather flow, v across, in FEATHER units (1 = one feather) |
| 0.95 | iridescent feather card | as 0.90 |
| 0.90 | feather card | u 0 base -> 1 tip, v k..k+1 across (k + 0.5 = shaft; whole number k = barb pattern of this card) |
| 0.85 | iridescent solid plumage (under 0.95 cards, distant models) | as 1.00 |
| 0.75 | bill / claw keratin | u 0 base -> 1 tip, v around |
| 0.60 | bare skin: cere, lids, gape, legs | metres-ish, isotropic |
| 0.50 | eye | u radial: 0 centre, 0.5 pupil edge, 1.0 iris edge, >1 sclera; v = angle / 2pi |
| 0.35 | plain lit surface: accessories, effects | any |

Iridescence costs no extra vertex data: vertex RGB = the colour seen **face-on in good light**, strength = its **saturation** (grey, black and
white vertices look like ordinary plumage, so fade the patch out by desaturating). At a glancing angle the hue moves towards blue / violet
(green -> blue -> violet, purple -> red -> bronze, up to about 80 degrees); without direct light the patch gets dark and keeps a dull sheen. Use bright, saturated
colours (sRGB like all vertex colours): mallard head (0.05, 0.55, 0.25), pigeon neck (0.15, 0.6, 0.35) with (0.6, 0.2, 0.55) below it, peafowl (0.05, 0.25, 0.8).

Ids are read flat per triangle, tolerance +-0.02: never share a vertex between two regions and never interpolate the alpha. Vertex RGB is the base colour (iris colour for the eye). Vertex AO is not available: bake into RGB sparingly.
`BirdSurface` (static constants, `Content/Models/BirdSurface.cs`) holds the numbers. Until a species is converted it emits alpha 1.0
everywhere and must still render acceptably.

**Shading (Graphic Agent, `BirdEngine/Graphics`, `assets/shaders`)**: `MaterialKind.Bird` = variant `BIRD` of the lit shader:
- feather card: procedural vane/barb structure, shaft, ragged alpha edge, tip fray; soft wrap diffuse + sheen, thin-feather transmission
- under-plumage: broken-up staggered feather rows, never a visible regular grid
- keratin: smooth GGX with fine growth striation and wear at the tip; skin: soft, slightly rough
- eye: iris fibres, limbal ring, dark pupil, wet cornea (sharp sun glint, sky reflection), darker towards the upper lid
- distance: feather detail fades to its mean before it aliases.
- Lighting audit: no new shadow systems. Check AO/contact/shadow maps for double darkening.

**Integration (Code Agent)**: measurement harness, LOD, culling, budgets, skins/accessories compatibility, then gameplay data of new species.

## Budgets (near LOD, one bird)
Low 6k, Medium 12k, High 20k, top 35k triangles; still <= 30 draws. Distant LOD <= 600. A 5v5 match and the forest scene must not
lose more than 10 % frame time against the baseline in `docs/BIRD_PERF.md`. No new presets, no "HD" modes.

## Stages
1. Baseline screenshots + performance. 2. Eagle. 3. Lead review against the reference photo from front, 3/4, side, in front/back/overcast
light. 4. Other existing species. 5. New species, each with its own profile. 6. Final performance + before/after.
