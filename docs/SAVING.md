# Saving and loading

A game can be saved at any moment and loaded later. It then continues exactly
as if it had never stopped. The tests check this byte for byte: they run a
game, save it mid-walk, load it, run both copies for 20 more days, and compare
everything.

## In the game

| Key | Action |
|---|---|
| F5 | Quick save to the slot `quicksave` |
| F9 | Quick load from `quicksave` |

`SaveGameManager` (a scene object, created automatically if missing) also offers
`Save(slot)`, `Load(slot)`, `ListSaves()`, `Exists(slot)` and `Delete(slot)`
for a future save/load menu. Slot names may use letters, digits, `-` and `_`,
up to 40 characters.

Files are written to `Application.persistentDataPath/Saves/`:

```
quicksave.tsav        the game
quicksave.meta.json   readable summary (date, in-game date, population) for menus
```

If loading fails because the file is damaged, edited, too old or from a newer
version, the current game keeps running and the reason goes to the event log.

## What is saved

Everything that changes during play:

- **Time:** calendar to the minute, and the random generator's exact state, so
  the dice roll the same afterwards. The date is saved as such; loading finds
  the played day on or after it, so a save still loads after the year's
  length in config changed. The world keeps the played days per year it was
  saved with (`WorldSnapshot.playedDaysPerYear`): plant ages count played
  days and are rescaled if config's year length differs.
- **World:** every tile (terrain, climate, fog, reserved flag, road), every
  resource node with its amount, plant stage and age, and buildings with
  their ids, construction progress, assigned builder, room (`occupantLimit`),
  tenants (`occupantIds`), stock (`storage`, `lots`), this hour's heating
  (`heatingC`), crop (`cropState`, `cropDays`), spoiled food (`spoiled`),
  whether a site still waits for its materials (`awaitingMaterials`), a
  home's water (`waterL`), and the move out of a forbidden zone
  (`replacedById`, `replacesId`, -1 for none; `demolish`, `demolishProgress`).
  Who lives where is derived from the tenants.
- **Tribe:** every living character: sheet, body (position, path, step along
  it, facing, activity locks, speed from the load) and brain (state, current
  task, sleep, restlessness, alarm, last wake cause, unreachable tiles, cargo
  and its batches, packed meals, the water bucket, minutes worked today, the
  active task and the paused ones). The sheet includes the birthday
  (`birthDayOfYear`), the lifespan (`lifespanYears`, 0 until drawn), job,
  tool, who carries a little one (`carriedById`, -1 for none), thirst and
  flask. The dead are kept for family history. Id counters are saved too.
- **Goods:** the settlers' goods by the camp fire (`inventory`,
  `inventoryLots`), the piles on the ground (`groundPiles`), and what the
  next planned building lacked at the last plan (`plannerMissing`).
- **Graves:** every grave (the dead's id, name, dates, tile, where the body
  lies and who carries it, burial and carving progress, the funeral) and the
  first grave's tile (`hasGraveyard`, `graveyard`).
- **Zones:** the player's zones (`zones`: id, kind, rectangles and their
  bounding box, allow or forbid, scope, category, building type, resource).
  No-entry tiles are rebuilt from them on loading.
- **Dungeon** (`dungeon`): the entrances (kind, tile, active, signs given, the
  next one planned), a year of thefts with what nobody has noticed yet, and
  traces lying about, and land where the plants are dying (`blights`).
- **The elder's book** (`elderBook`): what the elder has heard.
- **Other:** the task board (orders, children to carry, the next task id),
  lingering scents, the stock graph's readings, and the event log (last
  2,000 entries).

What is **not** saved: the JSON config, which is reloaded from
`Resources/Config`. Each save stores a fingerprint of the config. Loading with
different config works but logs a warning.

## File format

```
[ "TRSV" | version | flags | IV (16 bytes, if encrypted) | payload | HMAC-SHA256 (32 bytes) ]
```

- **payload:** UTF-8 JSON, then gzip (flag 1), then AES-256-CBC (flag 2).
- **HMAC:** covers everything before it. An edited or damaged file is refused
  instead of loading garbage.
- **Keys:** derived from a passphrase built into the game
  (`SaveCodecOptions.DefaultPassphrase`). This is light protection against
  casual editing, **not real security**: anyone with the game code can decrypt
  saves.
- **Readable mode:** turn off both `encrypt` and `compress` on
  `SaveGameManager`. The file is then plain JSON, handy for debugging or
  modding. Loading accepts both kinds.
- **Large arrays:** per-tile data is packed as little-endian binary in base64
  strings (`BinaryPacking`).
- **Size and speed:** a 400×400 world is about 8.5 MB of JSON and a 4.4 MB file.
  Saving takes roughly 0.7 s, loading about 0.6 s (measured on mono).
- **Crash safety:** writing goes to a temp file first. The old file is kept as
  `.bak` until the swap is done, and loading falls back to `.bak` if a crash left
  only that.

## How it works in code

