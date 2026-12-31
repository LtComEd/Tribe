# Configuration reference

All files are in `Assets/Resources/Config/`. Keys starting with `_` are comments
and are ignored. Enum values are written as names, e.g. `"Berries"`, and are
case-insensitive. A missing or misspelt entry never crashes the game: it is
listed in `ConfigDatabase.Problems` (a warning in Unity) and a safe default is
used.

Units: **ages** in game-years, **rates** per game-hour unless the name says
otherwise, **needs** from 0 (critical) to 100 (satisfied), **distances** in
tiles, **temperatures** in °C, **loudness and intensity** on a roughly 0–1
scale.

---

## species.json — biology per species

One entry per species (only `human` for now).

| Section | Fields | Used by |
|---|---|---|
| `ageGroups[]` | `group` (AgeGroup), `maxAge` (exclusive), `hpModifier`, `moveModifier` | `CharacterSheet.AgeGroup`, `MaxHP`, `MovementSpeed` |
| `adultAge`, `startingAge {min,max}` | Adulthood; settler age range (inclusive) | `IsAdult`, `CharacterFactory` |
| `body` | `baseHP`, `hpPerConMod`, `minHP`, `baseMoveSpeed`, `movePerDexMod`, `minMoveSpeed`, `tilesPerHourPerSpeed`, `carryKg`, `carryKgPerStrMod`, `minCarryKg`, `carryLitres`, `overloadMax`, `overloadSlowdown`, `minLoadSpeed`, `birthWeightKg`, `adultWeightKg`, `carriedUntilAge`, `baseStamina`, `staminaPerConMod`, `statMin`, `statMax` | Derived stats on `CharacterSheet`. Walking speed = `tilesPerHourPerSpeed × MovementSpeed` tiles per **game** hour (`tilesPerHourPerSpeed` 4: about 12 for an average adult, less when loaded). Carrying: see below |
| `inheritance` | `statVariance` (±, per stat), `traitVariance` (±, per personality trait) | `CharacterSheet.InheritStats` |
| `needsDecay` | `hunger`, `hungerChild`, `restIdle` (3), `restMoving` (6; neither while asleep), `social`, `staminaRecoverIdle`, `staminaDrainMoving` | `NeedsRules.ApplyHour` |
| `damage` | `starvationPerHour`, `exhaustionPerHour` (HP lost while hunger or rest is 0) | `NeedsRules.ApplyHour` |
| `dailyHealing` | `sharePerWeek` (0.1: a tenth of full health in 7 days), `minHunger`, `minRest` | `LifecycleRules.ApplyDailyHealing` |
| `reproduction` | `pregnancyDays`, `childbirthDeathRisk`, `childbirthRiskPerConMod`, `newbornHunger`, `birthCryLoudness`, `femaleFertileAge {min,max}`, `femalePeakAge {min,max}` (19–35; main fertile years), `offPeakFactor` (¼ of the chance outside them), `maleFertileAge {min,max}`, `conceptionChancePerDay` (0.0005: about 2.5 children per couple), `conceptionChancePerConMod`, `postpartumDays`, `pregnancyHungerMultiplier` | `LifecycleRules`, `FamilyRules`, `Tribe` (births) |
| `aging` | `statChangePerStep`, `elderStepEveryYears`, `lifeExpectancy` (72), `lifespanSpread` ({-10, +20}) | `CharacterSheet.ApplyAgingEffects`; `LifecycleRules.Lifespan`: each person's lifespan, triangular between 62 and 92, most likely 72; they die of old age on that day |
| `senses` | `hearingRange`, `smellSensitivity`, `perceptionPerWisMod`, `comfortMinC`, `comfortMaxC` | `WakeRules` |
| `names` | `male[]`, `female[]`, `family[]` | `CharacterFactory` |

