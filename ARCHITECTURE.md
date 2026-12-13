# Architecture — BIRD GAME BETA GRAPHICS

```
BIRD GAME LAUNCHER.exe  (WinForms, .NET Framework 4.8)      BirdGame.exe  (.NET Framework 4.8 / net8.0 dev)
 ├─ first-run wizard, settings, system check                 ├─ BirdGame        game logic + scenes
 ├─ verify/repair (files.manifest)                           ├─ BirdEngine      BIRD ENGINE
 └─ starts BirdGame.exe ───────────────────────────────────▶ └─ BirdGame.Common  shared with the launcher
            ▲                                                              │
            └──────────── %APPDATA%\BirdGame\settings.json ◀──────────────┘  (one settings file, both apps)
```

## Projects
| Project | Target | Purpose |
|---|---|---|
| `src/BirdGame.Common` | net48; net8.0 | Version info, `GameSettings` (graphics/audio/controls/language), `Localization` (EN/RU/UK), `PlayerProfile` (diamonds, cosmetics), `FileManifest`, `GamePaths`, `Log`, JSON with atomic writes + `.bak` fallback. No graphics dependencies so the launcher can use it. |
| `src/BirdEngine` | net48; net8.0 | **BIRD ENGINE** — see below. |
| `src/BirdGame` | net48 (WinExe); net8.0 (dev) | The game: scenes, gameplay systems, procedural content, Forest Valley map. |
| `src/BirdGame.Launcher` | net48 | `BIRD GAME LAUNCHER.exe`. |
| `tests/BirdGame.Tests` | net8.0 | xUnit tests for settings, localization, survival, inventory, shop, saves, abilities, audio mixing. |

## BIRD ENGINE (`src/BirdEngine`)
| Folder | Responsibility |
|---|---|
| `Core` | `Engine` (window via Silk.NET/GLFW, OpenGL 3.3 core context, frame loop, scene switching, screenshots), `Scene` base class. |
| `Graphics` | GL wrappers (`ShaderProgram`, `Texture2D`, `Mesh`, `MeshData`), `Camera` (frustum culling), `Material`, `Lighting`, `SceneRenderer` (queued draws, instancing, shadows, sky, water, post-processing), `ParticleSystem`. |
| `UI` | `UIRenderer` (batched 2D: AA rounded rects via SDF shader, gradients, textures, text), `Font` (stb_truetype atlases incl. Cyrillic), `Gui` immediate-mode widgets in the blue 2014 style. |
| `Input` | `InputManager`: keyboard/mouse, rebindable named actions, locked cursor, injected input for automation. |
| `Audio` | `AudioEngine` software mixer (buses Music/Effects/Environment/UI, 3D panning, OGG/WAV, music streaming + crossfade), NAudio WinMM output, `Microphone` loudness meter. |
| `Assets` | `AssetManager`: resolves `assets/`, caches textures/text, texture-quality downscaling, visible fallback for missing files. |
| `MathUtil` | `MathX` helpers, deterministic `Rng`, gradient `Noise` (fBm, ridged). |

Rendering frame: `Scene.Update` → `SceneRenderer.Begin` → queued `Draw/DrawInstanced` → `End()` (shadow pass → sky → opaque →
transparent/water → particles → post-processing) → UI pass (`UIRenderer`).

## Game (`src/BirdGame`)
Scene flow: Main Menu → PLAY → LOCAL MODE → Bird Selection → Forest Valley (gameplay). SHOP, SETTINGS from the menu; MULTIPLAYER shows
"MULTIPLAYER SERVERS ARE NOT OPEN YET." Scene routing lives in `Core/GameApp.cs` (`GameApp.Go("local" | "select" | "game" | "continue" | "shop" | "settings" | "menu")`).

| Folder | Responsibility |
|---|---|
| `Core` | `GameApp` (scene routing, profile), `GameArgs` (automation flags), `GlProbe` (`--probe-gl` used by the launcher). |
| `Scenes` | `MainMenuScene` + `MenuBackground` (3D valley, animated birds), `LocalModeScene`, `BirdSelectScene`, `GameScene` (+ `.Hud`, `.Audio`), `ShopScene`, `SettingsScene`, `TestScene`. |
| `Gameplay` | `BirdSpecies`, `Abilities`, `PlayerController` (walk/fly/glide/swim physics), `Survival`, `Inventory`, `ResourceField`, `NpcBirds` (NPC AI state machine), `Shop`, `Achievements`, `SaveGame`, `WorldClock` (day/night), `ThirdPersonCamera`. Pure C#, unit-tested. |
| `Content` | Procedural 3D content: `Models/` (12 bird species, LODs, accessories, `BirdAnimator`), `Environment/EnvironmentModels` (trees, grass, rocks, nests, items), `Geometry/MeshKit`, preview scenes (`--scene models`, `--scene valley`). |
| `World` | `ForestValley`: deterministic heightfield (forest west / winter centre / plains east), lakes, chunked terrain LODs, instanced scenery, perches, nests, resource spawns, collision. |
| `Rendering` | `BirdVisual`, `ItemMeshes`, `MenuStage` (backdrop for select/shop/settings). |
| `UI` | Game UI panels (settings panel, HUD helpers). |
| `Net` | `Multiplayer.cs`: network session interface with the local-only implementation (see below). |

Details: gameplay numbers in `docs/GAMEPLAY.md`, rendering in `docs/GRAPHICS.md`, music and SFX in `docs/MUSIC.md`.

## Multiplayer readiness
Local Mode only. Networking is behind an interface in `src/BirdGame/Net/Multiplayer.cs` with a local implementation (`LocalSession`); chat messages and player state
are routed through it so a future server implementation can replace it. Voice chat is disabled until multiplayer exists; the
microphone is used only for local loudness reactions and nothing is transmitted.

## Data & persistence
`%APPDATA%\BirdGame\settings.json` (shared), `profile.json` (diamonds, cosmetics, achievements), `saves\slot1.json`, `birdgame.log`.
All writes are atomic (temp file + replace, previous version kept as `.bak`).

## Team
Development was split between five specialised agents with strict file ownership (see `docs/TEAM.md`).
