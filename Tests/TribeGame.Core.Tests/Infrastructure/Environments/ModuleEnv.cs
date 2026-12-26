using System;
using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// A small simulation in which the clock drives only the module under
    /// test (SimulationContext.DriveOnly): everything is built and connected,
    /// so the module works as in the game, but nothing else runs by itself.
    /// No brains act unless the Tribe is driven, no planner lays out sites
    /// unless the Planner is, and so on — the test sets the scene by hand and
    /// watches one module react.
    ///
    /// Module environments derive from this and add helpers for their
    /// subject (FarmEnv.Field, WaterEnv.Thirsty, …). Shared helpers:
    ///   Hours(n), Days(n), UntilHour(h)   time (the driven modules run)
    ///   Built(type, at), Site(type, at)   buildings, finished or as sites
    ///   Person(at, …)                     someone (no brain unless asked)
    ///   Store(type, amount)               the settlers' goods by the camp fire
    ///   Logged(code)                      chronicle entries of a kind
    /// </summary>
    public abstract class ModuleEnv
    {
        public SimulationContext Sim { get; private set; }
        public ConfigDatabase Config { get { return Sim.Config; } }
        public RecordingLog Log { get; private set; }
        public FakeRandom Random { get; private set; }

        /// <param name="drive">The systems the clock drives, picked from the built context.</param>
        protected ModuleEnv(ConfigDatabase config, Func<SimulationContext, object[]> drive,
                            int width = 20, int height = 20, GameCalendar calendar = null, string[] map = null,
                            TileType fill = TileType.Grass)
        {
            Log = new RecordingLog();
            Random = new FakeRandom();
            var b = new SimBuilder(config).Size(width, height, fill).Random(Random).Log(Log)
                                          .Calendar(calendar ?? new GameCalendar(6));
            if (map != null) b.Map(map);
            Sim = b.Build();
            Sim.DriveOnly(drive(Sim));
        }

        // ── Time ─────────────────────────────────────────────────────────────

        public void Hours(int n) { Sim.AdvanceHours(n); }
        public void Days(int n)  { Sim.AdvanceHours(n * GameCalendar.HoursPerDay); }

        /// On to the next time the clock shows this hour (at most a day).
        public void UntilHour(int hour)
        {
            do Sim.AdvanceHours(1); while (Sim.Calendar.Hour != hour);
        }

        // ── The scene ────────────────────────────────────────────────────────

        /// A finished building (paid for, BuildingCompleted raised).
        public BuildingData Built(BuildingType type, GridPos at)
        {
            var b = Site(type, at);
            Sim.Construction.Complete(b);
            return b;
        }

        /// A site, laid out and paid for, not built yet.
        public BuildingData Site(BuildingType type, GridPos at)
        {
            var b = Sim.Construction.PlaceBuilding(type, at, skipResourceCheck: true, quiet: true, allowTrees: true);
            if (b == null) throw new InvalidOperationException("Can't place a " + type + " at " + at);
            return b;
        }

        /// Someone in the tribe; without a brain unless asked (nobody acts by
        /// themselves in a module test).
        public Character Person(GridPos at, float age = 30f, bool brain = false, Action<SheetBuilder> setup = null)
        {
            var sb = new SheetBuilder(Config).Age(age);
            if (setup != null) setup(sb);
            return Sim.Tribe.Spawn(sb.Build(), at, brain);
        }

        /// Goods by the camp fire (the settlers' goods).
        public void Store(ResourceType type, float amount) { Sim.Dump.Add(type, amount); }

        public TileData Tile(int x, int y) { return Sim.Grid.GetTile(x, y); }

        // ── What happened ────────────────────────────────────────────────────

        public List<LogEntry> Logged(string code)
        {
            return Sim.EventLog.Where(e => e.code == code);
        }

        public List<LogEntry> Diagnosed(string code) { return Sim.Diagnostics.WithCode(code); }
    }
}
