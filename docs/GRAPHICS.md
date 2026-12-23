# BIRD ENGINE — Graphics (renderer, post-processing, particles, UI)

Owner: Graphics agent. Code: `src/BirdEngine/Graphics/**`, `src/BirdEngine/UI/**`, shaders `assets/shaders/**`.
Target: **OpenGL 3.3 core / GLSL 330** (Windows 7 DX10-class GPUs and newer). No compute, no SSBO,
no `layout(binding)`, no GL 4.x calls, ASCII-only shaders. Also runs on Mesa llvmpipe (Xvfb screenshots).

## Frame pipeline (`SceneRenderer.End`)

1. Particles (CPU). **Light of the frame** (`Atmosphere.cs`, Medium and up, by day): one lookup texture with the sky radiance (single scattering of
   Rayleigh, Mie and ozone + an estimate of the higher orders), recomputed a few rows per frame when the sun moves. Sun colour, sky, shade and
   haze all come from it. At night and on Low the colours of `Lighting` are used.
   **Night**: `TimeOfDay` drives it, not `SunDirection` (the scenes put the moon there once the sun is 3 degrees down). The sun light fades to
   zero before that switch and the moon light rises after it, so nothing jumps. Moon (0.7 degrees, phase), stars and Milky Way are in
   `clouds.glsl`; the ray-marched clouds keep running with the moon as light; `nightEye` in `tone.glsl` takes colour out of dim surfaces.
2. **Sun shadows**: cascades in a depth array (`Material.CastShadows`, `Material.ShadowOnly`, bird cut-outs in cascade 0 only).
3. **Sky visibility** (Super / Extreme, `SkyVisibility.cs`): depth + colour of the surroundings from one of 24 sky directions per frame (256 x 256),
   averaged into a 48 x 16 x 48 grid (84 x 28 x 84 m) around the camera. Gives the share of the sky each point sees and the leaf-coloured light
   that comes through the canopy instead: forest interiors are interiors. All 24 directions are rendered at once after a jump.
4. **Opaque pass**: GGX + Lambert, ambient = sky x visibility + canopy light + one bounce from the ground (colour = mean of the terrain layers
   nearby). On Super / Extreme it also writes motion vectors (camera, wind, moving parts) and albedo.
   Plants and twigs between the camera and the followed bird dissolve (`SceneRenderer.FocusPosition/FocusRadius`, `Mesh.FadeCore`, `clearView` in
   `lit.frag`); trunks over 25 cm, logs and stone stay, shadows are unaffected.
5. Sky; **clouds** (`CloudDome.cs`, Medium and up by day): cumulus and cirrus ray-marched into one hemispherical picture (768-1536 px), one of 48 strips per
   frame, averaged with the previous picture and moved with the wind in between; also seen in water. Then a colour + depth copy, **water / heat haze / translucent** (back to front), particles.
6. Super / Extreme: **screen-space light** (`ssgi.frag`, half size: occlusion 0-2 m and one bounce of what is visible), **sun-lit air** (`air.frag`,
   half size: the view ray marched through the shadow cascades), both applied in `resolve.frag`; then **temporal anti-aliasing** (`taa.frag`,
   16 sub-pixel offsets, variance clipping). It replaces MSAA; the alpha test of leaves and feathers is spread over frames.
7. High and up: automatic exposure (70 % adaptation). Bloom = 4-5 % of the light, no threshold. **AgX** display transform (`tone.glsl`, all presets).
   FXAA / MSAA on Medium to Ultra. No vignette, grain, chromatic aberration; sharpening only as the mild `restore` on Extreme.

**Photo light (Super / Extreme).** `toneMapPhoto` in `tone.glsl` replaces the flat AgX base: mid grey 0.18 -> code 106, 1.0 -> 209, 8 = white, saturation
taken from reference photos; exposure adapts by 55 % (snow stays white, a forest dark), bloom is 1.75 % of the light, sunlit snow is no longer compressed.
Extreme only: clouds 2048 px in 96 strips, marched with adaptive steps (`torn()` in `cloud_dome.frag`: edges torn down to 15 m, neutral blue-grey bases);
occlusion out to 420 m; crowns beyond the sky-visibility grid see 58 % of the sky; leaves mirror 30 % of the sky; no visible beams at midday (they come
with the mist); narrower resampling and alpha dither in the temporal pass, mip bias -1 and a ring-free `restore` of local contrast in `composite.frag`.
All of it is gated by the temporal chain or `uDetail` / `uFine`; High was checked pixel by pixel and is unchanged.