**How carrying works** (`CarryRules`): an adult's comfortable limit is
`carryKg + STR mod × carryKgPerStrMod` kg (at least `minCarryKg`; 25 kg for
STR 10) and `carryLitres` (40 L, + the tool's `carryLitres`); children's limits
shrink with their body weight. The load is the larger of kg/limit and
litres/limit. Up to `overloadMax` (2×) can be carried, at
`1 − (load − 1) × overloadSlowdown` of normal speed (never below
`minLoadSpeed`). People hand their load in once it reaches the comfortable
limit, so the last harvest may overload them (a hunter's catch, about 33 kg of
game, always does). Body weight grows from `birthWeightKg` (3.5) to
`adultWeightKg` (70) until `adultAge`; children younger than
`carriedUntilAge` (2) are carried and their weight counts for the carrier.

## individuals.json — behaviour of individuals

- `generation.startingStock` `[{resource, amount}]`: what the settlers bring
  (Wood 100, Stone 20, RawMeat 30, Berries 20), laid down by the camp fire.
  Replaces the Inspector list on `TribeManager`.
- `foodSupply.limits`: berries now have `spoilLimit` true with `mealShare` 1:
  no more berries are gathered than the whole tribe eats before they spoil.
- Species `needsDecay.safetyRecover` (2): Safety regained an hour.
- items.json shelf lives (calendar days): Fish 4, Mushrooms 14, Herbs 42.
- `water` (WaterSystem): `homeLitresPerDay` (10, at home, from the home's
  water), `outsideLitresPerDay` (2, out, from the flask; also the drinking
  share at home), `flaskLitres` (4), `refillFlaskBelowL` (1) and
  `seekWaterAtThirst` (30): when to go for water, `urgentThirst` (70),
  `thirstPerHourDry` (3) and `thirstRecoverPerHour` (25), `dehydrationPerHour`
  (3 HP at thirst 100), `bucketLitres` (20 a trip home),
  `homeRefillBelowShare` (0.6: a home asks for water below this share),
  `searchRadius` (40 tiles to a well or shore).

`calendar.playedDaysPerYear` (150): how many of the year's 360 calendar days
are played. Each month plays its share, spread evenly from the 1st; the dates
in between are skipped. 150 makes a year an hour of play at 1 real second per
game hour. A played day keeps 24 hours. Year-scale settings count calendar
days and keep their share of the year: species `pregnancyDays`,
`postpartumDays`, `conceptionChancePerDay`, `relationships.mourningDays`,
`farming.growDays` and `grainStorageDays`, items `shelfLifeDays`. Day-scale
settings stay per played day: needs, work hours, regrowth per day,
`meals.carryDays`, `foodSupply.shortageDays`. `farming.wheatPerHarvest`
(1,125) feeds 5 people for the 75 played days between harvests.

| Section | Fields | Meaning |
|---|---|---|
| `startingNeeds` | `hunger`, `rest`, `safety`, `social`, `fulfillment` | Needs of a new character |
| `burial` | `graveDistance` (20), `graveSearchRadius` (10), `digHours` (2), `buryPriority` (58), `buryTiming` (DayRound), `gravestoneStone` (5), `carveHours` (3), `ceremonyHour` (18), `ceremonyHours` (1), `gatherLeadHours` (2), `mournPriority` (72), `friendAffection` (30), `socialPerCeremonyHour` (20) | Graves outside the camp, the carpenter's gravestone, the funeral (see ARCHITECTURE, The dead) |
| `meals` | `startingFood` (Bread) | What the settlers bring packed, a day of it each |
| `meals` | `homeOrFireWithinHours` (1), `homeOrFireWithinHoursWorking` (0.25) | Hungry people eat at home or by the camp fire if it is at most this many hours' walk away (the second in work time) |
| `housing` | `elderAge` (60), `elderMoveInChancePerDay` (0.1) | Parents this old whose children are all grown may move in with one of them, each day there is room |
| `generation.families` | `enabled`, `grandparentAge` (60–70), `parentAge` (26–38), `childTrials` (5), `childChance` (0.5) | The settlers arrive as households of grandparents, a child with a partner and their children |
| `meals` | `carryDays` (1) | Where people eat their fill they pack food for this many days of their own hunger plus a carried child's, and eat from it first |
| `thresholds` | `eatUntil` (90) | At home or at a place with food (settlers' goods, food pile, food on the ground), people eat until hunger reaches this |
| `thresholds` | `seekFood` (35), `hungryStatus`, `isStarving`, `starvingAlarm`, `starvingStatus`, `isExhausted`, `wellRested`, `inDanger`, `lonely` | When needs trigger behaviour, statuses and HUD tint |
| `schedule` | `sleepStartHour`, `sleepEndHour`, `workStartHour`, `workEndHour` | Windows may wrap past midnight |
| `sleep` | `maxHours`, `maxHoursWhenExhausted`, `restPerHour` (12.5: 8 hours from empty to full), `staminaPerHour`, `wakeAtRest`, `collapseAtRest` | Sleep length and recovery. At night a sleeper sleeps on until `schedule.sleepEndHour` (at most `maxHours`); a daytime nap ends at `wakeAtRest`. A sleeper loses no Rest and takes no exhaustion damage. At `collapseAtRest` or below (keep it ≥ species `restMoving`) people pass out where they stand |
| `foraging` | `targets[] {resource, searchRadius}`, `rawNutritionPerUnit` | Wild food tried in order when hungry and no home or other place has food |
| `gathering` | `baseAmountPerAction`, `skillGainPerAction`, `skillToEfficiencyDivisor`, `searchRadius`, `farTripHomeBy`, `unreachableMemoryHours`, `pathAttemptsPerDecision`, `minTileAmount`, `scrapDetourTiles` | Harvest per hour (`baseAmountPerAction` 5, unless the item sets `gatherPerAction`); skill speeds it up by `1 + skill / divisor`. Resources are looked for within `searchRadius` (70) tiles, and the trip must fit the day's job hours; for building material only the way there and an hour's work, with the way home by `farTripHomeBy` (24, midnight). A tile with less than `minTileAmount` left is passed over for a fuller one at most `scrapDetourTiles` further away |
| `jobs[]`, `idleTasks[]` | `{job, resource, skill}` | Job → what to gather. Jobs without an entry (and Farmer) use the idle tasks; Carpenter builds |
| `building` | `searchRadius`, `hoursPerVisit` | Carpenters look for unfinished buildings this close |
| `tasks` | `priorities {alarm, eat, careForChild, sleep, order, jobTask, housekeeping, haul, work, chat, wander, idle}`, `timing {…the same kinds, + unload}` ("Work", "Recreation" or "DayRound"), `preemptMargin`, `urgentHunger`, `urgentRest`, `maxPaused`, `pausedHours`, `distancePenalty`, `skillBonus`, `claimedBonus`, `orderExpiryHours` | Task priorities; when needs interrupt; how board tasks are scored and matched; order expiry (see ARCHITECTURE.md, "The brain and tasks") |

`tasks.siteOrderPenalty` (2): building sites are built in the order they were
planned: each open site planned before a site takes this much priority off it
(2 = 10 tiles), at most 4 sites' worth, recomputed every hour so it never
drops a site's tasks below routine work.
| `labour` | `childWorkAge` (8: younger children don't work; older ones gather and carry like the jobless), `jobHoursPerDay`, `settlerJobs[] {job, skill}` (given on settling, before anything else: a Hunter and a Farmer, each the best at the skill), `quotas[] {share, roles[] {job, skill}}` (10 % woodcutters; 10 % food: Gatherer, Hunter, Gatherer, Farmer — the first slots × roles in order, counting jobs already held), `workplaces[] {building, job, skill}` | Who gets a job (see below) and how many hours a day they work at it. One worker per workplace building (a Butcher per Butchery) |
| `housing` | `homeSearchRadius`, `homeRadius`, `foodPerTenant`, `woodTargetHours`, `restockBelow`, `minCarry`, `cookingWood` | Moving into homes; walking home to eat or sleep; how much food and firewood a home aims to hold and when tenants fetch more (see below) |
| `relationships` | `socialRadius`, `affectionPerHourNearby`, `attractionPerMod`, `minAffection`, `maxAffection`, `partnerThreshold`, `minPartnerAge`, `maxAgeGapYears`, `mourningDays`, `conceptionMaxDistance` | Bonding, partnering, conception distance, grief |
| `waking` | `lightSleepThreshold`, `deepSleepThreshold`, `tirednessDepthWeight`, `exhaustedDepthBonus`, `coldDiscomfortPerDegree`, `heatDiscomfortPerDegree`, `thermalWakeMinRest` (below this Rest cold and heat can't wake a sleeper), `shakeStrength`, `restlessHoursAfterWaking`, `comfortSearchRadius`, `safetyLossOnAlarm`, `raiseAlarmRadius`, `shoutLoudness` | When sleepers wake and what they do next |
| `wander` | `chance`, `radius`, `attempts` | Strolling in free time |
| `farming` | `growDays` 90, `sowingMonths` [3, 4, 8, 9], `frostMonth` 12, `frostLoss` 0.5, `seedPerField` 60, `wheatPerHarvest` 1125, `peoplePerField` 5, `grainStorageDays` 180 | Wheat fields: who farms, when to sow, how long wheat grows (never in winter), the harvest (2 a year feed 5 people), how many fields and grain stores to plan; the frost on the first played day of `frostMonth` destroys `frostLoss` of the harvest still on the fields |
| `troubles` | `hour` (9), `waitDays` (3), `slowDays` (10), `remindDays` (20), `orderDays` (3) | What the village can't get done is told after `waitDays` without progress if there is a real obstacle, after `slowDays` if somebody could have; again every `remindDays`. A failed order stays on the elder's list for `orderDays` |
| `monitor` | `enabled`, `remindEveryHours` (24), `resolveAfterHours` (3), `staleClaimHours` (4), `staleOpenHours` (72), `claimChurnPerDay` (12), `failedTasksPerDay` (8), `taskBacklog` (150), `stuckHours` (2), `stepChangesPerHour` (40), `starvingHours` (3), `starvingWithFood` (20), `parchedHours` (6), `stalledSiteDays` (5), `waitingSiteDays` (10) | The SimulationMonitor's limits for strange behaviour, reported behind the scenes (diagnostics log, F12 panel), never to the player; see ARCHITECTURE, Logs and the monitor |
| `statistics` | `sampleEveryHours` (6), `samplesKept` (240) | The stock graph: a reading of wood, food and clay in store every so many hours, the last so many kept (60 days) and saved |
| `foodSupply` | `shortageDays` (30) | Below this many days of food for everyone, the gathering shares rise, up to all of it at none |
| `foodSupply` | `limits` | Per group (`items`): `share` of all food it may make up while there is other food (berries 0.1, meat 0.1); `spoilLimit` + `mealShare`: not gathered while the tribe has more than `mealShare` × daily hunger × shelf life (meat 0.5) |
| `tasks` | `cleanAtSpoiled` (10) | A building holding this much spoiled food asks someone without a job to clear it away |
| `tasks` | `haulMaxWalkHours` (2) | Goods on the ground are carried to a pile only by someone within this many hours' walk of them (player orders excepted) |
| `tasks` | `standingSearchRadius` (3) | People walk through each other but never stand still on one tile (someone carried excepted); a taken tile sends them to the nearest free one within this many tiles |
| `idle` | `chatBelowSocial`, `chatRadius`, `socialPerChat`, `affectionPerChat`, `loiterChance`, `loiterRadius` | Passing time when nothing else applies (any time of day): below `chatBelowSocial` Social, walk to the nearest awake person within `chatRadius` and chat for the rest of the hour (both gain `socialPerChat` Social and `affectionPerChat` × an hour nearby's affection); otherwise loiter, strolling up to `loiterRadius` tiles with `loiterChance`. `singlesByTheFireChance`, `singlesByTheFireRadius`: in free time a single adult goes to the camp fire and stays within that many tiles of it, with that chance at each decision |
| `generation` | `personality {trait: {min,max}}`, `startingSkillPool[]`, `primarySkill {min,max}`, `secondarySkill {min,max}` | Random settlers |

**How waking works:** depth = `(100 − Rest)/100 × tirednessDepthWeight`, plus
`exhaustedDepthBonus` if exhausted, capped at 1. The threshold goes from
`lightSleepThreshold` (depth 0) to `deepSleepThreshold` (depth 1). A stimulus
wakes the sleeper if its felt intensity is at least the threshold.

**How jobs are handed out:** for each quota, `share × living adults`
(rounded up) people hold one of its roles. Open slots go to idle adults with
the best `skill`, cycling through the roles (first a Gatherer, then a Hunter,
then a Farmer, …). Nobody loses a job. The job's tool comes with it. Default:
10 % Woodcutters, and 10 % Gatherers, Hunters and Farmers together. People
with a job work `jobHoursPerDay` (9) hours a day within the work window. No
trip is started that wouldn't fit — walk (by the real path), an hour's work
and the walk to the stockpile — in the hours left: the job hours, or for
everyone the time until the work window closes. Builders are chosen
separately (best Carpentry) for each building site.

**How homes are stocked:** a home aims for `foodPerTenant × tenants` food
(capped by the building's `foodCapacity`) and enough firewood for
`woodTargetHours` of heating at tonight's outdoor temperature (capped by
`woodCapacity`). In free time a tenant carries a load
(up to their CarryCapacity, emptier stock first) from the nearest place
holding it (settlers' goods, a stockpile, the ground) once a
stock is below `restockBelow` of its target and the trip would move at least
`minCarry`. Food includes the raw meat a home cooks (fetched first); a home
that cooks keeps at least `cookingWood` firewood, even in summer.

## tiles.json — terrain

`tiles[]`: `type` (TileType), `passable`, `buildable`, `movementCost` (1 = grass),
`standOn` (people may stop here to wander, idle, sleep or wait; false for
water, which is only waded through — shallow water costs 4, so a path crosses
it only to save a long detour — or entered to fish).
`pathfinding`: `maxIterations` (search budget), `diagonalCostMultiplier`,
`roadSpeedFactor` (1.3): walking on road is this much quicker, and the path
cost there is divided by it.

`plants` — living resources (ages in game years: `calendar.playedDaysPerYear` played days):

| Section | Fields | Meaning |
|---|---|---|
| `trees` | `growsOn` (tile types), `youngAtYears` 3, `matureAtYears` 12, `oldAtYears` 60, `oldDeathChancePerYear` 0.05 | Sapling → young tree → tree → old tree → dead tree |
| | `saplingWood` 5, `youngWood` 40, `treeWood` 150, `oldWood` 200, `woodRegrowPerYear` 20 | Wood grows from the previous stage's amount to the stage's own; cut wood regrows |
| | `felledBelowWood` 5 (a young tree felled leaves no stump), `deadWoodShare` 0.6, `deadRotYears` 8, `stumpRotYears` 4, `sproutChance` 0.3 | Cut below `felledBelowWood`, a tree is felled and leaves a stump. A dead tree keeps part of its wood (dry). Rotted away, a dead tree or stump is replaced by a sapling with `sproutChance` |
| | `offspringChancePerYear` 0.06, `offspringRadius` 3 | Trees and old trees seed a sapling on a free tile of `growsOn` |
| `bushes` | `growsOn`, `oldAtYears` 4, `youngBerries` 50, `youngRegrowPerDay` 0.8, `oldBerries` 150, `oldRegrowPerDay` 2, `spreadChancePerYear` 0.05, `spreadRadius` 1, `deadRotYears` 1 | Young and old berry bushes; both spread. A withered one stands `deadRotYears` |
| `herds` | `roamsOn`, `moveChancePerHour` 0.3 | Herds of game wander one tile at a time; hunted below 1 animal, a herd is gone |

Saplings and stumps can't be cut. World generation settings (forest size,
clearings, how many bushes and herds) are in `WorldGenSettings`, set from the
WorldGenerator Inspector.

## items.json — resources

`items[]`: `type` (ResourceType) and the following:

- `nutrition`: hunger restored per unit eaten (at home or wherever food lies). 0 means it can't
  be eaten as is. Higher nutrition is eaten first.
- `gatherSkill`: the skill trained when harvesting it. Empty means none.
- `gatherNoise`: loudness of harvesting, which can wake sleepers.
- `weightKg`, `volumeL`: per unit, for carrying. Wood 2 kg / 3 L, game
  3 kg / 4 L, berries 0.2 kg / 0.3 L, stone 3 kg / 1.5 L, raw meat
  0.5 kg / 0.6 L, …
- `gatherPerAction`: harvested per hour of work, before skill and tool;
  0 = `gathering.baseAmountPerAction`. Berries 15, wheat 60, seed 10.
- `shelfLifeDays`: a batch spoils this many calendar days after it was
  stored (0 = keeps), counted in played days (rounded, at least 1). Berries
  42, raw meat, game, cooked meat and bread 14 (6 played days at 150 a
  year), wheat 360.

`tools[]`: handed out with a job (see `labour` in individuals.json).

- `tool` (ToolType: Axe, Hoe, Spear, Basket), `job`: the job that gets it.
- `resources[]`, `efficiency`: harvesting those resources is multiplied by
  `efficiency` (Axe ×1.5 on Wood, Spear ×1.5 on WildGame, Basket ×1.2 on
  Berries, Mushrooms and Herbs). The Hoe helps nothing until farming exists.
- `carryLitres`: added to how much the holder can carry (Basket +20 L).
- The Knife (Butcher) speeds butchering ×1.5.

`recipes[]`: turning one resource into another at a building.

- `name`, `building`, `input`, `output`, `inputPerHour`, `outputPerInput`.
- `worker`: the job that works it at that building, from and into the
  building's own stock (Butchering at the Butchery: 4 WildGame → 8 RawMeat an
  hour); the worker then carries the output to a stockpile. Empty
  means tenants do it at home each hour someone is in, from and into the
  home's own stock (Cooking in a Hut: 3 RawMeat → 3 CookedMeat an hour); Baking in a Hut:
  3 Wheat → 3 Bread an hour, 0.3 wood each).
- `woodPerInput`: firewood burned per unit (Cooking 0.5). From the home's
  woodpile at home, from the building's own stock at a workshop.
- `skill`, `skillGainPerHour`: speeds the work up like gathering skill, and is
  trained (Butchering: Hunting; Cooking: Cooking). A tool that helps with the
  input speeds it up too.

## skills.json — skills

- `learning`: `defaultGain`, `learningRatePerMod` (per INT and WIS modifier),
  `diminishCap`, `minDiminish`, `maxSkill`. Gain per use is
  `base × (1 + (INT+WIS mods) × rate) × max(minDiminish, 1 − skill/diminishCap)`.
- `skills[]`: `skill`, plus weights `str`, `dex`, `con`, `intel`, `wis` and
  `cha`. Each weight multiplies that ability's modifier in skill checks.

## classes.json — levels and classes

Counted and shown on the character sheet only, see ARCHITECTURE, "Levels and
classes".

- `levelHours[]`: experience for levels 1 to 20, in hours of work (0, 600, 2400,
  9000, 24000, ...). Above level 5 a first guess.
- `classLevel` (3): from here on people have a class. `practiceHours` (200): work
  they must have done for it. `settler`: what those without one are called.
- `settledAge` (30): new settlers this old start at level 2.
- `fightHours` (40): a point of battle experience, only for those without a class.
- `tiers[]`: `Civilian` 5, `Soldier` 10, `Hero` 20 (`maxLevel`).
- `classes[]`: `id` (saved: don't rename), `name`, `tier`, `jobs` (work that counts
  for it; none = can't be reached yet).

## buildings.json — buildings

- `fallback`: used for building types not listed.
- `construction`:
  - `farmMinFertility`
  - `carpentrySpeedDivisor`: progress is multiplied by
    `1 + Carpentry / divisor`.
  - `carpentrySkillGainPerHour`
  - `workNoise`
  - `startingFuelHours` (24): firewood the camp fire comes with, in hours of burning.
  - The building plan (SettlementPlanner): `campBuilding` (CampFire) is laid
    out free where the settlers arrive; then `settlementSites[]`
    (FoodStockpile, Woodpile, MaterialStockpile — building material, ToolStockpile,
    Butchery, GrainStore) in order, one the tribe lacks materials for holding up
    those after it; and `housingBuilding` (Hut), not held up by them,
    until every member has a place in a home, finished or being built, with
    at most `maxOpenHousingSites` (1) under construction. A site is placed when
    the tribe has its materials anywhere — settlers' goods, stockpiles, the ground (less what other
    sites still wait for) and then waits for the carpenter to carry them over; `siteSearchRadius` (20) tiles from the camp centre,
    `siteSpacing` (1) free tiles around every building's footprint. The carpenter builds
    them all and gathers what the next one lacks.
  - `stumpDigDayShare` (0.5): digging out a stump on a building site takes
    this share of a working day (labour.jobHoursPerDay); `maxStumpTasks` (3):
    stumps asked to be dug out at a time (nearest the camp first).
  - `startZoneMinPlains` (0.5), `startZoneMaxWater` (0.2): what a start
    site must have; a new game searches the inner half of the map for the
    best such square (see ARCHITECTURE.md, Start site).
    `startZoneSearchRadius` (30): only when settlers are put down at a given
    spot (tests): the zone's centre within this many tiles of it.
  - `startZoneSize` (25): the start site's "build anything" zone, this many
    tiles square (0: none).
  - `demolishHoursShare` (0.5): tearing a building down takes this share of
    its build hours; `demolishRecovery` (0.7): this share of its build cost
    (rounded down) is left on the ground afterwards.
- `buildings[]`:
  - `type`, `displayName`, `description`
  - `waterCapacityL`: litres of water a home holds (Hut 200; 0 = none);
    `waterSource`: people fill flasks and buckets here (the Well: 1×1,
    12 stone and 4 wood, 10 hours; first of `settlementSites`).
  - `category`: `Housing`, `Storage`, `Workshop` (shops and workshops),
    `Field`, `Road` or `Other` (default) — what a zone for a kind of
    building matches. `Road` (1×1, 4 stone and 1 wood, 2 hours) is one road
    tile; zones never apply to it.
  - `occupantLimit`, `minBuilders`; `adultLimit`: a dwelling takes at most this
    many adults among its occupants (Hut: 4 adults, 8 people in all)
  - `indoors`: people go inside, so any number may stand on one of its tiles
    (homes, butchery, grain store, forge, watch tower)
  - `buildHours`: for one builder at Carpentry 0.
  - `capacity`: units a plain stockpile holds in its own stock (0 = no
    limit), sized for 25 settlers for 3 months.
  - `width`, `height`: footprint in tiles from its bottom-left tile — houses
    (Hut) 2×3, stockpiles (food, wood, grain) 3×3, shops (butchery,
    forge) 2×2, camp fire 1×1. Every tile must be buildable.
  - `buildCost[] {resource, amount}`
  - `warmthC`, `warmthRadius`: warmth near the finished building. Only the
    strongest source counts; they don't add up. Ignored for dwellings.
  - `fuelPerHour`, `fuelCapacity`: a fire that burns firewood (CampFire: 1.5
    an hour, holds 60). Out of wood it gives no warmth; below half full,
    people without a job bring more. 0 = needs none.
  - `warmthAtLeastC`: while lit, tiles within `warmthRadius` are at least
    this warm (CampFire: 15°C, even in winter). 0 = none.
  - `stores[]`: makes it a stockpile. Gatherers carry their harvest to the
    nearest finished one with room for it (FoodStockpile: all food —
    berries, mushrooms, herbs, fish, raw and cooked meat, bread — but no
    unbutchered game; Woodpile, shown as "Wood Stockpile": Wood; Butchery:
    WildGame). What no finished stockpile takes is dropped on the ground where it
    was gathered and carried in once a pile has room.
  - `storageWorkDays`: > 0 makes it a workshop's store, filled for the work
    done there (its gathering job is asked to supply it) and capped at that
    many days of it:
    `storageWorkDays × inputPerHour of its worker recipes × jobHoursPerDay`.
    Butchery 7 → 7 × 4 × 9 = 252 game, a week of butchering. While every
    stockpile for a resource is full, nobody gathers it — hunters stop hunting
    game and help with other work.
  - `dwelling`: people can live here (Hut). There are no tents: people
    live in huts or by the camp fire (`Tent` stays in the enum, unused).
  - `foodCapacity`, `woodCapacity`: how much food and firewood the home holds.
  - `insulationC`: inside is this much warmer than outside without a fire.
  - `heatingTargetC`, `woodPerDegreeHour`: while a tenant is home, the fire
    burns `woodPerDegreeHour` wood per degree it adds per hour, up to
    `heatingTargetC` inside. `woodPerDegreeHour` 0 means no fireplace.
    Example: Hut at −12 °C outside → −6 °C unheated, 24° short → 1.2 wood/h.

## senses.json — world senses

- `scents[]`:
  - `type` (ScentType)
  - `alarming`: wakes with alarm and spreads it.
  - `onlyWhenHungry`
  - `wakeWeight`: multiplier on felt strength. 0 means it never wakes anyone.
  - `radius`, `decayPerHour`
- `temperature`:
  - `coldestC`, `hottestC`: tile climate 0 maps to `coldestC`, 1 to `hottestC`.
  - `springOffsetC`, `summerOffsetC`, `autumnOffsetC`, `winterOffsetC`
  - `nightDropC`, `nightStartHour`, `nightEndHour`

Air temperature = `lerp(coldestC, hottestC, tile.temperature)` + season offset
− `nightDropC` at night + warmth of the strongest finished building in range.

---

## speech.json — what people say

Only for show: nothing here changes the game. More about it:
[DUNGEON_AND_SPEECH.md](DUNGEON_AND_SPEECH.md).

- `linesPerHour` (0.2): for the whole tribe, on average.
- `talkFromAge` (3), `replyChance` (0.6): chance that someone near answers;
  `hearingTiles` (3): what "near" is.
- `rememberLines` (25): the last lines said aren't said again.
- `rumourPauseHours` (120): after someone brings up a rumour, nobody brings up
  the same one for so long. 0 = no pause.
- `logSize` (500): lines kept for the Talk panel.
- `lines[]`: `topic`; `replyTo` (an answer to that topic; empty: no answer);
  `when` (facts that must all hold, `!` = not); `weight`; `text`, with
  `{fragments}` and `{words}`. A misspelt fact in `when` is **not** reported:
  that line is just never said (or, with `!`, always allowed).
- `fragments[]`: `name`, `options` (interchangeable pieces).
- `events[]`: a chronicle `code` gives the fact `tag` for `hours`, and the
  words `<tag>.who` and `<tag>.building`; for a foe's sign also `<tag>.what`,
  its text from dungeon.json. Several codes may share a tag (`strange`).
- `words[]`: `key` (a ResourceType or BuildingType) and the spoken `word`.
- `elder`: the elder's screen. `keepPerSubject` (40): the newest so many for
  each subject; `subjects[]`: `name`, `topics[]` (of `lines`), `empty` (shown
  while nobody has spoken of it).

## dungeon.json — entrances

- `shareOfTypes` (0.5): share of the kinds below on each map, one of each.
- `edgeMargin` (12), `minFromCamp` (35), `firstWithin` (90): tiles.
- `minApartShare` (0.2): least distance between two, as a share of the map's
  shorter side.
- `rumourFirstDay` (15), `rumourEveryDays` (40): played days.
- `rumourWrongShare` (0.3): share of rumours that name a wrong direction.
- `entrances[]`: `type` (EntranceType), `displayName`, `rumour` (fits after
  "there is"), `ground[]` (TileType), `nearMountain`, `foe` (who lives below;
  never shown to the player), `signs[]`. Entries with an unknown or repeated
  type are left out.
- `attack` of an entrance, how its foe fights: `crowd` (what people call them;
  fits after "sees" and "the", never the name), `aim` (`Store`: grabs food and
  runs; `Loner`: whoever is furthest from the others; `Village`: whoever is
  nearest), `goods[]` (Store), `hourFrom`/`hourTo`, `numbers` (times the usual
  count), `hp`, `attack`, `defence`, `damage` (die), `dread`, `courage`,
  `speed` (tiles an hour), `fearsFire`, `astray` (whoever loses their nerve
  follows it).
- `signs[]` of an entrance: `kind`, `texts[]` (one is picked each time), `goods[]` (Theft only: what it
  takes, in this order). Kinds and what the texts must fit:

| Kind | What it does | Texts |
|---|---|---|
| `Theft` | food gone from a stockpile, butchery or grain store | what is left behind, a whole sentence |
| `Noise`, `Smell`, `Chill` | wakes sleepers near a building at night | after "heard", "smelled", "felt" |
| `Herds` | game within 7 tiles of one spot runs from the camp, by day | a whole sentence |
| `Trace` | something left near a building until found | after "finds" |
| `Blight` | trees and bushes die in an area, over some days | a whole sentence |
| `Watched` | someone alone out of doors at dusk feels eyes on them | a whole sentence |
| `Sighting` | the foe stands near the village at dusk and is seen | after "saw"; what it looks like, never its name |

`fights`, the same for all attacks (its `_comment` explains the dice):

- `enabled` (true): false = none by themselves; the developer menu still works.
- `raidsAfter` (6) signs, then about every `quietDays` (30); never while more
  than a fifth of the people starve.
- `perAdultFirst` (0.3), `perAdultLast` (0.5): foes for each adult fit to
  fight, `minFoes` (2) to `maxFoes` (6); from `comeFromTiles` (22); they go
  home after `patienceMinutes` (240).
- `sightDay` (14), `sightNight` (12), `alarmTiles` (20), `callTiles` (35: whoever is
  this near, fit and brave enough comes to help), `shoutLoudness`,
  `fightLoudness`, `stirLoudness`, `stirMinutes`: who notices.
- `blowMinutes` (10), `weapons[]` (`tool`, `damage` die), `bareDamage` (3),
  `haste` (1.3), `unfitBelow` (0.4 of full health).
- `nerveMinutes` (30), `companionTiles` (5), `fireTiles` (5), `safetyLoss`.
- `emissaryPower` (2), `emissaryKilledShare` (0.5), `emissaryKilledDays` (150):
  when the foes send an emissary.
- `downHours` (6), `deathChance` (0.04): of whoever loses all health.
- `levels[]` (1, 3, 7, 14): battle experience for each point of fight bonus. Not
  the level on the character sheet (classes.json).
- `foeLevel`: what each level above the first adds to a foe (`health` as a share);
  `maxLevel` (3) in an entrance's `attack`. All foes come at level 1 so far.
- `stealMinutes`, `lootShare` (0.015 of all food for one thief), `leaveTiles`,
  `bodyHours`, `astrayTiles`.

`foes`, the same for all:

- `enabled` (true): false = no signs at all.
- `firstDay` (150): played days before the first foe stirs (after the first
  winter). Lower it to see signs sooner.
- `quietDaysFirst` (10), `quietDaysLast` (5): days between signs, times 0.6 to
  1.4; from the first to the last over `growSigns` (12) signs.
- `nightFrom` (22), `nightTo` (3): hours of everything but `Herds`.
- `shyTiles` (5): a thief avoids a store with someone awake this near.
- `maxStolenShare` (0.2): never more than this share of the food goes within
  a year. **The user's limit (28 Dec 2026).**
- `theftShareFirst` (0.03), `theftShareLast` (0.1): of all food, one theft.
- `strengthFirst` (0.5), `strengthLast` (0.9): of noises, smells and cold,
  compared with `waking` in individuals.json. `chillTiles` (8): their reach
  for cold; smell uses senses.json `Strange`, noise the species' hearing.
- `herdTiles` (45), `herdFleeTiles` (12), `seenTiles` (25): herds this near
  the camp may be frightened, run so far, and are seen from so near.
- `traceDays` (5): then a trace is gone.
- `blightFrom` (12), `blightTo` (45): tiles from the camp where land may die;
  `blightRadiusFirst` (3), `blightRadiusLast` (6): how large; only where at
  least `blightLeastPlants` (6) live. For `blightDays` (8) each plant there
  dies with `blightDailyDeath` (0.25) a day: about 9 in 10 in the end.
  `blightSeenTiles` (4): seen from so near its edge.
- `duskFrom` (17), `duskTo` (21): hours for `Watched` and `Sighting`.
  `aloneTiles` (6): nobody else awake so near.
- `sightingsAfter` (3): signs before a foe shows itself. `lurkTilesFirst` (10),
  `lurkTilesLast` (5): how far from a building it stands; `sightTiles` (12):
  seen from so far; `lurkMinutes` (240): unseen it goes; `stareMinutes` (180):
  seen it stays; `shyOfPeople` (3): someone so near drives it off;
  `retreatSteps` (15), `retreatStepMinutes` (4): how it walks away.
- `safetyLoss` (10): Safety it costs whoever notices.

Where the entrances stand is saved (since format 9): changing their places
here only affects new games. Foes and signs change in running games too.
