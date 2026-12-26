using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// The dead are buried 20 tiles out, get a gravestone from the carpenter,
    /// and relatives and friends gather for the funeral.
    [TestFixture]
    public class BurialTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _fire;
        static readonly GridPos Camp = new GridPos(40, 40);

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Random(new SeededRandom(3)).Size(80, 80).Calendar(new GameCalendar(8, 1, 3, 900)).Build();
            _fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, Camp, skipResourceCheck: true);
            _sim.Construction.Complete(_fire);
        }

        Character Person(int age, GridPos at, Gender g = Gender.Male)
        {
            var b = Sheet().Age(age);
            b = g == Gender.Male ? b.Male() : b.Female();
            return _sim.Tribe.Spawn(b.Build(), at);
        }

        void Days(int days, params Character[] people)
        {
            for (int h = 0; h < days * 24; h++)
            {
                foreach (var p in people) if (p.IsAlive) p.Sheet.Hunger = 100f;
                _sim.AdvanceHours(1);
            }
        }

        [Test]
        public void ADeath_GetsAGrave20TilesOut_ThatCantBeBuiltOn_AndABurialTask()
        {
            var dead = Person(80, Camp + new GridPos(2, 0));
            Person(30, Camp + new GridPos(0, 2));
            dead.Die("old age");

            var g = _sim.Burials.GraveOf(dead.Id);
            Assert.That(g, Is.Not.Null);
            Assert.That(GridPos.Distance(Camp, g.tile), Is.InRange(19f, 21f), "about 20 tiles out");
            Assert.That(_sim.Grid.GetTile(g.tile).IsBuildable, Is.False, "nothing is built on a grave");
            Assert.That(g.bodyTile, Is.EqualTo(Camp + new GridPos(2, 0)), "the body lies where they died");
            Assert.That(_sim.Tasks.Find(t => t.kind == GameTaskKind.Bury && t.targetCreatureId == dead.Id), Is.Not.Null);
        }

        [Test]
        public void LaterGraves_LieNearTheFirst()
        {
            var a = Person(80, Camp + new GridPos(2, 0));
            var b = Person(81, Camp + new GridPos(3, 0));
            a.Die("old age");
            b.Die("old age");
            var first = _sim.Burials.GraveOf(a.Id).tile;
            var second = _sim.Burials.GraveOf(b.Id).tile;
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(GridPos.Distance(first, second), Is.LessThanOrEqualTo(1.5f), "right next to it");
        }

        [Test]
        public void TheDead_AreCarriedAndBuried_GetAGravestone_AndAreMourned()
        {
            var dead     = Person(80, Camp + new GridPos(2, 0));
            var wife     = Person(76, Camp + new GridPos(0, 2), Gender.Female);
            var friend   = Person(40, Camp + new GridPos(-2, 0));
            var stranger = Person(35, Camp + new GridPos(0, -2));
            var builder  = Person(30, Camp + new GridPos(3, 3));
            dead.Sheet.spouseId = wife.Id; wife.Sheet.spouseId = dead.Id;
            friend.Sheet.Affections[dead.Id] = 50f;
            builder.Sheet.currentJob = JobType.Carpenter;
            _sim.Dump.Add(ResourceType.Stone, 20f);
            var all = new[] { wife, friend, stranger, builder };

            dead.Die("old age");
            Days(3, all);

            var g = _sim.Burials.GraveOf(dead.Id);
            Assert.That(g.state, Is.EqualTo(GraveState.Marked), "buried, and the gravestone stands");
            Assert.That(g.bodyTile, Is.EqualTo(g.tile));
            StringAssert.Contains(dead.Sheet.FullName, g.Inscription);
            StringAssert.Contains("died 1 March 900", g.Inscription);
            StringAssert.Contains(", born ", g.Inscription);
            Assert.That(g.ceremonyHeld, Is.True);
            CollectionAssert.Contains(g.mourners, wife.Id, "the widow came");
            CollectionAssert.Contains(g.mourners, friend.Id, "the friend came");
            CollectionAssert.DoesNotContain(g.mourners, stranger.Id, "a stranger didn't");
            Assert.That(_sim.Dump.GetAmount(ResourceType.Stone), Is.EqualTo(20f - Config.Individuals.burial.gravestoneStone).Within(0.01f));
        }

        [Test]
        public void BirthYear_CountsTheBirthdayFromToday()
        {
            Assert.That(BurialRules.BirthYear(40, 100, 200, 900), Is.EqualTo(860), "birthday already this year");
            Assert.That(BurialRules.BirthYear(40, 300, 200, 900), Is.EqualTo(859), "birthday still to come");
        }

        [Test]
        public void TheFuneral_IsTodayIfThereIsTime_ElseTomorrow()
        {
            Assert.That(BurialRules.CeremonyStart(1000 + 10, 10, 18, 2), Is.EqualTo(1000 + 18));
            Assert.That(BurialRules.CeremonyStart(1000 + 17, 17, 18, 2), Is.EqualTo(1000 + 18 + 24));
        }
    }
}
