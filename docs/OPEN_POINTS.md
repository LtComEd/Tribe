# Open points

Known issues, unfinished features and design questions, roughly by priority
within each section. Keep this file current: remove items when they are done.

## 1. Not yet verified

- **Unity has not been opened with these changes.** Core and every non-editor
  Unity script were compiled against stand-ins for the Unity API, with both
  the old and new input system. The stand-ins can be more forgiving than the
  real API. `SceneBuilder` (editor) was not compiled.
- **Save/load has not run inside Unity.** It was tested with System.Text.Json
  and DataContract, not with `JsonUtility`. Things to check in the editor:
  - F5/F9 work.
  - Views rebuild after loading.
  - `JsonUtility` handles the nested snapshot classes (`GridPos[]`,
    `Stimulus`, `BrainTask`).
  - Whether a loaded game continues bit for bit. If `JsonUtility` rounds
    floats, positions may differ in the last digit; the game is still fine, but
    a saved game would no longer replay exactly.
- **`dotnet test` has not been run.** The tests were run with mono and
  NUnit 2.6, and with a small reflection runner on .NET 8 with System.Text.Json
  (555 of 555 passed with mono on 20 Dec 2026, including the module tests). The NuGet packages (NUnit 4, test SDK) were never
  restored.
- **The isometric view** (camera at 30°, 2:1 tiles) was compiled against
  stand-ins and previewed outside Unity, not run in Unity. Check:
  - The Grid turns isometric on its own (`WorldRenderer.Awake`), also in a
    scene built before; tiles meet without gaps or seams.
  - Clicks select the right tile (left: tile panel, right: orders), and
    clicking a character still shows its sheet.
  - The camera starts on the settlement, pans, and stops at the map's edge.
  - Markers and characters stand on their tiles (marker pivot 0.2 from the
    bottom); characters are drawn above markers.
  - What we can't get done (29 Dec): the list over "Food and work" on the
    elder's screen, and its "Show" button moves the camera and closes the screen.
  - The emissary's window (30 Dec): checked with `tools/hudcheck.sh` only; see
    `DUNGEON_AND_SPEECH.md`, "To check in Unity".
  - The first fights and the developer menu (29 Dec): see
    `DUNGEON_AND_SPEECH.md`, "To check in Unity".
  - The settlers' pictures (29 Dec): right size beside huts and trees, they
    look the way they walk, clicking them hits (children too), red when
    starving, bluish when exhausted, a carried child sits behind the carrier's
    shoulder, speech bubbles sit just above the head.
  - Dragging with the right button pans the map (also while following a
    character); a right-click without moving still gives an order.
  - The ground tiles are 64×32 px.
  - Standing objects (18 Dec): trees, bushes, rocks and herds stand on their
    tiles and hide people behind them but not in front; people stand on
    their feet and clicking them still hits; buildings show as houses,
    fenced yards and the camp fire; sites as frames. Tilemaps in Individual
    mode sort by the cell's position: check that a tall tree's sorting
    matches its foot, not its middle.
  - Transitions: the 4 "Ground" tilemaps appear under TerrainTilemap, edges
    meet without seams or gaps, foam shows on shores, and a new field
    (farmland) redraws its edges. Start-up bakes about 1,000 edge pieces;
    check it doesn't add a noticeable pause.
  - Graphics → Renderer2D now sorts transparent sprites by Y (custom axis),
    for the objects layer to come.
  - The fog tiles (`TilePalette`) are still square; they aren't drawn today.
- **Homes in a real game:** the home line in the character panel uses a `°`
  sign; check the HUD font shows it.
- **Standing objects and buildings** were run outside Unity on stand-ins and
  previewed, not run in Unity. Known limits:
  - A building sorts by its footprint's front corner: someone standing just
    beside a big building's front corner, outside it, can be drawn behind
    its wall.
  - Stockpiles show 4 fill levels by their total; what the heap looks like
    doesn't follow which goods they hold (all sacks in the food pile, even
    with only meat). Smoke follows home heating only: a hut that bakes but
    isn't heated (summer) doesn't smoke.
  - Objects sharing a tile (a tree and a bush) sort in no fixed order.
  - Building art is cached per type and size; a site doesn't show its
    progress.
- **Sites, trees and the starting zone** (20 Dec 2026): every building
  found tree-free land, no tree outside a site was cut, and nobody strayed
  far from camp. The start site is chosen over the inner half of the map
  (StartSiteFinder); full-year runs on seeds 3, 7 and 11 started on 60–99 %
  plains and nobody died.
