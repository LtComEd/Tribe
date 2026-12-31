# Architecture

## Two layers

```
┌──────────────────────────── Unity layer (TribeGame.Runtime) ────────────────────────────┐
│ GameBootstrap  GameRoot (composition root)  GameConfig (loads JSON)  UnityAdapters      │
│ SimulationManager  SaveGameManager  LogFiles (Logs/diagnostics.log, chronicle.log)      │
│ WorldGenerator  WorldRenderer ── GroundTiles TransitionTiles GroundComposer RoadTiles   │
│                                  FieldTiles ObjectArt/ObjectSprites BuildingArt IsoView │
│                                  ResourceMarkers ChimneySmoke                            │
│ TribeManager  BuildingManager  CharacterController2D  CharacterVisuals  BrainController │
│ OnScreenUI  DiagnosticsPanel (F12)  ZoneTool  PlayerOrders  UIManager                   │
└───────────────┬──────────────────────────────────────────────────────▲──────────────────┘
                │ calls: SimulationRunner.Advance, ChooseStart, Settle, │ events: MemberAdded,
                │        Generate, SaveFileStore, GameRoot.Replace      │ MemberDied, BuildingPlaced,
                ▼                                                      │ ContextReplaced, Added
┌──────────────────────────── Core (TribeGame.Core, no UnityEngine) ───┴──────────────────┐
│ SimulationContext ─┬─ ConfigDatabase  IRandom  ILog  GameCalendar  Hooks / DriveOnly    │
│                    ├─ Logs: GameEventLog (chronicle)  DiagnosticsLog  SimulationMonitor │
│                    ├─ WorldGrid ── TileData, ResourceNode, BuildingData                  │
│                    ├─ Pathfinder ── MinHeap      WalkableArea  SummedTable              │
│                    ├─ Goods: Dump (settlers' goods)  GroundGoods  Goods  Lots           │
│                    ├─ ConstructionService ── BuildingCatalog   ZoneMap   RoadSystem      │
│                    │                          DemolitionSystem                           │
│                    ├─ Tribe ─┬─ Character ─┬─ CharacterSheet                             │
│                    │         │             ├─ CharacterBody ── PathFollower              │
│                    │         │             └─ Brain ── BrainAgent + behaviours + BrainTask │
│                    │         ├─ CharacterFactory                                         │
│                    │         └─ FamilySystem                                             │
│                    ├─ SensoryWorld ── TemperatureModel                                   │
│                    ├─ Tasks: TaskBoard  BuildingTasks  StandingSpots                     │
│                    ├─ Settlement: SettlementPlanner ── StartSiteFinder                   │
│                    │              LabourSystem  StockpileRegistry  HousingSystem         │
│                    │              CarrySystem  FarmSystem  FireSystem  WaterSystem       │
│                    ├─ Food: SpoilageSystem  FoodSupply  StockHistory                     │
│                    ├─ Nature: PlantSystem  HerdSystem                                    │
│                    └─ BurialSystem ── Grave                                              │
│ Pure rules: NeedsRules  LifecycleRules  GatheringRules  WakeRules  FamilyRules           │
│             HouseRules  CarryRules  ProductionRules  FarmingRules  FoodSupplyRules       │
│             PlantRules  FoodRules  BurialRules  BuildingLook                             │
│ World generation: WorldGenerationAlgorithm + INoise2D (PerlinNoise / UnityPerlinNoise)   │
│ Time: SimulationRunner (real time → ticks)   Persistence: SaveGameMapper, SaveMigrations,│
│       SaveCodec, SaveFileStore, SaveData (snapshots)                                     │
└─────────────────────────────────────────────────────────────────────────────────────────┘
```

**Core** holds the whole simulation. It has no reference to UnityEngine, so it
compiles and runs in plain .NET. The test project builds it straight from
source and runs whole simulations headless.

**The Unity layer** only drives time, renders, and handles input and UI.
MonoBehaviours read their Core objects from `GameRoot.Context` and listen to
Core events. They contain no game rules.

## Composition: `SimulationContext`

One object creates and connects everything a simulation needs, so tests can
build several independent simulations. Core has two statics: the `EventLog`
shortcut for the HUD, and `GameCalendar.PlayedDaysPerYear`, which each
context sets from its config (see OPEN_POINTS, technical debt).

The constructor records what the clock drives as `Hooks` (step, system,
action) and subscribes them in this order. `DriveOnly(systems…)` drops the
others, so a test can run one module apart from the rest (the module
environments in Tests/).

