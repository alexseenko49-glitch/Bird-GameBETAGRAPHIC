# Photorealistic world, 7 new maps, cases and UI: plan and contracts

## What is wrong today (Extreme screenshot, forest_valley)
Not shadows and not anti-aliasing. (1) Leaves are single flat polygons about 1 m wide with painted edges. (2) Trunks are bare poles.
(3) The ground is one flat painted texture with a few identical tufts; real forest floor is fully covered (litter, twigs, moss, grass of
several species, stones). (4) All colours are saturated, hand-painted, without roughness variation. (5) Every surface has the same scale.
So: real scanned materials and vegetation first, then light transport, then camera. More shadow maps / MSAA are not the goal.

## Asset rule
CC0 only (Poly Haven, ambientCG; both CC0-1.0, reachable from here). Every downloaded asset: source URL, author, licence in
`ASSET_CREDITS.md` + `assets/nature/SOURCES.json`. Raw downloads stay outside the repo; only processed files ship. Total addition to the
package <= 350 MB, repo files < 50 MB each. Nothing from Quixel, Sketchfab, game rips or image search.

## Contract: files
- Surface set `assets/nature/ground|rock|bark/<name>_{albedo,normal,orm}.jpg|png` (orm: R occlusion, G roughness, B height), 2K for
  hero sets, 1K else; low presets sample smaller mips.
- Foliage atlas `assets/nature/foliage/<name>_{albedo(alpha),normal,trans}.png` with dilated colour under alpha.
- Mesh `assets/nature/models/<name>.bgm` (own compact binary, quantised, little endian) written by `tools/models/gltf_to_bgm.py`: LOD0..LOD3
  + billboard impostor; submeshes with material names. Loader `src/BirdGame/Content/Environment/BgmModel.cs`.
- `NatureKit` (`Content/Environment/NatureKit.cs`): `Get("spruce_a")`, tags (tree, bush, grass, flower, rock, deadwood, cactus, palm...),
  size, trunk collision radius, perch points, per-preset LOD. Maps only use this API.
- Material additions (Graphic Agent): `Material.Orm`, foliage translucency map, terrain layers with ORM + height blending (4 -> 6 layers).

## Maps (all new ones derive from ProceduralWorld)
| id | Name (en / ru) | Idea |
|---|---|---|
| amber_canyon | Amber Canyon / Янтарный каньон | red sandstone canyons, arches, mesas, dry river, cacti |
| gull_coast | Thousand Gull Coast / Берег Тысячи Чаек | sea cliffs, stacks, dunes, lighthouse, surf |
| ashen_peak | Ashen Peak / Пепельный пик | volcano, black basalt, lava glow, steam, burnt trees, green pockets |
| lavender_hills | Lavender Hills / Лавандовые холмы | rolling lavender rows, stone walls, cypress, old mill |
| coral_crown | Coral Crown / Коралловая корона | turquoise atoll, palms, white sand, jungle core, waterfalls |
| ruby_autumn | Ruby Autumn / Рубиновая осень | maple and birch in full autumn around a still lake, mist |
| sunfire_savanna | Sunfire Savanna / Саванна Огненного Солнца | tall golden grass, acacias, kopjes, water holes, low sun |
New `Region` values are appended (saves/network): Canyon, Coast, Volcanic, Lavender, Tropics, Autumn, Savanna.

## Rendering for Super/Extreme (Graphic Agent)
Physically based chain: scanned PBR inputs -> sky/sun in physical ratios -> image based lighting from captured probes -> diffuse GI with
colour bleeding -> correct foliage transmission -> temporal AA/upsampling for alpha foliage -> filmic camera (exposure, tone, bloom, DoF only
in photo/menu views). Other presets get the new assets and the same tone curve, without the expensive passes. OpenGL 3.3, no compute.

## Stages
1. Kit + renderer + cases + UI/arena (parallel). 2. Forest Valley converted = reference, Lead review against forest photos. 3. Other two old
maps + 7 new maps. 4. Performance, previews, before/after sheets, build.

## Usage notes for map builders (from the Graphic Agent and 3D Agent A)
- **NatureKit**: override `SetupKit(kit, cover)`: `KitSets[(int)PT.X] = kit.Set(...)` (empty array hides the type), add `CoverLayers` (render-only
  ground cover). Terrain: `NatureTerrain.Create(engine, snowLayer, "ground set", "rock:set", ...)`. Example: end of `World/ForestValley.cs`.
- **Sea**: `Kind = Water`, `Material.Waves` = wave height m (0.4 lagoon, 1.0 coast). Vertex R = depth (0 beach .. 1 from ~6 m), G/B = direction to
  the beach * 0.5 + 0.5. Cells 2-3 m near the player. `WaterScatter`/`WaterAbsorb`: lagoon (0.02, 0.16, 0.17)/0.25, cold ocean (0.006, 0.035,
  0.05)/1. Foam and wet sand are automatic; collision uses the mean height.
- **Lava**: `Kind = Lava`, UV in metres, v = flow direction, `FlowSpeed` m/s, `Emissive = Vector3.One`, no shadow.
- **Heat haze**: `Kind = HeatHaze`, `CastShadows = false`, vertical quads, vertex alpha = strength (0 at the edges); invisible on Low.
- **Air**: `Lighting.HazeTint` (ash (1, .85, .7), desert (1.05, .95, .82)), `FogDensity`, `LightShafts` 0-1, `CloudCoverage` > 0.75 = overcast,
  `ExposureBias` per map. By day from Medium up sun/sky/ambient colours come from the sun direction (the colour fields act at night and on Low).
