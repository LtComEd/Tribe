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

        // ── Dying trees and bushes ───────────────────────────────────────────

        // A wood of old trees and a few bushes, 12 to 18 tiles east of the camp.
        void Plant()
        {
            for (int x = 32; x < 39; x++)
                for (int y = 16; y < 25; y++)
                    _env.Tile(x, y).resources.Add((x + y) % 4 == 0 ? PlantRules.NewBush(5f, _env.Config.Plants.bushes)
                                                                  : PlantRules.NewTree(30f, _env.Config.Plants.trees));
        }

        int Count(System.Predicate<ResourceNode> which)
        {
            int n = 0;
            for (int x = 0; x < 40; x++) for (int y = 0; y < 40; y++) n += _env.Tile(x, y).resources.FindAll(which).Count;
            return n;
        }

        [Test]
        public void ABlight_KillsTreesAndBushes_BitByBit_OnlyInItsArea()
        {
            Plant();
            _env.Foes.enabled = true;
            int living = Count(r => r.IsLivingPlant);
            Assert.That(_env.Give(SignKind.Blight, "Grey leaves."), Is.True);
            var b = _env.Dungeon.Blights.Single();
            Assert.That(Count(r => r.IsLivingPlant), Is.EqualTo(living), "nothing dies at once");
            _env.Active.nextSignHour = long.MaxValue;      // no other sign meanwhile
            _env.Days(1);
            int first = b.killed;
            _env.Days(7);
            Assert.That(b.killed, Is.GreaterThan(first).And.GreaterThan(5));
            Assert.That(Count(r => r.IsLivingPlant), Is.EqualTo(living - b.killed));
            Assert.That(Count(r => r.stage == PlantStage.DeadTree), Is.GreaterThan(0));
            Assert.That(Count(r => r.stage == PlantStage.DeadTree || r.stage == PlantStage.DeadBush), Is.EqualTo(b.killed));
            for (int x = 0; x < 40; x++)
                for (int y = 0; y < 40; y++)
                    foreach (var r in _env.Tile(x, y).resources)
                        if (!r.IsLivingPlant) Assert.That(GridPos.Distance(new GridPos(x, y), b.tile), Is.LessThanOrEqualTo(b.radius));
            int killed = b.killed;
            _env.Days(30);
            Assert.That(Count(r => r.IsLivingPlant), Is.EqualTo(living - killed), "it stops");
        }

        [Test]
        public void ABlight_IsToldOnce_ByWhoeverComesNear()
        {
            Plant();
            _env.Give(SignKind.Blight, "Grey leaves.");
            _env.Active.nextSignHour = long.MaxValue;
            _env.Days(3);
            Assert.That(_env.Logged("sign.blight"), Is.Empty);
            var c = _env.Person(_env.Dungeon.Blights.Single().tile);
            _env.Sim.AdvanceMinutes(10);
            var told = _env.Logged("sign.blight").Single();
            Assert.That(told.creatureId, Is.EqualTo(c.Id));
            Assert.That(told.text, Is.StringEnding("sees trees and bushes dying. Grey leaves."));
        }

        [Test]
        public void WithoutPlants_ThereIsNoBlight()
        {
            Assert.That(_env.Give(SignKind.Blight), Is.False);
        }

        // ── Being watched, sightings ─────────────────────────────────────────

        [Test]
        public void OnlySomeoneAlone_FeelsWatched()
        {
            var a = _env.Person(new GridPos(30, 30));
            var b = _env.Person(new GridPos(32, 30));
            Assert.That(_env.Give(SignKind.Watched, "Eyes."), Is.False, "two together");
            b.Body.PlaceAt(5, 5);
            b.Sheet.age = 4f;        // too young to say so
            float safety = a.Sheet.Safety;
            Assert.That(_env.Give(SignKind.Watched, "Eyes."), Is.True);
            var told = _env.Logged("sign.watched").Single();
            Assert.That(told.creatureId, Is.EqualTo(a.Id));
            Assert.That(told.text, Is.StringEnding("felt watched, out there alone. Eyes."));
            Assert.That(a.Sheet.Safety, Is.LessThan(safety));
        }

        [Test]
        public void AFoe_NobodySees_GoesAway_AndNobodyKnows()
        {
            Assert.That(_env.Give(SignKind.Sighting, "a shape"), Is.True);
            Assert.That(_env.Dungeon.Lurkers.Single().seenAt, Is.EqualTo(-1));
            Assert.That(_env.Give(SignKind.Sighting, "a shape"), Is.False, "one at a time");
            _env.Sim.AdvanceMinutes(_env.Foes.lurkMinutes + 1);
            Assert.That(_env.Dungeon.Lurkers, Is.Empty);
            Assert.That(_env.Dungeon.Sightings, Is.Empty);
            Assert.That(_env.Logged("sign.sighting"), Is.Empty);
        }

        [Test]
        public void ASeenFoe_IsToldOnce_Stares_ThenWalksHome()
        {
            _env.Give(SignKind.Sighting, "a shape");
            var l = _env.Dungeon.Lurkers.Single();
            var seer = _env.Person(new GridPos(l.tile.x + (l.tile.x > 20 ? -8 : 8), l.tile.y));
            _env.Sim.AdvanceMinutes(1);
            Assert.That(l.seenAt, Is.GreaterThanOrEqualTo(0));
            Assert.That(_env.Logged("sign.sighting").Single().creatureId, Is.EqualTo(seer.Id));
            Assert.That(_env.Dungeon.Sightings.Single().text, Is.EqualTo("a shape"));
            var stood = l.tile;
            _env.Sim.AdvanceMinutes(_env.Foes.stareMinutes / 2);
            Assert.That(l.tile, Is.EqualTo(stood), "it stares");
            float far = GridPos.Distance(l.tile, _env.Active.position);
            _env.Sim.AdvanceMinutes(_env.Foes.stareMinutes / 2 + _env.Foes.retreatStepMinutes * 2 + 2);
            Assert.That(l.steps, Is.GreaterThan(0));
            Assert.That(GridPos.Distance(l.tile, _env.Active.position), Is.LessThan(far));
            _env.Sim.AdvanceMinutes(_env.Foes.retreatStepMinutes * (_env.Foes.retreatSteps + 2));
            Assert.That(_env.Dungeon.Lurkers, Is.Empty);
            Assert.That(_env.Logged("sign.sighting").Count, Is.EqualTo(1));
        }

        [Test]
        public void ASeenFoe_LeavesAtOnce_WhenSomeoneComesClose()
        {
            _env.Give(SignKind.Sighting, "a shape");
            var l = _env.Dungeon.Lurkers.Single();
            _env.Person(new GridPos(l.tile.x + (l.tile.x > 20 ? -2 : 2), l.tile.y));
            _env.Sim.AdvanceMinutes(2);
            Assert.That(l.leaving, Is.True);
        }

        [Test]
        public void AFoe_ShowsItself_OnlyAfterOtherSigns()
        {
            var cfg = _env.Active.config;
            cfg.signs = new[]
            {
                new SignConfig { kind = "Sighting", parsedKind = SignKind.Sighting, texts = new[] { "a shape" } },
                new SignConfig { kind = "Trace", parsedKind = SignKind.Trace, texts = new[] { "a feather" } },
            };
            _env.Foes.sightingsAfter = 4;
            while (_env.Active.signs < 4) { Assert.That(_env.Dungeon.Lurkers, Is.Empty); _env.Hours(1); }
            for (int h = 0; h < 40 * 24 && _env.Dungeon.Lurkers.Count == 0; h++) _env.Hours(1);
            Assert.That(_env.Dungeon.Lurkers.Count, Is.EqualTo(1));
            Assert.That(_env.Sim.Calendar.Hour, Is.InRange(_env.Foes.duskFrom, _env.Foes.duskTo + 1));
        }

        [Test]
        public void WithNobodyAlone_TheFoeShowsItselfInstead()
        {
            _env.Active.config.signs = new[]
            {
                new SignConfig { kind = "Smell", parsedKind = SignKind.Smell, texts = new[] { "a smell" } },
                new SignConfig { kind = "Watched", parsedKind = SignKind.Watched, texts = new[] { "Eyes." } },
                new SignConfig { kind = "Sighting", parsedKind = SignKind.Sighting, texts = new[] { "a shape" } },
            };
            _env.Foes.sightingsAfter = 0;
            _env.Active.nextKind = (int)SignKind.Watched;
            _env.Active.nextSignHour = _env.Sim.Calendar.TotalHours + 1;
            _env.Hours(1);
            Assert.That(_env.Active.lastKind, Is.EqualTo((int)SignKind.Sighting));
            Assert.That(_env.Give(SignKind.Noise, "steps"), Is.False, "nobody sleeps");
        }
    }
}