| Step  | System                              | What happens                                  |
|-------|-------------------------------------|-----------------------------------------------|
| Hour  | `WaterSystem`                       | everyone drinks (home water, flask, at a source); thirst, parched |
|       | `Tribe`                             | needs decay, sleep, brain hour, bonding        |
|       | `CarrySystem`                       | little ones picked up / put down, nursed, napping |
|       | `SettlementPlanner`                 | lays out the buildings the tribe has materials for; relocations |
|       | `BuildingTasks`                     | posts what the buildings need done             |
|       | `BurialSystem`                      | bodies laid down or followed, gravestones asked for, funerals called and held |
|       | `TaskBoard`                         | expire orders, finish/free tasks, match open tasks to creatures |
|       | `FireSystem`                        | fires burn their firewood                      |
|       | `HousingSystem`                     | home fires burn wood, pots cook and bake, for whoever is home |
|       | `SensoryWorld`                      | scents fade; sleepers checked for smell, cold  |
|       | `HerdSystem`                        | herds of game wander                           |
|       | `DungeonSystem`                     | places the entrances (first hour); from day 150 on, the active foe's signs |
|       | `FightSystem`                       | does the active foe dare to attack? (its minute steps run in `Tick`, after the people's) |
|       | `TroubleWatch`                      | once a day: what the village can't get done, and why |
|       | `StockHistory`                      | a reading for the stock graph, every few hours |
|       | `SimulationMonitor`                 | last: looks for strange behaviour (reads only) |
| Day   | `Tribe`                             | birthdays (each on their own `birthDayOfYear`: a year older), deaths of old age (the day `lifespanYears` runs out), healing, pregnancy and births, then conception |
|       | `HousingSystem`                     | who lives where (adults first, children with their parents) |
|       | `LabourSystem`                      | builders for sites, jobs for new adults        |
|       | `PlantSystem`                       | trees and bushes age, grow, seed, die and rot; other resources regrow |
|       | `SpoilageSystem`                    | new batches dated, old ones spoil              |
|       | `FarmSystem`                        | the frost (1 December), wheat grows (not in winter) and ripens |
| Month | `ConstructionService.DecayBuildings`| placeholder (no decay yet)                     |

## Time: fixed ticks

The simulation only moves through `SimulationContext.Tick()`, one **game
minute**:

1. `Tribe.Update(1/60 h)` → `Character.Update`. Bodies walk
   `tilesPerHourPerSpeed × MovementSpeed × SpeedFactor × 1/60` tiles
   (`SpeedFactor` < 1 when carrying too much). Brains finish arrived tasks and
   make any decision that is due; carried children don't decide.
   `CarrySystem.Update` then puts carried children where their carriers are,
   and `SimulationMonitor.Tick` counts step changes (reads only). Each runs
   only while its system is driven (`DriveOnly`).
2. `Calendar.AdvanceMinute()`. Every 60th tick rolls the hour and raises the
   hour, day, month, season and year events in the table above.

Every new game starts at dawn on 1 March (`GameCalendar` default), so the
settlers arrive in spring. Months have 30 days; `DayOfYear` runs 0–359.
Settlers get a random birthday, newborns the day they are born.

**A short year.** Only `calendar.playedDaysPerYear` (individuals.json, 150)
of the 360 calendar days are played: each month plays its share (12 or 13),
spread evenly from the 1st, and the dates in between are skipped (1, 3, 6,
8 … March). At 1 s per game hour a year is an hour of play. A played day
keeps its 24 hours, so the daily rhythm doesn't change. Rules about the day
run per played day (needs, work hours, regrowth per day, food eaten); rules
about the year count calendar days, so they keep their share of the year:
pregnancy (270 days: 9 months), postpartum, mourning, conception chances,
crop growth, grain storage and shelf lives (converted with
`GameCalendar.CalendarDaysToPlayed`/`CalendarDaysToHours`, or advanced by
`DaysAdvancedToday`). Plant ages and yearly chances run per played year.
Birthdays and lifespans catch dates that were skipped (`ReachedToday`).

Real time never enters game logic, so a run is the same at any speed or frame
rate. `SimulationRunner` turns real time into ticks: each frame
`Advance(realSeconds)` runs `realSeconds × timeScale × 60 / secondsPerGameHour`
ticks, capped per frame. Its `InterpolationAlpha` lets views draw between the
previous and current tick. Tests call `AdvanceMinutes`/`AdvanceHours` directly.

In Unity, `GameRoot` builds the context (world 400×400; the world seed also
seeds the simulation, `SeedFromWorld`), sets `EventLog.Current` and attaches
`LogFiles`. `WorldGenerator` generates the world and then calls
`Planner.ChooseStart()` for the start site. `SimulationManager` owns the runner and calls `Advance` every
frame. `CharacterController2D` places each sprite between `PrevWorldX/Y` and
`WorldX/Y` using the runner's alpha.

## One character

```
Character  (Core)                         CharacterController2D  (Unity)
 ├─ CharacterSheet   stats, needs, family  ├─ copies Body.WorldX/Y to the Transform
 ├─ ICharacterBody   position, movement    ├─ CharacterVisuals: colour, facing, death fade
 │   └─ CharacterBody → Pathfinder + PathFollower
 └─ Brain            decisions             └─ BrainController: shows Brain.State in the HUD
```

- `Character.Update` (every tick) moves the body and runs the brain.
- `Character.OnHour` applies `NeedsRules`, raises `NeedsChanged`, kills the
  character at 0 HP, then calls `Brain.OnHour`.
- `Character.OnDay` heals the character and advances pregnancy. It raises
  `BirthDue` when the baby is due.
- `Character.OnBirthday` makes them a year older. Natural death is a
  lifespan drawn once per person (`LifecycleRules.Lifespan`, species.json
  `aging`: 62–92 years, most likely 72, triangular, average about 75; for
  someone already older, a lifespan beyond their age). `Tribe.OnDay` draws it
  on their first day and lets them die of old age on the day it runs out.
- `Character.Die` raises `Died`. `Tribe` removes the member and leaves a scent.
  `TribeManager` then fades and destroys the view.

### Levels and classes

(The user's rules, 31 Dec 2026: `CONCEPT_DUNGEON.md` in the project.) Everyone
has a `Career` on their sheet, changed only by the pure `ClassRules`. Levels 1
and 2 are allround settlers; at level 3 someone gets the class they have worked
most for. Civilian classes end at 5, soldiers at 10, heroes at 20. `Become`
changes the class and keeps the old one with its level in `Career.past`.

**It only counts and is shown on the character sheet.** `BrainAgent` adds each
minute at work, `FightSystem` a little for each fight. Nothing reads it back: work
speed comes from the skills, fights from battle experience
(`FightRules.FightBonus`). Nobody becomes a soldier or a hero yet, and nothing calls
`Become` except a settler's first class. Foes have a `level` too
(`FightRules.AtLevel`), but all come at level 1, which is what dungeon.json says.

## The brain and tasks

Everything a creature does is a **`GameTask`**: a kind (eat, sleep, work,
go there, gather, build, carry a child, …), an origin (need, routine, system,
player), a priority, a **timing**, a target (tile, building or creature), who does it
(pre-assigned, or anyone meeting its requirements: adult, job, skill), a
status, an expiry, and the step in progress. Tasks are plain data.

**Timing.** Every task is bound to a time (`TaskTiming`, individuals.json
`tasks.timing`):

| Timing | When | Tasks (default) |
|---|---|---|
| Work | in work hours; with a job, within the day's job hours | the job's gathering, build/supply/workshop tasks, hauling |
| Recreation | free time: outside work hours, after the day's job hours, or any time without a job | restocking the home, wandering |
| DayRound | any time | alarm, eating, sleeping, fetching a child, player orders, handing in what is still carried after work, chatting, loitering |

A task whose timing doesn't allow it now is not considered; a paused one
waits until it does.

**Deciding.** When `Brain` decides (each hour, or when asked, and only when the
body is free), the candidates whose timing allows it are tried highest
priority first and the first that starts wins (individuals.json
`tasks.priorities`):

```
alarm 90 (after an alarming wake-up) → eat 80 → carry a child 75 → a funeral 72
→ sleep 70 → player orders 60 → burying the dead 58 → building tasks 55
→ housekeeping 50 → haul 45
→ clear spoiled food 42 → work 40 → chat 12 → wander 10 → idle 5
```

- Needs and routine are behaviours (Alarm, Food, Sleep, Home, Work, Wander,
  Idle) that start a step when they apply. Idle comes last and always
  starts: a lonely creature (Social below `idle.chatBelowSocial`) walks over
  to the nearest awake person and chats (both gain Social and affection);
  anyone else loiters. So a worker with nothing to do in work hours chats or
  stands about instead of freezing. In free time a single adult (no
  partner) mostly goes to the camp fire instead and stays within
  `idle.singlesByTheFireRadius` of it (`IdleBehaviour.TrySitByTheFire`,
  asked first by Wander and Loiter), where the singles meet.
- **Sleep.** Rest falls 3 an hour (6 walking) while awake and rises
  `restPerHour` (12.5) an hour asleep, so 8 hours take it from empty to full.
  At night a sleeper sleeps on until morning. Rest below
  `waking.thermalWakeMinRest` is too tired to be woken by cold or heat. Each
  hour, before anything else, someone at `sleep.collapseAtRest` or below
  collapses: the walk stops, the task is paused, they sleep where they stand.
- Board tasks (`BoardBehaviour`) compete at their score: priority −
  `distancePenalty` per tile + `skillBonus` per skill point (+ `claimedBonus`
  for one the creature already has).
- The task last put aside competes at its own priority and is resumed.

With the default priorities this is the old fixed order; a run with
interruptions switched off gives a byte-identical event log.

**Eating.** A hungry creature (Hunger below `thresholds.seekFood`) prefers
to eat at home or by the camp fire when it is near: at most
`meals.homeOrFireWithinHours` (1 h) of walking, `homeOrFireWithinHoursWorking`
(15 min) in work time. In order: at home, from the home's stock; by the camp
fire (within 3 tiles), its packed meals (`BrainAgent.Meals`) or the
settlers' food there; walk home (EatAtHome) if near and holding food that
can be eaten now — raw meat and wheat waiting to be cooked don't count;
walk to the camp fire (EatAt) if near and it has meals packed or food lies
there; its packed meals where it is; what it carries; standing at a food
pile or food on the ground, from there; walk to the nearest such place
(EatAt); wild food (Forage). A carrier whose little one is hungry and who
has nothing packed goes for food the same way, to pack for it. At home
or a pile it eats until full (`thresholds.eatUntil`, 90) and packs food for
the day: `meals.carryDays` of its own hunger plus that of a child it
carries, best food first. Standing at home or such a place with too little
packed, it packs even when not hungry. Packed meals are kept apart from the
cargo (never handed in), weigh like any load, spoil like any food, and feed
a carried child first. So a day's work rarely needs a walk back to eat.

**Steps.** A task is carried out in **`BrainTask`** steps: walk to a tile, then
do something (Forage, Gather, Build, SleepAt, Shake, Wander, EatAtHome, EatAt,
StockHome, Haul, FetchSupplies, Process, Collect, Sow, Clean or PickUp). Each tick the brain checks
whether the walk has ended at the target and, if so, completes the step. An
action takes the rest of the hour. A task like "gather 30 wood there" takes
many steps (hauling the load in between).

**Agenda and interruptions.** Each brain has an `Agenda`: the active task and
a stack of paused ones (at most `maxPaused`, dropped after `pausedHours`).
Every hour an urgent need — hunger below `urgentHunger`, rest below
`urgentRest` — whose priority beats the active task by `preemptMargin` stops
the walk and pauses the task (carrying, building, recipes, orders) or drops it
(a stroll). When the need is met, the paused task competes again and is
walked from where the creature now stands. Before that, someone hungry
(below `seekFood`) with packed meals eats them on the way without stopping
(`FoodBehaviour.SnackOnTheWay`).

**Children.** Under `labour.childWorkAge` (8) children only eat, sleep, play
and chat. From that age they help like adults without a job — gathering in
work hours and carrying goods to the piles (Haul tasks) — but take no other
board task (building, supplying, restocking, cleaning). Goods lying on the
ground are fetched only from within `tasks.haulMaxWalkHours` (2 h) of the
hauler.

**The task board.** `TaskBoard` (`SimulationContext.Tasks`) holds the tribe's
shared tasks: player orders, children to carry and what buildings ask for
(see Work and stockpiles). A task is pre-assigned or
open; open tasks are reserved for the most suitable free creature (best
score among adults who are awake, not carried and not on another board task)
when posted and every hour. Starting a task claims it; nobody else takes a
reserved or claimed task while its holder lives. A claimant keeps its task
while a short need (a meal, a drink, an alarm) comes first, but not over a
night's sleep; once something else is under way, every board task it still
claims without doing it (not active, not put aside) goes back on the board
(`Brain.LetGo`).
Every hour the board expires old orders (`orderExpiryHours`), finishes tasks
whose target is gone (site built, tile empty, child picked up) and frees tasks
of the dead. Agendas hold handles (board id + step); the board holds progress.

**Player orders** (`TaskBoard.Order`, `OrderAt`; in Unity `PlayerOrders`):
right-click a tile to build the site, gather the resource or go there — for
the character shown in the panel, or for the most suitable free adult. The
order is given when the button is let go without the mouse having moved;
dragging with the right button pans the map instead.
Backspace cancels the last order.

**Carrying a child** (`CarrySystem`): someone next to a child that needs
carrying picks it up at once; otherwise a CareForChild task is posted, for the
parent or open to any adult, and whoever does it walks over and picks it up.

Behaviours share a `BrainAgent`: sheet, body, simulation, config, current
step, cargo and helpers (`StartTask` remembers unreachable tiles,
`TryWalkToResource`, `Gather`, `MakeNoise`). `SensoryWorld` wakes sleepers
through `Brain.WakeUp(stimulus)`.

## Senses and waking

A stimulus is a noise, smell, touch, cold or heat. Its felt intensity takes
distance, the species' senses and Wisdom into account. A sleeper wakes when it
reaches a threshold between `lightSleepThreshold` and `deepSleepThreshold`,
set by sleep depth. Depth grows with missing rest. See `WakeRules`.

- **Noise** is instant (`EmitNoise`). Sources are gathering (`gatherNoise`),
  building work, a newborn's cry and alarm shouts.
- **Smells** linger and fade hourly (`AddScent`). Death leaves Rot, and death
  in childbirth also leaves Blood. An alarming smell (blood) alarms the
  sleepers nearby once, when it is left; the hourly check only wakes for
  other smells, and not twice for the one that already woke a sleeper —
  otherwise a death at night kept waking everyone until they died of
  exhaustion.
- **Touch** (`Shake`) needs the waker on the same or a neighbouring tile.
- **Temperature** is checked hourly. It combines tile climate, season, night
  and the warmth of the strongest finished building nearby. Near a lit fire
  it is at least the fire's `warmthAtLeastC` (see The camp fire). Inside a
  home it is the indoor temperature instead (see Homes).

## The camp fire

`FireSystem` keeps fires that need firewood (buildings.json `fuelPerHour`,
`fuelCapacity` — the camp fire: 1.5 wood an hour, holding 60, about 40
hours). Each hour a finished fire burns its wood (`BuildingData.storage`);
while it has some it is lit, and every tile within `warmthRadius` (3) is at
least `warmthAtLeastC` (15°C), even on a winter night. Out of wood it gives
no warmth. Below half full it asks for firewood (a Supply task for people
without a job, haul 45): they pick up wood at the nearest place holding it
and feed the fire.

## Work and stockpiles

`SettlementPlanner` decides what to build, `LabourSystem` who holds which
job, and `BuildingTasks` what the buildings ask of people — as tasks on the
TaskBoard, which the creatures take by priority and suitability.

| Building | Task | For | Priority |
|---|---|---|---|
| site waiting for materials | Bring each material it lacks, from wherever it lies | carpenters | jobTask 55 |
| site with its materials | Build it | carpenters | jobTask 55 |
| next planned site | Gather the missing material (clay, …) | carpenters | jobTask 55 |
| workshop (butchery) | Process its recipes | its worker (butcher) | jobTask 55 |
| stockpile with stock (butchery) | Supply what it stores, while it has room | the job that gathers it (hunters) | jobTask 55 |
| workshop output (meat) | Haul it to a stockpile that takes it | its worker (the butcher) | haul 45 |
| settlers' goods by the camp fire, goods on the ground | Carry each kind to a stockpile with room | people without a job | haul 45 |
| any building with spoiled food | Clear it away | people without a job | clean 42 |
| camp fire below half its firewood | Bring firewood | people without a job | haul 45 |
| home | Restock food and firewood (in free time) | its tenants | housekeeping 50 |

Their timing comes from `tasks.timing`: building, supply and workshop tasks
(`jobTask`) and hauling (`haul`) are work — taken only in work hours, within
the day's job hours, and if the trip fits; restocking (`housekeeping`) is done
in free time. Tasks end when the building no longer needs them (site built,
stock full or empty, home stocked).

- **Building plan** (hourly, stateless): the camp fire where the settlers
  arrived (`Tribe.Settle` → `SettlementPlanner.OnSettled`, free), then the
  `settlementSites` — food, wood, building material and tool stockpiles, the
  butchery and a grain store — around it, in that order (one the tribe lacks
  materials for holds up those after it); huts until every member has a
  place in a home (one hut site at a time, not held up by the stores); and,
  once there is a farmer, wheat fields and more grain stores (see Farming).
  `MissingMaterials` is saved with the game, since the carpenter's Supply
  tasks follow it.
  A site is placed when the tribe has its materials (`Goods.Available`: the
  settlers' goods, the stockpiles and the ground, less what other sites still wait for); what the
  next one lacks is `MissingMaterials`. The site then waits for them
  (`BuildingData.awaitingMaterials`): carpenters carry them over into its
  storage (`ConstructionService.Lacking`, `Deliver`), and once all are there
  they are used up and building starts. The settlers' camp fire comes free.
- **Builders:** while there are sites, someone is a carpenter (the idle adult
  best at Carpentry). The carpenter takes the Build and Supply tasks from the
  board — the best-scoring first, so usually the nearest site — and helps
  gather when there are none.
- **Workplaces:** one worker per workplace building (`labour.workplaces`): a
  butcher, with a knife, as soon as the butchery is laid out.
- **Recipes** (items.json): the butchery asks its butcher to work while it
  holds game; each Process step turns an hour's worth into raw meat from the
  butchery's own stock. The meat stays at the butchery until the butcher
  carries it to the food pile (Haul task: Collect at the butchery, Haul to
  the pile).
  Home recipes are done by `HousingSystem` each hour a tenant is in: raw meat
  is cooked and wheat baked into bread over the hut's fire with its firewood. Homes fetch raw meat first,
  and cooked meat (the most nutritious food) is eaten first.
- **Jobs:** each `labour.quotas` entry gives a share of the adults (rounded
  up) one of its roles, best skill first, and hands over the job's tool
  (`CharacterSheet.tool`; effects in items.json). Runs again daily.
- **Working day:** `BrainAgent` counts minutes spent Working, Building or
  Hauling. At `jobHoursPerDay` the job stops for the day: no new job task
  starts, a walk to gather or build is abandoned, and a task is only started
  if walk + one hour of work + the walk to the stockpile fits in the hours
  left. The straight line is checked first, then the real path once planned
  (a target behind a detour is given up for a while). Idle people help in all
  work hours, with trips that fit before the work window closes — but only
  while a stockpile has room for what they'd bring (spoiled food counts),
  and they never supply homes or shops: tenants stock their homes, a shop's
  worker carries its goods.
- **Hauling:** harvest goes into the character's `Cargo` when a finished
  stockpile takes it, up to their carrying capacity (body + tool). A full
  load, a finished day or the end of work hours sends them to the nearest
  such pile with room (Haul). Harvest no finished pile takes is dropped on
  the ground where it was gathered (`GroundGoods`); a load nobody has room
  for is put down where its carrier stands. People without a job carry goods
  from the ground to a pile once one has room: a Haul task per pile and kind
  (Collect there, Haul to the pile).
- **Where goods are** (`Goods`): there is no shared store. Goods lie in
  three kinds of places — the settlers' goods by the camp fire
  (`SimulationContext.Dump`: what they brought; nothing is ever added, it is
  only used up or carried to the piles by people without a job), piles on
  the ground (`SimulationContext.Ground`, one per tile), and a stockpile's
  own stock (`BuildingData.storage`, in batches): food pile (all food but
  unbutchered game and grain), grain store (wheat and seed), wood pile,
  building material pile (clay, flint, stone, sand, limestone, planks, cut
  stone), tool pile (axes, hoes, spears, baskets, knives), and the butchery, whose store holds up to a week of the
  butcher's game. People walk to them to eat, to fetch home supplies,
  building materials and seed (`GoodsPlace`: a building, or a tile on the
  ground). When the piles for a resource are full — counting what still
  waits by the camp fire and on the ground — it isn't gathered: hunters stop
  hunting game until the butcher has made room. Before there is a camp fire
  (small test setups) the settlers' goods have no place and are at hand
  everywhere.

## Strolls

Wandering (`WanderBehaviour`, free time) stays within twice `wander.radius`
of home, or the camp fire for the homeless: someone further off strolls back
towards it. Before, strolls drifted without end and little children, who
don't fetch food, starved far from camp.

## Field pictures

Each field tile shows its stage (`BuildingLook.FieldStageAt`, Core): bare
soil until sown (and once its own wheat is harvested), seeds for the first
15 % of `farming.growDays`, sprouts until half, tall green wheat until ripe,
ripe golden wheat while wheat stands on it. `FieldTiles` (Unity) paints 4
variants per stage (furrows across the tile, plants along the ridges);
WorldRenderer draws them on the building layer and redraws tiles whose stage
changed every `resourceRefreshSeconds`. A field not yet sown is drawn a
little see-through; the wheat object marker is left off field tiles.

## Frost

On the first played day of `farming.frostMonth` (December) the frost comes
(`FarmSystem.FrostToday`, stateless so it holds after a load): a field still
growing is marked `frostBitten` and ripens with `frostLoss` (half) of its
harvest; ripe wheat still on a field loses that share at once. Sowing months
are March, April, August and September; a September field rarely ripens
before the frost, rests in winter and ripens in March with half.

## Food stores, spoiling and farming

**Capacity.** Plain stockpiles hold `capacity` units each (buildings.json),
sized for 25 settlers for 3 months: food pile 13,500 (25 × 6 berries' worth a
day × 90), wood pile 9,000 (25 × 4 wood a winter day × 90), building
material 400, tools 50,
grain store 6,750 (25 × 3 wheat a day × 90). Each pile has its own room; when
all piles for a resource are full, nobody carries more of it in and it isn't
gathered (`StockpileRegistry.Room`, `TotalRoom`).

**Spoiling.** Every container — the settlers' goods, each pile on the
ground, each building's stock, each carrier's load — keeps its goods in
batches (`Lots`). Each day
`SpoilageSystem` dates the batches stored since yesterday (today +
items.json `shelfLifeDays` in calendar days, counted as played days: berries
42 → 18, raw meat, game, cooked meat and bread 14 → 6, wheat 360 → 150 at
150 played days a year) and spoils those whose day has come, with one log line.
Spoiled food stays where it spoiled — in the pile, home or shop, or by the
camp fire for the settlers' goods — and takes up room there
(`BuildingData.spoiled`) until someone without a job walks over and clears
it away (a Clean task, once `tasks.cleanAtSpoiled` has piled up). Food on
the ground or carried that spoils is gone. There is no rubbish heap. Moving goods between containers moves their batches, so food fetched
home keeps its date; whatever is eaten or used is the oldest first. Batches
are saved.

**What food is gathered** (`FoodSupply`, `FoodSupplyRules`, individuals.json
`foodSupply`). Food is counted in hunger restored — raw goods by what they
cook into (game and raw meat as cooked meat, wheat as bread) — across the
settlers' goods, the ground, every building and every load. While there is other food,
berries and meat are each gathered only up to 10 % of all food. When the
food lasts fewer than 30 days for everyone, that share rises in step with
the shortage, to all of it when the food is gone. Meat is also not hunted
while the tribe has more than it eats before it spoils (half its daily
hunger × 7 days). `WorkBehaviour.Wanted` asks this before anyone gathers, so
gatherers and hunters turn to other work instead.

**Farming** (`FarmSystem`, `FarmingRules`, individuals.json `farming`).
Gatherers whose foraging skill and intelligence are both above the tribe's
adult average are farmers. Once there is one, the planner lays out wheat
fields (FarmPlot, 3×3 fertile grass, within twice the site radius) — one per
5 settlers — and grain stores for half a year of wheat. A field site is
finished by sowing it, not by a carpenter: in the sowing months (March, April,
August and September, `farming.sowingMonths`, so the harvests in June–July and
November come about half a year apart; frost on 1 December costs half of what
is still on the fields) a
Sow task asks a farmer to carry 60 seed to the field and sow it — picked
up wherever it lies (seed first, then wheat), or, with none, gathered as
wild grain on grassland (dropped, then picked up, while there is no grain
store). A sown field grows 90 days, not counting winter days, then ripens with
1,125 wheat on its tiles (`farming.wheatPerHarvest`) — two harvests a year feed
5 people year round. Ripe
tiles post Gather tasks anyone may take; the wheat goes to the grain store
(a harvest the grain stores have no room for waits on the field).
Harvested bare, the field waits to be sown again. Huts bake wheat into bread
(recipe Baking, 1 wheat → 1 bread of nutrition 20, 0.3 wood).

## Zones, moving buildings and roads

The player draws rectangles with the Zones panel (`ZoneTool`, Unity); the
rules are Core.

- **Zones** (`ZoneMap`, `SimulationContext.Zones`): a zone is one or more
  rectangles (`Zone.Rects`) of one kind (`ZoneKind`):
  - **Build** zones allow or forbid building for anything, a building
    category (`BuildingCategory`: Housing, Storage, Workshop, Field, Other;
    from `category` in buildings.json) or one building type. Forbidding wins.
    If any allow zone matches a type, new buildings of that type must stand
    wholly inside matching allow zones; with none, they go anywhere. Roads
    are never zoned.
  - **Gather** (anything, or one resource), **Hunt** (wild game) and **Fish**
    zones: if any zone matches a resource, it is gathered only inside such
    zones (`ZoneMap.AllowsGather`, checked in `BrainAgent.TryWalkToResource`,
    which all gathering and foraging goes through).
  - **Graveyard**: graves go to the free tile there nearest the first grave
    (`BurialSystem.ChooseTile`); nothing is built there.
  - **NoEntry** / **NoChildren**: copied onto `TileData.noEntry` (not saved,
    rebuilt whenever zones change). The pathfinder never steps from an open
    tile onto a closed one (children: also no-children tiles), so people
    walk round, and someone inside can still walk out. Nothing is built or
    gathered in a no-entry zone.
  - **Layers** (`ZoneLayer`, from the kind): Building (Build, Graveyard),
    Gathering (Gather, Hunt, Fish), Access (NoEntry, NoChildren). Zones of
    different layers share tiles freely, and each layer's rules apply on
    its own (a tile can be in a housing zone and a wood-gathering zone).
  - Drawing: a new zone is one rectangle; **AddTo** grows the zone on top
    in the current layer at the drag's start tile (only the new tiles are
    added); **Reduce** cuts the rectangle out of every zone of the layer it
    touches (zones left empty go); **Erase** removes the layer's touched
    zones whole. Without a layer (the Core overloads) they act on all.
  - **Sites and trees:** the planner lays a site out where the fewest trees
  and stumps stand (`WorldGrid.TreesOn`), then the nearest; it may stand on
  trees (`TileData.IsBuildableLand`, `CanPlace(..., allowTrees)`) and is
  built (or a field sown) only once its footprint is clear
  (`ConstructionService.NeedsClearing`). Only planned sites are cleared:
  each tree on one is a felling task (a `Gather` of its wood for people
  without a job, at haul priority), and wood gatherers take trees on sites
  first (`WorldGrid.IsSiteLand`); every other tree in a building zone is left
  standing (`ZoneMap.IsBuildingLand`), so the land isn't left full of stumps.
  A stump on a site is a `ClearStump` task (people without a job, at most
  `construction.maxStumpTasks` at a time, nearest the camp first): digging
  (`TaskKind.DigStump`) takes `stumpDigDayShare` (0.5) × `labour.jobHoursPerDay`
  = 4.5 hours, gives no wood, and the hours dug are kept in the stump's `quantity`.
- **Start site** (20 Dec 2026): before a new game, right after the world is
    generated, `WorldGenerator` calls `SettlementPlanner.ChooseStart()`.
    `StartSiteFinder` looks at every `startZoneSize` (25) square whose
    centre lies in the inner half of the map (the middle half of its width
    and height): it must have at least `startZoneMinPlains` (50 %) grass, at
    most `startZoneMaxWater` (20 %) water, and land that can be walked as
    one piece (90 % of its passable tiles reachable from its middle, so no
    river cuts it). Of those, the best has the most grass, the most fertile
    soil, and trees, berries, game and fresh water within 10 tiles; nearer
    the map's centre breaks a tie. Summed tables score every square in O(1);
    only the best are flood-filled (about 30 ms on 400×400). If none
    qualifies, the square with the most grass for its water (a diagnostics
    warning `start.site`). The square becomes a "build anything" zone, the
    camp fire goes nearest its middle, the settlers arrive there and the
    camera jumps to it.
- **Start zone at a given spot** (`SettlementPlanner.PrepareStart`, from
    `Tribe.Settle`, when no zone exists yet, e.g. in tests): the zone is the
    nearest qualifying square within `startZoneSearchRadius` (30) of the
    arrival point (`StartSiteFinder.NearestTo`). The settlers then arrive inside it,
    where the camp fire goes, so people, their goods and the camp start
    together.
- **The planner** (`SettlementPlanner.FindSite`) only takes sites the zones
  allow; for a type with its own zones it searches those zones' tiles (any
  distance from the camp), otherwise round the camp as before.
- **Moving out** (`SettlementPlanner.PlanRelocations`, each plan): a site in a
  forbidden zone is given up and its delivered materials dropped on the
  ground. A finished building there gets a replacement of the same type
  where it is allowed, once the materials are there (`replacedById` /
  `replacesId` link the two). When the replacement is finished
  (`DemolitionSystem`), the old one is marked `demolish`, if it is still
  forbidden; a Demolish task goes to the carpenter, who works it like a
  build (`BrainTask.Build`, `WorkBehaviour.CompleteBuild` branches) for half
  the build hours (`construction.demolishHoursShare`). Then 70% of the build
  cost (`demolishRecovery`, rounded down) and the building's stock are
  dropped on the ground for the haulers, tenants become homeless and find
  the new home, and the building is removed (`ConstructionService.RemoveBuilding`,
  event `BuildingRemoved`). If the zone is erased before the replacement
  stands, the old building stays.
- **Roads** (`RoadSystem`, `SimulationContext.Roads`): `Plan` places 1×1
  `Road` sites; the carpenter supplies and builds them like any site; when
  one is finished it is removed and its tile gets `road`. `Remove` cancels
  sites (dropping their materials) and takes up road. Road tiles clear small
  plants, block new plants and buildings, and are 30% quicker to walk
  (`Pathfinder.SpeedFactorAt`, used by `CharacterBody`; the path cost is
  divided by the same factor, and while any road exists the A* estimate is
  scaled down so roads worth a detour are found).

## Water

`WaterSystem` (hourly, before the tribe's needs and death check) and
`WaterBehaviour` (individuals.json `water`).

- **Drinking:** everyone except the little ones being carried
  (`Carrying.IsCarryAge`: they get water from their food) uses
  `homeLitresPerDay` (10) while inside their home, drawn from the home's
  water (`BuildingData.waterL`, up to `waterCapacityL`: 200 for huts), and
  `outsideLitresPerDay` (2) while out, from their flask (`CharacterSheet.FlaskL`,
  up to `flaskLitres` 4). At home with a dry home the drinking share comes
  from the flask. Standing at a well or a shore they drink there and top
  the flask up.
- **Thirst** (`CharacterSheet.Thirst`, 0–100): rises `thirstPerHourDry` (3)
  an hour without enough to drink, falls `thirstRecoverPerHour` (25) with
  enough. At 100 it costs `dehydrationPerHour` (3) HP an hour, faster than
  starving (2), so someone without any water dies in about a day and a half.
  Above 50 nobody heals.
- **Getting water** (`WaterBehaviour`, a need like eating, `GameTaskKind.Drink`):
  when the flask is below `refillFlaskBelowL` (1) or thirst reaches
  `seekWaterAtThirst` (30): fill up at home if it has water, or where they
  stand if it is a source; otherwise walk (`TaskKind.DrawWater`) to home if
  it has water and is no further than the nearest source, else to the
  nearest finished well or shore tile (a passable tile next to shallow or
  deep water) within `searchRadius` (40). Urgent at `urgentThirst` (70).
- **Filling homes:** a home with tenants below `homeRefillBelowShare` (60%)
  posts `CarryWater` for its tenants (`BuildingTasks`): fill the bucket
  (`bucketLitres` 20, `BrainAgent.BucketL`) at the nearest well or shore
  (`FetchWater`), carry it home (`PourWater`); repeated until nearly full.
  The bucket's weight isn't counted in the load.
- **The well** (`BuildingType.Well`, `waterSource` in buildings.json) never
  runs dry. It is the first of the planner's `settlementSites`, so it
  comes right after the camp fire; like any site it holds up the ones
  after it until the tribe has its stone and wood.

## Stock graph

`StockHistory` (`SimulationContext.Stocks`) takes a reading of wood, food and
clay every `statistics.sampleEveryHours` and keeps the last `samplesKept`
(saved with the game). It counts the settlers' goods, the ground and every
building's stock; food is everything eaten as it is or cooked into food (game, raw
meat, wheat), in units — the same food `FoodSupply` counts. The HUD's Stocks button (top bar) shows them as a line graph with the
current amounts.

## Footprints and standing room

Buildings cover `width × height` tiles from `position`, their bottom-left
tile (buildings.json: houses 2×3, stockpiles 3×3, shops 2×2, the camp fire
1×1). Every footprint tile points to the building (`TileData.buildingId`),
so it can be clicked, walked to and lived in anywhere. Being home, at a
workshop or near a warm building counts from the nearest footprint tile
(`BuildingData.Contains`, `DistanceTo`, `NearestTileTo`). The planner looks
for a spot where the whole footprint is buildable, with `siteSpacing` free
tiles around it. A tree (grown, old or dead) or a stump makes a tile
unbuildable; saplings, young trees and bushes on the footprint are cleared
away when the site is laid out (`TileData.HasStandingTree`,
`ClearSmallPlants`).

People walk through each other, but no two stand still on the same tile
(`StandingSpots`); a carried child shares its carrier's tile. Inside a
finished building marked `indoors` in buildings.json (homes, the butchery,
the grain store, the forge, the watch tower) any number share a tile, so a
family sleeps at home together; open piles, the camp fire and fields keep
one person per tile. A tile is
taken if someone stands on it or is walking there to do something. Before
every walk `BrainAgent.StartTask` moves the target to a free tile: at a
building, the free footprint tile nearest the walker, else one right next to
it; elsewhere, the nearest free tile around the target. Harvest and wild food
are only taken from a free tile (gatherers pick another bush or tree).
Settlers arrive on tiles of their own; someone idle on a shared tile steps
aside; a sleeper or someone collapsing on a taken tile lies down on the next
free one.

## Carrying

Items weigh something and take room (items.json `weightKg`, `volumeL`); people
have a comfortable limit in both (`CarryRules`, from species.json and STR,
smaller for children, more litres with a basket). Up to twice the limit can be
carried, walking slower the more it is over (`ICharacterBody.SpeedFactor`, set
from the load every tick). Gatherers and the butcher head for the stockpile
once they reach the limit, so one last harvest may overload them — a hunter's
catch always does. Home supplies are fetched up to the comfortable limit.

`CarrySystem` carries the little ones (younger than `carriedUntilAge`): the
mother, else the father, else the nearest adult picks them up at birth or
when their carrier dies. A carried child goes where the carrier goes, makes
no decisions, is nursed when hungry (from the carrier's load, their home, or
the place with food the carrier stands at) and topped up to full whenever
the carrier is at home or at such a pile and naps whenever it isn't well rested; its body weight counts in
the carrier's load. `CharacterSheet.carriedById` records who carries whom.

## The dead

`BurialSystem` (`SimulationContext.Burials`; individuals.json `burial`) with
`BurialRules`. A death creates a `Grave`: name, birth and death date
(`birthDayOfYear` and the age give the birth year), where the body lies, and
the grave's tile. The first grave is a random free tile `graveDistance` (20)
tiles from the camp centre, one the tribe can walk to (`Planner.Reaches`);
later ones go on the free tile nearest it, so a graveyard grows there. Grave tiles are `TileData.isReserved`: nothing is
built on them.

1. **Burial:** a Bury task (58, any time, adults) asks someone to walk to the
   body (TakeBody), carry it to the grave and dig and fill it (Bury steps,
   `digHours` 2). Whoever puts the task aside lays the body down where they
   stand, for the next bearer.
2. **Gravestone:** once buried, a Gravestone task (a job task for
   carpenters) has the carpenter fetch `gravestoneStone` (5) stone — from
   wherever it lies, or quarried — and carve the stone at the grave (Carve
   steps, `carveHours` 3): "name, born 14 May 868, died 3 March 902". The
   tribe keeps a carpenter while a grave waits for its stone.
3. **Funeral:** relatives (partner, parents, children, brothers and sisters,
   grandparents, grandchildren) and friends (affection ≥ `friendAffection`)
   get a Funeral task (72) to gather at the grave, today at `ceremonyHour`
   (18:00) if there are still `gatherLeadHours` to go, else tomorrow. They set
   out that long before; each hour there during the ceremony restores
   `socialPerCeremonyHour` Social. Who came is kept and logged.

The map shows a mound for a grave, a cross once the stone stands, and a dark
bar for a body waiting to be buried; the tile panel shows the inscription.

## Homes

`HousingSystem` (in `SimulationContext`) with the pure formulas in `HouseRules`:

- **Households:** a hut takes 4 adults (`adultLimit`) and 8 people in all
  (`occupantLimit`) — usually a pair of grandparents, their child with a
  partner, and that couple's children (with the grandparents, room for 4
  children). Daily and whenever a dwelling is finished, `AssignHomes`:
  1. moves the groups that want a home of their own (`MovesWanted`) into an
     empty one: grandparents when the home's children (living there, or
     homeless for want of room) are more than leave room for them; a grown
     child with a partner living with a parent who is younger than
     `housing.elderAge` (60) or still has children to raise — with their own
     children;
  2. lets parents past `elderAge` whose children are all grown, living by
     themselves, move in with a grown child who has room
     (`elderMoveInChancePerDay`);
  3. brings partners together (if there is room) and moves the homeless in:
     with their partner, their parents, into an empty home (adults), or
     wherever there is room within `homeSearchRadius`. Adults go first;
     then each child moves to a parent's home where there is room, waits
     with a parent who has no home yet, and only a child without a living
     parent goes wherever there is room (so families stay together).
  Moving out waits for an empty home: `HomesWanted` — the groups waiting
  plus the homes the homeless families need, less empty homes and homes
  being built — is what the planner builds huts for. The dead move out. Who
  lives where is the building's `occupantIds`; the system holds no state of
  its own.
