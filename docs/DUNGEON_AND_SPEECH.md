# Dungeon entrances and spoken lines

Written 23-25 Dec 2026 by the dungeon and speech chat, committed 26 Dec on
the branch `claude/dungeon-speech`. Only new files: no existing code and no
save format changes. The design behind it: `claude/CONCEPT_DUNGEON.md` in the
claude.ai project.

**Status (28 Dec):** entrances are part of the game and saved; the first foes
give signs; people talk about them; the elder's screen collects the talk (save
format 11); foes watch the village and are seen, and then attack (29 Dec, save
format 12). Speech works in Unity
(the user, 28 Dec). Foes, their pictures, dying land and the elder's screen:
**not yet run in Unity**.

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
| `Core/Dungeon/FightSystem.cs`, `FightRules.cs`, `FightState.cs` | Raids, who fights and who runs; the dice; the saved state |
| `Core/Dungeon/EmissarySystem.cs` | When the foes have won: the emissary, the elder's answer, the end point; saved |
| `Core/World/DungeonEntrances.cs` | `DungeonPlacer` (which entrances, where), `RumourMill` (what is whispered) |
| `Core/Speech/SpeechBook.cs` | Picks and puts together sentences (pure) |
| `Core/Speech/SpeechSystem.cs` | Who speaks, facts about them, answers, the talk log |
| `Core/Speech/ElderBook.cs` | What the elder has heard, by subject; saved |
| `UI/ElderView.cs` | The elder's screen |
| `World/FoeArt.cs` | Painter: the eight foes, 64 × 72 px |
| `World/FoeView.cs` | Shows seen foes on the map; `FoePictures` keeps the pictures |
| `UI/FightView.cs`, `UI/DevView.cs`, `UI/EmissaryView.cs` | Alarm line, health bars, damage numbers; the developer menu; the emissary's window |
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
may be nearer by chance). So a map has one kind of foe. Each foe has four
to six kinds of sign that fit its place; theft is only one of several.

| Place | Foe | Signs |
|---|---|---|
| Giant tree | bark imps | theft (wheat, berries, bread), laughter, trace |
| Old graveyard | the restless dead | steps, smell of earth, trace, dying land |
| Temple ruins | pale crawlers | scraping, shed skin, theft (meat) |
| Ancient gate | shades | sudden cold, frightened herds, trace, dying land |
| Cave mouth | cave goblins | theft (any food), animal smell, pattering feet |
| Stone circle | will-o'-wisps | humming, frightened herds, trace |
| Dry well | well creepers | voices, foul smell, trace, dying land |
| Sunken crypt | bog ghouls | smell of rot, frightened herds, theft (meat), dying land |

- They begin after the first winter (day 150; confirmed by the user), one every 6-14 days, later
  every 3-7, and grow stronger. Never the same kind twice in a row, unless
  the other kinds can't be given.
- **At most 20 % of the food goes within a year**, measured in hunger stilled:
  what is there plus what was taken. In a bad year people may starve.
- **A theft is known when someone awake comes to the store.** Then the
  chronicle tells it and the numbers on screen drop (Stocks, tile panel). Until
  then they show what people believe. Bakers and planners already reckon with
  the real stock.
- **Dying land:** in an area 12 to 45 tiles from the camp (radius 3, later 6)
  about 9 in 10 trees and bushes die within 8 days. Dead trees still give some
  dry wood; withered bushes give nothing and crumble after a year. The village
  knows once someone awake comes near.
- **Being watched** (gate, tree, ruins, circle, well, crypt): at dusk (17-21 h)
  someone awake, out of doors, with nobody else within 6 tiles, feels eyes on
  them. If nobody is alone, the foe shows itself instead.
- **Sightings** (all foes), at dusk, only after three other signs: the foe
  stands 10 tiles from a building, later 5. The first person awake within 12
  tiles sees it, and **only then the map shows it**. It stares for 3 hours, or
  goes at once if someone comes within 3 tiles, walks up to 15 tiles towards its
  entrance and is gone. Unseen, it leaves after 4 hours and nobody ever knows.
  A game hour is a second, so a faint picture stays for a day where it was seen.
- Noticing any sign costs 10 Safety. Nobody runs from a sign.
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

**Dying land, measured 28 Dec** (same tool, speech attached): nobody died.

| Foe | Areas in the year | Living trees near the camp, without → with foes | Bushes | Food at year end |
|---|---|---|---|---|
| the restless dead (7) | 6 | 800 → 744 | 351 → 330 | 6,650 → 6,672 |
| bog ghouls (11) | 6 | 894 → 741 | 270 → 267 | 6,957 → 6,838 |

"Near" is within 45 tiles. At that pace a wood shrinks noticeably over the
years; nothing stops it yet.

**Watched and seen, measured 29 Dec** (same tool): nobody died.

