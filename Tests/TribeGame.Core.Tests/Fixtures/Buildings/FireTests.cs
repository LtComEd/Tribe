using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// The camp fire burns firewood and keeps the tiles around it warm.
    [TestFixture]
    public class FireTests : CoreTestBase
    {
        SimulationContext InWinter(int hour)
        {
            return Sim().Size(30, 30).Calendar(new GameCalendar(hour, 10, 1, 900)).Build();   // 10 January
        }

        BuildingData Fire(SimulationContext sim)
        {
            var fire = sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(15, 15), skipResourceCheck: true);
            sim.Construction.Complete(fire);
            return fire;
        }

        [Test]
        public void ALitFire_KeepsTheTilesAround_AtFifteenDegrees_EvenInWinter()
        {
            var sim = InWinter(2);
            var fire = Fire(sim);
            var near = new GridPos(17, 15);
            var far = new GridPos(25, 25);
            Assert.That(sim.Senses.Temperature.AirTemperatureC(far), Is.LessThan(15f), "a cold winter night");
            Assert.That(sim.Senses.Temperature.AirTemperatureC(near), Is.LessThan(15f), "no wood: no warmth");

            fire.AddStored(ResourceType.Wood, 20f);
            Assert.That(sim.Senses.Temperature.AirTemperatureC(near), Is.GreaterThanOrEqualTo(15f));
            Assert.That(sim.Senses.Temperature.AirTemperatureC(far), Is.LessThan(15f));
        }

        [Test]
        public void TheFire_BurnsItsWood_ThenGoesOut()
        {
            var sim = InWinter(2);
            var fire = Fire(sim);
            var def = sim.Construction.Catalog.Get(BuildingType.CampFire);
            fire.AddStored(ResourceType.Wood, def.fuelPerHour * 3f);
            sim.AdvanceHours(2);
            Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(def.fuelPerHour).Within(0.01f));
            sim.AdvanceHours(2);
            Assert.That(fire.GetStored(ResourceType.Wood), Is.EqualTo(0f));
            Assert.That(FireSystem.IsLit(fire, def), Is.False);
        }

        [Test]
        public void ALowFire_IsFedBySomeoneWithoutAJob()
        {
            var sim = InWinter(9);
            var fire = Fire(sim);
            var pile = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(4, 4), skipResourceCheck: true);
            sim.Construction.Complete(pile);
            pile.AddStored(ResourceType.Wood, 200f);
            sim.BuildingTasks.Refresh();
            var task = sim.Tasks.Find(t => t.kind == GameTaskKind.Supply && t.targetBuildingId == fire.id);
            Assert.That(task, Is.Not.Null);
            Assert.That(task.requiredJob, Is.EqualTo(JobType.Idle));

            sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(8, 8));
            for (int i = 0; i < 6 * 60 && fire.GetStored(ResourceType.Wood) < 10f; i++) sim.Tick();
            Assert.That(fire.GetStored(ResourceType.Wood), Is.GreaterThanOrEqualTo(10f));
            Assert.That(pile.GetStored(ResourceType.Wood), Is.LessThan(200f));
        }
    }
}
