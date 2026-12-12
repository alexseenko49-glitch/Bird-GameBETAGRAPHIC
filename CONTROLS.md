# Controls — BIRD GAME BETA GRAPHICS

Third-person camera: you always see your bird from behind. All keys can be rebound in
**Settings → Controls → Key bindings** (stored in `%APPDATA%\BirdGame\settings.json`, shared with the launcher).

| Key | Action |
|---|---|
| **W A S D** | Move (on the ground: walk/run; in the air: steer and pitch) |
| **Mouse** | Rotate the camera (sensitivity and invert-Y in Settings) |
| **Mouse wheel** | Camera zoom |
| **Space** | Flight: take off from the ground, flap to climb in the air (Ostrich: jump — the ostrich cannot fly) |
| **Ctrl** | Descend / dive |
| **Shift** | Sprint on the ground, speed boost in the air (uses stamina) |
| **Q** | Active ability of your bird (has a cooldown) |
| **E** | Interact: pick up items, eat, drink from lakes |
| **F** | Bird call (NPC birds hear it and react) |
| **Tab** | Inventory (click an item to use it) |
| **T** | Text chat (Enter sends, Esc closes) — Local Mode only, nothing is sent over the network |
| **V** | Voice input (push to talk) — local microphone loudness only; NPC birds react to loud sounds. Enable the microphone in Settings first. Audio is never recorded or transmitted. |
| **Esc** | Pause menu (Resume, Settings, Save and quit to menu) |
| **F3** | Performance overlay (FPS) |

## Active abilities (Q)
| Bird | Ability | What it does |
|---|---|---|
| Parrot | Echo Call | Attracts the attention of nearby NPC birds |
| Hummingbird | Quick Dash | Rapid burst in the movement direction |
| Eagle | Sky Dive | Fast downward dive, speed is kept when pulling up |
| Raven | Shadow Flight | Temporarily much less noticeable to NPC birds |
| Ostrich | Power Sprint | Temporary large running speed boost |
| Pigeon | Air Brake | Sharp stop in flight and instant direction change |

Exact values (cooldowns, durations, speeds) are listed in `docs/GAMEPLAY.md`.