| Foe | Felt watched | Sightings | Remarks to the elder | Food at year end, without → with foes |
|---|---|---|---|---|
| cave goblins (7) | not theirs | 6, all seen | 74 | 6,650 → 6,158 |
| bog ghouls (11) | once | 2, both seen | 47 | 6,957 → 6,997 |

(The goblins' run was made just before the last change, that a foe shows
itself when nobody is alone; goblins don't watch, so it doesn't concern them.)

## The first fights

Weak foes against settlers (rules agreed 29 Dec, `CONCEPT_DUNGEON.md`
"Combat"; the numbers are proposals). After six signs the foe attacks about
every 30 days, never while the village starves.

| Foe | What people call them | After | When |
|---|---|---|---|
| bark imps | small creatures of bark and twigs | someone alone | 10-17 h |
| the restless dead | grey figures in shrouds | whoever is nearest; keep away from the fire | 22-3 h |
| pale crawlers | long pale things | someone alone | 9-17 h |
| shades | tall shadows (most frightening, weak blows) | whoever is nearest; keep away from the fire | 21-2 h |
| cave goblins | small crooked fellows with sacks | a store, then off with the food | 22-3 h |
| will-o'-wisps | pale dancing lights | someone alone; whoever loses their nerve walks after them | 19-22 h |
| well creepers | black dripping things | someone alone | 7-19 h |
| bog ghouls | hunched muddy figures (strongest blows) | someone alone | 8-18 h |

- **Alarm:** the first person awake to see them shouts, which wakes sleepers.
  At night thieves rummage and others knock at doors, so somebody usually
  wakes. Whoever is awake 20 to 35 tiles off, fit and brave enough comes to
  help; the others there go on with their day. A raid nobody sees is never told; a theft is then found as before.
- **Fear:** a d20 + fear rating (wisdom, aggression and loyalty against
  caution, 2 for each battle level) + up to 3 for companions near must reach
  the foe's dread. Who passes fights, who fails runs home. Tested again when
  badly hurt or when someone near is struck down; who ran may come back after
  half an hour if others still fight.
- Children, the pregnant, the badly hurt, the starving and whoever carries a
  child never fight. Foes leave children alone and don't enter homes.
- **Running home** never leads through the foes: first out of their reach.
- **Blows** every 10 minutes, the first one 1 to 10 minutes after the alarm: d20 + strength + battle level against the foe's
  defence; axe and spear do d6, knife and hoe d4, bare hands d3.
- **Foes may run** when hurt or when one falls (then the numbers against them
  lower their roll), and once, when they first find themselves outnumbered 2 to 1
  (a plain roll). The diagnostics say why each one ran (`raid.runs`). They keep
  away from fire and doors, but strike back at whoever strikes them from there.
  A thief struck down drops the food; the 20 % limit holds.
- **Struck down:** lies 6 hours, then gets up with 1 health point; 4 in 100
  die. Wounds heal 10 % a week.
- Whoever struck a blow, or took one while standing, gains battle experience,
  more for each foe struck down.
- The game slows to a tenth while the village fights; choosing a speed
  switches that off until the fight is over.

**Measured 29 Dec, before the changes of 30 Dec.** Five raids by each foe on two villages of 12 (about
8 adults; `tools/ZzFights.cs`): 2 to 4 foes came; on average 2 to 8 people fought, 2 to 5 ran, 0.2 to 2.8 were
hurt and 0 to 1.4 struck down (most by bog ghouls, softened a little afterwards);
nobody died in 80 raids. Whole second years (`tools/ZzFoes.cs`): cave goblins (7) 3 raids noticed, 1 person
struck down, 3 foes killed, food at year end 6,650 without and 7,087 with foes; bog ghouls (11)
3, 1 and 1, food 6,957 and 6,502. Nobody died.

Someone struck down stays weak for weeks and can die of an hour of hunger that
wouldn't hurt others (seen once in a test with twice as many ghouls as normal).

**Measured 30 Dec**, 12 raids by each foe on two villages, before and after that
day's changes (averages over 192 raids):

| | Before | After |
|---|---|---|
| foes that ran only because outnumbered | 124 | 66 |
| minutes from the first blow to the last | 39 | 48 |
| people hurt in a raid | 1.1 | 1.8 |
| foes struck down in a raid | 0.9 | 1.0 |
| people killed, in all raids together | 2 | 4 |

Whole second years with foes the same day: cave goblins (seed 7) and bog ghouls
(seed 11) each raided three times and were driven off each time; nobody died, no emissary
came, food at year end 6,840 and 6,748. Battle experience of the 8 adults after
that year: 0 to 4 and 0 to 5, so battle level 0 to 2, on average about 1.

**The emissary** (the user, 30 Dec: the end point for now). The foes send one of
theirs to the elder when

- foes have killed half the people within a year (150 played days), or
- the foes in sight that still attack are twice as strong as all defenders
  together, wherever these are (everyone fit to fight).

