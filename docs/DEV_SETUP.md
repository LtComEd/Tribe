# Development setup: getting the code, compiling, testing, simulating, delivering

How Claude works on Tribe, so any chat in this project can continue the same
way. Rewritten 25 Dec 2026 after feedback from a second chat
(`claude/DOC_FEEDBACK.md`). Current state (snapshot, what is merged, what
waits for the user): **`claude/STATUS.md`**. Which files to read for a task,
and step-by-step recipes: **`docs/RECIPES.md`**.

## 1. Where the code lives

| Place | What | Use it for |
|---|---|---|
| The user's PC "achim-desktop", `E:\Unity\repos\Tribe` | **the real repo** (Unity 6 project, git); the only copy with every `.meta`, scene and setting | The user commits and pushes himself. Claude reaches it through the device bridge (`mcp__remote-devices__*`) only while the PC is online. |
| GitHub `LtComEd/Tribe` (public) | the shared copy **once the user pushes** (decided 25 Dec 2026). Until then it holds a version from March: **don't use it** until `claude/STATUS.md` says it is current. | `git clone`, the fastest way to get a tree on disk |
| `Tribe-repo-*.zip` in the project's **files** (an upload, not a doc) | the full tree, when the user has uploaded one (STATUS names the current one) | `project_read` saves an uploaded zip **to disk**, see §2 |
| `source/*.cs.txt`, `source/SIGNATURES.txt`, `config/`, `docs/` in the project | the code as searchable text | **reading and searching only**. A project doc comes back as text in the chat, and a chat can't save 1.4 MB of text to disk except by retyping it. |
| The chat's sandbox (`/home/claude/...`) | a working copy | every chat starts **empty** |

**How the 22 Dec rebuild was "tested":** in the chat that made the bundles,
from its own copy of the bundles on disk, not through `project_read`. That
proved the bundles are complete, but not that a new chat can get them onto
disk. It can't (the feedback is right), so §2 doesn't use them.

**Don't build against stand-ins of the game's classes.** If no route in §2
works, stop and ask the user for the zip.

## 2. A fresh sandbox, step by step

```bash
# 1. Tools (Ubuntu). Tested: mono 6.8, NUnit 2.6.4; apt works in a chat sandbox.
apt-get update && apt-get install -y mono-mcs mono-devel nunit-console git
pip install --break-system-packages opencv-python-headless    # previews only
```

2. **Get the tree.** Take the first route that works:

   | Route | How |
   |---|---|
   | a. GitHub (once STATUS says it is current) | `GIT_LFS_SKIP_SMUDGE=1 git clone --depth 1 https://github.com/LtComEd/Tribe /home/claude/proto/src` (read-only, no account needed) |
   | b. Zip in the project's files | `Projects project_info` lists the uploads. `project_read` on `Tribe-repo-….zip` saves it to disk and returns the path. Then `mkdir -p /home/claude/proto/src && cd /home/claude/proto/src && unzip -q <path>` |
   | c. The PC (bridge online) | stage the repo from `E:\Unity\repos\Tribe` (`device_stage_files`), skipping `Library/`, `Temp/`, `Logs/` |
   | d. A zip attached to the chat | ask the user, then unzip as in b |

   After the clone or unzip, check that the tree is there. If it isn't, stop:
   ```bash
   test -f /home/claude/proto/src/Assets/Scripts/Core/Simulation/SimulationContext.cs \
     || echo "NO TREE: stop and ask the user for Tribe-repo.zip"
   ```

3. **Get the tools.** `tools/*` are small docs: `project_read` each one, then
   save the text with the Write tool under `/home/claude/tools/` with the
   same name, and `chmod +x /home/claude/tools/*.sh`.

4. **Track your own changes:**
   `cd /home/claude/proto/src && git init -q 2>/dev/null; git add -A && git commit -qm "base: <snapshot from STATUS>"`.
   On a GitHub clone, make a branch instead: `git switch -c <topic>`.

5. **Build and test:** `/home/claude/tools/runtests.sh`. Expect the count in
   STATUS (555 at the 25 Dec snapshot): `Errors: 0, Failures: 0`, about 20 s.

6. **Unmerged work** (`unmerged/<name>/` in the project) isn't in the tree.
   Lay it over the tree only when your task is to merge it (see its doc).

The tree has no `Library/`. `ProjectSettings/`, `Packages/` and scenes come
along with routes a–c. The test `.csproj` is git-ignored, and `dotnet test`
needs NuGet, which the sandbox can't reach, so always use mono here.

## 3. Two layers and what can be checked where