**Plants (Super / Extreme).** Distant trees are view-dependent impostors: one quad per tree that turns to the camera (`impostorVertex` in `wind.glsl`,
`Material.Wind = -1`), with 8 directions x 2 heights per variant in `assets/nature/models/tex/sheet_*` (albedo; normal + gap occlusion in blue), baked from
LOD0 by `tools/models/nature/impostors.py` and dissolved into each other. The old crossed cards only cast the shadow. `leafColor` in `lit.frag` darkens the
- Lavender Hills on Super / Extreme: past the ground cover the row cushions carry the violet of the flowers (vertex colours, `LavenderHills.Rows`), cut rows are uneven. Amber Canyon keeps its approved look (`NatureKit.ScanColours`, `uFrozen` in `lit.frag`): compare `m_canyon` when shared plant or light code changes.
greens to photo values and gives each plant its own colour from a position hash (`vVary` in `lit.vert`, render only). `NatureKit.Lush` is the C# gate;
`NatureKit.ScanColours` (foliage `Material.Frozen = 1`) switches all of it off for one map: Amber Canyon. High was checked pixel by pixel and is unchanged.

If a temporal target or shader is not supported, Super and Extreme run like Ultra.

**Air:** `Lighting.FogDensity` 0.0025 = clear day (about 37 km visibility), extinction grows with its square (0.005 = 9 km). The default ground mist
(`FogHeightDensity` 0.0012) exists only in the morning; what a map adds on top of 0.0012 stays all day.

**Cost** (llvmpipe, CPU time per frame, Forest Valley start with the 0.3 content, 1280x720, against the renderer before the world stage): Low 0.8x,
Medium 1.0x, High 1.05x. Software renderers get uncompressed textures: decoding BC blocks in software doubles the frame time, hardware does it for free.

## Materials

| Kind | Inputs |
|---|---|
| Lit, Foliage | `Orm` (R occlusion, G roughness, B height; replaces `Roughness`), `Parallax` (UV units, Lit, Super / Extreme within 14 m), `Transmission` (leaf light, sRGB) |
| Terrain | 4-6 `Layers` / `LayerNormals` / `LayerOrms` / `LayerUVScale` (repeats per metre) / `LayerRelief` (m), `SnowLayer` (-1 = none). Weights: vertex colour = layers 0-3, vertex UV = layers 4, 5 when there are more than 4. Packed into two texture arrays at the first draw (`TerrainTextures.cs`). Height blending, no visible tiling (High and up), side projection on cliffs, wet shores at the four nearest waters |
| Terrain on Super / Extreme | `photo` branch of `terrain.glsl`: seven octaves of sloped noise (1-92 m, each ends at two pixels) give relief, clefts and colour patches at any distance; layer borders torn by the same field; bare rock on steep ground, strata on bedded rock, stones on earth, dimples and ripples on sand, sastrugi on snow, litter and shade where trees stand (`ProceduralWorld.TreeShade`, carried as normal length - 1). `LayerKind` = what a layer is, `LayerGrade` = natural mean colour (linear) + contrast, applied when the arrays are packed; both set in `NatureTerrain` |
| Water | `Waves` (m; 0 = lake), `WaterScatter`, `WaterAbsorb`. Sea: vertex colour R = depth, GB = direction to the beach. Screen-space reflections on Super / Extreme, otherwise sky + canopy. Super / Extreme: slope mostly in short ripples, net-like foam in broken lines, light net on shallow bottoms |
| Lava | UV in metres, v = flow; `FlowSpeed`, `Emissive` |
| Smoke | mesh from `SmokeColumn.Build(vent, radius, puffs, seed, material)`; `SmokeHeight`, `SmokeDrift`, `SmokePeriod`, `SmokeRadius`, `SmokeGlowHeight`, Tint = colour, Opacity = density of a puff, Emissive = glow from below. Fades softly against the ground |
| HeatHaze | vertex alpha = strength; needs the scene copy (not on Low) |

Texture files under `/nature/` and `/terrain/` (from 256 px): mip chain built on the CPU, cut-outs keep their coverage, compressed by the driver on
upload: BC1 / BC3 with `EXT_texture_compression_s3tc`, normals BC5 (core). Without S3TC they stay RGBA8. Normal maps: z is rebuilt from x, y.

