# Development setup: getting the code, compiling, testing, simulating, delivering

How Claude works on Tribe, so any chat can continue the same way. Updated
26 Dec 2026: the repo is on GitHub and chats work in it with git. Current
state (what is merged, what waits for the user): `claude/STATUS.md` in the
claude.ai project. Which files to read for a task and step-by-step recipes:
`docs/RECIPES.md`.

## 1. Where the code lives

| Place | What |
|---|---|
| **GitHub `LtComEd/Tribe`** (public), branch `main` | **the shared repo.** Every chat clones it and delivers by pushing. |
| The user's PC, `E:\Unity\repos\Tribe` | his working copy with Unity. He pulls what chats push, tests in Unity, and pushes his own changes (scenes, settings). |
| The claude.ai project "Game" | the shared notebook: PROJECT_GUIDE, STATUS, DIRECTION, HANDOVER, the concept docs. No code. |
| The chat's sandbox | `/home/claude/tribe`, a clone; every chat starts empty |

**One chat works at a time** (the user's decision, `claude/DIRECTION.md`),
with a handover as in `claude/HANDOVER.md`.

## 2. A fresh sandbox, step by step

1. **Install git** if it is missing: `apt-get update && apt-get install -y git`.

2. **Get push access and clone.** Call the `add_repo` tool with owner
   `LtComEd`, repo `Tribe`, access `push`, and run the clone command it
   returns (into `/home/claude/tribe`, with a long timeout). Then
   `register_repo_root`. If push access is refused, a plain read-only clone
   still works:
   `GIT_LFS_SKIP_SMUDGE=1 git clone https://github.com/LtComEd/Tribe /home/claude/tribe`.
   Deliver as a zip then (§8).

3. **Name yourself in git:**
   `git -C /home/claude/tribe config user.name "Claude" && git -C /home/claude/tribe config user.email "noreply@anthropic.com"`

4. **Install, build and test, in one command:**
   `cd /home/claude/tribe && tools/setup.sh` (give it 10 minutes; usually 1-2).
   It installs what is missing (mono 6.8 with `mcs`, NUnit 2.6.4), then runs
   the whole suite. Expect the count in STATUS and `Errors: 0, Failures: 0`.
   If it differs, stop and tell the user before changing anything.
   `tools/setup.sh --art` also installs OpenCV for the art previews (§7).
   Later test runs only need `tools/runtests.sh`.

   By hand, if the script can't be used:
   `apt-get install -y mono-mcs mono-devel nunit-console libnunit-framework2.6.3-cil git`,
   then `pip install --break-system-packages opencv-python-headless` for the
   previews, then `tools/runtests.sh`.

The tools are in the repo (`tools/`, outside `Assets/`, so Unity ignores
them). The test `.csproj` is git-ignored and `dotnet test` needs NuGet,
which the sandbox can't reach, so always use mono here.

## 3. Two layers and what can be checked where

| Layer | Path | UnityEngine? | Checked in the sandbox by |
|---|---|---|---|
| Core (the simulation) | `Assets/Scripts/Core/**` | **never** | full compile + NUnit |
| Unity scripts | `Assets/Scripts/{World,UI,Systems,Tribe,Characters,AI,Editor}`, `GameBootstrap.cs` | yes | `mcs --parse` (syntax only); the art painters also compile against `tools/UnityFake.cs` (`preview.sh`) |
| Tests | `Tests/TribeGame.Core.Tests/**` | no | compiled with Core |

```bash
cd /home/claude/tribe && mcs --parse $(find Assets/Scripts -name "*.cs" -not -path "*/Core/*")   # silent = OK
```

Unity can't run here. Anything only Unity shows (scene wiring, Inspector
values, real sorting, IMGUI layout) is **"not yet run in Unity"**. Say so when
delivering, add it to `docs/OPEN_POINTS.md`, and ask the user to check it.

## 4. Code rules

- **C# 7.3 at most; the sandbox compiles with 7.2, so write 7.2.** Mono's
  `mcs` accepts at most 7.2, which is a little stricter than Unity's 7.3.
  Game code needs nothing from 7.3. **No tuples** (value tuples, `(a, b)`
  returns or deconstruction), no switch expressions, no target-typed `new()`,
  no `??=`, no records, no `init`, no nullable reference types, no ranges or
  indices, no `using` declarations, no default interface methods. `out var`,
  expression-bodied members, local functions and pattern `is` are fine.
  (`tools/Scene2.cs` uses tuples; it is a tool, not game code.)