Strength is counted for each fighter as the root of (chance to hit × average
damage × health left), and added up. The emissary offers the village its life if
it submits. From then on the game stands still. "We fight" or "We submit" is
written into the chronicle and saved; what follows isn't built. In the 192 raids
above it never came: easy foes come in numbers that fit the village.

**Developer menu** (F10; also the "Dev" button in the editor and development
builds): pick a foe, choose how many, click the map; or let one just stand
there; let the map's own foe attack; call their emissary; remove all foes (and send the
emissary away); heal everyone; show foes
nobody has seen; switch the slowing off. What it places is part of the game
and is saved.

## The elder's screen

The user, 28 Dec: a screen for the elder where rumours and speech about other
important topics are collected; "later this screen will get more life".

The "Elder" button in the top bar opens it and counts what is new since it was
last closed. Four subjects (speech.json `elder`): rumours, strange things, food
and work, our people. Each note shows who said it, when, the answer, and how
often the very same was said. Only what was said aloud gets there, also when
no bubble was in view. In the test years the elder heard 47 and 49 remarks
about strange things, of about 800 lines.

Over "Strange things" stand pictures of the foes people saw, with who saw each
last and what it looked like to them; never a name.

It is saved with the game. Nothing in the simulation reads it, so speech still
changes nothing (tested).

Over "Food and work" stands **what we can't get done now** (`TroubleWatch`, the
user, 29 Dec: "missing resources and unfulfillable jobs should generate speech
and land in the elder screen"), with the reason, for how long, and a "Show"
button that takes the camera there:

| Held up | Reasons it tells |
|---|---|
| material for a building, game for the butchery | none on this land, too far, no way there, nobody has the job, nobody got round to it |
| a site that has its material | no carpenter, trees in the way, nobody got round to it |
| ripe wheat | grain store full, too few hands |
| work (butchery, sowing, burials, gravestones, little ones) | nobody has the job |
| an order of the player | no way there, nobody had the time |

It is told after 3 days without progress (10 if somebody could have done it), a
failed order at once, and again every 20 days. Whoever is concerned says it
aloud within the hour, or when awake; others bring it up at most every 5 days.

## Speech

148 lines and 65 answers with 35 sets of interchangeable pieces. A line has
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

**About the signs:** for 4 days after the chronicle tells of a sign, people
speak of it in its own words ("Brigit found a wreath gone to dust. Right by our
doors!"), the finder differently from the others. For 15 days believers blame
one of the whispered places, often a wrong one, and doubters laugh. Topics:
`theft`, `night`, `herds`, `trace`, `blight`, `watched`, `sighting`; `doubt` for the doubters.

Speech only watches: it reads the simulation, has its own `SeededRandom` and
its own unsaved log (the elder's book apart).

## Known limits

- Nobody can enter or discover the entrances, and nobody goes looking after a
  sign or guards a store. No orders in a fight; nobody helps the wounded. Only sleepers are woken by noises and
  smells; someone awake doesn't notice those.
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

**Fights:** F10, pick "cave goblins", click a few tiles from a store. Foes walk
smoothly and look where they go; the alarm line appears and "Show" jumps there;
the game slows and is fast again afterwards; people run at the foes or home;
bars and numbers stand over the right figures; whoever is struck down lies on
the ground and gets up later; dead foes lie for half a day. A click with a foe
in hand selects nobody and gives no order. F5 and F9 in the middle of a fight.

**The emissary:** F10, "Their emissary comes now", or place 12 bog ghouls twice
or more near the village. The window opens in the middle, the game stands still and
"PAUSED" shows; speeds and Space change nothing; "Look round" makes it a small
line over the event log, "Back" opens it again; the map can still be moved; both
answers show the end; F5, then F9 brings the window back. "Remove all foes" ends
it, then unpause.

**Sightings:** set `foes.sightingsAfter` to 0 as well. A foe appears near the
village at dusk, looks towards where it walks, leaves, and a faint picture stays
for a day. Its picture also stands in the elder's screen under "Strange things".

**Dying land:** grey trees and withered bushes appear bit by bit in one area; a
click on a withered bush says so in the tile panel.

**The elder's screen:** the "Elder" button stands left of "Talk" and covers
neither it nor the date; the screen opens in the middle; the subjects switch;
long lists scroll with the wheel **without zooming the map**; a click or right
click on it does nothing to the map or to people behind it; the count of new
things resets when it is closed; after F9 the notes are those of the save.

**Entrances and speech:**

The four entrances stand on their tiles and hide people behind them; bubbles
follow the speaker and disappear after 5 s; the Talk button stands left of
"Zones" in the top bar and doesn't cover the date; its panel opens above the
event log and scrolls; bubbles near the edge don't hide the HUD in a
disturbing way (they are drawn over it); a click on it selects no tile and draws no zone; after F9
the entrances are where they were; `Logs/talk.log` fills.