- **Young children don't fetch food:** fixed for the case seen (strolls
  drifted far from camp); they still eat only what is at hand or packed.
- **Fields** (fixed 20 Dec 2026): sowing tasks required the Gatherer job, so
  the settlers' Farmer could never take them; and 60 wheat as seed (30 kg,
  48 l) is more than one load, so re-sowing from the harvest never happened.
  Now the Farmer sows, and seed is brought in several trips
  (`BuildingData.seedSown`, save format 6). Full-year runs (seeds 7, 11):
  sown in March, harvested in July, sown in August, harvested in November,
  sown again in March, 3,600–4,500 wheat in store, nobody died.
  Still to watch:
  - The first sowing depends on the fields' 5 wood arriving within March
    (12 played days); it did in both runs. A field missing March waits
    until August.
  - Sowing months are now March, April, August and September (20 Dec 2026),
    with frost on 1 December destroying half of what is still on the fields
    (growing or ripe; `farming.frostMonth`, `frostLoss`). In the test runs
    the farmer sowed early in March and August, harvested by early
    November, and the frost found nothing.
- **A start with no grassland gets no fields:** the start site is now
  searched over the whole inner half of the map (StartSiteFinder, 20 Dec
  2026), so a 400×400 world always had a good one in tests. A small map
  whose middle has no grass at all (seed 5, 80×80) still gets none: no site
  meets the rules (diagnostics warning `start.site`), no Farm Plot fits and
  most settlers starve. Options: search the whole map when the inner half
  fails, or let fields go on other fertile ground.
- **Zone kinds and water** (20 Dec 2026) are tested in Core (24 tests);
  the panel's new tools haven't run in Unity. Known limits:
  - A shore is any passable tile next to water, sea included (no salt water).
  - The bucket's 20 kg isn't counted in the carrier's load; homes are only
    filled by their own tenants.
  - The well comes first; the settlers bring 20 stone (individuals.json
    generation.startingStock), and loose stone lies on about 4 % of land
    tiles, so it no longer holds the plan up.
  - Thirst kills in about a day and a half without any water (HP are small).
  - Fixed: a walk to water whose standing spot lay off the bank ended
    without water and was repeated every hour (people died of thirst and
    exhaustion beside a lake). Water is now reached within 2 tiles, a spot
    that gave none is avoided for a while, and thirsty people look beyond
    `searchRadius` when nothing is nearer.
- **Zones and roads** (20 Dec 2026) are tested in Core (17 tests) and the
  road art and overlay were previewed outside Unity; the Zones panel,
  dragging and overlay haven't run in Unity. Check: the "Zones" button sits
  left of "Stocks" and doesn't cover the date; dragging doesn't also select
  a tile; a right click with a tool in hand gives no order; finished road
  tiles appear and their sites vanish; a torn-down building's sprite goes.
  Known limits:
  - Replacements are planned only when the tribe has the materials; the old
    building works meanwhile. Moving a stockpile drops its whole stock on
    the ground for the haulers.
  - Roads have no dual-grid edges and one kind only; road tiles are built
    in no particular order. The pathfinder searches more widely while any
    road exists (a smaller estimate), which costs some speed on big maps.
  - Only the planner's own buildings follow zones; the settlers' first camp
    fire takes the arrival tile only if allowed.
- **Character prefab:** if an intermediate patch was applied, the prefab may
  show three "Missing script" entries (`CharacterMovement`, `CharacterNeeds`,
  `CharacterLifecycle`). Remove them.

- **The larger text, the Exit button** and scrolling panels (28 Dec 2026)
  haven't run in Unity; checked with `tools/hudcheck.sh` only.
- **Being watched, sightings and the foes' pictures** (29 Dec 2026) haven't run
  in Unity.
- **The first foes' signs, dying land and the elder's screen** (28 Dec 2026)
  haven't run in Unity. Speech works there (the user, 28 Dec).
  What to check and the known limits: `DUNGEON_AND_SPEECH.md`.

## 2. Known issues and balance

- **The short year (150 played days, 19 Dec) is not re-balanced.** Births,
  deaths, pregnancy, crops and spoiling keep their share of the year, and a
  field still feeds 5 people (wheatPerHarvest 1,125). But anything that
  grows per year now grows 2.4× faster per played day while people use it
  per day: cut trees regrow (woodRegrowPerYear), forests spread, saplings
  grow up, and herds and bushes still regrow per day. Winter is 37 played
  days, so a winter needs less firewood and stored food than before. The
  runs and numbers below were all measured with every day played.