`SceneRenderer.AddGlow(position, reach, colour)`: warm light of lava or fire, any number per frame, the 8 most important near the camera are used (Medium
and up, no shadows). `SceneRenderer.LandToHorizon` (set in every world Render) + `LandDistance`: ground, sea and landmarks reach the horizon on all
presets while trees and props dissolve at the view distance. A map with a sea continues it to the horizon in the sky shader (`farSea`).

## Presets (GraphicsSettings → renderer)

| Setting | Low | Medium | High | Ultra | Super (0.2) | Extreme (0.2.1) |
|---|---|---|---|---|---|---|
| Shadows (`ShadowQuality`) | off | 1 cascade 1024², 4-tap PCF, 70 m | 2 cascades 2048², 8-tap, 140 m | 3 cascades 2048², 16-tap Poisson PCF, 220 m | 4 cascades 3072², 16-tap per-pixel-rotated Poisson (wider penumbra), cascade blending, 340 m | 4 cascades 4096², **PCSS** (16-tap blocker search + 32-tap filter), 520 m |
| Render path | **forward straight to back buffer**, tonemap in shaders | HDR16F FBO + post | + auto exposure | + auto exposure | + sky visibility, screen-space light, sun-lit air, temporal AA | as Super with more steps, 2K terrain arrays (x64), relief 14 steps |
| Anti-aliasing | off | FXAA | FXAA | MSAA 4x (FBO) | temporal | temporal |
| Bloom | off | 4 mips | 6 mips | 6 mips | 6 mips | 7 mips |
| Terrain (`uDetail`) | 0: one sample per layer, 512 px | 1: + normals, cliffs, far scale, 1K | 2: + no tiling | 2 | 3: + relief 8 steps | 4: relief 14 steps, 2K |
| Material normal maps | off | on | on | on | on | on |
| Snow sparkle | off | on | on | on | on | on |
| Clouds | 2 octaves | 2 octaves | 2 octaves | 2 octaves | 3 octaves + light march (self-shadow, silver lining) + cirrus layer | 5 octaves, 3-step light march, powder, sun disc + corona |
| Particles budget / ambient density | 600 / 35 % | 1500 / 65 % | 3000 / 100 % | 3000 / 100 % | 5000 / 130 % | 9000 / 180 %, soft particles |
| `DetailDensity` / `DetailDistance` (for world code) | 0.4 / 45 m | 0.7 / 75 m | 1.0 / 110 m | 1.0 / 110 m | 1.0 / 170 m (`DetailSpawnScale` 1.5, `LodDistanceScale` 1.6) | 1.0 / 260 m (`DetailSpawnScale` 2.2, `LodDistanceScale` 2.6) |
| View distance (`camera.Far`, fog fade) | 250 m | 400 m | 600 m | 900 m | 1400 m | 2400 m |

`ApplySettings(GraphicsSettings)` applies all of this live (shadow map re-created, FBOs re-created on the next frame).
Texture quality changes apply to textures loaded afterwards (AssetManager caps sizes at load time).

### Measured on Mesa llvmpipe (software rasterizer, 1280x720, menu scene, fallback scenery)

| Preset | ms/frame | draw calls (shadow) | triangles | note |
|---|---|---|---|---|
| Low | ~107 | 99 (0) | 126k | direct path, no shadows/post |
| Medium | ~313 | 301 (128) | 333k | HDR + FXAA, 1x1024 shadows |
| High | ~524 | 446 (255) | 522k | HDR + FXAA, 2x2048 shadows |
| Ultra | ~1148 | 644 (453) | 769k | MSAA 4x (very expensive in software), 3x2048 shadows |

(llvmpipe is CPU-only; real GPUs are 1-2 orders of magnitude faster. Ratios are what matter: Low is ~3x cheaper than Medium, ~10x cheaper than Ultra.)

### Measured 0.2 (llvmpipe, 1280x720, menu with the real ForestValley, UI hidden)

| Preset | ms/frame | draw calls (shadow) | triangles | note |
|---|---|---|---|---|
| Low | ~80 | 148 (0) | 183k | direct path |
| Medium | ~325 | 338 (163) | 531k | HDR + FXAA, 1x1024 |
| High | ~434 | 504 (278) | 1218k | HDR + FXAA, 2x2048 |
| Ultra | ~1510 | 759 (481) | 2183k | MSAA 4x, 3x2048 |
| Super | ~2015 | 1042 (718) | 2930k | MSAA 4x, SSAO + shafts, 4x3072 |

