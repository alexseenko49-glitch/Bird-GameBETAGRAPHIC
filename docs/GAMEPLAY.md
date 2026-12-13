# BIRD GAME — Gameplay reference (Code agent)

All numbers come from the code. If you change one, update it here too:
`src/BirdGame/Gameplay/BirdSpecies.cs`, `Abilities.cs`, `Survival.cs`, `Inventory.cs`, `NpcBirds.cs`, `Achievements.cs`, `Shop.cs`.

## Scene flow

`GameApp.CreateScene(name)` / `GameApp.Go(name)`:

| name | scene |
|---|---|
| `menu` | Graphics agent's `MainMenuScene`. It is created by reflection, so the game compiles without it. If it is missing, `LocalModeScene(asMainMenu: true)` stands in. |
| `local` | LOCAL MODE: Continue (only if save slot 1 exists), New Game (asks before replacing a save), Back |
| `select` | Bird selection (all six birds free) → START → `game` |
| `game` | New game with `GameApp.Instance.SelectedBird` |
| `continue` | Loads save slot 1 |
| `shop`, `settings` | Shop, settings (full screen) |

The main menu calls `GameApp.Go("local")`, `GameApp.Go("shop")`, `GameApp.Go("settings")`.

## Birds (all free)

| Bird | Walk / Sprint m/s | Cruise / Max fly m/s | Climb m/s | Glide sink m/s | Turn °/s | Stamina | Flap cost /s | Boost cost /s | HP | Hunger / Thirst per min | Cold resist |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Parrot | 2.0 / 3.8 | 13 / 20 | 5.0 | 1.6 | 115 | 100 | 7 | 14 | 100 | 3.5 / 4.2 | 0.15 |
| Hummingbird | 1.1 / 2.0 | 15 / 24 | 7.0 | 2.6 | 210 | 80 | 3.2 | 9 | 55 | 5.0 / 5.5 | 0.00 |
| Eagle | 1.8 / 3.4 | 17 / 30 | 3.6 | 0.7 | 62 | 130 | 9 | 12 | 140 | 3.0 / 3.4 | 0.45 |
| Raven | 2.3 / 4.2 | 14 / 22 | 5.0 | 1.3 | 105 | 110 | 6.5 | 13 | 110 | 3.2 / 3.6 | 0.40 |
| Ostrich | 4.5 / 12.5 | cannot fly (jump 6.5 m/s) | – | – | – | 140 | – | – | 200 | 3.8 / 4.2 | 0.25 |
| Pigeon | 2.0 / 3.6 | 14 / 21 | 5.2 | 1.5 | 100 | 120 | 5 | 11 | 95 | 2.6 / 3.0 | 0.30 |

Stamina regenerates at about 12/s when standing. It regenerates at 60 % of that while walking (100 % for the ostrich, Powerful Legs) and at 2.5–4/s while gliding.
Below 0 stamina the bird is **exhausted**: it cannot flap, boost or sprint until stamina is back to 25 %.

### Passives

| Bird | Passive | Effect |
|---|---|---|
| Parrot | Mimicry | NPC notice radius ×0.6 and flee chance ×0.5. Player calls (F): 45 % of nearby birds become curious and come over, 45 % answer. |
| Hummingbird | Lightweight Wings | Very cheap flapping (3.2/s). Hovers automatically when slow: it holds altitude at half the flap cost. |
| Eagle | Sharp Sight | Items glow from 45 m (others: 10 m) and are drawn from 90 m. HUD markers with distance show items up to 60 m away. |
| Raven | Cunning | 30 % chance of +1 extra item on pickup. Food and water values +25 %. |
| Ostrich | Powerful Legs | Fastest runner, 6.5 m/s jump, full stamina regen while walking, 200 HP. |
| Pigeon | Urban Habit | Lowest hunger/thirst drain. Seeds give +50 % food. |

### Active abilities (Q)

| Ability | Bird | Cooldown | Duration | Effect | Needs |
|---|---|---|---|---|---|
| Echo Call | Parrot | 25 s | 8 s | NPCs within 45 m become Curious and fly or walk to you. Pulsing EchoWave particles. | – |
| Quick Dash | Hummingbird | 6 s | 0.35 s | +22 m/s burst in the move direction (on the ground: 13 m/s). | – |
| Sky Dive | Eagle | 12 s | ≤ 4 s | Steep dive at up to 42 m/s. Pulling up (Space, timeout, or automatically 7 m above ground) gives 3 s of 1.1× max speed. | air |
| Shadow Flight | Raven | 30 s | 8 s | NPCs notice you at 25 % of the usual distance. The bird is drawn semi-transparent (Opacity 0.4). | – |
| Power Sprint | Ostrich | 15 s | 5 s | Run speed ×1.7 (≈21 m/s), no sprint stamina cost. | ground |
| Air Brake | Pigeon | 5 s | 0.6 s hover | Keeps 10 % of air speed and turns instantly to the camera direction. | air |

