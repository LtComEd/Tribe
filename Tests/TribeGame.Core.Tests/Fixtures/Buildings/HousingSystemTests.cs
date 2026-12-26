using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="HousingSystem"/>: moving in, heating,
    /// eating from and restocking a home.
    /// </summary>
    [TestFixture]
    public class HousingSystemTests : CoreTestBase
    {
        SimulationContext _sim;
        BuildingData _hut;

        [SetUp]
        public void SetUp()
        {
            // A December night: cold enough that the hut needs its fire.
            _sim = Sim().Size(20, 20).Calendar(new GameCalendar(23, 5, 12, 900)).Build();
            _hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(10, 10), skipResourceCheck: true);
        }

        Character Spawn(GridPos at) { return _sim.Tribe.Spawn(Sheet().Build(), at, withBrain: false); }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => { _sim.Housing.AssignHomes(); _sim.Housing.OnHour(); }, Throws.Nothing);
        }

        [Test]
        public void FinishingAHome_MovesPeopleIn_UpToFourAdults()
        {
            var people = new List<Character>();
            for (int i = 0; i < 6; i++) people.Add(Spawn(new GridPos(2 + i, 3)));

            _sim.Construction.Complete(_hut);

            Assert.That(_hut.occupantIds.Count, Is.EqualTo(_sim.Construction.Catalog.Get(BuildingType.Hut).adultLimit));
            Assert.That(_sim.Housing.HomeOf(people[0].Id), Is.SameAs(_hut));
        }

        [Test]
        public void UnfinishedHome_TakesNobody()
        {
            Spawn(new GridPos(3, 3));
            _sim.Housing.AssignHomes();
            Assert.That(_hut.occupantIds, Is.Empty);
        }

        [Test]
        public void FireBurns_OnlyWhileSomeoneIsHome()
        {
            Spawn(new GridPos(3, 3));                 // a tenant, out and about
            _sim.Construction.Complete(_hut);
            _hut.AddStored(ResourceType.Wood, 20f);

            _sim.Housing.OnHour();
            Assert.That(_hut.GetStored(ResourceType.Wood), Is.EqualTo(20f), "nobody home");
            Assert.That(_hut.heatingC, Is.EqualTo(0f));

            Spawn(_hut.position);                     // a second tenant, at home
            _sim.Housing.AssignHomes();
            _sim.Housing.OnHour();

            Assert.That(_hut.GetStored(ResourceType.Wood), Is.LessThan(20f));
            Assert.That(_hut.heatingC, Is.GreaterThan(0f));
            Assert.That(_sim.Senses.Temperature.AirTemperatureC(_hut.position),
                        Is.GreaterThan(_sim.Senses.Temperature.OutdoorC(_hut.position) + 6f), "warmer than insulation alone");
        }

        [Test]
        public void DeadTenant_MovesOut()
        {
            var c = Spawn(new GridPos(3, 3));
            _sim.Construction.Complete(_hut);
            c.Die("test");
            Assert.That(_hut.occupantIds.Contains(c.Id), Is.False);
        }

        [Test]
        public void Restock_FillsFromTheTribeStore_WithinCarryAndTargets()
        {
            Spawn(new GridPos(3, 3));
            Spawn(new GridPos(4, 3));
            _sim.Construction.Complete(_hut);
            _sim.Dump.Add(ResourceType.Berries, 100f);
            _sim.Dump.Add(ResourceType.Wood, 100f);

            Assert.That(_sim.Housing.NeedsSupplies(_hut), Is.True);
            float moved = _sim.Housing.Restock(_hut, 20f);

            Assert.That(moved, Is.EqualTo(20f).Within(1e-3f));
            Assert.That(_sim.Dump.GetAmount(ResourceType.Berries) + _sim.Dump.GetAmount(ResourceType.Wood),
                        Is.EqualTo(180f).Within(1e-3f), "taken from the store");

            for (int i = 0; i < 10; i++) _sim.Housing.Restock(_hut, 20f);
            Assert.That(_sim.Housing.FoodStored(_hut), Is.EqualTo(_sim.Housing.FoodTarget(_hut)).Within(1e-3f));
            Assert.That(_hut.GetStored(ResourceType.Wood), Is.EqualTo(_sim.Housing.WoodTarget(_hut)).Within(1e-3f));
            Assert.That(_sim.Housing.NeedsSupplies(_hut), Is.False);
        }

        [Test]
        public void EatingAtHome_UsesTheHomeStock()
        {
            var c = Spawn(new GridPos(3, 3));
            _sim.Construction.Complete(_hut);
            _hut.AddStored(ResourceType.Berries, 3f);
            c.Sheet.Hunger = 20f;

            Assert.That(_sim.Housing.TryEatAtHome(_hut, c.Sheet), Is.True);
            Assert.That(_hut.GetStored(ResourceType.Berries), Is.EqualTo(2f));
            Assert.That(c.Sheet.Hunger, Is.GreaterThan(20f));
        }
    }
}