- **Winter nights are too cold to sleep through — without a home.** Heated
  huts solve it for their tenants: in 30-day December runs (seeds 7, 11, 21),
  two stocked huts for 8 people cut cold wake-ups from 14–133 to 0. The lit
  camp fire now keeps the 3 tiles around it at 15°C, so before the huts
  stand those sleeping right by it are warm; the rest of the camp is not.
  Not re-measured since.
- **Interruptions are rare.** Urgent hunger or tiredness now interrupt a walk
  and pause the task, but trips are planned to fit the day, so in 30-day runs
  nobody got urgent mid-walk. Long player orders are where it matters.
- **Orders don't reserve their target.** Others may gather from an ordered
  tile; the order is done when the tile is empty. A build order and the site's
  assigned builder work side by side.
- **Only needs interrupt.** A new order or a child to fetch waits for the next
  decision (at most an hour) instead of interrupting the current walk.
- **Found in the last logic review, not changed (by design or minor):**
  - A claimant keeps its board task through a meal (not through sleep: a
    sleeper's claims go back on the board), so a task taken just before
    eating waits for that meal.
  - A board task that needs a job nobody has (game for the butchery with no
    hunter) stays on the board unmatched until someone gets that job.
  - Fetching a child that can't be reached is retried at every decision.
  - A paused task competes again at its base priority, not its score.
  - Homes post a new Restock task each time they run low (new id each time).
- **Free time has little in it yet:** restocking the home, wandering, chatting
  and loitering. Play, rest by the fire and crafts for oneself would fit there.
- **Chatting is the only thing that restores Social.** It is a plain top-up
  (`idle.socialPerChat`); personality, topics and quarrels don't come into it,
  and the person spoken to doesn't stop what they are doing.
- **Winter nights outside are rough.** Before the huts stand, people sleeping in
  the open are woken by the cold every hour or two (hundreds of wake-ups in a
  20-settler winter month). Since tired sleepers (Rest below
  `waking.thermalWakeMinRest`) sleep through the cold, nobody dies of it, but
  cold itself does no harm yet (no hypothermia).
- **Some settlers have 1 HP.** `MaxHP` is `baseHP + CON mod × hpPerConMod`,
  floored at `minHP` 1, so a very low CON makes a settler who dies after a
  single hour at zero hunger or rest.
- **Footprints come from buildings.json:** changing a building's size in
  config makes saved buildings of that type load at the new size from their
  old tile (bottom-left), which may overlap neighbours or water.
- **Standing room is checked when a walk starts.** Someone collapsing or
  standing up where they are can share a tile for a moment; a stockpile's 9
  tiles fill before haulers stand next to it. Nobody waits or queues.
- **Who carries what:** gatherers bring their own loads to a stockpile (or
  drop them where they gather while none takes them); people without a job
  carry the settlers' goods and goods on the ground to the piles and clear
  away spoiled food; carpenters carry
  building materials; tenants stock their homes; the butcher carries his
  meat to the food pile; hunters fill the butchery when it asks.
- **Lean stores before the first harvest.** With berries and meat each held
  to 10 % of the other, the stores sit at about 10 days of food until wheat
  comes in. Nobody starved in the runs (seeds 7 and 11), but a sudden loss
  (a bad hunt, bushes stripped) has little to fall back on.
- **Gathering for the job is still routine work**, not a board task (the
  woodcutter cuts wood, the gatherer gathers); the board only asks for what
  buildings need.
- **Households follow fixed rules** (grandparents move out for children,
  grown couples move out, old parents may move in): nobody chooses a home
  for its size, place or neighbours, families never swap homes, and a widow
  keeps hers. Moves go by blood and partnership only, so in-laws never move
  in.
- **Far from home, people now walk home to eat when nothing nearer feeds
  them.** The 1-hour / 15-minute reach is a preference: when there is no
  packed meal, pile or food on the ground, they go home or to the camp fire
  however far. Without this an elder hauling all day starved beside a full
  home (seed 11, December start).
- **Singles by the fire:** only in free time, and only once the camp fire is
  built; it doesn't matter whether it burns. They don't look for each other
  there, they simply chat with whoever is nearest.
- **Balance: job holders alone feed and heat the tribe.** The quotas (10 %
  woodcutters, 10 % food: gatherer, hunter, gatherer) are tuned so that,
  with average skill and average access, they supply 25 people: in 15-day
  runs of 25 settlers with nobody else gathering (seeds 7 and 21, June and
  December), each woodcutter cut 55–61 wood a day (need about 4 per person in
  winter, 1–2 in summer), each gatherer picked 57–95 berries and the hunter
  brought 15–18 game (60–72 berries' worth once butchered and cooked) — at
  least 150 berries' worth for 25 people. A camp far from grassland (seed
  11: the nearest bushes 40 tiles away) is not enough: gatherers bring 10 a
  day and people starve without idle helpers. Everyone without a job also
  gathers, so a normal camp piles up food (6,000+ berries after 30 days with
  20 settlers) until nearby bushes are stripped.
- **Runs with settler families** (25 settlers as households: 16 adults, 9
  children; 160×160). March start, seed 7, 400 days: 4 huts by day 30, 5
  fields, nobody died, everyone housed (homes 4+4, 4+4, 4+1, 4+0), no births
  in 300 days (expected: about one a year with 4 fertile couples at this
  rate). **December start, seed 11, 150 days: 5 starved in February (two
  elders over 60, children of 9 and 13, one 66-year-old)** — the first winter
  without grain and with 9 children to feed is too lean. Before this round's
  fixes the same seed lost 4 by March and, in between, up to 15 (when
  children stopped gathering). Not yet balanced: the first winter needs
  more food stored or more gatherers among the adults.
- **Found and fixed in those runs:** an elder hauled wood from 45 tiles away
  all day and starved with a full home; people far from home in work time
  didn't go home to eat when nothing else was near; a 3-year-old hauled
  goods; packed meals stayed in the bag on long walks.
- **Children of 3–7 used to gather and haul; now they don't.** 8 and up
  still do (`labour.childWorkAge`). Pre-schoolers sleep where they drop if
  their parents are away: they don't walk home on their own yet.
- **Cooked meat spoils in homes** (60–160 in the December runs) while others
  are hungry: homes stock more meat than the tenants eat in a week.
- **A year with farming, goods on the ground, packed meals and a fed camp
  fire** (25 settlers from March, seed 7, 160×160): the five stockpiles, the
  butchery, 7 huts, 5 fields and 2 grain stores stood within 30 days. One
  farmer sowed in March and August; harvests in June and November filled the
  grain stores. Nobody died; the tribe grew to 33. Spoiled over the year:
  about 23,000 berries, 1,100 wheat, 230 raw meat. June start (seed 21, 200
  days): nobody died. December start far from berries (seed 11, 150 days):
  one adult starved in April. In a December start the camp fire was out 28 of
  the first 192 hours (before it was first fed) and kept 15°C beside it on
  –12°C nights after that.
- **Packed meals:** people eat their fill at home or a pile and take a day's
  food along (for a carried baby too), so a day's work needs no walk back to
  eat. A pack is eaten in one go when hungry; there is no lunch break and
  no choosing food that keeps. Only where they eat do they pack, so someone
  far out with an empty pack still walks back.
- **More walking, more tiredness.** Fetching from piles and
  the ground and carrying goods in add many trips: on a busy day the average Rest falls to
  about 35 by bedtime (walking costs double). Nights put it right, but there
  is little reserve for a disturbed night.
- **Wood piles up on the ground before the wood pile stands:** idle people
  keep cutting while no pile takes it (7,300 wood on 122 tiles after 5 days
  in a December start, seed 11); it takes about a month to carry it all in
  once the pile is built. A cap by the room of the planned piles would help.
- **People eat more berries than bread.** Away from home they eat at the food
  pile, so wheat is mostly baked at home; berries may make up 10 % of all
  food (a full grain store makes that about 3,000), and most of those spoil.
- **Hunting isn't sustainable**: herds don't breed beyond their size or
  return, so hunters empty the map over months.
- **100 settlers not re-run** after the walking and gathering changes (too
  slow here); food was the limit before.
- **Most people still have no job.** The quotas cover 10 % woodcutters and
  10 % food jobs, plus a builder per site; everyone else stays Idle and
  forages or cuts wood in all work hours. Quotas never shrink and nobody
  changes jobs; a carpenter stays one after the sites are done (and gathers).
- **Cold wake-ups away from homes rose** with jobs and stockpiles: 47–310 a
  month in December runs without huts (was 14–133), mostly people sleeping
  right by the camp fire, which stays below `comfortMinC` in winter. Job
  holders finish earlier and sleep more lightly. Two heated huts for 8 people
  still bring it to 0.
- **The camp fire needs feeding:** it burns 1.5 wood an hour; people without a
  job keep it fed in work hours from the nearest wood (40 hours' worth when
  full, so it lasts the night). With nobody idle, or no wood, it goes out
  and gives no warmth. It isn't burning on arrival either: the carpenter
  builds it first (half an hour). Until the huts stand (about a week for 20 people,
  one carpenter), winter nights wake people: 125 cold wake-ups in a December
  run with 20 settlers, all in the first week.
- **One carpenter builds everything**, one site after another. Huts come
  after the stockpiles and the butchery, even in winter.
- **The butchery rarely fills.** Wild game is scarce (5–20 per forest tile,
  regrowing 0.05 a day): even 6 hunters for 20 people never filled the 252
  places in 12 days, so the stop-hunting rule seldom kicks in. It is covered
  by a test.
- **There are no predators yet, and game is a resource.** "Hunting" is harvesting
  `WildGame` from herds that wander the forest (`HerdSystem`); hunters with a
  full butchery or enough meat help with other work. Hunting predators comes
  with predators.
- **Only huts cook.** Nobody cooks on the camp fire yet.
- **Job days come out at about 8–9 hours**, not exactly 9: a trip that
  wouldn't fit in the hours left isn't started, and a haul at the end may run
  a little over.
- **Pairing is slow when people spread out.** In a two-year test run, 2 of 5
  possible couples formed. To speed it up, raise `socialRadius` or
  `affectionPerHourNearby`.
- **Status effects:** `Wounded` after childbirth clears once health is full.
  `Tired`, `Exhausted`, `SeriouslyWounded`, `Sick`, `Diseased`, `Happy` and
  `Inspired` are never set.
- **Needs without a cycle:**
  - Social is only restored by chatting (see above).
  - Safety drops with alarms and recovers `safetyRecover` (2) an hour; it has no effect yet.
  - Fulfillment and Stamina change but have no effect.
- **The event log keeps only the last 2,000 entries** (memory and save size).
  The entries are structured now (category, code, who, where) and Unity
  writes all of them to `Logs/chronicle.log`; statistics or a family tree
  would still need their own records.
- **Found in module test drives** (20 Dec 2026, Fixtures/Modules
  environments): fixed — children were housed apart from their parents
  for good (homes were handed out in joining order; now adults first,
  children follow a housed parent, and wait with a homeless one), and the
  first grave could land across a river where nobody could carry the body
  (graveyard tiles must now be reachable from the camp). Notes, not fixed:
  - Trees spread without limit (see Trees and plants in section 4).
  - Goods gathered by a player's order lie where they were gathered until
    someone hauls them to a pile (none without a stockpile).
- **Found by the monitor, not fixed yet** (full-year runs, 20 Dec 2026):
  - Hauling is only for people without a job: in a small or shrinking tribe
    where everyone has one (seed 5), goods on the ground lie for months
    ("nobody can do it").
  - Long haul trips are reported as `task.ghost`: the board finishes a Haul
    task (its pile emptied) while the carrier is still hours away with the
    load. Probably fine; the 4-hour limit may want to grow.
  - People are starving now and then before breakfast with food in store
    (hunger falls below `isStarving` overnight); now only reported after 3
    waking hours, which is rare.
  - After each step a brain picks its best board task again, so a carrier
    may drop a half-done Supply task for another; with the no-room fix this
    no longer loops, but the switching wastes trips.

## 3. Placeholders and unused members

These were in the original design or are hooks for later. They are kept on
purpose, but nothing uses them yet.

- **`BuildingData`:**
  - `condition` and `ConstructionService.DecayBuildings` (monthly decay is
    empty)
  - `BuildingDefinition.minBuilders`
- **`CharacterSheet`:** `jobPriority`, `SkillCheck`, `IsInDanger`, `IsLonely`.
- **The tool stockpile stays empty.** Tools are goods now (Axe, Hoe, Spear,
  Basket, Knife) and the pile takes them, but nobody makes tools, and tools
  are still handed out with a job rather than taken from the pile or put
  back when a job ends.
- **Personality traits** (Aggression, Ambition, Loyalty, Curiosity, Empathy,
  Caution) are rolled and inherited; Aggression, Loyalty and Caution count
  for the fear rating in fights, and all colour what people say.
- **`BrainState`:** Socialising, Patrolling, Researching, Trading and
  Grieving are reserved.
- **Scents:** `Smoke` and `Predator` are configured, but nothing produces them
  yet (fires and chimneys give no smoke scent; no animals).
- **Fog of war:** `TileData.fogState` and `WorldRenderer.RevealTiles` exist, but
  the simulation never reveals tiles.

## 4. Missing features

**Levels and classes** (31 Dec 2026)
- They change nothing yet, on purpose. To decide: what a level brings (stats,
  abilities), what follows from a class, what moves people to change (much contact with
  a profession, dramatic events), how far an old self fades.
- Only `soldier` and `mage` stand for their tiers in classes.json; the other soldier and
  hero classes aren't chosen. The hours above level 5 are guesses.
- Two measures of fighting exist side by side: battle experience (used) and the
  level (not used in fights). They should become one when soldiers come.
- The new lines on the character sheet haven't run in Unity (`tools/hudcheck.sh` only).

**Healthcare** (noted at the user's wish, 29 Dec 2026)
- For now everyone who is fed, rested and not parched gets back 10 % of full
  health a week (species.json `dailyHealing.sharePerWeek`; before, one point a
  day), so nobody badly hurt is well before about ten weeks. Nobody tends the
  wounded.
- To come: a healer (`JobType.Healer` and `SkillType.Medicine` exist, unused),
  herbs, bed rest, care by the family, wounds that differ or leave a mark.

**Clay far away** (from the user's game, 29 Dec 2026)
- Huts need clay, which lies only along coasts. Up to about 85 tiles on foot it
  is fetched in one long day; beyond `searchRadius` (70 straight) a village
  gets no hut. In 30 generated maps the nearest was 15 to 40 tiles off, in the
  user's game 50. The start site doesn't look for clay.

**Food chain**
- No kitchen yet: meals are cooked and baked in huts only (raw meat, wheat).
  A kitchen building to prepare meals is planned.
- Only berries, cooked meat and bread are eaten (at home or wherever they lie).
  Foragers eat wild game and fish raw where they find them.
- Every tribe starts with a farmer (`labour.settlerJobs`); beyond that, a
  gatherer farms only if above the
  average in foraging and intelligence, and the 10 % food quota gives 25
  settlers two gatherers. With no such gatherer there is no farming.
- Wheat is only grown, not traded; one crop (no rotation, no fallow years,
  no soil exhaustion, no weather).
- Seed: a field needs 60 seed; after the first harvest farmers sow wheat from
  the grain store. Wild grain regrows slowly and is never shown on the map.
- Fields are never given up or moved, and nobody weeds, waters or guards
  them.

**Work and the economy**
- Goods no stockpile takes (stone, sand, ore) stay on the ground or by the
  camp fire for ever. Piles on the ground have no size, and nothing stops
  people walking over them.
- Carrying goods in from the ground and the camp fire is the only hauling
  into piles: nobody moves goods from a full pile to a new one, or evens out
  two piles.
- Goods carried by someone who dies are lost.
- The building plan is fixed: camp fire, stockpiles, butchery, huts, then
  fields and grain stores. No second food or wood pile, no workshops beyond
  the butchery. Buildings are torn down only when a zone forbids them. There is no build menu yet.
- Firewood is burned in homes and the camp fire; no other fires (smokehouse,
  kiln, forge) yet. A fire only warms; nobody cooks on the camp fire.
- Stored food isn't shared between homes.

**People**
- Children under 2 are carried by a parent; from 3 to 7 they only eat,
  sleep, stroll and chat; from 8 (`labour.childWorkAge`) they gather and
  haul like adults without a job (with smaller carry limits). There's no
  play, child care beyond carrying and nursing, or learning from parents.
- Nursing feeds a carried child from the home's stock even when the carrier
  is far from home.
- A carried child weighs on the carrier but takes no room (litres). Nobody
  carries anything for someone else, and there are no carts or pack animals.
- Pregnancy doesn't slow anyone down.
- Social behaviour is only chatting: no sharing knowledge or conflict.
  Affection grows from being close and from chats.
- Partnerships are always between a man and a woman, because they drive
  reproduction. Orientation isn't modelled.
- **Burials are simple.** A body weighs nothing to its bearer and is not drawn
  as a person (only a dark bar on the map). Nobody stops working out of
  grief beyond the funeral hour and the partner's mourning period. The
  graveyard has no fence; without a graveyard zone it grows outward from the
  first grave, which is always on land the tribe can walk to.
  Bodies far away (someone died on a hunt) are fetched however far.
  Gravestones wait while there is no stone and no carpenter can reach any.

**Trees and plants**
- Trees have no species yet; all grow alike. Bushes have no seasons (they
  regrow in winter too) and die only of a blight (a foe's sign).
- **Dying land shrinks the woods:** in the test years up to 17 % of the living
  trees within 45 tiles of the camp died in a year (seed 11, bog ghouls).
  Nothing stops it yet; watch it over many years, or limit it.
- Bushes and trees spread without limit: left alone, bushes fill grassland in
  about a century and forests grow into it. In 40-year runs without people
  bushes went from 392 to about 1,700 and trees from about 1,460 to 2,800;
  in a module test drive (PlantEnv, 40×40 meadow) 60 trees became 312 in 60
  years (`offspringChancePerYear` 0.06, few deaths). A limit by crowding
  (fewer seedlings where trees stand close) would hold it.
- Tile types don't follow the trees: a forest tile without trees is still
  "Forest" ground, and grassland that trees spread into stays "Grass".
- Herds don't breed beyond their starting size, flee or split, and new herds
  never appear: hunting slowly empties the map.

**World and danger**
- No predators, disease or weather events. Only weak foes attack
  (`DUNGEON_AND_SPEECH.md`, "The first fights"): no guards, armour, iron
  weapons or stronger foes yet; no orders in a fight; nobody carries the wounded home. After the
  emissary's question nothing follows yet: occupation and revolt aren't built. Game herds flee from those but don't breed
  or fight.
- The danger perception designed in March (`DangerMap`: per-creature danger
  memory, hearsay, caution) and pathfinding weighted by danger and skills
  (climbing, swimming, bravery) are not integrated. Diagonal movement exists
  in the pathfinder but is switched off.

**AI**
- Needs and routine have fixed priorities; only board tasks are scored by
  distance and skill. Scoring needs by urgency (hungrier → higher) is the next
  step of utility AI.
- No flee task yet: there are no dangers. When predators come, a Flee need
  with a high priority and its own interruption rule fits in directly.

**HUD**
- Left-clicking a tile without a creature shows the tile panel (terrain,
  air temperature, fertility, each resource with amount and regrowth, any
  building with progress, tenants and stock). Not checked in Unity yet.
- It doesn't show partner, children, relationships, outdoor temperature or the
  last wake cause. The current task and the home (indoor °C, food, wood) are
  shown.

**Saving**
- No save/load menu yet: only F5/F9 and the `SaveGameManager` API (list,
  save, load and delete slots). No autosave.
- Saving runs on the main thread, about 0.7 s for a full map. To avoid the
  pause, capture on the main thread (about 0.1 s), then turn it into JSON,
  encrypt and write it on a worker thread.
- Saves are about 4.4 MB. Storing the world seed and only changed tiles would
  make them much smaller, but Unity's and the tests' noise differ, so the
  world would have to be generated by the same code on load.
- `SaveGame.CurrentFormatVersion` is 9 (`SaveMigrations.OldestLoadable` 3,
  the baseline of 20 Dec 2026); older saves don't load. Every change to the saved data bumps it and adds an
  upgrade step in `SaveMigrations` (see SAVING.md, "Changing the format").
- The renderer assumes a 400×400 world (`WorldMap.WIDTH`). A save of another
  size loads with a warning but would draw wrongly.
- The encryption key is built into the game. It's protection against casual
  editing only.

## 5. Technical debt and performance

- **`GameCalendar.PlayedDaysPerYear` is static** and set by every
  `SimulationContext` from its config, as are the static helpers that use it
  (`CalendarDaysToPlayed`, `PlantRules.DaysPerYear`). Two simulations with
  different year lengths in one process would disturb each other (tests all
  use the same config, so none do yet). Making it the calendar's own value
  means passing the calendar to those helpers.
- **The planner's reach** is a flood fill of the whole map from the camp,
  once per planning hour (160,000 tiles on 400×400): cheap enough now, but
  it could be kept and updated only when the terrain or zones change.
- **The big Unity classes** — `WorldRenderer` (about 700 lines),
  `OnScreenUI` (680) and `ZoneTool` (660) — each mix several jobs (terrain,
  objects, buildings, fields; HUD panels; zone tools and overlay). They were
  never compiled in Unity, so they were left whole until they have been;
  `HousingSystem` was split (households in `HousingSystem.Households.cs`).
- **Two "adults" lists:** `FarmSystem.Adults` counts everyone past childhood
  (teenagers too, for the farmer's "above average"), `LabourSystem.Adults`
  only those of `adultAge`. On purpose, but easy to confuse.

- **Allocation per call:** `WorldGrid.GetTilesInRadius` and
  `FindNearestResource` build lists every call and scan (2r+1)² tiles
  (101×101 for gathering), for every character decision.
- **Pathfinder:** allocates its dictionary, set and heap per search. The budget
  of 4000 iterations can fail long routes on a 400×400 map.
- **`FamilySystem.OnHour`** compares every pair of members every hour. That's
  fine for dozens of people but not for hundreds; use a spatial grid.
- **`TemperatureModel`:**
  - `FindComfortableSpot` scans radius² tiles × buildings.
  - `BuildingWarmthC` loops over all buildings per call.
- **Unity MonoBehaviours** still find each other through `Instance` singletons.
  That's acceptable for a thin layer, but it could use the same
  composition-root approach.
- **`TestJsonSerializer`** falls back to `DataContractJsonSerializer` on mono,
  which requires every field to be present in config JSON. Prefer
  `UnityJsonSerializer` when running tests inside Unity.
- **Goods queries walk all buildings and ground piles:** `Goods.Amount`, `NearestWith` and
  `Promised` look at every building each call (eating, restocking, planning,
  the stockpile room check). Fine for dozens of buildings.
- **Food counts on every gathering decision:** `FoodSupply` adds up the
  settlers' goods, the ground,
  every building and every load each time someone asks whether berries or
  game are wanted. Cheap for dozens of buildings; cache it per tick for
  hundreds.
- **`BuildingTasks.Refresh`** searches the board for each building's tasks
  every hour (buildings × tasks); an index by building would scale better.
- **`SpoilageSystem`** walks items × (buildings + people) once a day.
- **Ticks per frame:** at 20× speed with 1 s per game hour, a frame runs about
  20 ticks. Every character's `Update` runs every tick. That's fine for dozens
  of people; for hundreds, skip brains that have nothing pending.

## 6. Suggested next steps

Done since the last review (20 Dec 2026): zones (building, gathering,
access layers), roads, wells and water, the start site over the inner half
of the map, the frost and four sowing months, field pictures, the
structured chronicle and the diagnostics log with the simulation monitor,
module environments for testing one module at a time (`DriveOnly`), and the
refactor of shared helpers (`WalkableArea`, `SummedTable`,
`TileData.IsWater`). Before that: the fixed-step clock (the speed bug), tasks instead
of callbacks, save and load, homes with food and firewood stocks and heating,
stockpiles with hauling and capacities, job quotas with tools and 9-hour
days, a building plan built by the carpenter, the butcher and home cooking,
footprints and standing room, living trees, bushes and herds, the stock
graph, interruptions for urgent needs, food spoiling batch by batch with
cleaning, wheat farming and baking, gathering limits by food share, and
goods that lie where they are (the settlers' goods by the camp fire, piles
on the ground, each stockpile's own stock) with people walking to them;
settler families and households, birthdays, lifespans, burials with
gravestones and funerals, and the isometric view with 16 ground variants
per terrain and a climate tint (next graphics steps: GRAPHICS.md).

1. Open in Unity, try F5/F9 at different speeds, fix anything the stand-ins
   missed, and run `dotnet test`.
2. **Events as data:** done in part (20 Dec 2026): log entries are
   structured (category, code, who, where) and saved as such, the HUD filters
   by category, and the full chronicle goes to a file. Still text-based: the
   entry's text is written where it happens; statistics and family trees
   would read the codes.
3. **Population registry and spatial index** before animals arrive, so senses,
   bonding and AI don't scan everyone or large squares of tiles.
4. Namespaces (`TribeGame.Core.*`) and a GitHub Action that runs
   `dotnet test` on every push (the module tests make a quick first stage).
5. Gameplay: smarter building plans (huts first in winter, more builders),
   a cap on gathering before the piles stand, a kitchen, a spoil limit for berries,
   predators.
6. Utility AI and integrating the danger map.
