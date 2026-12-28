# Dungeon entrances and spoken lines

Written 23-25 Dec 2026 by the dungeon and speech chat, committed 26 Dec on
the branch `claude/dungeon-speech`. Only new files: no existing code and no
save format changes. The design behind it: `claude/CONCEPT_DUNGEON.md` in the
claude.ai project.

**Status (28 Dec):** entrances are part of the game and saved (format 9); the
first foes give signs. Unity scripts only syntax-checked: **not yet run in
Unity**.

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
| `Core/Dungeon/DungeonSystem.cs`, `DungeonState.cs` | The entrances in the game, the foes' signs, what the village notices, saving |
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

They are worked out once, from world seed, terrain and the camp's place
(`DungeonSystem`, in the first hour), and saved.

**Art:** 128 × 128 px, foot at (64, 24): landmarks two tiles wide, larger
than the 64 × 96 px objects. Colours outside the ART_STYLE palette: marble
(0.80, 0.74, 0.60), moss (0.36, 0.48, 0.22) and the gate's cold light
(0.34, 0.30, 0.46). Variant by position hash, salt `0x3E5A17C3`.

## The first foes: signs

Harm without a fight (the user, 28 Dec 2026). **Only one entrance is active at
first**: the one people whisper about first, 35-90 tiles from the camp (another
may be nearer by chance). So a map has one kind of foe. Each foe has three
kinds of sign that fit its place; theft is only one of several.

| Place | Foe | Signs |
|---|---|---|
| Giant tree | bark imps | theft (wheat, berries, bread), laughter, trace |
| Old graveyard | the restless dead | steps, smell of earth, trace |
| Temple ruins | pale crawlers | scraping, shed skin, theft (meat) |
| Ancient gate | shades | sudden cold, frightened herds, trace |
| Cave mouth | cave goblins | theft (any food), animal smell, pattering feet |
| Stone circle | will-o'-wisps | humming, frightened herds, trace |
| Dry well | well creepers | voices, foul smell, trace |
| Sunken crypt | bog ghouls | smell of rot, frightened herds, theft (meat) |

- They begin after the first winter (day 150), one every 6-14 days, later
  every 3-7, and grow stronger. Never the same kind twice in a row, unless
  the other kinds can't be given.
- **At most 20 % of the food goes within a year**, measured in hunger stilled:
  what is there plus what was taken. In a bad year people may starve.
- **A theft is known when someone awake comes to the store.** Then the
  chronicle tells it and the numbers on screen drop (Stocks, tile panel). Until
  then they show what people believe. Bakers and planners already reckon with
  the real stock.
- A noise, smell or cold that wakes nobody isn't in the chronicle; nor is a
  herd that ran unseen. Disturbances are never alarming: no shouting.
- The chronicle (category Strange, codes `sign.*`) never names the foe. The
  F12 panel (diagnostics) has the truth, for testing.

**Measured 28 Dec** (`tools/ZzFoes.cs`, 200 map, 12 settlers, seeds 7 and 11),
the second year from the same save with and without foes:

| Foe | Deaths | Stolen in the year | Food at year end, without → with foes |
|---|---|---|---|
| shades (both seeds) | 0 | nothing | 6,650 → 6,933; 6,957 → 6,508 |
| cave goblins (7) | 0 | 2,899 units in 5 thefts | 6,650 → 7,079 |
| bark imps (11) | 0 | 2,142 units in 5 thefts | 6,957 → 6,599 |

The limit stopped them at 20 % both times. With so much in store the village
gathers more berries and hardly feels it. Thieves from the first day on
(before the first harvest) also killed nobody: 15 to 44 units gone while
food was lean.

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

- Nobody can enter or discover the entrances, and nobody goes looking after a
  sign or guards a store. People don't talk about the signs yet, and only
  sleepers are disturbed (next delivery).
- Thieves only take food, from stockpiles, the butchery and grain stores: not
  from homes, the camp fire or the ground.
- Nothing stops a building or road being placed on one, and a tree on the
  same tile sorts in no fixed order with it.
- Talk isn't in the chronicle on purpose: it would push out the 2,000
  entries history needs.
- What was told isn't saved: after loading, a rumour may come up again before
  its pause is over.
- As with every HUD panel, clicking the Talk panel exactly over a person on
  the map behind it also selects that person (`OnMouseDown` doesn't know the
  panels).

## To check in Unity

**Foes:** set `foes.firstDay` to 3 in dungeon.json for a quick look. The F12
panel shows each sign as it happens; the event log only what someone notices.
After a theft the Stocks numbers stay until someone comes to the store, then
drop. The event log's filter now has "Strange". F5/F9 keeps it all.
**An old save** (format 8) loads and shows its entrances at the same places.

**Entrances and speech:**

The four entrances stand on their tiles and hide people behind them; bubbles
follow the speaker and disappear after 5 s; the Talk button stands left of
"Zones" in the top bar and doesn't cover the date; its panel opens above the
event log and scrolls; bubbles near the edge don't hide the HUD in a
disturbing way (they are drawn over it); a click on it selects no tile and draws no zone; after F9
the entrances are where they were; `Logs/talk.log` fills.
