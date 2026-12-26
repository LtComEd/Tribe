# Tests

Unit tests for `TribeGame.Core` that run **outside Unity**, in seconds.

```
dotnet test Tests/TribeGame.Core.Tests
```

Needs the .NET 8 SDK. The project compiles Core straight from
`Assets/Scripts/Core`, the same files Unity builds, so there is nothing to sync.
It uses `LangVersion 7.3`, so Core and the tests stay C# 7 compatible.

## Layout

```
TribeGame.Core.Tests/
  Infrastructure/
    CoreTestBase.cs        base class: Config, Random, Log, Events, builder shortcuts
    TestConfig.cs          loads the real Assets/Resources/Config/*.json
    TestJsonSerializer.cs  IJsonSerializer for tests (System.Text.Json; DataContract on mono)
    Builders/
      GridBuilder.cs       WorldGrid from an ASCII picture; tiles get a mild climate
      SheetBuilder.cs      CharacterSheet with neutral defaults, fluent setters
      SimBuilder.cs        a small, fully wired SimulationContext (.Size .Map .AtHour .Climate)
    Fakes/
      FakeRandom.cs        scriptable IRandom (saveable once the script is used up)
      FakeCharacterBody.cs ICharacterBody that records moves; arrive on demand
      FakeClock.cs         settable IGameClock
      FakeNoise.cs         constant or custom INoise2D
      RecordingLog.cs      ILog that keeps messages
  Fixtures/
    InfrastructureTests.cs harness self-checks + a one-week headless simulation
    <Area>/<Class>Tests.cs one wrapper per Core class, with a smoke test
                           and a list of ideas for targeted tests
```

The areas follow `Assets/Scripts/Core`: AI, Buildings, Characters, Common,
Config, Pathfinding, Persistence, Senses, Simulation, Time, Tribe, World.