```
SaveGameManager (Unity)
   └─ SaveFileStore         slots on disk, crash-safe writes, summaries
        ├─ SaveCodec        gzip + AES + HMAC  ⇄  JSON text
        ├─ IJsonSerializer  JsonUtility in Unity, System.Text.Json in tests
        └─ SaveGameMapper   SimulationContext  ⇄  SaveGame (data classes in SaveData.cs)
              uses Capture()/Restore() on GameCalendar, SeededRandom, PathFollower,
              CharacterBody, Brain (+ behaviours, UnreachableMemory), SensoryWorld,
              GameEventLog; maps sheets, tiles and buildings itself
```

Loading builds a **new** `SimulationContext`. `GameRoot.Replace(ctx)` swaps it
in and raises `GameRoot.ContextReplaced`. On that event:

- `SimulationManager` points its runner at the new simulation.
- `TribeManager` destroys all character views and builds one per loaded member.
- `BuildingManager` redraws buildings.
- `WorldRenderer` redraws terrain.
- `OnScreenUI` reloads the log through `EventLog.CurrentChanged`.

## Rules that keep saves working

1. **State is data.** No game state in lambdas, coroutines or MonoBehaviours.
   Brain actions are `BrainTask` objects, not callbacks.
2. **Enums only grow.** Saves store enums as numbers, so add new values at the
   end and never reorder or remove them.
3. **New state needs a home in the save.** When you add a field that changes
   during play, add it to the matching `*Snapshot` class and to
   Capture/Restore. The round-trip tests (`SaveLoadTests`) fail if a field is
   forgotten in the brain, sheet or body.
4. **Restore reads the current format only.** No "if missing, then…" code
   for old saves in `SaveGameMapper` or the systems' `Restore` methods.

## Changing the format

Every change to what is saved (a field added, renamed, removed or given a new
meaning) goes like this:

1. Bump `SaveGame.CurrentFormatVersion` (N → N + 1).
2. Add a step `N → N + 1` to `SaveMigrations.Steps`. It works on the loaded
   `SaveGame` data classes only: fill the new field with a sensible value,
   convert the old one, drop what is gone. Example: a new `BuildingSnapshot.dust`
   that should start at 1 → `foreach (var b in save.world.buildings) b.dust = 1f;`
   (a step may also do nothing, if the new field's default is right).
3. Change Capture and Restore for the new format, as if no older saves existed.
4. Add a line to the format history below.

`SaveGameMapper.Restore` runs `SaveMigrations.Upgrade` first, so a save of
any loadable version is brought up to date step by step before it is read.
A test (`EveryLoadableFormat_HasAnUpgradeStepToTheCurrentOne`) fails if a
version has no step. To drop support for old saves, raise
`SaveMigrations.OldestLoadable` and delete the steps below it; such saves
are then refused with a clear message, as are saves from newer versions.

## Format history

| Version | Change | Upgrade step |
|---|---|---|
| 3 | Baseline (20 Dec 2026): everything above. Saves of formats 1 and 2 no longer load. | — (oldest loadable) |
| 4 | `BuildingSnapshot.assignedBuilderId` removed (never used) | `Upgrade3To4`: nothing to do, the field is skipped when read |
| 5 | A stump's resource `quantity` holds the hours dug at it (stump removal) | `Upgrade4To5`: nothing to do, saved stumps have 0 (not dug yet) |
| 6 | `BuildingSnapshot.seedSown`: seed brought to a field for sowing | `Upgrade5To6`: nothing to do, 0 is right (sowing used to be one trip) |
| 7 | `BuildingSnapshot.frostBitten`: a growing field hit by the frost | `Upgrade6To7`: nothing to do, false is right (there was no frost before) |
| 8 | The event log as structured entries (`log`: LogEntry with time, category, code, ids, tile, text) instead of text lines (`eventLog`) | `Upgrade7To8`: each "[date] text" line becomes an entry with that date and text, category General |
| 9 | `dungeon`: entrances with their foes' state, thefts and traces (`DungeonSnapshot`) | `Upgrade8To9`: marked as not placed; `DungeonSystem` works the entrances out on the next hour, at the same places as before |
| 10 | `dungeon.blights` (dying land) and `elderBook` (what the elder has heard); plants may be `DeadBush` | `Upgrade9To10`: both empty |
| 11 | `dungeon.lurkers` and `dungeon.sightings` (foes seen near the village), `healing` (part of a health point) | `Upgrade10To11`: none seen; 0 is right |
| 12 | `fights` (foes on the map, raids, who takes part), `battleExperience`, `nextRaidHour` of an entrance | `Upgrade11To12`: no fight; 0 and -1 (not planned) are right |
| 13 | `troubles` (what is held up, since when, when it was told) | `Upgrade12To13`: none known yet |
| 14 | `emissary` (people killed by foes, the emissary and the answer), `daunted` of a foe | `Upgrade13To14`: no emissary, nobody counted yet |
| 15 | `career` of a person (class, experience, former classes, work done for each), `level` of a foe | `Upgrade14To15`: careers begin like a new settler's (from age 30 at level 2); foes at level 1 |
