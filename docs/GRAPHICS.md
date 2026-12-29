# Graphics

Goal: an isometric map with 16 variants for each kind of tile (ground,
trees, rocks, walls, …), varied in colour and brightness. Soft transitions
where one kind of ground meets another, chosen from templates. Forests that
look like forests where trees stand dense. Roads up to 3 tiles wide.

All of this is **view only**. The simulation (`TribeGame.Core`) does not
change, except for roads (see below), which are game state.

## Status

| Step | State |
|---|---|
| 1. Isometric projection | **Done** (16 Dec 2026), not yet run in Unity |
| 2. Ground variants and tint | **Done** (16 Dec 2026), placeholder art drawn in code |
| 3. Transitions | **Done** (16 Dec 2026), edge masks drawn in code, not yet run in Unity |
| 4. Objects layer with Y-sorting | **Done** (18 Dec 2026), art drawn in code, not yet run in Unity |
| 5. Forest density and canopy | Planned |
| 6. Roads | **Done, simpler than planned** (20 Dec 2026): one paved kind, no dual-grid edges; not yet run in Unity |
| 7. Walls | Planned |

Where the build differs from the plan below:

- **Sprites are plain quads** (`SpriteMeshType.FullRect`). Unity's default
  tight mesh cut the diamonds' stair-stepped edges and left hairline gaps
  that showed as stripes across the map (fixed 18 Dec).
- **Salts, not the world seed.** The world seed isn't kept in the game or
  the save, so variants hash the position with a fixed salt per kind
  (`GroundLook.SaltGround` + terrain). That is just as stable.
- **A tile's colour can only darken.** Unity clamps a tile's colour at 1, so
  the art is drawn 1 / 0.85 lighter and the average tint is 0.85. Tints
  then range from darker to a little lighter than the art's real colour.
- **Transitions have fixed rules in code** (`GroundTransitions`: priority
  and style per terrain), not config. 4 edge variants per mask. Land over
  water also gets a wet rim and a line of foam on the water side.
- **Objects keep the resource marker's machinery** (`ResourceMarkers`: only
  cells in view are checked, only changes written), now drawing pictures.
  The marker colours on the WorldRenderer Inspector are gone; the art has
  its own colours.
- **Buildings sort by their footprint's front corner.** Simple and right for
  most cases, but someone standing just left or right of a big building's
  front corner can be drawn behind its wall (see OPEN_POINTS).
- **Settings are on the WorldRenderer Inspector** (`groundLook`) for now,
  not in `graphics.json`. Move them there when transitions and roads add
  per-terrain settings.

## 1. Projection

- A Unity `Grid` with cell layout **Isometric**. The terrain sits on flat
  Tilemaps, and objects use Y-sorting.
- **Decided (16 Dec 2026): the camera looks down at 30°.** Tiles are 2:1,
  64×32 px (the placeholders too, since 16 Dec). Tile edges rise at
  26.57°, which gives clean pixel steps (2 across, 1 up). Grid cell size is
  (1, 0.5, 1). True isometric, with tile edges at 30° (√3:1 tiles, jagged
  edge lines), was rejected.
- Everything that turns tile coordinates into a world position goes through
  `IsoView` (Unity) and `IsoMath` (Core, tested): characters, markers,
  buildings, clicks, the camera and its bounds. `WorldRenderer.Awake` makes
  the Grid isometric, so older scenes need no rebuild.
- Sorting: Renderer2D's Transparency Sort Mode is **Custom Axis (0, 1, 0)**.
  Tilemaps draw from the top right (the back of the map) first. Object
  Tilemaps will use **TilemapRenderer Mode = Individual**. Characters and
  objects get their pivot at the foot.

## 2. Layers (top to bottom)

| Order | Layer | Content |
|---|---|---|
| 60 | Fog | as today, isometric |
| 50 | Objects | trees, rocks, walls, buildings, people (Y-sorted together) |
| 40 | Forest canopy | dense forest as a canopy mass (section 5) |
| 30 | Roads | road surface, dual grid (section 6) |
| 20 | Ground transitions | up to 3 overlays per cell (section 4) |
| 10 | Ground base | the lowest ground type in each cell |