Re-measured 0.2.1 (same setup; the scene now has the denser Super/Extreme vegetation of the Model agent's world code):

| Preset | ms/frame | draw calls (shadow) | triangles | note |
|---|---|---|---|---|
| Super | ~2090-2160 | 1069-1101 (739-771) | 4565k | MSAA 4x, SSAO + shafts, 4x3072 |
| Extreme | ~4075-4235 | 1207-1223 (871-887) | 7590k | MSAA 8x requested (llvmpipe clamps to 4x), full-res SSAO, PCSS 4x4096, 2400 m view |

Extreme is ~2x Super on llvmpipe; most of the extra cost is the 2.2x vegetation (+65 % triangles), the 4x4096 shadow
cascades (+15 % shadow draws over a 520 m range) and the full-resolution SSAO/shaft pass.

HD texture naming (agreed with the Texture agent): `assets/textures/<dir>/<name>@hd.<ext>` next to the normal file; the loader
(`AssetManager.HdVariant`) tries the same extension, then `.png`, then `.jpg`. Only used at TextureQuality 3.

## Bird material (`MaterialKind.Bird`)

`new Material { Kind = MaterialKind.Bird, Roughness = 0.7f }`; shaders `bird.glsl` and `feather.glsl` (variant `BIRD` of `lit.frag`, and of the
shadow caster). Vertex colour RGB = base colour, alpha = surface id, read **flat** per triangle (never share a vertex between two ids):

| alpha | surface | UV | shading |
|---|---|---|---|
| 1.00 | under-plumage | feather units, u along the feather flow | disturbed overlapping rows, no regular grid |
| 0.90 | feather card | u 0 base..1 tip, v k..k+1 across (whole number k = barb pattern) | outline, splits, shaft and barbs cut and shaded procedurally; wrapped diffuse, transmission |
| 0.95 / 0.85 | iridescent card / solid plumage | as 0.90 / 1.00 | vertex colour = colour seen face-on, its saturation = strength; hue moves towards blue at glancing angles |
| 0.75 | bill, claws | u 0 base..1 tip, v around | chalky wear, faint growth lines, thin warm edges and tip, smooth GGX |
| 0.60 | bare skin | - (part space) | fine pebbling, soft light |
| 0.50 | eye | u 0 centre, 0.5 pupil edge, 1 iris edge; v = angle / 2 pi | iris below a refracting wet cornea, lid shadow |
| <= 0.40 | plain | any | ordinary lit surface with `Roughness` / `Metallic` |

- White plumage in direct sun is exposed about half as bright as the scene, so feathers keep their relief; shade and overcast are unaffected.
- `Albedo` is only for skin patterns, applied to plumage ids only (`PatternScale` = tiles per metre in part space, 0 = by UV). `Normal`, `AlphaCutoff`, `Rim`, `NormalStrength`
  and `VertexAO` are ignored; always double-sided. `Emissive`, `Opacity` and `Metallic` work.
- Edges: alpha-to-coverage with MSAA, otherwise a derivative-sharpened cutoff. Every pattern fades to its mean before it can alias;
  `uDetail` 0 (Low) skips the barbs and rows.
- Translucent birds lay down depth first, so layered cards do not add up. Card cut-outs are alpha-tested in the first shadow cascade only.
- Shadows: `BirdGame.Rendering.BirdShadows` draws the instanced distant model with a `ShadowOnly` material for every bird that is small on screen;
  the player's bird, large birds and birds in a combat action cast their own (`BirdLodPolicy.OwnShadow`).

## Windows 7 / low-end fallback table

| Feature | Requirement | If missing / fails |
|---|---|---|
| Context | GL 3.3 core | Game shows the "update your GPU driver" message (Program.cs) |
| Shadow map | `DEPTH_COMPONENT24` 2D array + FBO complete | Shadows disabled (logged), lighting unchanged |
| HDR target | `RGBA16F` color-renderable | Falls back to RGBA8 LDR post (tonemap in shaders, no bloom) |
| Any FBO | FBO complete | Post-processing disabled for the session → direct forward rendering into the back buffer |
| MSAA FBO | `GL_MAX_SAMPLES` ≥ requested | Samples clamped; if the FBO fails → FXAA |
| Refraction copy | depth+color blit | Water falls back to alpha blending |
| Post shaders | compile/link | Post-processing disabled (logged) |
| Anisotropic filtering | `EXT/ARB_texture_filter_anisotropic` | Trilinear only |
| Optional textures | clouds / water normal / ice | Procedural runtime textures (clouds, water normal) or shader colors (ice) |
| Software GL | llvmpipe etc. (`GLDevice.IsSoftware`) | Works; use Low |

Low preset on an Intel HD 4000 class GPU: no shadow pass, no FBOs, single forward pass, ~100 draw calls in the menu.

## Public API additions (all source-compatible)

```csharp
// SceneRenderer
bool  IsVisible(Vector3 center, float radius);
int   CullInstances(Matrix4x4[] src, int count, Matrix4x4[] dst, float itemRadius, float maxDistance = 0);
float ViewDistance, DetailDensity, DetailDistance, FrameDelta, LastEndMs;
int   QueuedCount, ShadowDrawCalls;   bool ShadowsEnabled, PostProcessingActive;   string StatsText();
// Material (defaults keep the old look)
float NormalStrength = 1, AO = 1, Rim = 0, Sparkle = 0, Translucency = 0.6f, PatternScale = 0;  bool VertexAO = false, ShadowOnly = false;
// Lighting
void SetTimeOfDay(float t, float azimuthDegrees = 30);   // physically-inspired sun/sky/ambient/fog for a time of day
float FogHeightDensity, FogHeightFalloff, FogBaseHeight, CloudCoverage, CloudOpacity, WindStrength,
      Saturation, Contrast, BloomStrength, BloomThreshold, Vignette, BounceStrength;
Vector2 CloudSpeed, WindDirection;  Vector3 GradeGain, GradeLift;
// Camera
bool UseViewDistanceSetting = true;  Vector3 Right;
// ParticleSystem
void Clear();  int ActiveCount;  AmbientEffect Ambient;
// Misc
RenderTarget, ShadowMap, PostProcess, ShaderLibrary (#include support), ProceduralTextures, GLDevice caps.
```

Conventions: albedo PNGs are sRGB-authored and loaded with `srgb: false` (shaders linearize); `Lighting` sky/fog colors
are sRGB, sun/ambient colors are linear. Vertex color multiplies albedo; terrain vertex color = splat weights
(grass, snow, rock, dirt). Foliage sway scales with object-space height (origin at the ground). `Begin(time)` must
receive monotonically increasing time (wind, water, particles, clouds).

### 0.2 additions
- `SceneRenderer.LodDistanceScale`, `DetailSpawnScale`, `SuperDetail`; `PostProcess.Ssao`; `Lighting.AOStrength`, `Lighting.LightShafts`;
  `ShadowMap.MaxCascades = 4`.
- `ParticlePreset` appended: `HitSpark`, `FeatherBurst`, `StunStars`, `ChargeGlow`, `DodgeTrail`, `KnockoutPuff` (`SnowPuff` already existed).
- `UIRenderer.Assets`, `DrawQuad`, `DrawQuadCircleMasked`, `DrawTextureRotated`, `FillTriangle`; `ButtonStyle.Gold`.
- Game side: `BirdGame.UI.Minimap` (`Draw`, `DrawBigMap`, `CornerRect`, `Invalidate`), `MinimapMarker`, `MinimapMarkerKind`,
  `BirdGame.UI.LoadingScreen.Draw`, `BirdGame.Scenes.MapSelectScene(nextScene)`.

## UI toolkit (`BirdEngine.UI`)

`Gui` widgets: Button (+ keyboard-focus overload), Slider, Toggle, Selector, TextField, Panel, Label, Bar,
**Tabs**, **BeginScrollView/EndScrollView** (wheel, drag, clipping of drawing *and* hit-testing),
**Dialog** (modal OK / OK+Cancel, blocks other widgets automatically, Enter/Escape), **Tooltip**.
Signatures are listed at the top of `Gui.cs`. `UIRenderer` adds `DrawTextEx` (vertical gradient + letter spacing),
`DrawTextOutlined`, `FillSheen` (animated light sweep), `FillCircle`, `MeasureTextWidth`, `CurrentClip`.
