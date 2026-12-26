# Dungeon entrances and spoken lines

Written 23-25 Dec 2026 by the dungeon and speech chat, committed 26 Dec on
the branch `claude/dungeon-speech`. Only new files: no existing code and no
save format changes. The design behind it: `claude/CONCEPT_DUNGEON.md` in the
claude.ai project.

**Status (26 Dec, second delivery):** 578 tests pass (555 on `main` + 23).
The 60-day fingerprint is the same with speech attached (seeds 7 and 11).
Unity scripts only syntax-checked: **not yet run in Unity**.

**Fixed in the second delivery:** the Talk button and panel lay on the tribe
list and let clicks through to the map; the two config files bypassed
`ConfigDatabase`; the same rumour came up about once a day; there was no test
that speech changes nothing (now
`SaveLoadTests.Speech_OnlyWatches_TheGameRunsTheSameWithoutIt`).

`SpeechSystem` stays outside `SimulationContext`: it only feeds the view
(RECIPES section 4). `SpeechView` creates it.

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
| `Fixtures/World/DungeonPlacerTests.cs`, `Fixtures/Speech/SpeechBookTests.cs`, `SpeechSystemTests.cs` | 18 tests; 5 more in `ConfigDatabaseTests` and `SaveLoadTests` |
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

**Rumours don't repeat at once:** after someone brings one up, nobody brings
up the same one for `rumourPauseHours` (120, five days). Another rumour may be
told meanwhile, and the listener can always answer. Measured over 60 days
(200 map, 12 settlers, days 15-60, seeds 7 / 11): 32 / 38 rumours without the
pause, 10 / 10 with it.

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
- What was told isn't saved: after loading, a rumour may come up again before
  its pause is over.
- As with every HUD panel, clicking the Talk panel exactly over a person on
  the map behind it also selects that person (`OnMouseDown` doesn't know the
  panels).

## To check in Unity

The four entrances stand on their tiles and hide people behind them; bubbles
follow the speaker and disappear after 5 s; the Talk button stands left of
"Zones" in the top bar and doesn't cover the date; its panel opens above the
event log and scrolls; bubbles near the edge don't hide the HUD in a
disturbing way (they are drawn over it); a click on it selects no tile and draws no zone; after F9
the entrances are where they were; `Logs/talk.log` fills.
