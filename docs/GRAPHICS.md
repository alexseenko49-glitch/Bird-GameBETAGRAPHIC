# BIRD ENGINE — Graphics (renderer, post-processing, particles, UI)

Owner: Graphics agent. Code: `src/BirdEngine/Graphics/**`, `src/BirdEngine/UI/**`, shaders `assets/shaders/**`.
Target: **OpenGL 3.3 core / GLSL 330** (Windows 7 DX10-class GPUs and newer). No compute, no SSBO,
no `layout(binding)`, no GL 4.x calls, ASCII-only shaders. Also runs on Mesa llvmpipe (Xvfb screenshots).

## Frame pipeline (`SceneRenderer.End`)

1. Particles simulated (CPU) with the frame delta derived from `Begin(time)`.
2. **Sun shadows** — cascaded shadow map in a `GL_TEXTURE_2D_ARRAY` depth texture (`sampler2DArrayShadow`).
   Cascades are bounding spheres of frustum slices (rotation-invariant) snapped to shadow texels (no shimmering).
   Casters are culled per cascade (instanced draws use their aggregate bounds); alpha-tested foliage casts cut-out
   shadows; wind is applied in the shadow pass too; `Material.CastShadows = false` is respected; `Material.ShadowOnly = true` draws in
   this pass only (a cheap stand-in that casts for a detailed object); small foliage
   (grass) only casts into the first cascade. Normal-offset + slope-scaled bias. Skipped when the sun is below the horizon.
3. **Opaque pass** — sorted by shader, then coarse distance (front-to-back), then material (fewer state changes, early-Z).
   Lighting: Lambert + GGX specular (energy split by Fresnel), hemisphere ambient + one bounce of sunlight in the colour of the local
   ground + sky specular with specular occlusion, AO (`Material.AO` or vertex-alpha AO with `Material.VertexAO`; ambient only),
   derivative-based normal mapping (no tangent attribute),
   foliage translucency + wrap lighting, rim light (`Material.Rim`), snow/ice glitter (`Material.Sparkle`, terrain snow
   layer automatically), terrain splat with height-based blend sharpening, per-layer normal maps, distance detail
   fade (second texture scale), macro variation and triplanar rock (High/Ultra).
4. **Sky** (drawn after opaque, depth-tested at the far plane): Rayleigh-ish gradient from `Lighting` colors,
   forward-scattering glow, sun disk, moon + twinkling stars at night, scrolling 2-layer clouds
   (`textures/sky/clouds.png`, procedural fallback), horizon haze matching the fog.
5. **Water / transparent** (back to front). When post-processing is active, the opaque scene color + depth are
   copied (`glBlitFramebuffer`) so water gets refraction, depth absorption and soft shore edges; Fresnel sky
   reflection (with clouds), sun glitter, 3 scrolling normal-map layers (`textures/water/water_normal.png`, procedural
   fallback). `Frozen = 1` gives ice (`ice_albedo/ice_normal`). Without the scene copy water is alpha-blended.
6. **Particles** — one dynamic VBO, one draw call, premultiplied alpha (alpha + additive in one batch), procedural sprites.
7. **Post** — HDR RGBA16F scene → bloom (13-tap downsample + tent upsample mip chain) → exposure + ACES →
   gamma → grading (`Lighting.GradeGain/GradeLift/Saturation/Contrast`; contrast is an S-curve that keeps black and white) → vignette → dither → FXAA (AA = 1).
   MSAA 2x/4x renders into a multisampled FBO that is resolved by blit.
   Fog everywhere: distance fog + exponential height fog with sun-scattering tint, faded into the sky at the far plane.

## Presets (GraphicsSettings → renderer)

| Setting | Low | Medium | High | Ultra | Super (0.2) | Extreme (0.2.1) |
|---|---|---|---|---|---|---|
| Shadows (`ShadowQuality`) | off | 1 cascade 1024², 4-tap PCF, 70 m | 2 cascades 2048², 8-tap, 140 m | 3 cascades 2048², 16-tap Poisson PCF, 220 m | 4 cascades 3072², 16-tap per-pixel-rotated Poisson (wider penumbra), cascade blending, 340 m | 4 cascades 4096², **PCSS** (16-tap blocker search + 32-tap filter), 520 m |
| Render path | **forward straight to back buffer**, tonemap in shaders | HDR16F FBO + post | HDR16F FBO + post | HDR16F FBO + post | HDR16F + SSAO + sun shafts (half-res pass) | HDR16F + **full-res** SSAO (24 taps, bilateral blur) + 64-step shafts, filmic grade, CA, grain |
| Anti-aliasing | off | FXAA | FXAA | MSAA 4x (FBO) | MSAA 4x/8x (FBO) | MSAA 8x (clamped to GL_MAX_SAMPLES) |
| Bloom | off | 4 mips | 6 mips | 6 mips | 6 mips | 7 mips |
| Terrain detail (`uDetail`) | 0: single sample per layer, no normal maps | 1: + far-scale sample, layer normals | 2: + triplanar rock | 2 | 3: + screen-space water reflections | 4: + 48-step SSR with refinement, water/ice glints, aerial perspective |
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

