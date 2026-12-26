using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// Who lives with whom: grandparents, parents, children; 4 adults and 8 people a hut.
    [TestFixture]
    public class HouseholdTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp() { _sim = Sim().Size(40, 40).AtHour(12).Build(); }

        BuildingData Hut(int x, int y)
        {
            var b = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(x, y), skipResourceCheck: true);
            _sim.Construction.Complete(b);
            return b;
        }

        Character Person(int age, Gender g, Character mother = null, Character father = null)
        {
            var s = Sheet().Age(age).Build();
            s.gender = g;
            if (mother != null) s.motherId = mother.Id;
            if (father != null) s.fatherId = father.Id;
            return _sim.Tribe.Spawn(s, new GridPos(5 + _sim.Tribe.Population % 10, 5), withBrain: false);
        }

        static void Pair(Character a, Character b) { a.Sheet.spouseId = b.Id; b.Sheet.spouseId = a.Id; }

        // Grandparents (60+), their son with his wife, and `kids` children.
        List<Character> Family(int kids, out Character grandpa, out Character son, out Character wife)
        {
            grandpa = Person(62, Gender.Male);
            var grandma = Person(60, Gender.Female);
            Pair(grandpa, grandma);
            son = Person(32, Gender.Male, grandma, grandpa);
            wife = Person(30, Gender.Female);
            Pair(son, wife);
            var all = new List<Character> { grandpa, grandma, son, wife };
            for (int i = 0; i < kids; i++) all.Add(Person(2 + i, i % 2 == 0 ? Gender.Female : Gender.Male, wife, son));
            return all;
        }

        [Test]
        public void AHut_TakesFourAdults_AndEightPeopleInAll()
        {
            var hut = Hut(20, 20);
            Character g, s, w;
            Family(4, out g, out s, out w);
            _sim.Housing.AssignHomes();
            Assert.That(hut.occupantIds.Count, Is.EqualTo(8), "grandparents, parents and four children together");
            Assert.That(_sim.Housing.AdultsIn(hut), Is.EqualTo(4));
        }

        [Test]
        public void WithAFifthChild_TheGrandparentsMoveToAHomeOfTheirOwn()
        {
            var hut = Hut(20, 20);
            Character grandpa, son, wife;
            var family = Family(4, out grandpa, out son, out wife);
            _sim.Housing.AssignHomes();
            var baby = Person(0, Gender.Female, wife, son);
            _sim.Housing.AssignHomes();
            Assert.That(_sim.Housing.HomeOf(baby.Id), Is.Null, "no room yet");
            Assert.That(_sim.Housing.HomesWanted(), Is.EqualTo(1), "the planner should build one");

            var second = Hut(30, 20);
            _sim.Housing.AssignHomes();
            Assert.That(_sim.Housing.HomeOf(grandpa.Id), Is.SameAs(second));
            Assert.That(_sim.Housing.HomeOf(family[1].Id), Is.SameAs(second), "grandma too");
            Assert.That(_sim.Housing.HomeOf(baby.Id), Is.SameAs(hut));
        }

        [Test]
        public void AGrownChildWithAPartner_MovesOut()
        {
            var hut = Hut(20, 20);
            var mother = Person(45, Gender.Female);
            var father = Person(47, Gender.Male);
            Pair(mother, father);
            var daughter = Person(20, Gender.Female, mother, father);
            var young = Person(10, Gender.Male, mother, father);
            var partner = Person(21, Gender.Male);
            _sim.Housing.AssignHomes();
            Pair(daughter, partner);
            _sim.Housing.AssignHomes();
            Assert.That(_sim.Housing.HomeOf(partner.Id), Is.SameAs(hut), "moved in with her for now");
            Assert.That(_sim.Housing.MovesWanted().Count, Is.EqualTo(1));

            var own = Hut(30, 20);
            _sim.Housing.AssignHomes();
            Assert.That(_sim.Housing.HomeOf(daughter.Id), Is.SameAs(own));
            Assert.That(_sim.Housing.HomeOf(partner.Id), Is.SameAs(own));
            Assert.That(_sim.Housing.HomeOf(young.Id), Is.SameAs(hut), "the younger brother stays with his parents");
        }

        [Test]
        public void ElderlyParents_WithGrownChildrenOnly_MayMoveInWithAChild()
        {
            var own = Hut(10, 20);
            var child = Hut(30, 20);
            var oldMan = Person(66, Gender.Male);
            var oldWoman = Person(64, Gender.Female);
            Pair(oldMan, oldWoman);
            own.occupantIds.Add(oldMan.Id);
            own.occupantIds.Add(oldWoman.Id);
            var son = Person(38, Gender.Male, oldWoman, oldMan);
            child.occupantIds.Add(son.Id);

            for (int day = 0; day < 60 && _sim.Housing.HomeOf(oldMan.Id) == own; day++) _sim.Housing.AssignHomes();
            Assert.That(_sim.Housing.HomeOf(oldMan.Id), Is.SameAs(child));
            Assert.That(_sim.Housing.HomeOf(oldWoman.Id), Is.SameAs(child));
        }
    }
}
