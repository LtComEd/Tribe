# Class reference

Every class with its purpose and public functions, grouped by folder.
Fields and properties that only hold data are listed only when they matter.
Config data classes are described in [CONFIG.md](CONFIG.md).

- [Core / Common](#core--common)
- [Core / Config](#core--config)
- [Core / Time](#core--time)
- [Core / World](#core--world)
- [Core / Pathfinding](#core--pathfinding)
- [Core / Characters](#core--characters)
- [Core / AI](#core--ai)
- [Core / Senses](#core--senses)
- [Core / Speech](#core--speech)
- [Core / Buildings](#core--buildings)
- [Core / Tribe](#core--tribe)
- [Core / Simulation](#core--simulation)
- [Core / Persistence](#core--persistence)
- [Unity layer](#unity-layer)
- [Editor](#editor)

---

## Core / Common

### `GridPos` (struct)
Integer tile coordinate, Core's replacement for `Vector2Int`. It has the same
field names (`x`, `y`).

| Member | Description |
|---|---|
| `Zero`, `Up`, `Down`, `Left`, `Right` | Constants |
| `FromWorld(worldX, worldY)` | Tile that contains a world point (floors) |
| `Distance(a, b)` | Straight-line distance |
| `Manhattan(a, b)`, `Chebyshev(a, b)` | Grid distances. Chebyshev counts diagonal steps as 1 (a square radius) |
| `+`, `-`, `==`, `!=`, `Equals`, `GetHashCode`, `ToString` | Value semantics, `"(x, y)"` |

### `MathUtil` (static)
Small float helpers that behave like `Mathf`: `Clamp` (float and int),
`Clamp01`, `Lerp` (clamped), `FloorToInt`, `MoveTowards`.

### `IRandom` / `IPersistentRandom` / `SeededRandom`
The simulation's source of randomness. `Range(int min, int maxExclusive)`,
`Range(float min, float max)`, `Value` (0–1), `NextDouble()`.
`IPersistentRandom` adds `SaveState()` / `LoadState(state)`. `SeededRandom(seed)`
is a PCG32 generator whose whole state fits in a short string, so saves continue
the same random sequence. It also has `NextUInt()` and `Seed`.

### `ILog` / `NullLog`
Developer diagnostics: `Info`, `Warning`, `Error`. `NullLog.Instance` discards
everything. Unity uses `UnityLog`.

### `IJsonSerializer`
`FromJson<T>(json)` and `ToJson(value)`. Uses public fields by name, ignores
unknown keys and writes enums as numbers. Unity uses `UnityJsonSerializer`
(JsonUtility); tests use `TestJsonSerializer` (System.Text.Json).

### `LogEntry`, `LogCategory`, `LogLevel`, `About`
One log entry as data: `hour`, `minute`, `date` (as shown), `category`
(`General`, `Life`, `Work`, `Building`, `Farming`, `Food`, `Water`, `Burial`,
`Planning`, `Player`, `System`, `Diagnostic`; append only), `level` (`Debug`,
`Info`, `Warning`, `Error`), `code` (e.g. `"life.death"`, `"task.stale-claim"`),
`text`, and what it is about: `creatureId`, `buildingId`, `taskId`, `tile`.
`ToString()` gives the HUD line "[date] text"; `ToFileLine()` the log-file line
("h51:05 WARNING Diagnostic task.churn creature=3 task=23 | text"). `About` is
a small struct to say what an entry is about: `About.Creature(id).At(tile)`,
`About.Building(id)`, `About.Task(id)`, `About.Tile(p)`, `About.Nothing`.

### `GameEventLog`
The in-game chronicle shown in the HUD, as structured entries; saved.

| Member | Description |
|---|---|
| `Note(category, code, about, message, level)` | Add an entry (the usual form in Core: kind and subject first, text last); stamped by `Calendar` and copied to `Mirror` |
| `Write(message)`, `Write(category, message, about, code)` | Shorter forms (`Write(message)` is `General`, about nothing) |
| `Entries` | The most recent entries (up to `MaxHistory`, default 2,000), read-only |
| `History` | The same as HUD lines |
| `Where(match)`, `Has(code, sinceHour, creatureId, buildingId)` | Find entries |
| `Capture()`, `Restore(entries)` | For saving; replace the history when loading, without raising events |
| `Added` / `EntryAdded` | Events per entry, as data / as the HUD line |
| `Clear()` | Empty the history |

### `DiagnosticsLog`
The log behind the scenes (`SimulationContext.Diagnostics`): `Report(level,
code, about, text)` (and `Info`, `Warning`, `Error`), `Entries` (last
`MaxEntries`, 5,000), `Warnings` / `Errors` (counts since the start),
`WithCode(code)`, event `Added`. Warnings and errors also go to the `ILog`
(Unity console) as "[Diag] …". Not saved.

### `SimulationMonitor`
Watches the simulation every hour (and counts step changes every tick) for
strange behaviour and reports it to `Diagnostics`: stale claims, tasks worked
on after the board dropped them, old open tasks, tasks about missing
buildings, loops (a task dropped within a minute of being taken), a task
backlog, repeated give-ups, people walking on the spot or changing their step
every minute, starving with food in store, parched for long, stalled or
waiting sites, fields not sown, invalid values, overfull piles (codes in the
class comment; limits in individuals.json `monitor`). Each issue is reported
when it starts, as a reminder every `remindEveryHours`, and as resolved once
gone `resolveAfterHours`. `OpenIssues()`, `HasIssue(code)`. Only reads; its
bookkeeping isn't saved.

### `EventLog` (static)
Shortcut to the active `GameEventLog` for Unity code and the HUD.
`Current` (get/set), `Log(message)`, `History` and `Entries`. Events:
`OnNewEntry` (the line) and `OnNewLogEntry` (the entry), which keep working
when `Current` is replaced, and `CurrentChanged`, so the HUD can
reload after a load. `ResetForNewSession()` clears all subscribers. Core
classes take a `GameEventLog` instead.

---

## Core / Config

### `ConfigSources`
Raw JSON text for each config file (`species`, `individuals`, `tiles`,
`items`, `skills`, `buildings`, `senses`, `speech`, `dungeon`, `classes`).

### `ConfigDatabase`
Parsed, validated and indexed game config. Built once, then read-only.

| Member | Description |
|---|---|
| `FromJson(sources, parser)` | Parse and validate everything. Never throws on bad content |
| `Problems` | Everything that was missing or invalid, with the default used |
| `Fingerprint` | Hash of all config JSON text; saves store it to warn on mismatch |
| `Individuals`, `Pathfinding`, `SkillLearning`, `Construction`, `Temperature`, `Speech`, `Dungeon`, `Classes` | Whole config sections |
| `GetTile(TileType)`, `GetItem(ResourceType)`, `GetSkill(SkillType)`, `GetScent(ScentType)` | Fast lookups by enum (array index) |
| `GetBuilding(BuildingType)` | Building config, or the fallback |
| `GetSpecies(id)` | Species by id; falls back to the first species |
| `FoodsByNutrition` | Edible items, most nutritious first |
| `TryParseEnum<T>(text, out value)` | Case-insensitive; rejects numbers and unknown names |

### Config data classes
`SpeciesConfig.cs`, `IndividualsConfig.cs`, `TilesConfig.cs`, `ItemsConfig.cs`,
`SkillsConfig.cs`, `BuildingsConfig.cs`, `SensesConfig.cs`, `ClassesConfig.cs` and
`ConfigCommon.cs` (`FloatRange`, `IntRange`) mirror the JSON files one to one.
`SpeechConfig` and `DungeonConfig` stand with their classes (`SpeechBook.cs`,
`DungeonEntrances.cs`).
`ScheduleConfig` has two helpers, `IsSleepTime(hour)` and `IsWorkTime(hour)`.

---

## Core / Time

### `IGameClock`
Read-only "now": `Hour`, `TotalHours`.

### `GameCalendar`
Game time. There are 60 minutes an hour, 24 hours a day, 30 calendar days a
month and 12 months a year, but only `PlayedDaysPerYear` days are played
(config `calendar.playedDaysPerYear`); the dates in between are skipped. The
default start, used by every new game, is 06:00 on 1 March 900.

| Member | Description |
|---|---|
| `Minute`, `Hour`, `Day`, `Month`, `Year`, `TotalHours`, `CurrentSeason` | Current time |
| `AdvanceMinute()` | The simulation tick. Every 60th call runs `AdvanceHour` |
| `AdvanceHour()` | Rolls the date over first (midnight reads 00:00 of the next day), then raises ticks in order: hour, day, month, season, year. Tests use it to jump time without movement |
| `Capture()` / `Restore(snapshot)` | Save support |
| `AdvanceHours(n)` | Fast-forward |
| `OnHourTick`, `OnDayTick`, `OnMonthTick`, `OnSeasonChange`, `OnYearTick` | Events |
| `DayOfYear`, `DaysPerYear`, `DayOfYearName(d)` (static) | Calendar day 0 (1 January) to 359; "14 May" for a birthday |
| `PlayedDaysPerYear` (static), `PlayedDaysIn(month)`, `CalendarDayOf(month, index)`, `PlayedIndexOf(month, day)` | The year's length in play (set from the config by `SimulationContext`); each month's share, spread from the 1st |
| `DayIndex`, `PreviousDayOfYear`, `DaysAdvancedToday`, `ReachedToday(dayOfYear)` | Which played day of the month; how many calendar days the last new day moved on; whether a yearly date was reached with it (even if skipped) |
| `CalendarDaysToPlayed(d)`, `CalendarDaysToWholePlayed(d)`, `CalendarDaysToHours(d)` (static) | Year-scale spans in calendar days → played days or game hours |
| `GetDateString()` | e.g. `Day 3, April 900 AD \| 14:05 [Spring]` |
| `IsHourInWindow(hour, start, end)` (static) | Window test that may wrap past midnight |
| `SeasonOf(month)` (static) | Mar–May Spring, Jun–Aug Summer, Sep–Nov Autumn, Dec–Feb Winter |

`Season` is an enum.

---

## Core / World

### `TileData`
One tile.

| Member | Description |
|---|---|
| `x`, `y`, `Position` | Coordinates |
| `type`, `Rules` | Terrain and its `TileTypeConfig`. Change them with `WorldGrid.SetTileType` |
| `elevation`, `moisture`, `temperature`, `fertility` | Climate (0–1). `temperature` feeds `TemperatureModel` |
| `resources` | `ResourceNode` list |
| `buildingId` | -1 if empty |
| `IsPassable`, `IsBuildable`, `MovementCost` | From tiles.json. `IsBuildable` is also false if a building stands here |
| `SetType(type, rules)` | Low-level change of terrain |

### `ResourceNode`
A harvestable stock that regrows: `Harvest(amount)` returns what was actually
taken, `Regenerate(days)`, `isDepleted`.

### `WorldGrid`
All tiles and buildings, plus spatial queries. Pure data.

| Member | Description |
|---|---|
| `Width`, `Height`, `InBounds` | Size |
| `GetTile(x, y)`, `GetTile(pos)` | Tile or null |
| `CreateTile(x, y, type)` | Create and place a tile with the right rules |
| `SetTile`, `SetTileType(pos, type)`, `FillEmpty(type)` | Editing |
| `GetNeighbours(x, y, diagonal)` | 4 or 8 neighbours |
| `GetTilesInRadius(center, r)` | Square area |
| `FindNearestResource(origin, type, r, filter)` | Nearest passable tile with that stock; the filter can skip tiles |
| `FindBuildableTile(origin, r)` | Searches outward ring by ring |
| `PlaceBuilding(building, pos)` | Registers it; returns its id or -1 |
| `RestoreBuilding(building)`, `NextBuildingId` | Put back a saved building with its id |
| `GetBuilding(id)`, `GetBuildingAt(pos)`, `RemoveBuilding(id)`, `Buildings` | Building access |
| `RegenerateResources(days)` | Regrow every node (plain regrowth; the simulation uses `PlantSystem`) |
| `Config` | The config the grid was made with |

**`ResourceNode`** — `resourceType`, `quantity`, `maxQuantity`, `regenRate`,
`stage` (`PlantStage`: None, Sapling, YoungTree, Tree, OldTree, DeadTree,
Stump, YoungBush, OldBush), `ageDays` (age; for a dead tree or stump, days
since). `isDepleted` is also true for saplings and stumps. `IsTree`, `IsBush`.

**`PlantRules`** (pure) — `TreeStageAt`, `TreeWoodAt`, `NewTree`,
`NewDeadTree`, `AfterHarvest` (felling), `TreeDay`, `SeedsToday`, `NewBush`,
`BushDay`, `SpreadsToday`, `StageName`, `DaysPerYear`.

**`PlantSystem.OnDay`** — daily life of all plants, seeding and spreading,
regrowth of the rest. **`HerdSystem`** — `OnHour` moves herds; `Positions`; `Scare(from, radius, tiles)`: herds near run away, returns how many.
**`TileInfo.Describe(ctx, pos)`** — the tile panel's lines.

`NearestBuilding(from, match, maxDistance)`: nearest building matching a predicate (lower id on ties).

### `INoise2D` / `PerlinNoise`
Noise source for world generation, values roughly 0–1. `PerlinNoise(seed)` is
pure C#; Unity uses `UnityPerlinNoise` (`Mathf.PerlinNoise`).

### `WorldGenSettings`
Noise scales and octaves, elevation thresholds, resource densities and start
search radius. The Unity `WorldGenerator` fills it from its Inspector fields.

### `WorldGenerationAlgorithm`
Fills a `WorldGrid` from noise. The same seed, noise and settings give the
same world.

| Member | Description |
|---|---|
| `Generate(grid)` | Iterator; yields progress messages so Unity can spread the work over frames |
| `GenerateAll(grid)` | Runs it all at once |
| `StartPosition` | Chosen start location after generation |
| `ClassifyTile(elev, moist, temp)` | Terrain from climate values |
| `ComputeFertility(type, moisture)` (static) | Farm fertility |
| `SeedResources(tile)` | Puts resources on a tile by terrain |
| `FindStartLocation(grid)`, `ScoreStartLocation(grid, x, y)` | Samples random spots and keeps the best-scoring one |
| `BuildNoiseMap(...)` | Octave noise, normalised to 0–1 |

### `IsoMath` (static, pure)
The isometric projection, camera at 30° (2:1 tiles). Tile space is the
simulation's (1 unit = 1 tile, centres at x + 0.5); screen space is Unity
world space. View code only; it lives in Core so it can be tested.

| Member | Description |
|---|---|
| `HalfWidth`, `HalfHeight` | 0.5 and 0.25: half a tile's drawn size |
| `TileToScreen`, `ScreenToTile` | Tile space ⇄ screen space |
| `TileCentre(x, y)`, `TileAt(sx, sy)` | A tile's drawn centre; the tile under a screen point |
| `TileBoundsOfScreenRect(...)` | The tiles a screen rectangle can show (bounding box) |
| `ClampToMap(...)` | Moves a screen point onto the map (camera bounds) |

### `GroundLook` (static, pure), `GroundLookSettings`, `TileTint`
Picks each tile's look from a hash of its position, never from `IRandom`:
the same after save and load, nothing saved, no effect on the game.

| Member | Description |
|---|---|
| `Variants` | 16 |
| `Hash`, `Hash01`, `Variant(x, y, salt)` | Position hash; which of the 16 variants a tile shows. Salts (`SaltGround` + terrain, …) keep kinds independent |
| `Patch(x, y, salt)` | Smooth value noise, 0..1, for light and dark patches |
| `Tint(tile, settings)` | Colour multiplier: climate (dry/hot plants yellower, wet ones deeper green, poor soil browner), random warmth and brightness, patches. Never above 1 |
| `GroundLookSettings` | `brightnessJitter`, `warmthJitter`, `patchScale`, `patchAmount`, `climateAmount`, `fertilityAmount`, `averageTint` (WorldRenderer Inspector) |

### `GroundTransitions` (static, pure), `GroundLayer`, `TransitionStyle`
Soft transitions between terrains on a dual grid: drawn cell (i, j) is
centred where tiles (i-1, j-1), (i, j-1), (i-1, j) and (i, j) meet. View
code only; in Core so it can be tested.

| Member | Description |
|---|---|
| `Priority(type)` | Which terrain lies on top: deep water 0 … snow 9 |
| `StyleOf(type)` | Edge style: None (deep water), Wave, Straight (farmland), Jagged (rock), Reedy (swamp), Soft |
| `IsWater(type)` | Deep or shallow water (shores get foam) |
| `Corner(i, j, bit, w, h)` | The tile at corner bit 0–3 (bottom, right, left, top), kept on the map |
| `Layers(c0..c3, layers)` | The cell's layers, lowest first: the lowest terrain in full (mask 15), then each higher one over the corners that are it or higher. Returns 1–4 |
| `Field`, `Threshold`, `Edge(style, mask, variant, s, t)` | The edge's shape: covered where `Edge` > 0. The wobble is 0 on the cell's border, so neighbours meet |
| `EdgeVariant(i, j, type)` | Which of the `EdgeVariants` (4) a cell shows |

### `BuildingLook` (static, pure)
What a building's picture shows of its state. View rules; in Core so they can be tested.

| Member | Description |
|---|---|
| `FillLevel(stored, capacity)` | 0 empty, else 1–4 by quarters of the capacity (anything at all is 1; no limit: full at `UnlimitedFullAt` 200) |
| `Smokes(b)` | A finished building whose fire warmed it this hour (`heatingC` > 0) |

`TileType`, `ResourceType` and `FogState` are enums (WorldEnums.cs).

### `DungeonPlacer` (static, pure), `DungeonEntrance`, `EntranceType`
`Place(grid, camp, seed, cfg)`: the entrances of a map, worked out from seed,
terrain and camp only; not saved. `Wanted(kinds, share)`. An entrance has
`index` (0 = nearest the camp), `type`, `position`, `config`.

### `RumourMill` (static, pure), `Rumour`
`At(hours, entrances, camp, seed, cfg)`: the rumours going round now (`place`,
`direction` as told, `wrong`). `DirectionName(from, to)`.

---

## Core / Pathfinding

### `Pathfinder`
Weighted A* on a `WorldGrid`.
`FindPath(start, goal, allowDiagonal = false, ignoreImpassable = false)`
returns the tiles after `start` up to and including `goal`. The list is empty
if `start == goal` and null if no path exists or the search budget ran out.

### `MinHeap<T>` / `IHeapItem<T>`
Binary heap for the open set: `Push`, `Pop`, `Contains`, `DecreaseKey`. Items
track their own `HeapIndex`.

---

## Core / Characters

### `CharacterSheet`
Everything about one person, AD&D style.

| Group | Members |
|---|---|
| Identity | `id`, `firstName`, `lastName`, `FullName`, `gender`, `age`, `isAlive`, `speciesId`, `Config`, `Species` |
| Age | `AgeGroup`, `AgeGroupConfig`, `IsAdult` |
| Abilities | `Strength` … `Comeliness`, modifiers `StrMod` … `ComMod` (`(score − 10) / 2`) |
| Derived | `MaxHP`, `CurrentHP`, `MovementSpeed`, `TilesPerHour`, `MaxStamina`, `Stamina` (carry limits: `Brain.LimitKg` / `LimitLitres`) |
| Skills | `Skills`, `GetSkill`, `GetStatBonusForSkill`, `ImproveSkill(skill, gain)` (with diminishing returns), `SkillCheck(skill, rng, difficulty)` |
| Personality | `Aggression`, `Ambition`, `Loyalty`, `Curiosity`, `Empathy`, `Caution` (0–1) |
| Needs | `Hunger`, `Rest`, `Safety`, `Social`, `Fulfillment`, `IsStarving`, `IsExhausted`, `IsInDanger`, `IsLonely`, `ResetNeeds(cfg)` |
| Status | `StatusEffects`, `HasStatus`, `AddStatus`, `RemoveStatus` |
| Work | `currentJob`, `jobPriority` (unused); `Career`: class and level (`ClassRules`) |
| Family | `spouseId`, `motherId`, `fatherId`, `childIds`, `isPregnant`, `pregnancyProgress`, `pregnancyFatherId`, `lastBirthHour`, `mourningUntilHour` |
| Relations | `Affections` (id → −100..100), `GetAffection(id)` |
| Creation | `RollStats(rng)` (4d6 drop lowest), `InheritStats(mother, father, rng)`, `ApplyAgingEffects()` |

The constructor `CharacterSheet(config)` sets the starting needs. Enums
(`Gender`, `AgeGroup`, `SkillType`, `JobType`, `StatusEffect`) are in
CharacterEnums.cs.

### `ClassRules` (pure), `Career`, `ClassTime`
Levels and classes. `Level(sheet)`, `ClassOf(sheet)` (null: settler),
`Progress` (to the next level, -1: none), `Leaning` (most of the work so far),
`Begin` (a new settler), `Worked(sheet, job, minutes)`, `Fought(sheet, points)`,
`Become(sheet, classId)` (keeps the old self), `Copy`. `Career`: `classId`,
`minutes`, `past`, `practice`; saved as it is.

### `CharacterFactory`
Creates sheets. `CreateSettler(speciesId)` makes a random adult: name, age,
stats, personality and two skills. `CreateNewborn(mother, father)` makes a
baby that inherits from both parents (or rolls stats if the father is
unknown). `NextId` is the id the next sheet will get.

### `NeedsRules` (static, pure)
- `ApplyHour(sheet, isMoving, species, thresholds)`: one hour of decay. Hunger
  drains faster for pregnant women. Also handles stamina, damage at 0 and
  hunger statuses.
- `UpdateHungerStatus`
- `Eat(sheet, nutrition)`: capped at 100.
- `SleepHour(sheet, sleepCfg)`

### `LifecycleRules` (static, pure)
- `ApplyDailyHealing`
- `AdvancePregnancy`: true when the baby is due.
- `ChildbirthDeathRisk`
- `ApplyBirthday`
- `Lifespan(aging, roll)`: triangular, 62–92, most likely 72; `LifespanBeyond(aging, age, rng)` for someone already that old
- `YearsLived(sheet, dayOfYear)`, `LifespanReached(sheet, dayOfYear)`

### `GatheringRules` (static, pure)
- `SkillEfficiency(sheet, skill, cfg)`: `1 + skill / divisor`.
- `ToolEfficiency(sheet, resource, cfg)`: the tool's multiplier if it helps
  with that resource, else 1.
- `Harvest(tile, sheet, type, efficiency, cfg, maxAmount?)`: takes one
  action's worth (at most `maxAmount`) and trains the item's skill.

### `FoodRules` (static, pure)
`EatBest(eater, cfg, take)`: one unit of the most nutritious food the source
gives (`take(type, max)` → amount); a part unit (leftovers) feeds in
proportion. Used for the store, a home, what is carried, and nursing.

### `CarryRules` (static, pure)
`BodyWeightKg(sheet)`, `GrowthShare(sheet)`, `LimitKg(sheet)`,
`LimitLitres(sheet, cfg)` (+ tool), `CargoKg/CargoLitres(cargo, cfg)`,
`Load(kg, litres, limitKg, limitLitres)` (the tighter of the two),
`SpeedFactor(load, body)`, `UnitsThatFit(kg, litres, limits, item, maxLoad)`.

### `PathFollower`
Moves a point along a tile path in world units; tile centres are at +0.5.
`SetPath(path)`, `Advance(distance)` (`IsMoving` turns false at the end),
`Stop()`, `SetPosition(x, y)`, `X`, `Y`, `PrevX`, `PrevY` (before the last
Advance, for smoothing), `Tile`, `FacingLeft`, event `FacingChanged`,
`Capture()` / `Restore()`.

### `ICharacterBody` / `CharacterBody`
The physical side of a character, as the brain sees it.

| Member | Description |
|---|---|
| `TilePosition`, `WorldX`, `WorldY`, `PrevWorldX`, `PrevWorldY` | Where it is, and was before the last tick |
| `IsMoving`, `IsBusy` | Busy means moving or inside an activity, e.g. sleep |
| `MoveTo(dest)` | Starts an A* walk; already there counts as arrived. Returns false if there is no path. No callback: the brain notices arrival |
| `StopMoving()` | |
| `BeginActivity()` / `EndActivity()` | Paired lock for activities that don't move |
| `Tick(deltaGameHours)` | Walks `TilesPerHour × deltaGameHours` (`CharacterSheet.TilesPerHour` = `tilesPerHourPerSpeed × MovementSpeed`) |
| `PathTilesLeft` | Steps of the current walk still ahead |
| `SpeedFactor` | Walking speed multiplier from the load (saved) |
| `PlaceAt(worldX, worldY)` | Stand there without walking (being carried) |
| `FacingChanged` | Event for sprite flipping |
| `Capture()` / `Restore(snapshot)` | Position, path and activity locks |

`CharacterBody(sheet, pathfinder, startTile)` is the real one; tests use
`FakeCharacterBody`.

### `Character`
One living person: `Sheet` + `Body` + optional `Brain`.

| Member | Description |
|---|---|
| `Id`, `IsAlive` | |
| `AttachBrain(brain)` | |
| `Update(deltaGameHours)` | Called every tick: body tick, then `Brain.Update` |
| `OnHour()` | Needs, `NeedsChanged`, death at 0 HP, then `Brain.OnHour` |
| `OnDay()` | Healing, pregnancy; raises `BirthDue` |
| `OnBirthday()` | A year older, on the sheet's `birthDayOfYear` |
| `Die(cause)` | Once only; logs and raises `Died` |

---

## Core / AI

### `GameTask`, `Agenda`, `TaskBoard`, `BoardBehaviour`
- `GameTask` — kind (`GameTaskKind`), origin (`TaskOrigin`), status
  (`GameTaskStatus`), priority, timing (`TaskTiming`: Work, Recreation,
  DayRound), label; target tile / building / creature,
  resource, amount, progress; `assigneeId`, `preassigned`, requirements
  (adultsOnly, job, skill ≥ minSkill); createdHour, expiresHour, pausedHour;
  `Step` (the BrainTask in progress). Plain saveable data.
- `Agenda` — `Active`, `Paused` (top = newest), `SetActive`, `EndActive`,
  `PauseActive(now, max)` (returns what fell off), `PopPaused`,
  `DropStale(now, hours)`, `Clear`; saved in BrainSnapshot.
- `TaskBoard` — `Find(id)`, `Find(match)`, `Post`, `Order(kind, tile, assignee)`, `OrderAt(tile, assignee)`,
  `Cancel`, `CanDo(task, sheet)`, `Score(task, sheet, at)`,
  `BestFor(sheet, at, out score, filter)`, `MatchAll()` (reserve open tasks for the
  most suitable free creature), `Claim`, `Release`, `Complete`, `Fail`,
  `CancelAbout(kind, creature)`, `TargetOf(task)`, `OnHour()` (expiry, gone
  targets, dead holders, matching), `Capture`/`Restore`. `TaskFinished` event.
- `BoardBehaviour` — `Priority()` (best board task's score among those whose
  timing allows it now; work tasks also only if the trip fits), `TryStart()` (claim, start
  its next step), `Started` (the agenda handle), `Complete(handle, step)`
  (progress, done). Steps: GoTo → Wander; Gather → Gather (haul when
  loaded); Build → Build; CareForChild → PickUp; Supply → Gather anywhere,
  Haul to the building; Process → Process; Haul → Collect, Haul; Restock →
  FetchSupplies, StockHome.

### `Cargo`
What a character carries: `Add`, `Take` (returns what was taken), `Get`,
`Total`, `IsEmpty`, `Types` (enum order), `Capture()` / `Restore()`. Amounts
below `Epsilon` are dropped.

### `Brain`
Decides what one character does.

| Member | Description |
|---|---|
| `Brain(sheet, body, sim)` | Creates the agent and the behaviours |
| `Update()` | Every tick: completes a task whose walk ended at its target, then decides if a decision is pending and the body is free |
| `OnHour()` | One hour of sleep if asleep, otherwise a new decision is pending |
| `WakeUp(stimulus)` | Called by `SensoryWorld`. Ends sleep, starts a restless period, and if alarming starts raising the alarm. False if not asleep |
| `OnDeath()` | Stops sleep and the alarm |
| `OnPickedUp()`, `OnPutDown()` | Being carried: stop sleeping, walking and tasks; put down: decide again |
| `ActiveTask`, `PausedTasks` | The agenda, for the HUD |
| `State`, `CurrentTask`, `ActiveTask`, `PausedTasks`, `IsSleeping`, `LastWakeCause`, `LoadKg` / `LimitKg`, `LoadLitres` / `LimitLitres` | For the HUD, the monitor and tests |
| `Capture()` / `Restore(snapshot)` | The whole brain, including behaviours and task |

Decision order: alarm → food → sleep → home chores → work → chat → wander → idle.
Each hour `OnHour` first checks `CollapseIfExhausted()` (Rest at or below
`sleep.collapseAtRest`: stop, pause the task, sleep where they stand, "collapses
from exhaustion"), then urgent-need interrupts.

### `BrainAgent`
What every behaviour shares.

| Member | Description |
|---|---|
| `Sheet`, `Body`, `Sim`, `Config`, `Unreachable` | The character, simulation, config and remembered unreachable tiles |
| `CurrentTask`, `StartTask(task, remember)`, `TakeFinishedTask()`, `ClearTask()` | The task being walked to. A failed start is remembered as unreachable unless told not to |
| `State`, `SetState` | Current brain state |
| `DecisionPending`, `RequestDecision()`, `ConsumeDecision()` | "Decide again" flag |
| `Now`, `Hour` | Game time |
| `TryWalkToResource(type, radius, makeTask)` | Starts `makeTask(tile)` for the nearest reachable tile with that resource, passing over scraps for a fuller tile within `scrapDetourTiles`; tries up to `pathAttemptsPerDecision` |
| `IsReachable(tile)` | Not in the unreachable memory |
| `IsWorthGathering(tile, type)` | At least `minTileAmount` of it left |
| `Home`, `IsAt(building)`, `IsNearHome(home)` | The character's home (or null); standing on it; within `housing.homeRadius` |
| `Cargo` | What is carried |
| `LimitKg`, `LimitLitres`, `LoadKg` (cargo + carried children), `LoadLitres`, `Load`, `IsLoaded` | Carrying: limits, what is carried, share of the comfortable limit (≥ 1 = time to hand it in) |
| `RoomFor(type, comfortable)` | Units of an item that still fit, up to the most that can be carried (or the comfortable limit) |
| `UpdateLoadSpeed()` | Sets `Body.SpeedFactor` from the load; every tick |
| `CountWorkMinute()`, `JobHoursToday`, `JobHoursLeft`, `DoneWithJobForToday` | The working day: minutes spent Working, Building or Hauling count for people with a job; reset at midnight |
| `WalkHours(a, b)`, `PathWalkHours` | Rough straight-line walking time; time of the walk just started, by its path |
| `IsFreeTime`, `TimingAllows(timing)` | Free time (outside work hours, after the job hours, or no job); whether a task's timing allows it now |
| `HoursUntilWorkEnds` | Until `schedule.workEndHour`; caps `JobHoursLeft` for everyone |
| `Gather(type, efficiency)` | Harvest on the current tile |
| `MakeNoise(loudness, description)` | Noise at the current tile |
| `Log(message)`, `Note(category, code, message)` | Event log entry about this creature where it stands |

### `UnreachableMemory`
Tiles to skip until a game hour: `Remember(pos, untilHour)`,
`IsBlocked(pos, now)` (drops expired entries), `Count`, `Clear()`,
`Capture()` / `Restore()`.

### `BrainTask` / `TaskKind`
A task as plain data: walk to `target`, then do `kind`. Depending on the kind it
uses `resource`, `skill`, `buildingId`, `characterId` or `hours`. Factories:
`Forage`, `Gather`, `Build`, `SleepAt`, `Shake`, `Wander`, `EatAtHome`,
`StockHome` (both carry the home's `buildingId`), `Haul` (stockpile id) and
`FetchSupplies` (stockpile id; `resource` Wood means firewood, else food),
`Process` (workshop id, hours), `Chat` (the other's `characterId`). `ToString()` gives a
HUD text such as "Gather Wood at (12, 40)".

### Behaviours (`IBrainBehaviour.TryStart()` → true if something started)

| Class | Does |
|---|---|
| `AlarmBehaviour` | `Trigger()` (costs Safety), then: shout once and start a Shake task towards the nearest sleeper within `raiseAlarmRadius`; repeat. `CompleteShake(task)`, `IsActive`, `Cancel()` |
| `FoodBehaviour` | Below `seekFood`: eat food being carried, else from the home's stock when at home, else the best food from the store (both instant), else an EatAtHome task if home is near and has food, else a Forage task. `CompleteForage()`, `CompleteEatAtHome(task)` |
| `SleepBehaviour` | At night or when exhausted: at home if it is (or its firewood can make it) comfortable and near — lie down there or a SleepAt task to it; else a SleepAt task to the nearest comfortable spot that isn't someone else's home; else `LieDown()` unless restless. `SleepOneHour()`, `WakeUp()`, `Stop()`, `IsSleeping` |
| `HomeBehaviour` | In work hours with empty hands, when the home's food or wood is below its restock line and the store can help: FetchSupplies at the stockpile for the emptier stock, then StockHome (or pick up on the spot without a stockpile). `CompleteFetch(task)`, `CompleteStockHome(task)` |
| `WorkBehaviour` | During work hours: a Process task at a workshop (Butcher), a Gather task for the job's resource, a Build task (Carpenter: own site first, else gather `MissingMaterials`), or idle tasks — only if it fits in the job hours left. A full load or a finished day goes to the stockpile first (Haul). `CompleteGather(task)` (into the cargo if a stockpile takes it, else the store; tool bonus), `CompleteHaul(task)`, `CompleteBuild(task)`, `CompleteProcess(task)` |
| `WanderBehaviour` | Goes idle; with chance `wander.chance`, a Wander task to a random nearby passable tile |
| `IdleBehaviour` | `WantsToChat` (Social below `idle.chatBelowSocial`); `TryChat()` starts a Chat task to the nearest awake, walking member within `chatRadius` (state Chatting); `CompleteChat(task)` — if the other is still adjacent and awake, both gain `socialPerChat` Social and affection. `TryLoiter()` — state Idle, with `loiterChance` a short stroll; always true |

`BrainState` is an enum (Idle, SeekingFood, Sleeping, Working, Building,
RaisingAlarm, reserved values, then Housekeeping, Hauling and Chatting).

---

## Core / Senses

### `Stimulus` (struct)
What a sleeper felt: `Kind` (`StimulusKind`: Noise, Touch, Smell, Cold, Heat),
`Position`, `Intensity` (as felt), `Alarming`, `SourceId`, `Description`.

### `ActiveScent`
A scent on a tile: `Type` (`ScentType`), `Position`, `Strength` (fades
hourly), `Description`.

### `WakeRules` (static, pure)

| Member | Description |
|---|---|
| `SleepDepth(sheet, cfg)` | 0–1, from missing rest, plus extra when exhausted |
| `WakeThreshold(depth, cfg)` | Interpolates between the light and deep thresholds |
| `ShouldWake(sheet, felt, cfg)` | The deciding test |
| `Perception(sheet)` | Wisdom multiplier |
| `Falloff(distance, range)` | Linear 1 → 0 |
| `HeardIntensity(listener, loudness, distance)` | Noise as felt |
| `SmelledIntensity(sheet, scentCfg, strength, distance)` | Scent as felt; food only counts when hungry |
| `IsComfortable(sheet, airC)`, `ThermalDiscomfort(sheet, airC, cfg)` | Temperature |

### `TemperatureModel`

| Member | Description |
|---|---|
| `AirTemperatureC(pos)` | Outdoor temperature + building warmth; inside a finished home the indoor temperature (or the outdoor one if a fire nearby makes it warmer) |
| `OutdoorC(pos)` | Climate + season − night drop |
| `NightOutdoorC(pos)` | Tonight's outdoor temperature (firewood planning) |
| `IndoorC(home)`, `HomeAt(pos)` | Outdoor + insulation + this hour's heating; the finished dwelling on a tile |
| `BuildingWarmthC(pos)` | Strongest finished warm building in range (dwellings excluded) |
| `SeasonOffsetC(season)`, `IsNight(hour)` | |
| `FindComfortableSpot(sheet, from, radius, allowed?)` | Nearest comfortable passable tile that `allowed` accepts, or null |

### `SensoryWorld`
Delivers stimuli and wakes sleepers.

| Member | Description |
|---|---|
| `EmitNoise(at, loudness, description, sourceId, alarming)` | Instant; returns how many sleepers it woke. The source doesn't wake itself |
| `AddScent(at, type, strength, description)` | Adds a scent and checks nearby sleepers at once |
| `Shake(waker, wakerPos, sleeper, alarming)` | Same or neighbouring tile only |
| `OnHour()` | Fades scents; checks every sleeper for smell, then temperature |
| `TryGetStrongestSmell(character, out stimulus)`, `CheckTemperature(character)` | Parts of the hourly check |
| `Deliver(character, stimulus)` | Wakes if strong enough; raises `SleeperWoken` |
| `IsAsleep(character)` (static) | |
| `Temperature`, `Scents` | |
| `CaptureScents()` / `RestoreScents(...)` | Save support |

The list of creatures comes from a callback (today the tribe), so animals can
be added without changing this class.

---

## Core / Dungeon

### `DungeonSystem`
Owns the entrances and what comes out of them. `Entrances`, `Stolen`,
`Traces`, `Blights`, `Lurkers` (foes standing about; shown once `seenAt >= 0`),
`Sightings`; `OnHour` (places the entrances, gives planned signs), `Update` (every
minute: who notices), `Give(entrance, sign)`, `MayStillSteal()`,
`Unnoticed(buildingId, type)` (stolen, not missed yet), `Capture`, `Restore`.

### `SignKind`, `StolenGoods`, `SignTrace`, `Blight`, `Lurker`, `FoeSighting`, `EntranceSnapshot`, `DungeonSnapshot`
What a foe does, and the saved state. `FoesConfig`, `SignConfig`: their part
of dungeon.json.

### `FightSystem`
Raids by weak foes and how the village meets them. `Foes`, `Raids`,
`Fighters`, `IsOn` (a fight the village knows of), `FighterOf(id)`,
`IsDown(id)`, `RaidOf(foe)`, `AttackOf(type)`; `OnHour` (planned raids),
`Update` (every minute), `Start(entrance)`, `Place(type, tile, count, store)`,
`Clear()`, events `Struck(Blow)` (for the view) and `Killed(type)`, `Capture`, `Restore`.

### `EmissarySystem`, `EmissarySnapshot`, `FoeVictim`; `EmissaryWhy`, `EmissaryAnswer`
The end point of a lost war. `IsHere` (the game stands still), `Why`, `Answer`,
`Killed`, `FoePower`, `VillagePower`, `Crowd`; `Update` (every minute),
`Measure(...)`, `Send(type, why)`, `Reply(answer)`, `Dismiss()` (developer menu),
`Capture`, `Restore`.

### `FightRules` (pure)
`D20`, `Hits`, `Attack`, `Defence`, `DamageDie`, `FightBonus` (of battle
experience), `FearRating`, `IsFit`, `Numbers` (how many foes come), `AtLevel` (a foe's numbers at its level),
`HitChance`, `Power` (what a person or a foe weighs in a fight).

### `Foe`, `Raid`, `Fighter`, `FightSnapshot`; `FoeMood`, `Stance`, `RaidAim`
The saved state. `FightsConfig`, `WeaponConfig`, `AttackConfig`: their part of
dungeon.json.

### `TroubleWatch`, `Trouble`, `TroubleKind`, `TroubleWhy` (Core/Simulation)
What the village can't get done. `Known` (told, latest first), `Look()` (once a
day by the clock), `Describe(trouble)`, `Find(key)`, `Capture`, `Restore`.
A new kind needs: finding it, `Explain`, `Describe`, `OverText`, and lines with
topic `want` in speech.json (`TroubleWatchTests.EveryHoldUp_HasWordsForThePeople`).

## Core / Speech

### `SpeechBook`, `SpeechFacts` (pure)
Sentences from speech.json. `Fitting(facts, replyTo)`: the lines that hold
now; `Pick(lines, rng)` by `Weight`; `Fill(text, facts, rng)`; `WordFor(key)`;
`Keys(text)`: its {names}; `SpeakerWords`: the words a speaker may have.
`SpeechFacts`: `Tag`, `Word`, `Holds(condition)`.

### `SpeechSystem`, `Utterance`
Who speaks, and who answers. Only watches the simulation, with random numbers
of its own; not part of `SimulationContext`. `OnHour()`, `SomeoneSpeaks()`,
`FactsOf(c, listener)`, `Entrances`, `Log`, event `Said`, `Detach()`.

### `ElderBook`, `ElderNote`, `ElderSubject`, `ElderConfig`
What the elder has heard, by subject (speech.json `elder`). `Hear(utterance)`
keeps it if its topic belongs to a subject (the same words again are one note
with `times`; an answer goes with what it answers); `About(subject)`: newest
first; `Subjects`, `Capture`, `Restore`. Read only by the view.

---

## Core / Buildings

| Class | Description |
|---|---|
| `BuildingType` | Enum of all building kinds |
| `BuildingDefinition` | Static data per type: cost, build hours, capacity, description; for homes `dwelling`, `foodCapacity`, `woodCapacity`, `insulationC`, `heatingTargetC`, `woodPerDegreeHour`, `HasFireplace` |
| `BuildingCatalog` | All definitions from buildings.json: `Get(type)`, `All` |
| `BuildingData` | A placed building: `id`, `buildingType`, `position`, `isConstructed`, `constructionProgress`, `occupantIds` (tenants), `HasRoom`, `storage` (a home's food and wood: `GetStored`, `AddStored`, `TakeStored`), `heatingC` (degrees the fire adds this hour); `condition` is not used yet |
| `StockpileRegistry` | Finished buildings whose `stores` list a resource; in `SimulationContext.Stockpiles`. `Takes(b, r)`, `AnyTakes(r)`, `NearestFor(r, from, minRoom)` (with room), `NearestForAny(types, from)`; own stock: `IsPile(b)`, `IsWorkshopStore(b)`, `Capacity(b)` (storageWorkDays × worker recipe input/h × job hours), `Stored(b)`, `Room(b)`, `HandIn(b, r, amount, store)` (into its own stock up to its room, or the tribe store; returns what was taken) |
| `ProductionRules` (static, pure) | Recipes: `InputForHour(recipe, efficiency, input, wood)`, `OutputFor`, `WoodFor`, `Efficiency(recipe, worker, cfg)` (skill × tool) |
| `HouseRules` (static, pure) | `UnheatedIndoorC`, `IndoorC`, `HeatingNeededC`, `WoodPerHour`, `HeatFromWood`, `WoodTarget`, `FoodTarget`, `NeedsRestock`, `FillRatio` |

### `BurialSystem`, `Grave`, `BurialRules`
Graves outside the camp (`SimulationContext.Burials`). On `Tribe.MemberDied`
a `Grave` is chosen (first one `graveDistance` out, later ones near it) and
a Bury task posted. `GraveOf`, `GraveAt`, `BodyAt`, `NeedsBuilder`,
`StillNeeded(task)`; steps `PickUpBody`, `Dig`, `Carve`, `Attend`; hourly
`OnHour` (bodies, gravestone tasks, funerals); `Capture`/`Restore`.
`Grave.Inscription` gives "name, born …, died …". `BurialRules`: `BirthYear`,
`IsRelative`, `IsMourner`, `CeremonyStart`.

### `HousingSystem`
Homes and their tenants; created by `SimulationContext` (`Housing`). Holds no
state: tenants, stock and heating live on `BuildingData`.

| Member | Description |
|---|---|
| `OnHour()` | Each home with a fireplace and a tenant inside burns wood for this hour and sets `heatingC` |
| `OnDay()` / `AssignHomes()` | The homeless move in (partner's, parent's, else nearest home with room); partners move together. Also runs when a dwelling is finished. The dead are removed |
| `HomeOf(id)`, `Homes()`, `IsHome(b)`, `AnyoneHome(home)` | Lookups |
| `FoodStored`, `FoodTarget`, `WoodTarget`, `NeedsSupplies` | Stock and targets |
| `TryEatAtHome(home, sheet)` | Eats one unit of the best food in the home |
| `Cook(home)` | One hour of the home's recipes by the best cook at home (raw → cooked meat, burning firewood); also run from `OnHour` |
| `HomeFoods(home)` | What counts as the home's food, fetch order: recipe inputs first (raw meat), then edible food best first |
| `WoodFirst(home)` | Firewood is the emptier stock worth fetching |
| `PickUp(home, cargo, carry, wood, food)` | Takes what the home is missing from the tribe store into a cargo |
| `Deliver(home, cargo)` | Puts carried food and wood away up to the capacities; the rest stays carried |
| `Restock(home, carry)` | Pick up and deliver at once (tests, no walking) |

### `ConstructionService`

| Member | Description |
|---|---|
| `PlaceBuilding(type, pos, skipResourceCheck)` | Checks the tile (and fertility for farms) and the cost, then pays and places it. Raises `BuildingPlaced` |
| `ProgressConstruction(building, builder, hours)` | Adds progress (faster with Carpentry) and trains Carpentry; completes the building when done |
| `Complete(building)` | Finishes it at once; raises `BuildingCompleted` |
| `RemoveBuilding(building)` | Takes it off the map; raises `BuildingRemoved` (torn down, given up, a finished road tile) |
| `PlaceBuilding(…, quiet)` | `quiet` leaves out the log line (road tiles) |
| `DecayBuildings()` | Monthly; placeholder |
| `Catalog` | |

---

### `ZoneMap`, `Zone`, `ZoneRect`, `ZoneScope`, `ZoneKind`

The player's zones (`SimulationContext.Zones`). A `Zone` has a kind
(`ZoneKind`: Build, Gather, Hunt, Fish, Graveyard, NoEntry, NoChildren),
rectangles (`Rects`; `x`, `y`, `width`, `height` are their bounding box),
`forbid` (Build), a scope (`Any`, `Category`, `Type`) with `category`,
`buildingType` or `resource`. `Matches(def)` (Build zones, never a road),
`MatchesGather(resource)`, `Contains`, `Overlaps`, `Area`, `Subject`.

| Member | Description |
|---|---|
| `Add(x, y, w, h, forbid, scope, category, type)` | Draws a building zone; raises `Changed` |
| `AddKind(kind, x, y, w, h, scope, resource)` | Draws a zone of another kind |
| `AddTo(startX, startY, x, y, w, h, layer)` | Grows the zone on top (in that layer) at the start tile; null if none |
| `Reduce(x, y, w, h, layer)` | Cuts the rectangle out of every zone (of that layer) it touches; returns how many changed |
| `EraseOverlapping(x, y, w, h, layer)` | Removes touched zones (of that layer) whole |
| `ZoneAt(x, y, layer)`, `On(layer)`, `LayerOf(kind)` | Zones by layer (`ZoneLayer`: Building, Gathering, Access; `Zone.Layer`) |
| `HasGatherFor(r)`, `AllowsGather(r, at)` | Gathering, hunting, fishing zones |
| `HasGraveyard`, `GraveyardTiles()` | Graveyard zones |
| `NoEntryAt(x, y)`, `Attach(grid)` | No-entry rules; kept on `TileData.noEntry` |
| `IsBuildingLand(at)` | Inside an allowing building zone: its trees are left standing unless a site is planned on them |
| `EraseOverlapping(x, y, w, h)`, `Clear()` | Removes zones; returns how many |
| `HasAllowFor(type)` | Does any allow zone match this type? |
| `Allows(type, x, y, w, h)` | May this footprint be built? Forbid wins; with allow zones for the type, every tile must lie in one |
| `Forbids(building)` | Does a forbid zone touch its footprint? |
| `CandidateTiles(type)` | The tiles of the type's allow zones (where the planner searches) |
| `Capture()`, `Restore(zones)` | Saving |

### `WaterSystem`

Water (`SimulationContext.Water`). `OnHour` (everyone drinks: home water at
home, else the flask; thirst and dehydration), `Drinks(sheet)` (not the
little ones), `Capacity(b)`, `IsWell(b)`, `IsSource(at)` (beside a well or
water), `NearestSource(from, fits, out wellId)`, `HomeNeedsWater`,
`HomeWantsMore`, `Pour(home, litres)`, `FillFromHome(sheet, home)`,
`FillAtSource(sheet)`.

### `DemolitionSystem`

Tears down buildings whose replacement stands. Listens to
`BuildingCompleted`: a finished building with `replacesId` marks the old one
`demolish` (if a zone still forbids it). `AnyPending`, `HoursToDemolish(b)`,
`Progress(b, worker, hours)` (with the carpentry bonus), `TearDown(b)`
(drops `Recovery` × build cost and the stock, removes it), `CancelSite(site)`
(a forbidden site: drops what was delivered, removes it). `HoursShare`,
`Recovery` from `construction` config.

### `RoadSystem`

Roads (`SimulationContext.Roads`). `Plan(x, y, w, h)` places 1×1 `Road` sites
on buildable tiles; a finished one is removed and its tile becomes road.
`Remove(x, y, w, h)` cancels sites and takes up road. `SetRoad(tile, road)`
(clears small plants, keeps `WorldGrid.RoadCount`, raises `RoadChanged`),
`Planned`.

---

## Core / Tribe

### `ResourceInventory`
The shared store: `Add`, `Remove` (all or nothing), `GetAmount`, `Has`,
`GetAll` (a copy).

### `Tribe`

| Member | Description |
|---|---|
| `Settle(start, count, stock)` | Fills the store, places a lit camp fire and spawns settlers near the start |
| `Spawn(sheet, pos, withBrain)` | Adds a character; raises `MemberAdded` |
| `Members`, `Population` | Living members |
| `FindMember(id)`, `FindSheet(id)` | Living members only |
| `FindAnyone(id)` | Includes the dead, for family history |
| `Update(deltaGameHours)`, `OnHour()`, `OnDay()` | Pass ticks to every member (over a copy of the list) and to `Family`; `OnDay` also holds the birthdays of the day |
| `Factory`, `Family`, `SpawnScatter` | `Factory.NextId` is settable for loading |
| `Departed`, `RestoreDeparted(sheet)`, `RestoreMember(sheet, body, brain)` | Save support; the restore methods raise no events |
| `MemberDied` | Raised after removal, the death scent and widowing |

Births: the mother leaves the Pregnant state and her birth time is recorded.
Both parents are linked to the child, the childbirth risk is rolled, and the
baby's cry is emitted.

### `LabourSystem`
Who does what; in `SimulationContext.Labour`. State lives on sheets (`currentJob`,
`tool`) and buildings.

| Member | Description |
|---|---|
| `AssignSettlerJobs()` | The jobs a new tribe starts with (`labour.settlerJobs`: a hunter, a farmer), each to the idle adult best at its skill; skips a job already held. `Tribe.Settle` runs it before the planner, so the butcher (also chosen by hunting) doesn't take the best hunter |
| `OnSettled()` | After the planner laid out the camp: settler jobs (if not yet given), builders, workplaces, jobs |
| `OnSitesChanged()` | New sites: `AssignBuilders()`, `AssignWorkplaces()` |
| `OnDay()` | Builders, workplaces, then jobs |
| `AssignWorkplaces()` | One worker per workplace building (planned or finished), best at the skill: the butcher |
| `AssignBuilders()` | While there are sites, make sure someone is a carpenter (the idle adult best at Carpentry) |
| `AssignJobs()` | Fills each quota's open slots (`Slots(share, adults)` = share × adults rounded up) with the best-skilled idle adults: the first slots' roles in order, counting those who already hold one |
| `GiveJob(character, job)` | Sets the job and hands over its tool |
| `Adults()` | Living adults |

### `CarrySystem`
Carrying the little ones; in `SimulationContext.Carrying`.

| Member | Description |
|---|---|
| `Update()` | Every tick: carried children are placed on their carriers |
| `OnHour()` | `AssignCarriers()`, then each carried child is nursed if hungry and naps if not well rested |
| `AssignCarriers()` | Children under `carriedUntilAge` without a living adult carrier are picked up (mother, father, nearest adult); older ones are put down. Also runs when someone is born |
| `CarriedKg(carrierId)`, `CarriedBy(carrierId)` | Weight and list of the children someone carries (weight cached) |
| `IsCarryAge(sheet)` | Young enough to be carried |
| `PickUpBy(child, carrier)` | Pick up now (carrier next to the child); cancels the child's CareForChild task |

### `BuildingTasks`
What buildings ask of people, as TaskBoard tasks; in `SimulationContext.BuildingTasks`.


Also clearing sites: `FellingTasks` posts a wood `Gather` for each tree on a
site, `StumpTasks` (in `Refresh`) a `ClearStump` for each stump on one, `StumpHours` (half a working day), `StumpOn(tile)`,
`DigStump(at, hours, worker)` (true when the stump is out; no wood).

| Member | Description |
|---|---|
| `Refresh()` / `OnHour()` | Posts (once each) Build per site, Supply per missing material, Process per workshop with input, Supply per stock-keeping pile with room, Haul per workshop output, Restock per home that needs it |
| `StillNeeded(task)` | Whether the building still needs it (the board finishes tasks that aren't) |
| `InputAt(shop, input)` | A recipe's input: the workshop's own stock, else the tribe store |

### `SettlementPlanner`
What to build, and where; in `SimulationContext.Planner`. Reads the world, holds no state.

| Member | Description |
|---|---|
| `ChooseStart(near)` | Before a new game: the start site in the inner half of the map (`StartSiteFinder`), its build zone marked out; returns where the settlers arrive (the camp fire's place nearest its middle) |
| `PrepareStart(arrival)` | Settlers put down at a given spot: the start zone near it (`StartZoneCorner`) if none exists; returns the camp fire's place |
| `OnSettled(arrival)` | Lays out the camp building (free) where the settlers arrived, then `Plan()` |
| `OnHour()` / `Plan()` | Places the settlement sites in order, then housing while `HousingShortfall() > 0` (≤ `maxOpenHousingSites` open), whatever the store can pay; tells `LabourSystem` |
| `CampCentre` | Position of the oldest camp building, or null |
| `MissingMaterials` | What the next unaffordable building lacks |
| `HousingShortfall()` | Members without a place in a dwelling (finished or being built) |
| `FindSite(centre)` | Nearest buildable tile with `siteSpacing` free tiles around, on land reachable from the centre |
| `Reaches(at)` | The tribe can walk from the camp to this tile (flood fill once per hour; true before there is a camp) |

### `StartSiteFinder` (static)
`Find(grid, constructionConfig, near)` → `Site` (`corner`, `size`, `centre`,
`meetsRules`, `plains`, `water`, `score`): the best `startZoneSize` square
centred in the inner half of the map with enough grass, little water and
land walkable as one piece (`Walkable(grid, x0, y0, size)`), scored on grass,
soil, and wood, food and fresh water within `SurroundTiles` (10).
`NearestTo(grid, config, arrival, size)`: settlers put down at a given spot
(`SettlementPlanner.PrepareStart`, tests): the nearest qualifying square
within `startZoneSearchRadius`.

### `WalkableArea` (static), `SummedTable`, `GridPos.Neighbours4`
Shared map helpers. `WalkableArea.Fill(grid, start[, x0, y0, w, h, out
reached])`: the tiles an adult can walk to from `start` (4 neighbours,
passable, may enter), for the planner's reach and start sites.
`SummedTable(grid, value)`: `Sum(x0, y0, w, h)` of a per-tile value in O(1).
`TileData.IsWater` / `IsWaterType(type)`: river, lake or sea.

### `FamilyRules` (static, pure)

| Member | Description |
|---|---|
| `AreCloseKin(a, b)` | Parent/child or (half-)siblings |
| `IsAvailableForPartner`, `CanPartner(a, b, cfg, now)` | Free, adult, man and woman, age gap OK, not mourning, not kin |
| `AreMutuallyFond` | Both at or above `partnerThreshold` |
| `AffectionGainPerHour(from, to, cfg)`, `AddAffection(...)` | Bonding (clamped) |
| `IsFertileAge`, `CanConceive(sheet, cfg, now)` | Fertility, starvation, pregnancy, postpartum |
| `ConceptionChance(mother, father, cfg, now)` | Daily chance, 0–1 |
| `Conceive(mother, father)` | Sets the pregnancy and the Pregnant status |

### `FamilySystem`
Applies `FamilyRules` to a group: `OnHour(members)` handles bonding and
partnering, `OnDay(members)` ends mourning and rolls conception,
`OnPartnerDied(deceased, survivor)` widows the survivor, and
`FormPartnership(a, b)` pairs two people directly. Events: `PartnershipFormed`,
`Conceived`.

---

## Core / Simulation

### `SimulationContext`
Creates and wires one whole simulation. Constructor:
`(config, width, height, random?, log?, calendar?)`. Properties: `Config`,
`Random`, `Log`, `EventLog`, `Diagnostics`, `Calendar`, `Grid`, `Pathfinder`,
`Dump` (the settlers' goods), `Ground`, `Goods`, `Construction`, `Zones`,
`Roads`, `Demolition`, `Tribe`, `Tasks`, `BuildingTasks`, `Standing`,
`Senses`, `Housing`, `Stockpiles`, `Labour`, `Planner`, `Carrying`, `Farms`,
`Fires`, `Water`, `Food`, `Spoilage`, `Stocks`, `Burials`, `Plants`,
`Herds`, `Monitor`, `WorldSeed`.

| Member | Description |
|---|---|
| `Tick()` | One game minute: everyone moves and may act, then the clock advances |
| `AdvanceMinutes(n)`, `AdvanceHours(n)` | Many ticks |
| `TickHours` | Tick length in game hours (1/60) |
| `Hooks` | What the clock drives, in order: `ClockHook` (`step` Hour/Day/Month, `system`, `action`) |
| `DriveOnly(systems…)` | Tests: the clock drives only these (the others stay built and connected but idle; Tribe also covers the people's minute steps). The module environments in Tests/ use it |

See [ARCHITECTURE.md](ARCHITECTURE.md) for the tick wiring.

### `SimulationRunner`
Turns real time into ticks.

| Member | Description |
|---|---|
| `Advance(realSeconds)` | Runs `realSeconds × TimeScale × 60 / SecondsPerGameHour` ticks, at most `MaxTicksPerFrame`; returns how many ran |
| `InterpolationAlpha` | Fraction of the next tick already elapsed, for smoothing |
| `Sim`, `SecondsPerGameHour`, `TimeScale`, `Paused`, `TicksPerSecond`, `Reset()` | |

---

## Core / Persistence

See [SAVING.md](SAVING.md) for the big picture.

| Class | Description |
|---|---|
| `SaveData.cs` | Plain data classes: `SaveGame` (root, `CurrentFormatVersion`), `SaveSummary`, `CalendarSnapshot`, `WorldSnapshot`, `BuildingSnapshot`, `TribeSnapshot`, `CharacterSnapshot`, `SheetSnapshot`, `BodySnapshot`, `PathFollowerSnapshot`, `BrainSnapshot`, … |
| `SaveMigrations` (static) | `OldestLoadable` (3), `Upgrade(save)`: runs the upgrade steps N → N + 1 up to `SaveGame.CurrentFormatVersion`; `CoversAllVersions()`. One step per format change; none yet |
| `SaveGameMapper` (static) | `Capture(ctx, slot, utcNow)` → `SaveGame`; `Restore(save, config, log)` → a new `SimulationContext` (upgrades loadable older formats with `SaveMigrations`, refuses too old, newer or incomplete saves); `CaptureSheet` / `RestoreSheet` |
| `SaveCodec` (static) | `Encode(json, options)` → bytes; `Decode(bytes, passphrase)` → JSON. Gzip + AES-256 + HMAC, or plain JSON |
| `SaveCodecOptions` | `Compress`, `Encrypt`, `Passphrase`; `ReadableJson()` |
| `SaveFileStore` | Slots in a folder: `SaveSimulation(ctx, slot)`, `LoadSimulation(slot, config, log)`, `Save` / `Load` (raw), `List()` (newest first), `Exists`, `Delete`, `IsValidSlotName`, `PathFor`. Crash-safe writes |
| `BinaryPacking` (static) | `PackBytes` / `UnpackBytes`, `PackFloats` / `UnpackFloats`: base64 little-endian arrays |
| `SaveFormatException` | Damaged, edited, incomplete or newer save |

---

## Unity layer

| Class | Description |
|---|---|
| `GameRoot` (static) | Composition root. `Context` (lazy), `EnsureCreated()`, `Replace(ctx)` with the `ContextReplaced` event (a game was loaded), `WorldWidth`/`WorldHeight`/`SimulationSeed`. Resets its statics on entering Play Mode |
| `GameConfig` (static) | Loads `Resources/Config/*.json` with `UnityJsonSerializer` and logs `Problems`. `Current`, `Use(db)`, `Reload()`, `LoadFromResources()` |
| `UnityAdapters` | `UnityLog`, `UnityJsonSerializer`, `UnityPerlinNoise`, and `GridPos ↔ Vector2Int` (`ToVector2Int`, `ToGridPos`) |
| `SimulationManager` | Owns a `SimulationRunner`, feeds it `Time.deltaTime` each frame, and switches it to the new simulation on load. `secondsPerGameHour`, `timeScale`, `isPaused`, `SetPaused`, `SetTimeScale`, `GetDateString`, `Calendar`, `InterpolationAlpha` |
| `SaveGameManager` | Saving and loading in Unity: `QuickSave`, `QuickLoad`, `Save(slot)`, `Load(slot)`, `ListSaves`, `Exists`, `Delete`. Inspector: `quickSaveSlot`, `folderName`, `encrypt`, `compress` |
| `GameBootstrap` | Checks scene references, adds a `SaveGameManager` if missing, starts world generation. Keys: Space pauses, 1–4 set the speed, F5 quick save, F9 quick load |
| `WorldMap` | Gives renderers tile access: `Grid`, `GetTile` |
| `WorldGenerator` | Inspector settings; runs `WorldGenerationAlgorithm` over several frames with `UnityPerlinNoise`, renders, then raises `OnWorldReady(start)`. Discards its world if a save was loaded meanwhile |
| `WorldRenderer` | Makes the Grid isometric (Awake), draws the ground (variant and tint per cell, one batch), buildings, fog, camera pan (keys, or dragging with the right mouse button, which also stops following), zoom and follow; keeps the view's centre over the map. `DragThresholdPixels` (6) tells a right-drag from a right-click. `RenderAll` (also after a load), `PlaceBuildingSprite` (a standing sprite per building from `BuildingArt`, fields flat), `RedrawBuildings`, `RemoveBuildingSprite`, `RefreshTile`, `RevealTiles`, `JumpToTile`, `FollowTransform`, `StopFollowing`. Inspector `groundLook`. Draws the ground on 4 tilemaps "Ground 0"–"Ground 3" (the dual grid, half a tile down) under the empty TerrainTilemap |
| `IsoView` (static) | Unity side of `IsoMath`: `Configure(grid)`, `TileToWorld`, `TileCentre`, `WorldToTile`, `TileUnderScreen(cam, screen)`, `TilesInView(cam, margin)`. Everything drawn at a tile or clicked goes through it |
| `TransitionTiles` | Edge pieces baked at start from `GroundTiles`: each terrain's art cut to the 14 partial masks in 4 variants, in its style; land over water also with a wet rim and foam. `Build(ground)`, `Get(type, mask, variant, foam)` |
| `GroundComposer` | What a drawn cell of the dual grid shows: `Load(w, h, tileAt)`, `Refresh(x, y)`, `Compose(i, j, pieces)` (tile and tint per layer, tints averaged over the corners of each terrain), `CellsWide`/`CellsHigh` |
| `GroundTiles` | Placeholder ground art: 16 variants per terrain, 64×32 px diamonds drawn in code (one 4×4 atlas per terrain), drawn lighter so tints can darken them. `Build(averageTint)`, `Get(type, variant)`, `Blank` (white diamond for buildings) |
| `TileTextureFactory`, `TilePalette` | Placeholder fog tiles and character sprites; `GenerateAll` |
| `ResourceMarkers` | The standing objects: one tilemap per kind (trees, bushes, rocks, herds, clay, wheat, piles, graves) in Individual mode at the characters' sorting order. `Reset(w, h)`, `Refresh(tileAt, w, h, cells)` (only cells in view, only changes). Variant, brightness, offset and mirror per tile from a position hash |
| `ObjectArt`, `ObjectKind` | Placeholder object art, 64 × 96 px with the foot at (32, 12): `Paint(kind, variant)`, `VariantsOf(kind)` (16 for trees, bushes, rocks; 4 others). Light from the upper left, soft shadows |
| `ObjectSprites` | All object pictures in one atlas, as tiles with the foot as pivot: `Build()`, `Get(kind, variant)` |
| `BuildingArt` | Placeholder building art: `Paint(type, w, h, built, colour, fill, lit)` → pixels, size, pivot (the footprint's bottom corner) and `chimneyTop`. Houses with chimneys, stockpiles in fill levels 0–4, camp fire lit or out, sites. `IsFlat` (fields), `HasChimney`, `ShowsFill` |
| `ChimneySmoke` | Animated smoke puffs over a chimney, one sorting order above the objects; `Add(building, at, order, phase)`. Turned on by WorldRenderer while `BuildingLook.Smokes` |
| `TribeManager` | Calls `Tribe.Settle` on world ready (unless a game is loaded). Creates a prefab view per `MemberAdded`, fades views on `MemberDied`, and rebuilds all views after a load. `Characters`, `Goods`, `Tribe`, `Population`, `FindController(id)`, Inspector `settlerCount` (12; renamed from `startingCount` so scenes take the new default); the settlers' goods come from `generation.startingStock` in individuals.json |
| `BuildingManager` | Draws building sprites on `BuildingPlaced`, removes them on `BuildingRemoved`, and redraws them after a load; `PlaceBuilding(type, Vector2Int)` |
| `ZoneTool` | The Zones panel ("Zones" button in the top bar): layer tabs Building / Gathering / Access, each with its own zone tools, plus Add to zone, Reduce zone, Erase zone (on that layer), Road and Remove road (Building), and "Show all layers"; the subject list (anything, a category, one type); left-drag a rectangle to apply; right click or Esc puts the tool down. Shows the zones on the map while open (tilemaps "Zones", "Zone preview"). `Busy` (PlayerOrders gives no order then), `WantsMouse(screen)` (OnScreenUI doesn't select a tile) |
| `BuildingArt.Paint` (Well) | A stone shaft with water, windlass and a small roof |
| `FieldTiles` | Field pictures: 5 stages × 4 variants (`Build()`, `Paint(stage, variant)`, `Index`); WorldRenderer draws them per tile by `BuildingLook.FieldStageAt` |
| `RoadTiles` | Road art: 16 cobble variants as ground diamonds, `Build()`, `Paint(variant)`. WorldRenderer draws finished road on the tilemap "Roads" |
| `CharacterController2D` | View of one `Character`: draws it between its previous and current tick position in `LateUpdate`, click selects, `PlayDeath()`. `Bind`, `Character`, `Sheet`, `Visuals` |
| `CharacterVisuals` | The person's picture (changes with age), tint for needs, facing, death fade (Inspector look values). Sorts by the feet with trees and buildings. `Bind`, `FadeOut`, `Height`, `HalfSize` (click area), `CentreHeight`, `Offset` (a carried child at the carrier's shoulder) |
| `SettlerArt`, `SettlerPictures` | The 32 painted settlers (`Paint(gender, stage, variant, shadow)`, 40 × 64 px, foot at (20, 6), looking right) and their sprites, kept once painted |
| `CharacterLook` (Core) | Which picture: `StageOf(AgeGroup)` (`LifeStage` SmallChild, Teenager, Adult, Old) and `VariantOf(id)` 0–3. Not saved |
| `BrainController` | Shows `Brain` state on the prefab: `Bind`, `CurrentState`, `CurrentTask`, `IsSleeping`, `Brain` |
| `OnScreenUI` | IMGUI HUD: event log (reloaded after a load; "Show:" picks a category), population, store, selected character sheet with state and task, follow and jump buttons. Adds the `DiagnosticsPanel`. `SelectCharacter`, `JumpAndFollow` |
| `SpeechView` | Creates itself. Runs the `SpeechSystem` of the current game; bubbles, the "Talk" button and panel, `Logs/talk.log`. `Speech` |
| `Hud` | Shared by all panels: text size (`Scale`), styles, `Line` / `Row` / `Height` (rows as high as the font needs), places (`BarRect`, `Top`, `MiddleX`, `LogTop`...), `Cover` and `HasMouse` (is the mouse on a panel?) |
| `ExitView` | Creates itself. The "Exit" button and its question: save and quit (quick save), quit without saving, keep playing; the game is paused meanwhile |
| `ElderView` | Creates itself. The elder's screen: subjects on the left, what was said on the right; the "Elder" button counts what is new. |
| `DevView` | Creates itself. The developer menu (F10; button "Dev" in the editor and development builds): places foes with a click, starts a raid, clears foes, heals. `Busy`, `ShowUnseen`, `HasButton` |
| `EmissaryView` | Creates itself. The emissary's window: why it came, "We fight", "We submit", "Look round"; after the answer the end point |
| `FightView` | Creates itself. Alarm line with a "Show" button, health bars, damage numbers |
| `FoeView`, `FoePictures`, `FoeArt` | Creates itself. Seen foes on the map, standing about or attacking, a faint picture for a day afterwards; the pictures (one per kind, 64 × 72 px, foot at (32, 10), facing left) |
| `DungeonEntranceViews`, `EntranceArt` | One sprite per entrance: `Show(entrances, order)`, `Clear()`; placeholder pictures, 128 × 128 px with the foot at (64, 24) |
| `DiagnosticsPanel` | Debug panel (F12): the monitor's open issues and recent reports (Info optional); click a line to jump to its tile; a badge with the counts while hidden; "Open log folder" |
| `LogFiles` (static) | Writes `diagnostics.log` and `chronicle.log` (every chronicle entry, beyond the 2,000 kept) to `persistentDataPath/Logs`; a session's files replace the last ones (kept as `*-previous.log`). `GameRoot` attaches each new or loaded simulation |
| `UIManager` | Singleton that forwards `ShowCharacterSheet` / `HideCharacterSheet` to `OnScreenUI` |

## Editor

| Class | Description |
|---|---|
| `SceneBuilder` | *TribeGame* menu: build a complete scene (managers, tilemaps, camera, Character prefab), print its status, check the menu works |
| `MenuTest` | *TribeGame → 0. Verify Editor Assembly*: checks that editor scripts compile |

Test helpers (builders, fakes) are described in [../Tests/README.md](../Tests/README.md).