- **Heating:** each hour a home with a fireplace burns wood from its own stock
  while a tenant is inside — `(heatingTargetC − outdoor − insulationC) ×
  woodPerDegreeHour`, or what is left. The degrees paid for go into
  `BuildingData.heatingC`; `TemperatureModel` reads indoor = outdoor +
  insulation + heating. Runs after the brains and before the senses, so a
  sleeper who just came home is judged by the warm room.
- **Food:** tenants eat from the home's stock when they are home; a hungry
  tenant near home walks home to eat (EatAtHome) before walking to a pile.
- **Sleep:** a near home that is (or its firewood can make it) comfortable is
  where tenants sleep. There are no tents: someone without a home sleeps by
  the camp fire (within its `warmthRadius`) when it is within `homeRadius`.
  Otherwise the old comfort search applies, and other families' homes are
  excluded from it.
- **Restocking:** a home low on firewood or food posts a Restock task for its
  tenants (in free time). `HomeBehaviour`, with empty hands, walks to the
  nearest place holding the emptier stock (FetchSupplies) — for
  food, the nearest one holding the first food the home wants in its order
  (raw meat and wheat to cook and bake, then the best food), so the grain
  store isn't passed over for the berry pile — picks up a load and carries
  it home (StockHome) — see CONFIG.md.

