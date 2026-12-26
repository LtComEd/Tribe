using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Base class for Core test fixtures. Before every test it provides:
    ///   Config  — the real game config (shared, read-only; use TestConfig.LoadFresh() to modify)
    ///   Random  — a fresh FakeRandom (seeded, scriptable)
    ///   Log     — a fresh RecordingLog
    ///   Events  — a fresh GameEventLog
    /// plus shortcuts for the builders.
    ///
    /// Derived fixtures may add their own [SetUp]; NUnit runs this one first.
    /// </summary>
    public abstract class CoreTestBase
    {
        protected ConfigDatabase Config;
        protected FakeRandom     Random;
        protected RecordingLog   Log;
        protected GameEventLog   Events;

        [SetUp]
        public void CoreTestBaseSetUp()
        {
            Config = TestConfig.Default;
            Random = new FakeRandom();
            Log    = new RecordingLog();
            Events = new GameEventLog();
        }

        protected SheetBuilder Sheet() { return new SheetBuilder(Config); }
        protected SimBuilder   Sim()   { return new SimBuilder(Config).Random(Random).Log(Log); }

        protected WorldGrid Grid(params string[] rows) { return GridBuilder.FromAscii(Config, rows); }
        protected WorldGrid Grid(int width, int height, TileType fill = TileType.Grass)
        {
            return GridBuilder.Filled(Config, width, height, fill);
        }
    }
}
