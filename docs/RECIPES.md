# Recipes: what to read for a task, and where to make each kind of change

Written 25 Dec 2026, updated 26 Dec for the git workflow. It lists
the places a change touches, so a new chat neither misses one nor reads the
whole project to find them. When a recipe here turns out wrong or
incomplete, fix it here.

## 0. Reading cheaply

Sizes are rough, in thousands of tokens (k). The claude.ai project holds
only the notebook docs (guide, status, direction, handover, concepts); code
and technical docs are in the repo.

| Read | When | Size |
|---|---|---|
| `claude/PROJECT_GUIDE.md`, `claude/STATUS.md`, `claude/DIRECTION.md` (project) | always, first | 5k |
| `docs/DEV_SETUP.md`, this doc | before any code work | 7k |
| `docs/ARCHITECTURE.md` | before changing a system, only its section | 14k |
| `docs/ART_STYLE.md`, `docs/GRAPHICS.md` | before any drawing | 6k |
| `docs/OPEN_POINTS.md` | to choose work, or to check that a bug is known | 8k |
| `docs/CLASS_REFERENCE.md`, `docs/CONFIG.md`, `docs/SAVING.md` | look up only | 14k, 6k, 2k |
| the code | in the clone (`/home/claude/tribe`): read only the files you need with the Read tool. Big ones: `World/WorldRenderer.cs` (~7k), `Core/AI/Brain.cs` (~5k), `Core/Tribe/SettlementPlanner.cs` (~5k) | — |

Find a class with `grep -rn "class Name" Assets/Scripts`, or its members
without the bodies with `python3 tools/bundle.py . /tmp/sig` and a search in
`/tmp/sig/source/SIGNATURES.txt`.

## 1. Task → read these

| Task | Read (on disk: `Assets/Scripts/...`) | Docs |
|---|---|---|
| New building type | `Core/Buildings/BuildingType.cs` (append to the enum), `config/buildings.json`, `BuildingCatalog`, `ConstructionService`, `SettlementPlanner` (if the AI plans it), `BuildingTasks` (if it needs work done), `World/BuildingArt.cs`, `WorldRenderer.GetBuildingColor` | ARCHITECTURE "Construction" and "Planner", CONFIG `buildings.json` |
| New thing on the map (resource, plant, object) | `Core/World/ResourceNode.cs` and `ResourceType` in `WorldEnums.cs` (append), `PlantSystem` / `HerdSystem` if it grows or moves, `World/ResourceMarkers.cs` (a picker and a layer), `World/ObjectArt.cs` | ART_STYLE §8, GRAPHICS §2b |
| A landmark (bigger than a tile, not a building) | as above, but its own view; see ART_STYLE §2 "Landmarks" and §5 below | `docs/DUNGEON_AND_SPEECH.md` (the first one) |
| New need | `Core/Characters/CharacterSheet.cs` (value + threshold), `NeedsRules`, `config/individuals.json` (`needs`, `thresholds`), a behaviour that serves it (`Core/AI/Behaviours`), `Brain` (order of behaviours), `CharacterVisuals` if it shows | ARCHITECTURE "Needs", "Brain"; example: thirst (`WaterSystem`, `WaterBehaviour`) |
| New behaviour or task | `Core/AI/Behaviours/IBrainBehaviour.cs` and a sibling as template, `Brain` constructor (priority order), `GameTaskKind` (append), `TaskBoard` (posting, matching, `Score`), `BrainTask`, `Agenda` | ARCHITECTURE "Brain", "Task board" |
| New class, or what levels do | `config/classes.json`, `ClassRules` | ARCHITECTURE "Levels and classes", CONFIG |
| New job or skill | `config/skills.json`, `LabourSystem` (jobs), `TaskBoard.CanDo` | CONFIG |
| Farming, food, cooking | `FarmSystem`, `FarmingRules`, `FoodSupply`, `FoodRules`, `ProductionRules`, `HousingSystem` (home cooking), `SpoilageSystem` | ARCHITECTURE "Farming", "Food" |
| New zone kind | `Core/Buildings/ZoneMap.cs` (`ZoneKind`, layers), `UI/ZoneTool.cs` (colour, button), the systems that obey it | ARCHITECTURE "Zones" |
| New HUD part | `UI/OnScreenUI.cs` (layout), `UI/Hud.cs` (styles, places), §6 below | — |
| New saved state | §2 below | SAVING |
| New config file | §1a below | CONFIG |
| World generation | `Core/World/WorldGenerationAlgorithm`, `WorldGenSettings`, `World/WorldGenerator.cs` (Inspector values), `StartSiteFinder` | ARCHITECTURE "World" |
| Art only | the painter in `World/`, `tools/preview.sh` | ART_STYLE, GRAPHICS |