## Family

`FamilySystem`, owned by `Tribe`:

- **Every hour:** pairs within `socialRadius` gain affection, more if the other
  has higher CHA or COM. Mutual affection of at least `partnerThreshold`
  between compatible adults makes them partners. Close family never pair.
- **Every day:** a fertile couple within `conceptionMaxDistance` rolls for
  conception: `conceptionChancePerDay` (0.0005) in the woman's main fertile
  years (`femalePeakAge`, 19–35), `offPeakFactor` (¼) of it elsewhere in her
  fertile ages (16–45). `FamilyRules.ExpectedChildren` works out what a
  couple can expect — about 2.5 children when they pair at 20 — and a test
  holds the config to it.

**The settlers** (`Tribe.Settle`, individuals.json `generation.families`)
arrive as households: a pair of grandparents (60–70), one of their
children with a partner (26–38), and that couple's children (5 coin flips
at ½ — 2.5 on average — born while the mother was 19–35); the last
household is cut short to make the number. Little ones arrive in their
mother's arms. Everyone brings a day's food packed (`meals.startingFood`,
bread), carriers their little one's too, and the camp fire comes with
`startingFuelHours` (24) of firewood.
- **On death:** the surviving partner is widowed and grieves for `mourningDays`.

`Tribe.FindAnyone` keeps dead members' sheets, so a child can still inherit
from a dead father.