Today's sorting orders: ground −3 to 0, flat fields 1, fog 2, and the
objects, buildings and people together at 5 (`WorldRenderer.objectSortingOrder`
= `CharacterVisuals.sortingOrder`), sorted among themselves by how far up the
screen they stand.

## 2b. Standing objects (built)

- **Objects** (`ResourceMarkers`, art in `ObjectArt`, atlas in
  `ObjectSprites`): trees by stage (sapling, young, grown, old, dead, stump;
  16 variants each, 4 of the 16 grown and old ones are firs), berry bushes
  (young, with berries), rocks (3 sizes by what is left; flint bluish, iron
  ore rusty, copper greenish, coal dark), herds, clay, ripe wheat, piles of
  goods, graves, gravestones and bodies (4 variants each). Every picture is
  64 × 96 px with its foot at the tile's centre; trees cast a soft shadow.
- Each kind has its own tilemap in **Individual** mode at the characters'
  sorting order, so objects and people hide each other correctly. The
  variant, a ±12 % brightness, a small offset and a mirror image come from
  a position hash. Plain stone shows on about 6 mountain tiles in 10, so
  slopes look rocky without a wall of boulders.
- **Buildings** (`BuildingArt`, one SpriteRenderer each, sprites shared by
  type and size): houses as timber-framed walls with a hipped roof (thatch on
  huts, a stone chimney on every house and workshop but the grain store),
  stockpiles as a fenced yard with a heap (logs on the wood pile, sacks in
  the others) in 4 fill levels or a bare yard when empty
  (`BuildingLook.FillLevel`: by quarters of the capacity), the camp fire as
  a ring of stones with flames or burnt-out logs when it has no wood, sites
  as corner posts and a half-built frame. Smoke (`ChimneySmoke`: soft puffs
  that rise, drift and fade) rises from the chimney while the home's fire
  warmed it this hour (`BuildingLook.Smokes`). Buildings are checked with
  the objects, twice a second, and their picture changes when their state
  does.
  Fields stay flat on the building tilemap. A building's pivot and sort point
  is its footprint's bottom corner, so people indoors are hidden.
- **People** stand on their feet: the pivot of their picture is the
  foot (`SettlerArt.FootX/FootY`) and they sort by it; the click area sits
  round the figure and is smaller for a child.

## 3. Variants, colour and brightness (built)

- **16 variants per category.** Ground (per terrain type), trees (per
  stage: sapling, young, grown, old, dead, stump), rocks, bushes and walls.
  There is one 4×4 atlas per category and stage, so assets can be added
  without code changes. The ground's placeholder atlases are drawn in code
  by `GroundTiles`.
- **The variant is picked by a hash, not by a random number:**
  `GroundLook.Variant(x, y, salt)`. This stays the same after save and load,
  needs nothing in the save, and never touches the simulation's `IRandom`,
  so determinism is kept.
- **Colour:** `GroundLook.Tint` gives each cell a multiplier, applied with
  the cell's colour (`TileChangeData`, tiles with `TileFlags.None`):
  - Climate: on plant-covered ground (grass, forest floor, swamp, farmland),
    dry and hot tiles turn yellower, wet ones deeper green, and poor soil
    browner. Rock, sand, snow and water ignore the climate.
  - Jitter: a hash gives ±4 % brightness and ±4 % warmth per cell, and a
    low-frequency noise adds patches about 12 tiles across (±10 %). Random
    jitter alone looks like a chessboard; the patches make it read as
    natural ground.
  - Later, a season shift is one extra multiply per season.
- If tints need a wider range, one small shader with an HSV offset in vertex
  colour replaces the multiply and needs no other changes.

## 4. Ground transitions: dual grid with 16 templates (built)