## 1a. Recipe: a new config file

Example: `senses.json`, the last file added.

1. `Assets/Resources/Config/<name>.json`, with a `_comment` on every
   section, as in the other files.
2. A file class in `Core/Config/` (`[Serializable]`, public fields with
   defaults), like `SensesFile` in `SensesConfig.cs`.
3. `ConfigSources`: add a `string <name>` field.
4. `ConfigDatabase.FromJson`: `db.Build<Name>(Parse<<Name>File>(src.<name>, "<name>.json", db, parser))`;
   `Build<Name>` checks values and adds to `_problems` for bad entries
   (unknown names, missing sections, out-of-range values). Expose it as a
   property.
5. `ComputeFingerprint(src)` must include the new text. It feeds the
   save's `configFingerprint`, and a save loaded with different config only
   **warns**; it still loads. So old saves warn once after the change.
   That's expected, not a format change.
6. Unity: `Systems/GameConfig.LoadFromResources` reads it (`<name> = ReadText("<name>")`).
7. Tests: `TestConfig.ReadSources` reads it. Add a test that the real file
   loads with no problems and one that a broken entry is reported
   (`TestConfig.LoadWith`).
8. `docs/CONFIG.md`: a section with every field.

A config file changes no save format. The **determinism fingerprint**
changes only if the new values change behaviour.

## 2. Recipe: a new saved field

Examples: format 6 (`BuildingData.seedSown`), format 8 (structured log
entries).

1. The state lives in a plain field of a Core class (no state in lambdas or
   MonoBehaviours).
2. The snapshot in `Core/Persistence/SaveData.cs` (or the class itself, if
   it is saved whole, like `BuildingData`): add the field. Big per-tile data
   is packed as base64 (`WorldSnapshot`).
3. `SaveGameMapper.Capture` writes it and `Restore` reads it, as if no older
   saves existed. No "if missing" code.
4. `SaveGame.CurrentFormatVersion` N → N + 1 (**take the number from
   `claude/STATUS.md`** and reserve it there first).
5. `SaveMigrations`: a step `UpgradeNToN1(SaveGame save)` that fills the new
   field for old saves (often a sensible default; empty if the default value
   is right), added to the `Steps` dictionary (`{ N, UpgradeNToN1 }`).
6. Tests in `Fixtures/Persistence/SaveLoadTests.cs`: the round trip (every
   field survives) and the upgrade from format N.
7. `docs/SAVING.md`: "What is saved" and a line in the format history.

## 3. Recipe: a new system

Example: `WaterSystem`.

1. `Core/<Area>/<Name>System.cs`, constructed with `SimulationContext ctx`.
   It reads other systems through `ctx`.
2. `SimulationContext`: a property, and construction in the constructor
   **after** everything it uses in its constructor (the order there is
   the dependency order).
3. Clock: `Hook(ClockStep.Hour|Day|Month, system, system.OnHour)`, placed
   in the hook list where its effects belong (the comments there give the
   reasons for the order). Never subscribe to the calendar directly in game
   systems; `Hook` keeps `DriveOnly` and `Hooks` working.
4. Saved state: §2. Config: in an existing file's section or §1a.
5. A module environment (`Infrastructure/Environments/SystemEnvs.cs`,
   `ModuleEnv` base) that calls `DriveOnly(ctx.<Name>)`, and tests in
   `Fixtures/Modules/`.
6. Log codes for what can go wrong; the monitor may watch it
   (`SimulationMonitor`).
7. ARCHITECTURE (the clock table and a section), CLASS_REFERENCE.

## 4. Recipe: a system that only watches

Examples: `SimulationMonitor` (in Core), speech (`SpeechSystem`).

- It **reads** the simulation and never writes game state: no tasks, no
  needs, no goods, no `ctx.Random`.
- It **may have its own `SeededRandom`**. The rule "all randomness through
  the context" is about the game's outcome; an observer's choices don't
  change the outcome, so they don't belong in the game's random stream
  (using it would change the game).