Targeted tests so far: `HouseRulesTests`, `HousingSystemTests` and
`HomeBehaviourTests` (homes: heating, moving in, restocking, eating),
`LabourSystemTests` (sites, builders, quotas, tools, butcher),
`SettlementPlannerTests` (camp fire, sites, huts for everyone, missing
materials), `AgendaTests`, `TaskTimingTests`, `TaskBoardTests` (orders, matching, priorities, expiry,
saving), `BrainTests` (tasks, interrupting and resuming),
`IdleBehaviourTests` (chatting, loitering, collapsing), sleep and waking in
`SleepBehaviourTests`, `NeedsRulesTests` and `WakeRulesTests`,
`CarryRulesTests` (limits, load, overload slowdown, baby and hunter's catch),
`CarrySystemTests` (babies carried, nursed, handed on, put down at two),
`ProductionTests` (butchery tasks for butcher, hunters and haulers, butchery stock and capacity, hunters stopping, food pile
only taking meat, butchering, home cooking), `CargoTests`,
`WorkBehaviourTests` (carrying, hauling, axe, 9-hour day), and
`Persistence/SaveLoadTests.cs`:

- A game saved mid-walk and loaded continues exactly like the original. It
  compares the full state after 20 more days, including the event log.
- Every brain, sheet and body field survives a round trip, and so do a home's
  tenants, stock and heating.
- Every codec option round-trips, and edited files, wrong passphrases and
  newer formats are refused.
- File slots: saving, listing, loading, deleting, recovery after a crash
  mid-write, and unsafe slot names.
- Speed: a game played at 1× and at 20× with uneven frame times ends
  identical.

## Writing a test

```csharp
[TestFixture]
public class BrainTests : CoreTestBase
{
    [Test]
    public void HungryCharacter_EatsFromStoreFirst()
    {
        var sim   = Sim().Size(10, 10).AtHour(12).Build();
        var sheet = Sheet().Hunger(20).Build();
        var body  = new FakeCharacterBody(new GridPos(5, 5));
        sim.Inventory.Add(ResourceType.Berries, 1);

        new Brain(sheet, body, sim).Update();

        Assert.That(sheet.Hunger, Is.EqualTo(30));
        Assert.That(body.MoveRequests, Is.Empty);
    }
}
```

To test one brain behaviour on its own, build a `BrainAgent` with a
`FakeCharacterBody` and create the behaviour from it, e.g.
`new SleepBehaviour(new BrainAgent(sheet, body, sim))`. Behaviours start
`BrainTask`s. Call `body.CompletePendingMove()` and then `brain.Update()` to
make a task finish.

**Time** moves only by ticks: `sim.Tick()` is one game minute, and
`sim.AdvanceHours(n)` runs many. `sim.Calendar.AdvanceHour()` jumps the clock
without moving anyone, which is handy for needs and family tests.

**Temperature:** builders give every tile `GridBuilder.DefaultClimate` (0.6,
about 13°C by day and 7°C at night in spring). That way test sleepers are not
woken by cold unless a test sets the climate with `SimBuilder.Climate(...)` or
`GridBuilder.SetClimate(...)`. A climate of 0 means `coldestC` (-20°C).

Use only `Assert.That(...)` constraints. They work in every NUnit version from
2.6 to 4, and in Unity's Test Runner, so tests can move between them.

## Module environments: one module at a time

A whole simulation runs every system on every tick, so a test of farming
also runs brains, the planner and housing. To test one module apart from the
rest, use its environment (`Infrastructure/Environments`). It builds a small
simulation and has the clock drive only that module
(`SimulationContext.DriveOnly`): everything is built and connected, so the
module works as it does in the game, but nothing else runs by itself. The
test sets the scene by hand and watches the module react.

| Environment | Drives | Helpers |
|---|---|---|
| `FarmEnv(config, month)` | FarmSystem | `Field`, `Sown(daysAgo)`, `Wheat(field)`, `Cfg` (fertile ground everywhere) |
| `SpoilageEnv` | SpoilageSystem | `ShelfLife`, `AtCamp` |
| `FireEnv` | FireSystem | `CampFire(wood)`, `Def(type)` |
| `WaterEnv(config, map?)` | WaterSystem | `Drinker(at, flask, thirst, age)`, `Cfg` |
| `HousingEnv` | HousingSystem | `Hut(x, y)`, `HomeOf(person)` |
| `LabourEnv` | LabourSystem | `Adults(n)`, `Holding(job)` |
| `TaskBoardEnv` | TaskBoard | `Board`, `GoTo(x, y, assignee)` |
| `PlannerEnv(config, size, map?)` | SettlementPlanner | `Camp(x, y)`, `Sites()` |
| `BurialEnv` | BurialSystem | `Dies(at)`, `Task(kind)` |
| `TribeEnv` | Tribe (needs, brains, births) | — |
| `StockEnv` | StockHistory | `Cfg` |
| `MonitorEnv` | SimulationMonitor | `Cfg` |

All of them derive from `ModuleEnv`: `Hours(n)`, `Days(n)`, `UntilHour(h)`,
`Built(type, at)`, `Site(type, at)`, `Person(at, age, brain, setup)` (no
brain unless asked), `Store(type, amount)`, `Logged(code)` (chronicle entries
of a kind), `Diagnosed(code)`.

Modules that need no simulation at all have standalone environments:
`CalendarEnv` (counts the ticks), `StoreEnv` (Lots, ResourceInventory,
GroundGoods, Cargo), `PathEnv(config, map…)` (Pathfinder on an ASCII map),
`PlantEnv` (PlantSystem by days and years), `HerdEnv(config, map…)`,
`SiteEnv` (ConstructionService, ZoneMap, StockpileRegistry and their events).

```csharp
[Test]
public void ACampFire_BurnsItsWoodHourByHour()
{
    var env = new FireEnv(Config);          // only fires burn
    var fire = env.CampFire(30f);
    env.Hours(10);
    Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(15f).Within(0.01f));
}
```

The tests are in `Fixtures/Modules` (one fixture per module). A new module
gets an environment when it has a clock hook or a scene worth reusing; add
it to the table above.

## Running inside Unity instead

Unity's Test Framework is NUnit-based too. To run these in the editor, add an
EditMode test assembly that references `TribeGame.Core`, then copy or link the
`Infrastructure` and `Fixtures` folders into it. Outside .NET (Core),
`TestJsonSerializer` falls back to `DataContractJsonSerializer`, which needs every
field present in the JSON. Inside Unity, load the config with `UnityJsonSerializer`
instead.

## Regression checks

The simulation is deterministic for fixed seeds, at any speed. To check that a
refactor changes no behaviour, compare `SaveGameMapper.Capture(...)` JSON (or
the event log) of a long headless run before and after. `SaveLoadTests` shows
how.