| Layer | Path | UnityEngine? | Checked in the sandbox by |
|---|---|---|---|
| Core (the simulation) | `Assets/Scripts/Core/**` | **never** | full compile + NUnit |
| Unity scripts | `Assets/Scripts/{World,UI,Systems,Tribe,Characters,AI,Editor}`, `GameBootstrap.cs` | yes | `mcs --parse` (syntax only); the art painters also compile against `tools/UnityFake.cs` (`preview.sh`) |
| Tests | `Tests/TribeGame.Core.Tests/**` | no | compiled with Core |

```bash
cd /home/claude/proto/src && mcs --parse $(find Assets/Scripts -name "*.cs" -not -path "*/Core/*")   # silent = OK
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
- **Saving:** format 8, `SaveMigrations.OldestLoadable` = 3. Every new piece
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
`tools/ZzYear.cs` does all of this for seeds 3, 7 and 11.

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

The fingerprint's 666 and 552 diagnostics after 60 days are almost all
`task.stale-open` and its `.resolved`.

**Determinism fingerprint** (`tools/ZzFingerprint.cs`): seeds 7 and 11, 60
days, 200 map, hashes the whole save JSON; about 6 minutes. Copy it into
the tests, run it before and after, and compare: the Q lines must be
identical. Baseline at the 25 Dec snapshot:

```
Q seed 7 start (62, 51) hash 09f38c468ce7157b len 2441161 alive 12 buildings 13 diag 666
Q seed 11 start (120, 127) hash 7b7d6f6fc2837f74 len 2486449 alive 12 buildings 13 diag 552
```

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
  the centre, and 10 people as circles, sorted by foot height. The buildings
  are placed blindly, so choose a centre on land.
- Look at the result with the Read tool, and send new art to the user as a
  PNG.
- If new art needs a Unity API that `UnityFake.cs` lacks, add a small working
  stand-in there. Never change real art to suit the fake.

## 8. Delivering to the user

1. Commit in the sandbox (one commit per request, plain-English message).
   Sandbox commit hashes are **not** the user's commits.
2. **PC online:** stage the files you'll change from `E:\Unity\repos\Tribe`
   and compare them with your base. If the user edited one, merge; **never
   overwrite his edits**. Write with `device_commit_files` and list what was
   written. Deleting files needs his yes.
3. **PC offline:** zip only the changed and new files with their repo paths
   (`<Topic>-changed-files.zip`), send it with SendUserFile, and list deleted
   files in the message.
4. **Once GitHub is current** (STATUS): push a branch and let the user merge,
   **if** the chat has push access. Pushing needs the user to connect GitHub
   for Claude (`claude.ai/customize/connectors/integration-github`), and auto
   mode may still refuse; in that case deliver as in 2 or 3.
5. In the message: what changed, the test count, what is "not yet run in
   Unity", and what was noticed but not fixed.
6. Update in the same change: `docs/OPEN_POINTS.md`, `docs/ARCHITECTURE.md`,
   `docs/CLASS_REFERENCE.md`, `docs/SAVING.md` (format), `docs/CONFIG.md`
   (fields), `docs/GRAPHICS.md` / `docs/ART_STYLE.md` (art), and
   `claude/STATUS.md`.

## 9. Keeping this project current

After a delivered change:

```bash
python3 /home/claude/tools/bundle.py /home/claude/proto/src /tmp/upload "<snapshot label>"
```

This writes `source/*.cs.txt`, `source/SIGNATURES.txt`, `config/` and
`docs/`. Upload only the changed ones with `Projects project_write`
(`local_path`) to the same path. Writing to an existing path whose text
isn't in the chat's context is refused once, and the refusal shows the old
text; check it, then repeat the call. Then update `claude/STATUS.md`.

Every write invalidates the cache for all chats in the project, so batch the
writes and skip unchanged files. Work that isn't merged goes under
`unmerged/<name>/` (same layout, never inside `source/`), with a doc that
says so.

## 10. The tools (`tools/` in the project)

| File | What |
|---|---|
| `runtests.sh` | compile Core + tests with mcs, run NUnit |
| `ZzFingerprint.cs` | determinism fingerprint (copy into the tests, run, delete) |
| `ZzYear.cs` | a played year on seeds 3, 7, 11 with monthly Q lines and chronicle and diagnostics counts |
| `preview.sh` | compile the real art code against fakes, render pictures (`scene`, `fields`, `program`) |
| `UnityFake.cs`, `GameRootFake.cs` | stand-ins for the Unity types the art uses |
| `Scene2.cs`, `FieldPic.cs` | preview programs |
| `bundle.py` | repo → project layout, including `SIGNATURES.txt` |
| `unbundle.py` | project bundles → repo tree (only where the bundles are on disk already, e.g. unmerged work) |