Built as below, with these names: `GroundTransitions` (Core, tested: priority,
style, layers per drawn cell, the edge field), `TransitionTiles` (bakes the
edge pieces from the ground art at start), `GroundComposer` (what each drawn
cell shows, with tints averaged over the corners of each terrain) and four
tilemaps "Ground 0"–"Ground 3" under TerrainTilemap, shifted half a tile
down. TerrainTilemap itself stays empty. A changed tile redraws the 4 drawn
cells around it (`WorldRenderer.RefreshTile`).

The edge is where the corners' values, blended over the cell, cross a
threshold that wobbles by style and variant. The wobble is zero on the
cell's border, so neighbouring cells always meet, whichever variant each
shows (tested).

Classic 47-tile blob sets need a hand-made set for every pair of terrains.
Use a **dual grid** instead:

- The drawn grid is offset by half a tile, so each drawn cell has 4 real
  tiles at its corners. The game logic (pathing, clicks, footprints) keeps
  the real grid unchanged.
- Each terrain has a **priority**: deep water < shallow water < sand <
  swamp < grass < farmland < forest floor < mountain < snow.
- For each drawn cell:
  1. Draw the lowest-priority terrain among its 4 corners as the base.
  2. For each higher terrain present, in rising order, take a 4-bit mask
     (which corners are that terrain or higher) and draw transition template
     #mask, filled with that terrain's texture.
- That needs **16 masks** (0 = nothing, 15 = full) per template set.
- **A template set is an alpha mask style**, and each set has several
  variants per mask:
  - *soft* for grass over sand,
  - *jagged/rocky* for mountains,
  - *wavy with foam* for water,
  - *straight edge* for farmland.
- The config chooses which style each terrain uses (optionally per pair,
  for example grass→sand soft, grass→swamp reedy). The hash picks the
  variant, so neighbouring edges never repeat.
- **Baking:** at load, terrain texture × mask alpha becomes sprites once
  (`TransitionBaker`). For 9 terrains × 16 masks × 4 variants that's 576
  sprites, a few atlases. Nothing is computed per frame.
- Water stays the lowest priority, so shore templates always draw land over
  water, and foam sits on the land side.

## 5. Forests

- **Density map:** for each tile, count standing trees in a 5×5 square,
  weighted by stage (sapling 0.2, young 0.5, grown and old 1, dead 0.7). Keep
  it as a byte array in the view and update it with a running sum, so it
  is cheap.
- **Rendering by density:**
  - Below `sparse` (≈ 6), every tree is its own sprite (variant by hash,
    tinted).
  - Above `dense` (≈ 12), a **canopy layer** takes over. It uses the same
    dual-grid method, with a 16-mask canopy set, so a forest edge has a
    rounded outline. Trees inside dense forest are not drawn one by one;
    only trees along the canopy edge are, so the edge has trunks and depth.
  - Under the canopy, the ground shows as forest floor (darker, needles and
    leaves) through the transition system, even if the tile is "Grass".
- So forests **follow the living trees**, not the tile type. This fixes the
  look of the open point *"Tile types don't follow the trees"*. If the game
  logic should also follow, `PlantSystem` can switch the tile type when
  density stays over or under a threshold for a season.
- **Updates:** `PlantSystem` reports changed tiles (an event or a dirty
  list). The view refreshes only those 5×5 neighbourhoods, once a day.
- With many trees per tile (species later), the canopy colour comes from
  the main species. Autumn and winter later use the season tint.

## 6. Roads (1 to 3 tiles wide)

**As built (20 Dec 2026):** `TileData.road` is a bool (a paved road; the
other kinds below may come later). It is saved as a byte array
(`WorldSnapshot.roads`, part of save format 3). The player plans road with the Zones panel's Road tool, as a
rectangle of any size (drag 1 to 3 tiles wide). Each tile is a 1×1 `Road`
site built through the usual construction pipeline (4 stone, 1 wood, 2 hours,
config `buildings.json`); when done, the site goes and the tile becomes road
(`RoadSystem`). Walking on road is `pathfinding.roadSpeedFactor` (1.3) times
quicker, and the pathfinder costs it that much less. Nothing grows or is
built on road. Drawing: finished road is a tilemap "Roads" on the building
layer's grid with 16 cobble variants (`RoadTiles`, by position hash); a
planned tile is a see-through stone wash on the building tilemap. Edges are
plain diamond edges with a darker kerb; the dual-grid road edges below are
still a plan.