- Core never references `UnityEngine` (its asmdef has `noEngineReferences`).
  Unity code reaches Core through `GameRoot.Context` and the adapters in
  `UnityAdapters.cs` (log, random, JSON).
- **Determinism:** everything that changes the game uses only the context's
  `IRandom` (`SeededRandom`, saved). Never `System.Random`,
  `UnityEngine.Random`, `DateTime.Now`, or a `Dictionary`'s order in game
  logic. The view picks variants by position hash (`GroundLook`). A pure
  **observer** may have its own random generator (RECIPES §4).
- **Nothing static** in Core, with one known exception:
  `GameCalendar.PlayedDaysPerYear`, set by the `SimulationContext`
  constructor from the config.
- **Saving:** format 11, `SaveMigrations.OldestLoadable` = 3. Every new piece
  of game state needs a field, a format bump and a migration step (RECIPES
  §2, `docs/SAVING.md`). Enums only grow at the end. Every config field must
  be present in the JSON.
- Where things can go wrong, write a chronicle entry
  (`EventLog.Note(category, code, about, text)`) or a diagnostic
  (`Diagnostics.Report(level, code, about, text)`).
- Write docs and comments in plain English with short sentences, like the
  existing docs.

## 5. Running tests

`tools/runtests.sh [nunit args] [max lines] [grep pattern]` compiles Core and
the tests into `$OUT/tests.dll` (default `/tmp/tb8`), copies the config next
to it and runs `nunit-console`. A failed build prints `BUILD FAILED` and
stops; the old dll is deleted first, so it can't pass by mistake.

```bash
tools/runtests.sh                                          # whole suite
tools/runtests.sh "-run:TribeGame.Core.Tests.Modules"      # a namespace, fixture or test
tools/runtests.sh "-run:X" 40 "^Q|Tests run"               # diagnostic lines only
OUT=/tmp/tb9 tools/runtests.sh ...                         # a second build dir, while a long run uses /tmp/tb8
```

NUnit 2.6: `[TestFixture]`, `[Test]`, `[TestCase]`, `Assert.That(x, Is.EqualTo(y))`,
`[Explicit]` for tools. The base class `CoreTestBase` gives `Config`, `Log`,
`Sim()` (`.Size(w,h[,fill])`, `.Map(ascii rows)`, `.AtHour(h)`,
`.Climate(c)`, `.Random(r)`), `Sheet()` and fakes. See `docs/TESTS.md`.

**Time budget:** the whole suite stays **under 30 s** (17–20 s on 25 Dec).
One fixture should take **at most 2 s**, one test well under 1 s. A test
that needs more (a month of play, a 200-tile map) gets `[Explicit]` and is
a tool, not part of the suite. To see what is slow, add
`-xml:/tmp/r.xml` and read the `time` attributes.

### Which level of test for what

| Change | Enough | Also |
|---|---|---|
| a rule (pure function, `*Rules`) | unit test of the rule | — |
| one system's behaviour | a module test in its environment (`Fixtures/Modules`, `DriveOnly`) | the system's own fixture |
| several systems together, a new need or behaviour | module tests + a **full-year run** of seeds 7 and 11 (§6), checked against the normal ranges | — |
| a refactor, view-only code, docs | the suite | the **fingerprint** before and after: identical |
| anything saved | save/load round trip (`SaveLoadTests` pattern) | a full-year run |
| a pure observer (monitor, speech) | a test that the game runs the same with and without it (`SaveLoadTests.TheMonitor_OnlyWatches…`) | the fingerprint: unchanged |

## 6. Simulations ("test drives")

**Diagnostic test pattern:** a throwaway `Tests/TribeGame.Core.Tests/ZzDiag.cs`
with an `[Explicit]` fixture, run with
`runtests.sh "-run:TribeGame.Core.Tests.ZzDiag" 200 "^Q|Tests run"`, then
**deleted**. NUnit 2.6 puts a "." in front of a test's first console line,
so print `start` first and begin your own lines with `Q`.

**A real game, as the Unity start does it:**

```csharp
var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
var start = sim.Planner.ChooseStart();        // start site in the inner half; marks the start zone
sim.Tribe.Settle(start, 12, Config.Individuals.generation.parsedStartingStock);
int hours = GameCalendar.PlayedDaysPerYear * GameCalendar.HoursPerDay;   // one played year (150 days)
sim.AdvanceHours(hours / 12);   // in 12 steps, a Q line each
```

