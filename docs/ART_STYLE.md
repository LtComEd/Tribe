# Art style and graphics decisions

The binding style guide for everything drawn in Tribe. It works alongside
`docs/GRAPHICS.md`, which holds the technical plan, its status and the order
of work. Anything new that is drawn follows this doc, so the map stays
consistent whoever adds to it. Written 25 Dec 2026 against commit 8a74277.

**Reference picture:** `Tribe-reference-scene.png` in the project's files,
if the user has uploaded it: `tools/preview.sh scene 36 … 7 190 215` (seed 7:
mountain, meadow, forest, sand and a lake, the camp, a road, zones, people of
every age). It shows the style faster than this text.

**Status:** all art is still placeholder art **drawn in code** (pixel by
pixel, in C#). It has been looked at only in previews rendered outside
Unity (see `docs/DEV_SETUP.md`, "Previews"). Nobody has seen it in Unity
yet. Real art can replace it later, as long as it keeps the sizes, pivots
and variant counts below.

## 1. The look in one paragraph

Warm, readable, slightly painterly **pixel art** at 64 px per tile, seen from
a **2:1 isometric** camera. Shapes are simple and rounded, colours are
natural and mid-saturated (no neon, no pure black, no pure white). Light
comes from the **upper left**. There are no outlines: forms read through
light and shade and a soft drop shadow. Ground carries subtle colour
variation and soft, organic borders between terrains. Every object exists
in several variants so that nothing repeats in a visible pattern. Overlays
for player information (zones, plans, sites) are flat, see-through colour
washes on top of the world, never part of the world art.

## 2. Fixed decisions (don't change without the user)

| Decision | Value | Why / since |
|---|---|---|
| Projection | 2:1 isometric ("30° camera"), tile edges rise 2 px across per 1 px up (26.57°) | clean pixel steps; true 30° isometric rejected (16 Dec) |
| Tile size | **64 × 32 px** diamond | 1 world unit across |
| Pixels per unit | **64** | all sprites |
| Unity grid | `Grid` cell layout Isometric, cell size (1, 0.5, 1) | set in `WorldRenderer.Awake` |
| Filtering | `FilterMode.Point`, `TextureWrapMode.Clamp`, no mipmaps | crisp pixels |
| Sprite mesh | `SpriteMeshType.FullRect` (plain quads) | the tight mesh left hairline gaps (18 Dec) |
| Sorting | Renderer2D Transparency Sort Mode **Custom Axis (0, 1, 0)**; objects on Individual-mode tilemaps | whatever stands lower on screen is drawn in front |
| Object picture | **64 × 96 px**, foot at **(32, 12)** = tile centre | `ObjectArt.Width/Height/FootX/FootY` |
| Landmark picture | **128 × 128 px**, foot at **(64, 24)** = the centre of its home tile; about two tiles wide | for one-off big things that aren't buildings (dungeon entrances, 25 Dec); one SpriteRenderer each, like buildings |
| Building picture | sized from the footprint (32 px per half tile), pivot at the footprint's front corner | `BuildingArt` |
| Variants | **16** per ground type, tree stage, bush and rock size; **4** for herds, clay, wheat, piles, graves, gravestones, bodies, field stages, edge pieces | |
| Variant choice | **a hash of the tile position + a fixed salt per kind**, never the simulation's random generator | same after save and load, and the drawing can't change the game |
| Light | from the upper left: left faces lit, right faces shaded; shadows fall to the lower right (+3 to +4 px) | |
| Coordinates | everything goes through `IsoMath` (Core, tested) and `IsoView` (Unity) | never hand-write the projection |
| Logic grid | the drawing never changes the game grid; the dual grid is for drawing only | |

## 3. Palette

The colours as they are in code today, as RGB in the 0–1 range. Take new
colours from this family, or derive them by shading these.

**Ground** (`GroundTiles.BaseColour`). The art is drawn 1 / 0.85 lighter,
because a tile's tint can only darken. The values below are the final
average colours.

| Terrain | RGB | Detail drawn on it |
|---|---|---|
| Deep water | 0.12, 0.22, 0.48 | short wave crests, speckle |
| Shallow water | 0.28, 0.48, 0.76 | short wave crests, speckle; foam where land meets it |
| Sand | 0.86, 0.80, 0.58 | speckle |
| Desert | 0.90, 0.75, 0.45 | speckle, wind ripples |
| Grass | 0.40, 0.64, 0.28 | tufts and speckle |
| Forest floor | 0.24, 0.42, 0.18 | darker tufts of needles and leaves |
| Swamp | 0.32, 0.40, 0.24 | puddles (0.26, 0.34, 0.38), reeds |
| Farmland | 0.52, 0.37, 0.20 | furrows |
| Mountain | 0.54, 0.51, 0.47 | blotches, cracks, speckle |
| Snow | 0.92, 0.94, 0.98 | faint blue speckle |

**Materials**

| Material | RGB | Used for |
|---|---|---|
| Bark | 0.40, 0.27, 0.16 | trunks |
| Dead bark | 0.52, 0.47, 0.42 | dead trees |
| Leaves, young | 0.26, 0.50, 0.18 · 0.32, 0.54, 0.16 · 0.22, 0.46, 0.22 · 0.36, 0.52, 0.20 | broadleaf crowns, picked by variant |
| Leaves, old | 0.24, 0.36, 0.14 · 0.30, 0.36, 0.12 · 0.20, 0.32, 0.16 | darker, more olive |
| Needles | about 0.14–0.18, 0.34–0.40, 0.20 | firs (4 of the 16 grown and old variants) |
| Timber | 0.52, 0.36, 0.22 | house frames |
| Daub | 0.80, 0.70, 0.52 | house walls |
| Stone wall | 0.60, 0.58, 0.55 | forge, watch tower |
| Thatch | 0.78, 0.64, 0.34 | roofs of huts |
| Roof wood | 0.55, 0.38, 0.22 | well roof |
| Chimney stone | 0.50, 0.44, 0.40 | chimneys, in courses |
| Fire stones | 0.55, 0.53, 0.50 | camp fire ring |
| Flame | gradient 1.00, 0.92, 0.45 → 0.95, 0.35, 0.08 | fire |
| Openings | 0.18–0.22, 0.14–0.15, 0.10–0.12 | doors, windows (never pure black) |
| Cobble | stone 0.66, 0.63, 0.58, joints 0.34, 0.32, 0.29, kerb 0.45, 0.36, 0.25 | roads |
| Field trough / ridge | 0.31, 0.21, 0.13 / 0.50, 0.35, 0.21 | furrows |
| Wheat | sprouts 0.42, 0.70, 0.24; green 0.30, 0.55, 0.18; ripe 0.74, 0.58, 0.22 → 0.90, 0.76, 0.34 | field stages |
| Rock tints | flint bluish, iron ore rusty (1.00, 0.78, 0.64 multiplier), copper greenish, coal dark | rocks by resource |
| Marble | 0.80, 0.74, 0.60 | ruins, temple (dungeon entrances; accepted 25 Dec, the user may still veto) |
| Moss | 0.36, 0.48, 0.22 | on old stone |
| Cold light | 0.34, 0.30, 0.46 | the ancient gate's glow; the only cool light in the game, keep it rare |

**Building colours** (`WorldRenderer.GetBuildingColor`): a key colour for
each type. It tints the yard floor and the stockpile heap, and shows a
planned site.

| Type | RGB |
|---|---|
| Camp fire | 1.00, 0.45, 0.10 |
| Hut | 0.72, 0.55, 0.38 |
| Grain store | 0.90, 0.80, 0.20 |
| Farm plot | 0.50, 0.35, 0.18 |
| Forge | 0.40, 0.35, 0.30 |
| Food stockpile | 0.75, 0.30, 0.45 |
| Woodpile | 0.50, 0.32, 0.15 |
| Butchery | 0.60, 0.15, 0.15 |
| Material stockpile | 0.80, 0.55, 0.40 |
| Tool stockpile | 0.55, 0.55, 0.65 |
| Road (planned) | 0.62, 0.60, 0.56 |

**Overlays** (`ZoneTool`): flat washes at 22–55 % alpha. Each diamond has
a rim that is more opaque on the left and right corners, so neighbouring
zone tiles read as one area with a visible border.

| Zone | RGBA |
|---|---|
| Housing | 0.98, 0.76, 0.30, 0.30 |
| Storage | 0.40, 0.62, 0.98, 0.30 |
| Workshop | 0.78, 0.45, 0.92, 0.30 |
| Field | 0.50, 0.88, 0.30, 0.30 |
| Anything | 1, 1, 1, 0.22 |
| Other | 0.65, 0.65, 0.65, 0.30 |
| Gather | 0.30, 0.80, 0.55, 0.30 |
| Hunt | 0.70, 0.45, 0.20, 0.32 |
| Fish | 0.20, 0.75, 0.90, 0.32 |
| Graveyard | 0.35, 0.30, 0.45, 0.40 |
| Forbid | 0.95, 0.15, 0.10, 0.32 |
| No entry | 0.10, 0.05, 0.05, 0.45 |
| No children | 1.00, 0.55, 0.75, 0.32 |
| Road plan | 0.62, 0.60, 0.56, 0.55 |
| Erase / reduce preview | white 0.40 / orange 1, 0.55, 0.2, 0.45 |

A site still under construction is drawn at 75 % alpha. A building marked
for demolition is tinted 1.00, 0.62, 0.55. A planned road tile is a
see-through stone wash.

**People:** `SettlerArt.cs`, 40 × 64 px, foot at (20, 6), looking **right**
(mirrored when walking left). 32 pictures: man and woman × small child
(under 13), teenager (under 18), adult (under 56), old × 4 variants. Figures
are 25, 38, 44 and 40 px tall. A variant is one person's look for life: hair, skin
and clothes colour stay, the hair turns grey.

| Variant | Hair | Clothes |
|---|---|---|
| 0 | brown 0.36, 0.23, 0.13 | moss green 0.42, 0.49, 0.26 |
| 1 | fair 0.82, 0.66, 0.36 | blue 0.34, 0.44, 0.60 |
| 2 | red 0.68, 0.32, 0.14 | rust 0.66, 0.33, 0.21 |
| 3 | black 0.17, 0.14, 0.14 | undyed wool 0.68, 0.60, 0.47 |

Hunger and exhaustion are a tint over the picture: starving 1, 0.50, 0.45,
exhausted 0.62, 0.66, 1. A carried little one is drawn without a shadow
behind the carrier's shoulder. See them with
`tools/preview.sh program SettlerPic tools/SettlerPic.cs out.ppm`.

**UI:** dark panels (0.05, 0.05, 0.08 at 85 %), titles in warm
yellow-white (1, 0.9, 0.6), bold 18 px (12 × `Hud.Scale`), using IMGUI; all
panels take their look from `UI/Hud.cs`. There is no
UI art yet.

## 4. Colour variation: tints and jitter

`GroundLook.Tint` gives each ground cell a multiplier; `GroundLookSettings`
holds the values, which can be edited on the WorldRenderer Inspector.

- Brightness ±4 % and warmth ±4 % per cell (hash), plus low-frequency
  patches about 12 tiles across, ±10 %. Jitter alone looks like a
  chessboard; the patches make it read as natural ground.
- Climate, on plant-covered ground only (grass, forest floor, swamp,
  farmland): dry or hot ground turns yellower, wet ground deeper green
  (amount 0.6), and poor soil browner (0.35). Rock, sand, snow and water
  ignore the climate.
- Average tint 0.85. The art is drawn 1 / 0.85 lighter, so a tint can also
  brighten a little.
- Objects: ±12 % brightness, a small offset, and a mirror image, all by
  hash. On mountains, plain stone shows on about 6 tiles in 10.
- Seasons later: one extra multiply per season. If tints ever need a wider
  range, a small HSV shader replaces the multiply.

## 5. Terrain borders (dual grid)

- The drawn grid is offset half a tile, so each drawn cell has 4 real tiles
  at its corners.
- The higher-priority terrain draws over the lower: deep water 0 < shallow 1
  < sand 2 < desert 3 < swamp 4 < grass 5 < farmland 6 < forest floor 7 <
  mountain 8 < snow 9.
- The border style comes from the upper terrain: water **Wave** (with a wet
  rim and foam), farmland **Straight**, mountain **Jagged**, swamp **Reedy**,
  everything else **Soft**. Deep water has none.
- There are 4 edge variants per mask, chosen by hash. On a cell's border
  the wobble is zero, so pieces always meet (this is tested). The pieces are
  baked once at start (`TransitionTiles`, about 1,000 pieces).
- Rule: never place hard square edges between natural terrains. Only
  man-made ground (fields, roads) may be straight.

## 6. How things are drawn (the house rules for art)

- **Shading:** forms get a light-to-dark ramp across them (about ×1.1 on
  the lit side to ×0.75 on the shaded side). Box shapes have a lit left
  face and a shaded right face (about ×1.08 and ×0.78). Edges facing away
  from the light are darker.
- **Shadows:** a soft ellipse of dark, see-through colour under trees,
  shifted 3–4 px to the right. Small objects need none.
- **No outlines, no pure black or white.** The darkest colours are about
  0.10–0.20 (openings, the flue); the lightest is snow, about 0.95.
- **Texture by small marks:** tufts, cracks, courses of stone, furrows, wave crests and
  speckles at 4–25 % strength. Never noise that flickers between variants.
- **Variation inside a kind:** size ±10–20 %, a few base colours picked by
  variant, a random seed per kind and variant
  (`kind * 7907 + variant * 3571 + 101`). Every picture of a variant is the
  same on every run.
- **Readability first:** a resource must be told apart at normal zoom by
  its silhouette and colour family. Flint, iron, copper and coal rocks
  differ in tint; grown and old trees differ in size and leaf colour; dead
  trees are grey and bare.
- **State shown in the picture, not by icons:** stockpiles show a heap in 4
  fill levels (by quarters of capacity) or a bare yard; the camp fire has
  flames or burnt-out logs; chimneys smoke while the home was heated this
  hour; sites show corner posts and a half-built frame; fields have 5
  stages (bare, seeds, sprouts, green, ripe).
- **Buildings:** timber-framed daub walls; a hipped roof (thatch on huts); a
  stone chimney on every house and workshop but the grain store;
  stockpiles are a fenced yard; the well has a stone ring with dark water, a
  light rim, and a wooden roof. The pivot and sort point is the footprint's
  bottom (front) corner.
- **Fields:** furrows run along the tile's x axis, with stalks on the
  ridges, and back rows are drawn first.
- **Roads:** cobbles in 16 variants with a darker kerb on the diamond
  edges. Dual-grid road edges are still a plan.
- **Animation:** only chimney smoke so far (puffs that rise, drift and
  fade). Keep animation subtle and slow; nothing blinks.

## 7. Layers and sorting orders (today)

| Order | What |
|---|---|
| −3 … 0 | ground: 4 dual-grid tilemaps "Ground 0"–"Ground 3", ending at the TerrainTilemap's order (the TerrainTilemap itself stays empty) |
| building tilemap's order (1 in the scene) | flat fields and site washes on the building tilemap; the "Roads" tilemap takes the same order |
| that + 1 | zone overlays (ZoneTool): over fields and roads, under people and trees |
| 2 | fog (not drawn today) |
| 5 | objects, buildings and people together, sorted by how high on screen their foot stands (`WorldRenderer.objectSortingOrder` = `CharacterVisuals.sortingOrder`) |

Known sorting limits are listed in `docs/OPEN_POINTS.md`: someone just
beside a big building's front corner can be drawn behind it, and two
objects on one tile sort in no fixed order.

## 8. Adding new art: checklist

1. Put it in `Assets/Scripts/World/` as a static painter (like `ObjectArt`
   or `BuildingArt`). A painter takes kind, variant and state and returns
   `Color32[]`, drawn row by row from the bottom left. Keep it free of game
   state so the preview tool can run it. Draw on `ObjectArt.Canvas`
   (public): it has blobs, lines, trunks, boulders, cylinders and shadows
   with the house shading already in them.
2. Use the sizes and pivots in section 2: 64 × 32 for flat tiles, 64 × 96 with
   the foot at (32, 12) for standing objects, 128 × 128 with the foot at
   (64, 24) for landmarks. Buildings are sized from their footprint (32 px
   per half tile). Anything that must keep people or buildings off its tiles
   needs that in Core (a footprint or reserved tiles), not only a big
   picture (`docs/RECIPES.md` §5).
3. Make 16 variants (or 4 for rare things). Choose the variant with
   `GroundLook.Variant(x, y, salt)` and a **new salt constant** for the
   kind. Never use `IRandom` or `UnityEngine.Random`.
4. Take colours from section 3, light from the upper left, no outlines.
5. Pack the art into an atlas (one texture per family, like
   `ObjectSprites`) and set Point filtering and FullRect.
6. Preview it outside Unity: `EXTRA_ART=<your file> tools/preview.sh program
   <Main> <program.cs> …` (a small program like `tools/FieldPic.cs`), then
   add it to `tools/Scene2.cs` and look at it next to the existing art
   before delivering (`docs/DEV_SETUP.md` §7).
7. Update `docs/GRAPHICS.md` (status table) and this doc (palette, rules).
   In `docs/OPEN_POINTS.md`, record that it has not yet been checked in
   Unity.

## 9. Open visual work (in the order planned)

- Forest density map and canopy (GRAPHICS §5): forests follow the living
  trees, not the tile type.
- Walls with 16 connection pieces (§7).
- People: walking steps, work poses, tools and loads in hand; children who
  take after their parents (today the look comes from the id alone).
- Dual-grid road edges and road kinds (path, dirt, gravel, paved).
- Season tints; the fog tiles are still square.
- Foes: `FoeArt.cs` holds first pictures, one per kind, of our own design
  (`tools/FoePic.cs` renders them).
- Dungeon entrances: `EntranceArt.cs` holds first pictures (see
  `docs/DUNGEON_AND_SPEECH.md`). Check them against this guide.
- Moving the settings from the Inspector to `Config/graphics.json`.