## World generation

`WorldGenerationAlgorithm` classifies tiles from elevation, moisture and
temperature noise (`WorldGenSettings`, set from the WorldGenerator
Inspector), then seeds resources:

- **Forests** are land wetter than `forestMoisture`. Trees stand on
  `treeChanceInForest` of it, except in clearings (a low-frequency noise
  above `clearingThreshold`), aged 0–80 years, a few already dead. Grassland
  has a scattered tree here and there.
- **Berry bushes** grow on about 1 in 20 grassland tiles, young and old.
- **Wild grain** (seed for the fields) on 1 in 10 grassland tiles, 10–30
  each, regrowing slowly; not drawn on the map.
- **Herds of game** roam forest (`herdChanceForest`) and, rarely, grassland.
- Stone and ore on mountains, sand on beaches, fish in shallow water, herbs
  in swamps. **Clay** is placed last, in clusters along the coast: land tiles
  next to water where a low-frequency noise is above `clayClusterThreshold`.

Loose stone: besides the solid stone of mountains, a few stones (3–10, not
regrowing) lie on about 4 % of all other land tiles (twice as often in
deserts, 1.5× on snow, half in swamps; `WorldGenSettings.looseStone*`), so
every camp finds stone for its first buildings nearby.

## Living resources

Trees and berry bushes are `ResourceNode`s with a `PlantStage` and an age
(`PlantRules`, tiles.json `plants`). Each day `PlantSystem`:

- ages every tree: sapling → young tree → tree → old tree; an old tree may
  die and stands dead (dry wood) until it rots; its wood grows with its age,
  and wood cut from it regrows;
- lets trees and old trees seed a sapling within 3 tiles, and bushes spread
  to a neighbouring tile, on free ground of the right type;
- rots dead trees and stumps away; a sapling may take the spot;
- regrows everything else.

A tree cut down below `felledBelowWood` is felled; a grown, old or dead tree leaves a stump, a young tree nothing
(`PlantRules.AfterHarvest`, called by `GatheringRules.Harvest`). Saplings and
stumps can't be cut. `HerdSystem` moves the herds of game (WildGame nodes)
each hour to a neighbouring tile; hunters gather from the tile the herd is
on, and a herd hunted out is gone. The map draws each of them as a standing
object (`ResourceMarkers`; see GRAPHICS.md), the tile panel names each stage
and age.

## The isometric view

The map is drawn isometric, the camera looking down at 30°: a tile is a
diamond twice as wide as high. Only the Unity layer knows: the simulation
keeps its square grid and tile coordinates. `IsoMath` (Core, tested) turns
tile space into screen space and back; `IsoView` (Unity) wraps it and sets
the Grid to cell layout Isometric, size (1, 0.5, 1). Characters, markers,
buildings, clicks, the camera and its bounds all go through them.

