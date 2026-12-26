# Tribe

A medieval tribe simulation in Unity 6. A small band of settlers with AD&D-style
character sheets lives on a 400×400 procedurally generated world. They gather
food and wood, sleep, wake to noises, smells and cold, fall in love, raise
children, grow old and die. The aim is Dwarf Fortress-style depth with calmer,
more intelligent behaviour.

## What works today

- **World:** 400×400 tiles with biomes (grass, forest, water, mountain, swamp,
  desert, snow), resources, climate and a scored start location.
- **People:** AD&D stats (STR/DEX/CON/INT/WIS/CHA/COM), skills that improve with
  use, personality traits, needs (hunger, rest, safety, social), aging and death.
- **AI and tasks:** everything a person does is a task with a priority and a
  timing (work, free time or any time) —
  raise the alarm, eat, fetch a child, sleep, follow an order, keep house,
  work, wander. The highest that can start wins; urgent hunger or tiredness
  pauses the current task, which is resumed afterwards. A shared task board
  holds player orders (right-click a tile: build, gather, go there — for the
  selected person or the best-suited free adult) and children to carry, and what buildings need: sites to build and
  materials (carpenters), the butchery to work (butcher) and to fill with
  game (hunters), meat to carry to the food pile (anyone), homes to restock
  (their tenants). Paths use weighted A*.
- **Senses:** sleepers wake to noise, smell, being shaken, cold or heat. An
  alarmed person shouts and shakes others awake. The cold makes people sleep by
  the fire.
- **Work:** on arrival the settlers lay out a camp fire, a food and a wood
  stockpile and a butchery, and a carpenter builds them — then huts until
  everyone has a home, gathering the clay himself. Hunters bring game to
  the butchery (up to a week of the butcher's work; when it is full they stop
  hunting), the butcher carries the meat to the food pile (which takes all food but
  unbutchered game), and families cook
  it at home over the hut fire. 10 % of adults become woodcutters (with an axe) and
  10 % gatherers, hunters or farmers (basket, spear, hoe). Jobs take 9 hours a
  day. Harvest is carried to the nearest stockpile.
- **Carrying:** items have weight and size; people a comfortable carry limit
  (by strength, smaller for children, more with a basket). Carrying more, up
  to twice the limit, slows them down — so a hunter can bring home his catch.
  Babies under two are carried by their mother (else father or the nearest
  adult), who nurses them; their weight counts in her load.
- **Homes:** people move into finished huts (partners and children
  together). A home keeps food and firewood, which tenants fetch from the
  tribe store and eat from when home. A hut's fire burns wood by the outside
  temperature while someone is in, keeping it warm enough to sleep through
  winter nights.
- **Family:** affection grows between people who spend time together.
  Compatible adults become partners and have children, who inherit their
  parents' stats. A widowed partner mourns before bonding again.
- **Time:** the simulation runs in fixed one-game-minute ticks, so it plays
  out the same at every speed. Hour, day, month and year ticks with seasons.
  Pause and speeds of 1×, 3×, 10× and 20× (Space, 1–4).
- **Save and load at any moment:** F5 saves, F9 loads. Files are compressed,
  lightly encrypted and protected against tampering. See `docs/SAVING.md`.
- **HUD:** event log, character sheet, camera follow, jump to character.
- **Data-driven:** almost every tuning number is in
  `Assets/Resources/Config/*.json`.

## Repository layout

```
Assets/
  Resources/Config/      game data (JSON) — see docs/CONFIG.md
  Scripts/
    Core/                all simulation logic; no UnityEngine (TribeGame.Core.asmdef)
    AI/ Characters/ Systems/ Tribe/ UI/ World/
                         thin Unity layer: views, input, rendering (TribeGame.Runtime.asmdef)
    Editor/              scene builder menu (TribeGame.Editor.asmdef)
Tests/
  TribeGame.Core.Tests/  NUnit tests for Core, run outside Unity
docs/
  ARCHITECTURE.md        how the pieces fit together, tick flow, design rules
  CLASS_REFERENCE.md     every class and its public functions
  CONFIG.md              every JSON file and field
  SAVING.md              save/load: what is saved, file format, rules
  GRAPHICS.md            the isometric look: plan and status
  DUNGEON_AND_SPEECH.md  dungeon entrances and spoken lines: status, what to fix
  OPEN_POINTS.md         known issues, missing features, design questions
```

## Getting started

**In Unity:** open the project in Unity 6. On an empty scene run
*TribeGame → Build Scene* and save it, then press Play.

**Tests (no Unity needed):**

```
dotnet test Tests/TribeGame.Core.Tests
```

This needs the .NET 8 SDK. See `Tests/README.md` for the test helpers.

## Ground rules for code

- **C# 7.3 only.** No switch expressions, target-typed `new()`, `??=`, tuples or
  records. The test project enforces this. (The sandbox compiles with mono's
  `mcs -langversion:7.2`, slightly stricter; game code needs nothing from 7.3.)
- **Core never references UnityEngine.** Its asmdef has `noEngineReferences`.
  Unity types are converted at the edge (`GridPos ↔ Vector2Int`).
- **No magic numbers in logic.** Tuning goes in the JSON config.
- **Rules are pure functions** (`*Rules` classes); **state lives in services**
  (`Tribe`, `SensoryWorld`, …). Everything is wired in `SimulationContext`.
- **Unity objects are compared with `!= null`**, never with `?.` or `??`.
- **All game state is saveable data.** No state in lambdas, coroutines or
  MonoBehaviours, and enums only grow (saves store them as numbers). See
  `docs/SAVING.md`.
- **Time only moves through `SimulationContext.Tick()`.** One tick is one game
  minute. Never use real time (`Time.deltaTime`) in game logic.