The original plan:

- **Data (Core):** `TileData.road` is a byte: 0 none, 1 trodden path,
  2 dirt road, 3 gravel, 4 paved. Enums only grow. This is new game state,
  so it goes into the tile snapshot with a format bump and an upgrade step
  in `SaveMigrations` (see SAVING.md).
- **Width is not stored.** A road 3 tiles wide is three neighbouring road
  tiles. The dual grid merges them: the centre is full road, and the edges
  use road edge templates (16 masks, soft verges for dirt, kerbs for paved).
  A road 1 tile wide comes out as a band one tile wide, and diagonal roads
  get smooth corners, not stairs.
- **Making roads:**
  - Planner or player: a road brush with width 1, 2 or 3. It is laid along a
    pathfinder line, and the brush is stamped perpendicular to the direction
    of travel.
  - Optional, emergent: a traffic count per tile, decaying over time. Tiles
    walked often become a trodden path, and paths that are never used grow
    over.
- **Effect:** the pathfinder cost goes down by road type. Roads clear small
  plants and block trees from seeding.
- Bridges and fords come later, as objects on the Objects layer.

## 7. Rocks and walls

- **Rocks:** 16 variants, in three size classes. Rocks sit on the Objects
  layer, Y-sorted, and get the same tint and jitter.
- **Walls:** shape comes from a 4-bit mask of connections (N, E, S, W), which
  gives 16 pieces. Each piece has a few visual variants by hash. An
  isometric wall is drawn as an object with height, and its pivot is at the
  foot of the tile it stands on. Gates are their own pieces.

## 8. Performance (400×400 = 160,000 tiles)

- Ground, transitions and roads: Tilemaps in **Chunk** mode, filled in
  batches (`SetTiles(TileChangeData[])` with tile and colour together),
  never one cell at a time. The ground does this today.
- A full rebuild happens only on load (`ContextReplaced`). After that only
  dirty cells change: plant changes, new roads, new buildings.
- Object Tilemaps in Individual mode, with a few thousand trees, are fine.
  If not, draw objects only within the camera bounds plus a margin.

## 9. Configuration

For now `GroundLookSettings` on the WorldRenderer Inspector. Planned:
`Config/graphics.json`, read through `ConfigDatabase` like the other config:

```json
{
  "terrains": [
    { "type": "Sand",  "priority": 2, "transition": "soft" },
    { "type": "Grass", "priority": 4, "transition": "soft" }
  ],
  "transitionStyles": ["soft", "jagged", "wave", "straight", "reedy"],
  "jitter": { "brightness": 0.04, "warmth": 0.04, "patchScale": 0.08, "patchAmount": 0.10 },
  "forest": { "sparse": 6, "dense": 12 },
  "roads": [ { "type": 1, "name": "Path", "style": "soft", "costFactor": 0.8 } ]
}
```

## 10. Order of work

1. ~~Projection: isometric Grid, `IsoView` everywhere, camera, picking.~~
2. ~~Hash-based variants and tinting for ground.~~
3. ~~Dual-grid transitions with placeholder masks generated in code.~~
4. ~~Objects layer with Y-sorting: trees by stage, rocks, buildings, people.~~
5. Forest density map and canopy.
6. ~~Roads: data, brush, rendering, pathfinder cost~~ (simple version; dual-grid road edges and road kinds still open).
7. Walls.

## Fields (20 Dec 2026)

Field tiles have their own pictures (`FieldTiles`): 5 stages (bare, seeds,
sprouts, green, ripe) × 4 variants, 64×32 diamonds with furrows along the
tile's x axis and stalks along the ridges, back rows drawn first. Chosen per
tile by `BuildingLook.FieldStageAt` and a position hash. Previewed outside
Unity; not yet seen in Unity.