The ground has 16 variants per terrain (`GroundTiles`, drawn in code for now).
`GroundLook` picks each cell's variant and colour tint from a hash of its
position: the climate colours plants (dry and hot yellower, wet deeper green,
poor soil browner), with a little random brightness and warmth and soft light
and dark patches. A tile's colour can only darken its art, so the art is
drawn lighter and the average tint (0.85) brings it back. Nothing of this is
saved or touches `IRandom`.

Where terrains meet, the edge is soft: the ground is drawn on a **dual
grid**, half a tile off the game's tiles, so each drawn cell sits where 4
tiles meet. It shows the lowest of their terrains in full and each higher one
cut to its corners (16 masks, `GroundTransitions`), in that terrain's style:
soft, waves for water, straight for fields, jagged for rock, frayed for
swamp, and foam where land meets water (`TransitionTiles`,
`GroundComposer`).

Trees, bushes, rocks, herds, buildings and people stand on the ground as
pictures with their foot on the tile (`ResourceMarkers`, `ObjectArt`,
`BuildingArt`). They share one sorting order and the renderer sorts them by
how far up the screen they stand, so nearer things hide those behind. The plan for transitions, forests, roads and
walls is in [GRAPHICS.md](GRAPHICS.md).

## Config flow

```
Assets/Resources/Config/*.json ──(Unity: GameConfig + JsonUtility)──┐
                                 (tests: TestConfig + System.Text.Json)┴─► ConfigDatabase.FromJson
```