Each ability plays `sfx/ability_<id>` and a particle burst when used, and `sfx/ability_ready` when the cooldown ends. The HUD shows the ability icon (`textures/ui/abilities/<id>.png`), a cooldown overlay with seconds left, and a duration bar.

## Survival

Hunger and Thirst run from 100 (full) to 0. Warmth runs from 0 to 100: below 25 is **cold**, below 10 is **freezing**.

* Drain per second = rate/60 × activity, where activity = 1 + 0.5 (flying) + 0.5 (flapping, boosting or sprinting). Hunger drains ×1.3 more while cold.
* HP loss: starving 0.8/s, dehydrated 1.0/s, freezing 0.7/s × (1 − coldResist/2). HP regenerates at 0.5/s when hunger > 50, thirst > 50 and warmth > 40.
* Ambient warmth target = 78 − 70×snow − 18×night − 0.22×(altitude − 50 m) + 6 in forest shelter − 15 in water.
  Warmth falls toward the target at 1.6/s × (1 − 0.75×coldResist) and rises at 2.5/s. Eating gives 20 s of 2.5× faster warming.
* Cold slows stamina regeneration: ×0.6 when cold, ×0.35 when freezing.
* Death shows "YOUR BIRD HAS FALLEN" and the cause. Respawning at the nest restores 60 % HP, 60 hunger and 60 thirst, and loses half of every item stack except feathers.
* There is no sleeping system.

Day/night: `WorldClock`, 20 minutes per day. Night lasts from 0.78 to 0.22 (time of day). Surviving from nightfall to sunrise counts as "survived a night".

## Items

Items spawn at `ForestValley.ResourceSpawns` and come back after a respawn time. Press E to pick one up; Tab opens the inventory (12 slots); click an item to use it.

| Item | Food | Water | Warmth | Stack | Respawn |
|---|---|---|---|---|---|
| Berries | +16 | +6 | +2 | 10 | 90 s |
| Water (puddle, carried) | – | +30 | – | 5 | 60 s |
| Seeds | +12 (pigeon +18) | – | +2 | 15 | 70 s |
| Acorns | +26 | −2 | +6 | 10 | 120 s |
| Ice crystals (melted) | – | +18 | −5 | 10 | 100 s |
| Feathers | collectible (achievements) | | | 99 | 240 s |
| Lake sip (E at a lake or shore) | – | +25 | – | – | 0.9 s between sips |
| Frozen lake (E on the ice) | – | +15 | −3 | – | 0.9 s between sips |

Raven Cunning multiplies food and positive water values by 1.25.

## NPC birds

There are about 52 birds at Medium effects (×0.75 at Low, ×1.25 at High). States: Perched, Flying, Foraging, Resting, NestVisit, Alert, Flee, Curious.

| Species | Count | Regions | Notes |
|---|---|---|---|
| Blue Jay | 10 | Forest | Loud. When it flees it plays an alarm call: birds within 20 m become alert, and 40 % of them flee. |
| Woodpecker | 6 | Forest | Prefers high perches and drums (`birds/woodpecker_drum`) every 4–10 s. |
| Owl | 4 | Forest, Winter | Nocturnal: rests on high perches by day and is active at night. |
| Robin | 12 | Forest, Plains | Spends 70 % of its time foraging and pecking on the ground. Skittish. |
| Wild Goose | 12 (groups of 4) | Plains, lake shores | Walks in groups and honks. The whole group flees together. |
| Magpie | 8 | all | Curious (60 %): approaches slow, quiet players. |

How NPCs notice the player:
notice radius = species radius (12–22 m) × visibility (Shadow Flight 0.25) × (Mimicry 0.6) × (1 + speed/20).
Inside that radius a bird becomes alert. It flees if the player is fast (> 7 m/s) or within 45 % of the radius, rolling against its skittishness; curious species may approach instead.

