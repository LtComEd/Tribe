using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>What comes out of the entrances: signs, thefts, and what the village learns of them.</summary>
    [TestFixture]
    public class DungeonModuleTests : CoreTestBase
    {
        static readonly GridPos FarAway = new GridPos(3, 3);

        DungeonEnv _env;

        [SetUp]
        public void SetUp() { _env = new DungeonEnv(TestConfig.LoadFresh()); }

        float Shown(ResourceType type, BuildingData store)
        {
            return store.GetStored(type) + _env.Dungeon.Unnoticed(store.id, type);
        }

        // ── Entrances ────────────────────────────────────────────────────────

        [Test]
        public void OnlyTheFirstEntrance_IsActive()
        {
            Assert.That(_env.Active.active, Is.True);
            Assert.That(_env.Dungeon.Entrances.Count, Is.GreaterThan(1));
            Assert.That(_env.Dungeon.Entrances.Count(e => e.active), Is.EqualTo(1));
        }

        [Test]
        public void Signs_ComeOneAtATime_WithQuietDaysBetween_AndOnlyFromTheActiveEntrance()
        {
            _env.GrainStore(3000f);
            _env.Days(60);
            var e = _env.Active;
            // 60 days at 10 to 5 days apart (times 0.6 to 1.4).
            Assert.That(e.signs, Is.InRange(4, 14));
            Assert.That(_env.Dungeon.Entrances.Skip(1).All(x => x.signs == 0), Is.True);
        }

        [Test]
        public void NothingHappens_BeforeTheFirstDay_OrWhenSwitchedOff()
        {
            _env.Foes.firstDay = 30;
            _env.Days(29);
            Assert.That(_env.Active.nextSignHour, Is.EqualTo(-1));
            _env.Foes.enabled = false;
            _env.Days(60);
            Assert.That(_env.Active.signs, Is.EqualTo(0));
        }

        // ── Theft ────────────────────────────────────────────────────────────

        [Test]
        public void ATheft_IsUnknown_UntilSomeoneComesToTheStore()
        {
            var store = _env.GrainStore(1000f);
            var bran = _env.Person(FarAway);
            Assert.That(_env.Give(SignKind.Theft, "Scratches.", ResourceType.Wheat), Is.True);
            float gone = 1000f - store.GetStored(ResourceType.Wheat);
            Assert.That(gone, Is.EqualTo(30f).Within(1f), "3 % of the food at first");

            // Nobody knows: no entry, and the numbers on screen don't move.
            _env.Hours(5);
            Assert.That(_env.Logged("sign.theft"), Is.Empty);
            Assert.That(_env.Sim.Stocks.Measure().food, Is.EqualTo(1000f).Within(0.01f));
            Assert.That(TileInfo.Describe(_env.Sim, store.position), Has.Some.EqualTo("  Wheat 1000"));

            bran.Body.PlaceAt(store.position.x - 1, store.position.y);
            _env.Sim.AdvanceMinutes(1);
            var told = _env.Logged("sign.theft");
            Assert.That(told.Count, Is.EqualTo(1));
            Assert.That(told[0].creatureId, Is.EqualTo(bran.Id));
            Assert.That(told[0].text, Is.StringContaining("from the grain store: 30 wheat"));
            Assert.That(told[0].text, Is.StringEnding("Scratches."));
            Assert.That(_env.Sim.Stocks.Measure().food, Is.EqualTo(1000f - gone).Within(0.01f));
            Assert.That(TileInfo.Describe(_env.Sim, store.position), Has.Some.EqualTo("  Wheat 970"));
            Assert.That(bran.Sheet.Safety, Is.LessThan(100f), "it frightens the finder");
            Assert.That(_env.Dungeon.Entrances.Any(e => told[0].text.Contains(e.config.foe)), Is.False, "nobody knows who it was");
        }

        [Test]
        public void SeveralThefts_AreNoticedTogether()
        {
            var store = _env.GrainStore(1000f);
            _env.Give(SignKind.Theft, "x", ResourceType.Wheat);
            _env.Give(SignKind.Theft, "x", ResourceType.Wheat);
            float gone = 1000f - store.GetStored(ResourceType.Wheat);
            _env.Person(new GridPos(store.position.x - 1, store.position.y));
            _env.Sim.AdvanceMinutes(2);
            Assert.That(_env.Logged("sign.theft").Single().text, Is.StringContaining((int)gone + " wheat"));
            Assert.That(Shown(ResourceType.Wheat, store), Is.EqualTo(store.GetStored(ResourceType.Wheat)));
        }

        [Test]
        public void NeverMoreThanAFifthOfTheFood_IsStolenInAYear()
        {
            var store = _env.GrainStore(1000f);
            _env.Active.signs = 100;      // as bold as it gets
            for (int i = 0; i < 50; i++) { _env.Give(SignKind.Theft, "x", ResourceType.Wheat); _env.Days(1); }
            float gone = 1000f - store.GetStored(ResourceType.Wheat);
            Assert.That(gone, Is.InRange(180f, 200f));
        }

        [Test]
        public void AThief_KeepsAwayFromAWatchedStore()
        {
            var store = _env.GrainStore(1000f);
            _env.Person(new GridPos(store.position.x - 4, store.position.y));
            Assert.That(_env.Give(SignKind.Theft, "x", ResourceType.Wheat), Is.False);
            Assert.That(store.GetStored(ResourceType.Wheat), Is.EqualTo(1000f));
        }

        [Test]
        public void ASleeperBesideTheStore_NeitherStopsNorNoticesTheThief()
        {
            var store = _env.GrainStore(1000f);
            _env.Sleeper(new GridPos(store.position.x - 1, store.position.y));
            Assert.That(_env.Give(SignKind.Theft, "x", ResourceType.Wheat), Is.True);
            _env.Sim.AdvanceMinutes(5);
            Assert.That(_env.Logged("sign.theft"), Is.Empty);
        }

        // ── Noise, smell, cold ───────────────────────────────────────────────

        [TestCase(SignKind.Noise, "sign.noise")]
        [TestCase(SignKind.Smell, "sign.smell")]
        [TestCase(SignKind.Chill, "sign.chill")]
        public void ADisturbance_WakesASleeper_WithoutAlarmingTheCamp(SignKind kind, string code)
        {
            _env.Active.signs = 100;
            var c = _env.Sleeper(new GridPos(DungeonEnv.Camp.x + 1, DungeonEnv.Camp.y));
            Assert.That(_env.Give(kind, "something odd"), Is.True);
            Assert.That(c.Brain.IsSleeping, Is.False);
            Assert.That(c.Brain.LastWakeCause.Alarming, Is.False);
            Assert.That(_env.Logged(code).Single().text, Is.StringContaining("something odd"));
        }

        [Test]
        public void ANoiseNobodyWokeFrom_IsNotInTheChronicle()
        {
            _env.Sleeper(FarAway);
            _env.Give(SignKind.Noise, "a hum");
            Assert.That(_env.Logged("sign.noise"), Is.Empty);
            Assert.That(_env.Diagnosed("sign.noise").Count, Is.EqualTo(1), "the truth is kept behind the scenes");
        }

        // ── Herds and traces ─────────────────────────────────────────────────

        [Test]
        public void FrightenedHerds_RunFromTheCamp_AndKeepTheirAnimals()
        {
            var herd = GridBuilder.AddResource(_env.Sim.Grid, 26, 20, ResourceType.WildGame, 9f);
            Assert.That(_env.Give(SignKind.Herds, "Nothing was there."), Is.True);
            var at = _env.Sim.Herds.Positions.Single();
            Assert.That(GridPos.Distance(at, DungeonEnv.Camp), Is.GreaterThan(12f));
            Assert.That(_env.Tile(at.x, at.y).resources, Has.Member(herd));
            Assert.That(herd.quantity, Is.EqualTo(9f));
            Assert.That(_env.Logged("sign.herds"), Is.Empty, "nobody saw it");
        }

        [Test]
        public void SomeoneNear_SeesTheHerdRun()
        {
            GridBuilder.AddResource(_env.Sim.Grid, 26, 20, ResourceType.WildGame, 9f);
            var c = _env.Person(new GridPos(22, 20));
            _env.Give(SignKind.Herds, "Nothing was there.");
            Assert.That(_env.Logged("sign.herds").Single().creatureId, Is.EqualTo(c.Id));
        }

        [Test]
        public void ATrace_IsFoundByWhoeverComesBy_OrFades()
        {
            _env.Give(SignKind.Trace, "a shed skin");
            var at = _env.Dungeon.Traces.Single().tile;
            var c = _env.Person(at);
            _env.Sim.AdvanceMinutes(1);
            Assert.That(_env.Logged("sign.trace").Single().text, Is.StringEnding("finds a shed skin."));
            Assert.That(_env.Dungeon.Traces, Is.Empty);

            c.Body.PlaceAt(FarAway.x, FarAway.y);
            _env.Foes.enabled = false;
            _env.Give(SignKind.Trace, "a shed skin");
            _env.Days(_env.Foes.traceDays + 1);
            Assert.That(_env.Dungeon.Traces, Is.Empty);
            Assert.That(_env.Logged("sign.trace").Count, Is.EqualTo(1));
        }
    }
}