`ConfigDatabase` parses enum names and builds array lookups by enum, so lookups
are fast. Anything missing or misspelt is recorded in `Problems` and replaced
with a safe default. Unity logs each problem as a warning. The test
`RealConfig_LoadsWithoutProblems` fails if there are any.

## Logs and the monitor

Two logs, both of `LogEntry` (time, category, level, code, who, building,
task, tile, text):

- **The chronicle** (`GameEventLog`, `ctx.EventLog`): what the player reads in
  the HUD. Every Core write gives a category and a code
  (`EventLog.Note(LogCategory.Farming, "farm.sown", About.Building(id)…, text)`;
  a brain's `Note` adds the person and their tile). The HUD filters by
  category; the last 2,000 entries are saved; `LogFiles` writes all of them to
  `Logs/chronicle.log`. Code can ask the log (`Has(code, sinceHour)`) instead
  of matching text, as the planner's no-room warning does.
- **Diagnostics** (`DiagnosticsLog`, `ctx.Diagnostics`): behind the scenes,
  never in the chronicle and not saved. Written to `Logs/diagnostics.log`, to
  the Unity console (warnings and errors) and shown in the F12 panel.

The `SimulationMonitor` fills the diagnostics: after every hour's systems it
checks the task board (claims nobody acts on, tasks worked on after the
board dropped them, old open tasks — Info while someone could take them, a
warning when nobody can — tasks about missing buildings, quick take-and-drop
loops, a backlog, repeated give-ups), the people (walking on the spot,
changing step every minute, starving with food in store, parched), the
buildings (stalled and waiting sites, fields ready but not sown, overfull
piles, invalid stock) and once a day every tile's resources. An issue is
reported when it starts, reminded of every `remindEveryHours` and resolved
once gone `resolveAfterHours`, so one that comes and goes isn't repeated. It
only reads, so a game runs identically with `monitor.enabled` false
(`SaveLoadTests.TheMonitor_OnlyWatches…`).

Its first runs found and fixed (20 Dec 2026): claims kept over a night's
sleep and never released (`Brain.LetGo` now frees every board task still
claimed but neither active nor put aside, and a night's sleep no longer keeps
a claim); Collect steps with no room in the load, started again every minute
(`BoardBehaviour`: no pick-up without room; a Supply task clears what fills
the load first); sites laid out where nobody can walk (`SettlementPlanner`
keeps sites within the land reachable from the camp centre, a flood fill per
hour).

## Speech and dungeon entrances

See [DUNGEON_AND_SPEECH.md](DUNGEON_AND_SPEECH.md). `SpeechSystem` only
watches, like the monitor: it reads the simulation every hour and has its own
random generator and an unsaved log. What matters to the elder it also writes
into the `ElderBook` (in the context, saved), which the elder's screen shows
(`ElderView`) and nothing in the simulation reads.

`DungeonSystem` is part of the game: it owns and saves the entrances
(`DungeonPlacer` works them out once, from world seed, terrain and camp) and
lets the foe of the active one, the first people whisper about, give signs: thefts,
noises, smells, cold, frightened herds, traces, dying trees and bushes. It uses the context's
`IRandom`, but draws nothing before `foes.firstDay`. Every minute it checks
whether someone awake comes by a robbed store, a trace or dying land (`Update`): only then
does the village know. Until then `StockHistory.Measure` and `TileInfo` count
stolen food as still there. Nobody can enter the entrances yet.

`FightSystem` lets a few of those foes attack once they have given
`fights.raidsAfter` signs, and moves everyone who takes part: `Brain.JoinFight`
puts the current task aside and the brain decides nothing (`InFight`: state
Fighting, Fleeing or Unconscious) until `LeaveFight`. The foes' walk is a
`PathFollower` like the people's. Dice and fear are pure (`FightRules`). The
view slows time while the village fights (`SimulationManager.IsSlowed`); the
simulation doesn't know.

`EmissarySystem` checks every minute, after the fights, whether the foes have won
(half the people killed, or twice as strong as all defenders). Then it sends an
emissary and `SimulationContext.Tick` does nothing any more: the end point until
occupation and revolt are built. It draws no random numbers.

`TroubleWatch` compares once a day what is held up (material, sites, ripe
wheat, work nobody can do) with the day before. Without progress for some days
it finds the reason and writes it into the chronicle (`trouble.*`); failed
orders of the player at once. `SpeechSystem` lets whoever is concerned say so,
so it reaches the elder's book, and the elder's screen lists `Known`. It changes
nothing in the game. `SimulationMonitor` looks for faults of the program instead.

## Saving and loading

See [SAVING.md](SAVING.md). In short, `SaveGameMapper.Capture` turns the whole
`SimulationContext` into plain `SaveGame` data. `SaveCodec` compresses,
encrypts and signs it, and `SaveFileStore` writes slots safely. Loading builds
a new context. `GameRoot.Replace` swaps it in, and views rebuild on
`ContextReplaced`.

## Determinism

All randomness in a simulation goes through the context's `IRandom` (PCG32,
whose state is saved). World generation uses its own `SeededRandom(seed)`;
a new game reseeds the simulation from the same world seed
(`SimulationContext.SeedFromWorld`), so one number reproduces a whole run.
Time moves in fixed ticks. A run with the same seeds is therefore reproducible
at any speed and frame rate, event log included, and across save and load
(`SaveLoadTests` checks both). This makes
golden-master regression checks possible: run two game years headless and
compare the log. That's how the Brain split was verified to change nothing,
and the last refactoring (stockpile hand-in, building tasks, home foods)
gave an identical 150-day farming run.