### Super preset notes (0.2 BETA FULL)
- SSAO: 12-tap alchemy-style AO from the resolved depth (normals reconstructed from depth), half resolution, 4-tap blur,
  faded out beyond 60-140 m; applied before tone mapping (`Lighting.AOStrength`), but **only to the ambient share** of a pixel: opaque
  surfaces write 1 - ambient share into the scene alpha. Sunlight, fog, sky, water and birds are not darkened by it.
- Light shafts: 28-step radial march toward the sun's screen position over the sky mask (depth = 1), same half-res pass
  (G channel), added in the composite with `Lighting.SunColor * Lighting.LightShafts`.
- Water: 24-step screen-space reflection against the opaque scene copy; falls back to the sky reflection.
- All of it is GL 3.3 core / GLSL 330; if `ssao.frag` fails to compile or the targets are unsupported, Super runs as Ultra+.
- Low is untouched (no new work on the direct path).

## Extreme preset (0.2.1) - above Super, performance is not a goal

Settings: `ShadowQuality 5`, `TextureQuality 3`, `EffectsQuality 4`, `ViewDistance 2400`, `AntiAliasing 8` (clamped to `GL_MAX_SAMPLES`).
Every feature below is gated on those new levels.

| Area | Super | Extreme |
|---|---|---|
| Sun shadows | 4 x 3072, rotated 16-tap PCF, 340 m | 4 x 4096 (capped at 8192 / GL max), **PCSS contact-hardening** (16-tap blocker search through a non-comparing GL 3.3 sampler object on unit 15, 32-tap filter whose radius grows with receiver-blocker distance), 520 m |
| SSAO | half-res, 12 samples, 4-tap box blur | **full-res, 24 samples, 5x5 depth-aware bilateral blur**, larger radius |
| Light shafts | 28 steps | **64 steps**, 1.4x strength (volumetric look) |
| Bloom | 6 mips | 7 mips |
| Tone mapping / grade | ACES | ACES + highlight desaturation, **per-map grade** (`MapGrading`: warm Forest Valley, cold blue Snowy Fall, green-gold Endless Forest), subtle **chromatic aberration** (0.0016) and **film grain** (0.018) (`Lighting.ChromaticAberration`, `Lighting.FilmGrain`, `Lighting.MapGrade`) |
| Fog | distance + height fog | **aerial perspective**: wavelength-dependent extinction (distant terrain turns blue-grey) + Mie-like sun in-scattering |
| Water | 24-step SSR to 260 m | **48-step SSR + 5-step binary refinement** to 520 m, **sun glints** (sparse micro-facets), frost glints on ice |
| Sky | 3 cloud octaves, 2-step light march, cirrus | **5 octaves**, 3-step light march, powder term, **limb-darkened sun disc + corona + aureole**, deeper sunset band |
| Birds | `MaterialKind.Bird`, see "Bird material" | same shader, finer shadows |
| Vegetation | `DetailDistance` 170 m, spawn x1.5, LOD x1.6 | `DetailDistance` 260 m, `DetailSpawnScale` 2.2, `LodDistanceScale` 2.6 |
| Particles | 5000 / 130 % | **9000 / 180 %**, **soft particles** (depth fade against an opaque depth copy) |
| Textures | full size, 8x aniso | `<path>/<name>@hd.png|jpg` loaded instead of `<name>.png` when present (Texture agent's hi-res set), max 8192, **16x anisotropic** |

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

## Indirect light and tone curve

- Bounce: `SceneRenderer` averages the splat weights of the terrain chunks around the camera (`Mesh.AverageColor`, CPU only) into a ground colour and
  adds sun x ground colour to the ambient light, from below and from the side opposite the sun. `Lighting.BounceStrength` (0.9, 0 = off).
- Tone curve: ACES fit with a shorter toe (0.065 instead of 0.03), because the original crushed shaded bark, ground and dark plumage to black.
  The same function is in `common.glsl` and `composite.frag`; change both.
- Grass and dirt keep only 15 % of the sun's specular lobe (blades are not a smooth plane); sunlit snow is compressed instead of clipped.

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