- **Where to create it:**
  - If it is part of the game's own checking (like the monitor): in
    `SimulationContext`, hooked last, with a `_drive…` flag in `DriveOnly`.
  - If it only feeds the view (speech, effects): outside the context,
    created by the Unity side (a MonoBehaviour that builds it from
    `GameRoot.Context` and rebuilds it when the context is replaced on
    load). It subscribes to `ctx.Calendar.OnHourTick` after the context is
    built, so it runs after all game hooks. Its state is not saved.
- **Prove it:** a test that a game with and without it ends identical
  (`SaveLoadTests.TheMonitor_OnlyWatches_TheGameRunsTheSameWithoutIt`), and
  the fingerprint unchanged.

## 5. Recipe: a new standing object on the map

- **Many small things that come and go with the world's resources** (trees,
  rocks, herds, piles, graves): through `ResourceMarkers`. Add an
  `ObjectKind` (append), a painter case in `ObjectArt.Paint`, a picker, and a
  `NewLayer(...)` line. You get culling to the view, writing only changes,
  and sorting with people for free. Pictures 64 × 96.
- **Few big things with their own state** (buildings, landmarks): one
  `SpriteRenderer` each at `WorldRenderer.objectSortingOrder`, its pivot at
  the footprint's front corner (buildings) or its foot (landmarks), its
  sprite cached by kind and variant. Example: `WorldRenderer`'s building
  views; `DungeonEntranceViews` for landmarks.
- Painters can reuse `ObjectArt.Canvas` (public): blobs, lines, trunks,
  boulders, cylinders, shadows.
- If people or building sites must avoid it, that's game state: reserve the
  tiles in Core (`TileData.isReserved` or a building footprint), not in the
  view.

## 6. Recipe: a new HUD part

All UI is IMGUI (`OnGUI`), no art. **Screen areas in use** (`sw`, `sh` =
screen width and height):

| Area (names from `Hud`) | Who |
|---|---|
| top bar, full width: date left; buttons from the right: Exit, speeds, pause, state, Stocks, Zones, Talk, Elder, Dev (`Hud.BarRect(Hud.Bar.X)`) | `OnScreenUI`, `ExitView`, `ZoneTool`, `SpeechView`, `ElderView`, `DevView` |
| left column, `LeftWidth` (300 px), down to the bottom: tribe list, scrolls | `OnScreenUI` |
| right column, `RightWidth` (318 px), down to the bottom: character sheet, scrolls; tile panel beside it when both | `OnScreenUI` |
| between them, below `LogTop`: event log | `OnScreenUI` |
| from `MiddleX`, under the bar: stock graph or zone panel | `OnScreenUI`, `ZoneTool` |
| just above the event log: Talk panel (beside the zone panel, below the graph) | `SpeechView` |
| left of the right-hand panels, under the bar: diagnostics badge; its panel (F12) at the right | `DiagnosticsPanel` |
| there too, below the badge: the developer menu (F10) | `DevView` |
| just above the event log, during a fight: the alarm line; or the emissary's line | `FightView`, `EmissaryView` |
| centre, over everything else: the elder's screen; over that the emissary, and the question on leaving | `ElderView`, `EmissaryView`, `ExitView` |

**Keys and mouse in use:** Space (pause), 1–4 (speed), F5 save, F9 load,
F10 developer menu, F12 diagnostics, Esc (zone tool off, foe put away), Backspace (orders), arrows/WASD
(`Horizontal`/`Vertical` axes, camera), mouse wheel (zoom), left click
(select, draw zones), right click and drag (pan; orders).

**Rules:**
- Call `Hud.Begin()` first in `OnGUI`, and use its styles (`Title`, `Label`,
  `Small`, `Bright`, `Button`, ...). `Hud.Scale` (1.5) sizes all text; lengths
  go through `Hud.S(...)`.
- **Never give text a fixed height.** Use `Hud.Line` (wraps, moves y on),
  `Hud.Row` or `Hud.Height`. Fixed rows of 13-14 px cut the lower part of the
  text off until 28 Dec.
- Call `Hud.Cover("name", rect)` while your panel shows, so clicks and the
  wheel on it aren't taken as meant for the map (`Hud.HasMouse`); a panel over
  others also calls `Hud.KeepClicks(rect)`.
- Run `tools/hudcheck.sh`: it lists text that doesn't fit and draws the panels.
  Add a new panel to `tools/HudCheck.cs`.
- Claim a free key and area in `claude/STATUS.md` when two chats add HUD
  parts at the same time.

## 7. Recipe: delivering

`docs/DEV_SETUP.md` §8: a branch from the newest `main`, `tools/newmeta.py` for
new files under `Assets/`, `git add -A`, push the branch, the user merges.