Things to look at: `sim.Tribe.Members` (`IsAlive`, `Sheet`, `Brain`),
`sim.Grid.Buildings` (`isConstructed`, `buildingType`), `sim.Stocks.Measure()`
(food, wood, clay), `sim.Burials.Graves`, `sim.EventLog.Entries` (the
chronicle, grouped by `code`), and `sim.Diagnostics.Entries` / `.WithCode(..)`.
`tools/ZzYear.cs` does all of this for seeds 3, 7 and 11 (copy it into the
tests, as the fingerprint).

A played year on a 200 map took **about 45 minutes of wall time** per seed
here, two seeds side by side (NUnit reports 4–5 min), far longer than one
tool call (600 s). Run it in the background, two seeds at a time (the
sandbox has 2 cores), and read the output files later:

```bash
cd /tmp/tb8 && for s in 7 11; do nohup timeout 7000 nunit-console tests.dll -nologo \
  -run:"TribeGame.Core.Tests.ZzYear.Year($s)" > /tmp/year$s.txt 2>&1 & done
grep "^\.\?Q" /tmp/year7.txt
```

Don't rebuild into `/tmp/tb8` while these run; use `OUT=/tmp/tb9`.

**Normal ranges for a played year** (12 settlers, 200 map, `tools/ZzYear.cs`),
measured 25 Dec on seeds 7 and 11.

| Measure | Normal | Look closer when |
|---|---|---|
| People | all 12 alive all year; no births in the first year (4 children stay children) | anyone dies, or a grave appears |
| Buildings | by day ~12: camp fire, well, 4 stockpiles, butchery, 3 fields, grain store; 2 huts by day ~12–25 (4 adults each); nothing new later in year 1 | a site still unfinished after a month |
| Food (`Stocks.Measure().food`) | ~550–650 until the first harvest (about day 40–50), then 3,500–4,000; down to 2,000–3,300 before the second harvest; 5,000–6,300 after it | food falls below ~300, or no jump after a harvest |
| Wood | climbs to ~9,000 by mid-year, then stays (the woodpile's capacity) | below ~1,500 after the first month |
| Clay | 1–5 | — |
| Chronicle (last 2,000 entries) | mostly `work.gathered`, `work.handed-in`, `food.cooked`, `person.woken`; `person.collapse` 2–4 | `death`, many `food.spoiled` (> ~50) |
| Diagnostics | `task.stale-open` ~400–500 Info a year, nearly all `.resolved` (tasks nobody takes at once: normal); Warnings `person.thrashing` 3–7, `person.starving-with-food` 1–2, `task.ghost` 0–1, all resolved | any Error; Warnings that don't resolve; a code not listed here |

The fingerprint's 670 and 556 diagnostics after 60 days are almost all
`task.stale-open` and its `.resolved`.

**Determinism fingerprint** (`tools/ZzFingerprint.cs`): seeds 7 and 11, 60
days, 200 map, hashes the whole save JSON; about 6 minutes. Copy it into
the tests (`cp tools/ZzFingerprint.cs Tests/TribeGame.Core.Tests/`), run it before and after, and compare: the Q lines must be
identical. Baseline of 31 Dec (format 15)
(the tool ignores the hash of the config text that a save holds, so new
sentences or comments in the JSON don't matter, only changed behaviour):

```
Q seed 7 start (62, 51) hash 6bc832d4733f5c98 len 2443441 format8 09f38c468ce7157b len 2441161 alive 12 buildings 13 diag 670
Q seed 11 start (120, 127) hash 6f1dd09e1cd5b514 len 2488729 format8 7b7d6f6fc2837f74 len 2486449 alive 12 buildings 13 diag 556
```

`hash` is the whole save. `format8` is the same game written as before the
dungeon was saved: it equals the baseline of 25 Dec, which shows that the
foes (they stir on day 150) changed nothing before that.

Any change in behaviour, deliberate or not, changes the hash. Only changes
meant to keep behaviour (refactor, view code, docs) must keep it. The
ConfigDatabase fallback fix of 25 Dec doesn't touch it (it applies only when
the farming section is missing).

## 7. Previews of the art (outside Unity)

`tools/preview.sh` compiles the **real** art painters (`GroundTiles`,
`TransitionTiles`, `GroundComposer`, `ObjectArt`, `ObjectSprites`,
`ResourceMarkers`, `BuildingArt`, `RoadTiles`, `FieldTiles`, plus anything
in `EXTRA_ART`) with Core and `tools/UnityFake.cs`, which holds working
stand-ins for the few Unity types they use, and renders a picture.

```bash
tools/preview.sh scene 40 /tmp/pv/scene.png 7 200 200     # view 40 tiles, seed 7, centre tile (200,200), 400 map
tools/preview.sh fields /tmp/pv/fields.png
EXTRA_ART="$REPO/Assets/Scripts/World/EntranceArt.cs" \
  tools/preview.sh program EntrancePic tools/EntrancePic.cs /tmp/pv/e.ppm   # any preview program
```

- `Scene2.cs` draws like WorldRenderer: dual-grid ground, a road, zone
  washes, every standing object, a fixed set of buildings at offsets from
  the centre, and 16 settlers of every age, sorted by foot height. The buildings
  are placed blindly, so choose a centre on land.
- Look at the result with the Read tool, and send new art to the user as a
  PNG.
- If new art needs a Unity API that `UnityFake.cs` lacks, add a small working
  stand-in there. Never change real art to suit the fake.

## 8. Delivering: git

1. **Start each piece of work from the newest `main`:**
   `git fetch origin main && git switch -c claude/<topic> origin/main`.
   If the clone is shallow and you need history, see the instructions
   `add_repo` returned (`--unshallow`).
2. Work, test, update the docs (step 5). Commit in small steps with
   plain-English messages that say what and why.
3. **New files under `Assets/`:** run `python3 tools/newmeta.py` before
   committing, so every new file and folder has its `.meta`. Commit the
   `.meta` files with them. Unity would otherwise make its own on the PC,
   and the user's next pull would clash with them.
   `python3 tools/newmeta.py --check` must print nothing.
4. **Add new files explicitly** (`git add -A`, then `git status` to check):
   a commit without the new files is the commonest broken delivery.
5. Update in the same branch: `docs/OPEN_POINTS.md`, `docs/ARCHITECTURE.md`,
   `docs/CLASS_REFERENCE.md`, `docs/SAVING.md` (format), `docs/CONFIG.md`
   (fields), `docs/GRAPHICS.md` / `docs/ART_STYLE.md` (art).
6. `git push -u origin claude/<topic>`. The user merges the branch into
   `main` on GitHub and pulls on his PC. Never push to `main` unless the
   user has said so for this delivery. Deleting a remote branch may be
   refused by the connection; leave that to the user.
7. In the message: the branch, what changed and why (one line on which part
   of DIRECTION it serves), the test count, what is "not yet run in Unity",
   and what was noticed but not fixed.
8. Update `claude/STATUS.md` in the project.

**Without push access:** zip the changed and new files (with their `.meta`
files and repo paths), send it with SendUserFile, and list deleted files.
The user unpacks it into his folder, commits and pushes.

Pushing branches doesn't change the claude.ai project; only STATUS (and
plans) are updated there.