Reactions to sound:
* **F call**, within 32 m: 40 % answer, 25 % become alert, curious species may come over.
* **Microphone** (hold V, Settings › Audio › Microphone on): a level ≥ 0.55 reaches birds within 40 m (35 % flee, 35 % alert, 30 % answer). A level ≥ 0.2 reaches birds within 22 m (50 % alert, 30 % answer). Audio is never recorded or sent anywhere.

Performance: birds farther than 110 m update every 0.25 s. NPCs are drawn only within min(140 m, 0.4 × view distance), capped at the nearest 12/20/32 for effects Low/Medium/High.

## Achievements (diamonds — shown only in the Shop)

| Id | Goal | Reward |
|---|---|---|
| first_flight | Take off once | 5 |
| feathers_10 | Collect 10 feathers | 15 |
| explorer | Visit Forest, Winter and Plains | 15 |
| survive_night | Survive a night | 20 |
| ability_10 | Use your ability 10 times | 10 |
| frozen_lake_drink | Drink from the frozen lake | 10 |
| forager | Eat 25 food items | 10 |
| long_flight | Fly 2000 m in total | 15 |
| bird_friend | 5 NPC answers to your calls or voice | 10 |
| high_flyer | Fly 150 m above the ground | 10 |

The in-game toast reads: "Achievement unlocked: X / +N (reward added to your Shop balance)". The balance is never shown during gameplay. The starting balance is 150.

Shop catalog: 8 feather colors (30–60) and 8 accessories (20–90). Only one color can be equipped per bird; accessories stack. Everything is cosmetic.

## Saves

Saves are local JSON in `GamePaths.SaveSlotFile(1)`. A save holds:
* bird, position, yaw, flying state
* HP, hunger, thirst, stamina, warmth
* inventory slots
* time of day and day number
* discovered regions
* per-save stats and depleted item respawn timers

The game autosaves every 2 minutes, on "Save and quit to menu", and when the scene exits (including closing the window). The game does not save while the bird is dead.

## Controls

WASD move. Mouse orbits the camera and steers in flight. Wheel zooms.

| Key | Action |
|---|---|
| Space | Take off, flap or climb (ostrich: jump) |
| Ctrl | Descend |
| Shift | Sprint on the ground, boost in the air |
| Q | Ability |
| E | Pick up, drink, peck ice |
| F | Bird call |
| Tab | Inventory |
| T | Chat (Enter sends, Esc closes; local only) |
| V | Push-to-talk microphone (local loudness only) |
| Esc | Pause |
| F1 | Hide HUD |
| F3 | FPS / debug |

All keys except F1/F3 can be rebound in Settings › Controls.

## Automation flags (`--set key=value`, for screenshots and tests)

| key | meaning |
|---|---|
| `spawn=x,z` or `spawn=x,y,z` | Start position (y defaults to the ground) |
| `yaw=deg` | Bird and camera heading |
| `camyaw=deg` | Camera yaw relative to the bird (180 = look at its face) |
| `campitch=deg` | Camera pitch |
| `camdist=m` | Camera distance |
| `time=0..1` | Time of day |
| `timescale=N` | Clock speed multiplier |
| `fly=1` / `fly=H` | Start airborne (20 m or H m above the ground) |
| `hud=0` | Hide the HUD |
| `f3=1` | Show the debug overlay |
| `inventory=1` | Open the inventory |
| `give=berries:3,seeds:2` | Add items (ids: berries, water, seeds, acorns, ice_crystals, feathers) |
| `chat=1` | Open the chat with a demo message (`chatmsg=` text, `chattext=` typed text) |
| `pause=1` | Open the pause menu |
| `settings=1` | Open the in-game settings |
| `dead=1` | Kill the bird (death screen) |
| `hp=` `hunger=` `thirst=` `warmth=` `stamina=` | Set survival stats |
| `hold=W,Space,ShiftLeft` | Hold keys from `holdat` seconds (default 0.2); `release=T` releases them at T |
| `ability=T` | Press Q at T seconds |
| `call=T` | Press F at T seconds |
| `interact=T` | Press E at T seconds |
| `npcdemo=1` | Put one bird of each NPC species around the player |
| `mic=0.8` | Simulated microphone level (test only; marks the voice as active) |
| `continue=1` | With `--scene game`: load save slot 1 |
| `tab=audio\|controls\|language` | Settings scene tab |
| `tab=accessories\|challenges` | Shop scene tab |
| `item=ID` | Shop: preselect an item |
| `confirm=1` | Shop: open the purchase dialog |
