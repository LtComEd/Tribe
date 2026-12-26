# Dungeon entrances and spoken lines

Written 23-25 Dec 2026 by the dungeon and speech chat, committed 26 Dec on
the branch `claude/dungeon-speech`. Only new files: no existing code and no
save format changes. The design behind it: `claude/CONCEPT_DUNGEON.md` in the
claude.ai project.

**Status:** 555 + 14 tests pass. The 60-day fingerprint is the same with
speech attached (seeds 7 and 11). Unity scripts only syntax-checked: **not
yet run in Unity**.

## Still to fix, in this order

1. **The Talk button and panel lie on the tribe list** (left column, RECIPES
   section 6) and aren't in `OnScreenUI._panels`, so clicks also hit the map.
2. **The two config files bypass `ConfigDatabase`:** `SpeechView` reads them
   itself. Load them through `ConfigSources`, `GameConfig` and `TestConfig`,
   with `Problems` for unknown terrain and entrance names (RECIPES 1a).
3. **The same rumour is repeated too often** in the first weeks.
4. **No test yet that speech changes nothing.** Add one like
   `SaveLoadTests.TheMonitor_OnlyWatches...`; so far only the fingerprint
   shows it.
5. Decide whether `SpeechSystem` belongs in `SimulationContext` like the
   monitor. Today `SpeechView` creates it and it listens to `OnHourTick`.
6. The classes are missing from CLASS_REFERENCE; the landmark size and three
   colours from ART_STYLE.

## Files

| File | What |
|---|---|
| `Core/World/DungeonEntrances.cs` | `DungeonPlacer` (which entrances, where), `RumourMill` (what is whispered) |
| `Core/Speech/SpeechBook.cs` | Picks and puts together sentences (pure) |
| `Core/Speech/SpeechSystem.cs` | Who speaks, facts about them, answers, the talk log |
| `World/EntranceArt.cs` | Painter: 8 kinds × 4 variants, on `ObjectArt.Canvas` |
| `World/DungeonEntranceViews.cs` | Shows them, at `WorldRenderer.objectSortingOrder` |
| `UI/SpeechView.cs` | Bubbles, "Talk" panel, `Logs/talk.log`; creates itself |
| `Resources/Config/dungeon.json`, `speech.json` | All settings and sentences |
| `Fixtures/World/DungeonPlacerTests.cs`, `Fixtures/Speech/SpeechBookTests.cs` | 14 tests |
| `tools/EntrancePic.cs` | Preview program, like `FieldPic.cs` |

## Entrances

Eight kinds: giant tree, old graveyard, temple ruins, ancient gate, cave
mouth, stone circle, dry well, sunken crypt. Each map gets four, one of each
kind, on fitting ground people can walk to: the first 35-90 tiles from the
camp where the land allows, the others at least 80 tiles apart (400 map).
From day 15 people whisper about the first, then one more every 40 days.
About 30 % of rumours name a wrong direction.

They are worked out from world seed, terrain and the camp's place, so they
come back after loading. Nothing about them is saved.

**Art:** 128 × 128 px, foot at (64, 24): landmarks two tiles wide, larger
than the 64 × 96 px objects. Colours outside the ART_STYLE palette: marble
(0.80, 0.74, 0.60), moss (0.36, 0.48, 0.22) and the gate's cold light
(0.34, 0.30, 0.46). Variant by position hash, salt `0x3E5A17C3`.

## Speech

96 lines and 36 answers with 31 sets of interchangeable pieces. A line has
conditions (`when`) and is likelier the more it asks for: needs, health,
mood, age, character, job, current task, family, season, time of day, recent
chronicle events, rumours. Each person believes or doubts a rumour by
curiosity, caution and wisdom. `linesPerHour` (0.2) is for the whole tribe:
at 1 s per game hour that is one line about every 5 seconds.

Speech only watches: it reads the simulation, has its own `SeededRandom` and
its own unsaved log.

## Known limits

- Entrances are only seen and talked about: nobody can enter or discover them.
- Nothing stops a building or road being placed on one, and a tree on the
  same tile sorts in no fixed order with it.
- If the first camp fire is ever moved by a forbidding zone, the entrances
  move with it after loading. Saving them fixes this and is needed anyway
  once they have a state.
- Talk isn't in the chronicle on purpose: it would push out the 2,000
  entries history needs.
- The "Talk" button lies on the tribe list (see above).

## To check in Unity

The four entrances stand on their tiles and hide people behind them; bubbles
follow the speaker and disappear after 5 s; the Talk panel scrolls; after F9
the entrances are where they were; `Logs/talk.log` fills.