## 9. The tools (`tools/` in the repo)

| File | What |
|---|---|
| `setup.sh` | a fresh sandbox in one command: install the tools, build, run the tests (`--art`: also for the previews) |
| `runtests.sh` | compile Core + tests with mcs, run NUnit (repo: `/home/claude/tribe`, or set `REPO`) |
| `newmeta.py` | create missing Unity `.meta` files for new files and folders under `Assets/` |
| `ZzFingerprint.cs` | determinism fingerprint (copy into the tests, run, delete) |
| `ZzYear.cs` | a played year on seeds 3, 7, 11 with monthly Q lines and chronicle and diagnostics counts |
| `ZzFoes.cs` | the second year with and without foes, from the same save: deaths, food, what was stolen, every sign |
| `ZzFights.cs` | raids by all eight foes on one village, several times each: who fights, runs, is hurt, what is stolen, why foes ran (keeps its villages in `/tmp/tribe-raids`; delete them when the village itself has changed) |
| `viewcheck.sh` | compile the views no other tool compiles against stand-ins (`ViewStub.cs`): run it after changing a view |
| `hudcheck.sh` | run the real panels with a real village outside Unity: lists text that doesn't fit at four window sizes, draws them to `/tmp/pv/hud_*.png` (`HudFake.cs`, `HudCheck.cs`) |
| `preview.sh` | compile the real art code against stand-ins, render pictures (`scene`, `fields`, `program`) |
| `UnityFake.cs`, `GameRootFake.cs` | stand-ins for the Unity types the art uses |
| `Scene2.cs`, `FieldPic.cs` | preview programs |
| `bundle.py` | optional: writes `SIGNATURES.txt` (every type and public member, no bodies) and text bundles, for a chat without a sandbox |
