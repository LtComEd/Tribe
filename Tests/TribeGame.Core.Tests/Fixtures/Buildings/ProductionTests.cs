using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Recipes: <see cref="ProductionRules"/>, butchering at the butchery
    /// (WorkBehaviour) and cooking at home (HousingSystem).
    /// </summary>
    [TestFixture]
    public class ProductionTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(20, 20).AtHour(10).Build();
        }

        RecipeConfig Recipe(string name)
        {
            foreach (var r in _sim.Config.Recipes) if (r.name == name) return r;
            return null;
        }

        [Test]
        public void Rules_AreLimitedByInputAndWood()
        {
            var cooking = Recipe("Cooking");
            Assert.That(ProductionRules.InputForHour(cooking, 1f, 100f, 100f), Is.EqualTo(cooking.inputPerHour));
            Assert.That(ProductionRules.InputForHour(cooking, 1f, 1f, 100f),   Is.EqualTo(1f), "little meat");
            Assert.That(ProductionRules.InputForHour(cooking, 1f, 100f, 0.5f), Is.EqualTo(0.5f / cooking.woodPerInput), "little wood");
            Assert.That(ProductionRules.InputForHour(cooking, 1f, 100f, 0f),   Is.EqualTo(0f), "no wood, no cooking");
        }

        BuildingData Butchery()
        {
            var shop = _sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(5, 5), skipResourceCheck: true);
            _sim.Construction.Complete(shop);
            return shop;
        }

        BuildingData FoodPile()
        {
            var pile = _sim.Construction.PlaceBuilding(BuildingType.FoodStockpile, new GridPos(12, 12), skipResourceCheck: true);
            _sim.Construction.Complete(pile);
            return pile;
        }

        [Test]
        public void TheButchery_HoldsAWeekOfButcherWork()
        {
            var shop = Butchery();
            var r    = Recipe("Butchering");
            float week = 7f * r.inputPerHour * _sim.Config.Individuals.labour.jobHoursPerDay;
            Assert.That(_sim.Stockpiles.Capacity(shop), Is.EqualTo(week).Within(1e-3f));

            Assert.That(_sim.Stockpiles.HandIn(shop, ResourceType.WildGame, week + 30f), Is.EqualTo(week).Within(1e-3f));
            Assert.That(_sim.Stockpiles.Room(shop), Is.EqualTo(0f));
            Assert.That(_sim.Dump.GetAmount(ResourceType.WildGame), Is.EqualTo(0f), "kept at the butchery, not the store");
        }

        [Test]
        public void TheButchery_AsksItsButcherToWork_AndToCarryTheMeat()
        {
            var shop = Butchery();
            var pile = FoodPile();
            shop.AddStored(ResourceType.WildGame, 10f);
            var butcher = _sim.Tribe.Spawn(Sheet().Age(30).Job(JobType.Butcher).Build(), new GridPos(4, 4));
            var hauler  = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(6, 5));

            _sim.BuildingTasks.Refresh();
            var work = new List<GameTask>(_sim.Tasks.All).Find(t => t.kind == GameTaskKind.Process);
            Assert.That(work, Is.Not.Null);
            Assert.That(work.requiredJob, Is.EqualTo(JobType.Butcher));

            var r = Recipe("Butchering");
            for (int i = 0; i < 4 * 60 && shop.GetStored(ResourceType.RawMeat) <= 0f; i++) _sim.Tick();
            float used = 10f - shop.GetStored(ResourceType.WildGame);
            Assert.That(used, Is.GreaterThan(0f), "the butcher worked");
            Assert.That(shop.GetStored(ResourceType.RawMeat) + _sim.Dump.GetAmount(ResourceType.RawMeat),
                        Is.EqualTo(used * r.outputPerInput).Within(0.01f), "the meat waits at the butchery");

            for (int i = 0; i < 8 * 60 && pile.GetStored(ResourceType.RawMeat) <= 0f; i++) _sim.Tick();
            Assert.That(pile.GetStored(ResourceType.RawMeat), Is.GreaterThan(0f), "the butcher carried meat to the food pile");
            Assert.That(butcher.Sheet.isAlive && hauler.Sheet.isAlive, Is.True);
        }

        [Test]
        public void AButcheryWithRoom_AsksHuntersForGame_AndStopsWhenFull()
        {
            var shop = Butchery();
            _sim.BuildingTasks.Refresh();
            var supply = new List<GameTask>(_sim.Tasks.All).Find(t => t.kind == GameTaskKind.Supply && t.targetBuildingId == shop.id);
            Assert.That(supply, Is.Not.Null);
            Assert.That(supply.requiredJob, Is.EqualTo(JobType.Hunter));

            shop.AddStored(ResourceType.WildGame, _sim.Stockpiles.Capacity(shop));
            _sim.Tasks.OnHour();
            Assert.That(supply.status, Is.EqualTo(GameTaskStatus.Done), "full: no more game wanted");
        }

        [Test]
        public void TheFoodPile_TakesAllFood_ButUnbutcheredGame()
        {
            var pile = FoodPile();
            foreach (var food in new[] { ResourceType.Berries, ResourceType.Mushrooms, ResourceType.Herbs, ResourceType.Fish,
                                         ResourceType.RawMeat, ResourceType.CookedMeat, ResourceType.Bread })
                Assert.That(_sim.Stockpiles.Takes(pile, food), Is.True, food.ToString());
            Assert.That(_sim.Stockpiles.Takes(pile, ResourceType.WildGame), Is.False, "game goes to the butchery");
            Assert.That(_sim.Stockpiles.Takes(pile, ResourceType.Wood), Is.False);
        }

        [Test]
        public void Hunters_StopHuntingGame_WhileTheButcheryIsFull()
        {
            var shop = Butchery();
            GridBuilder.AddResource(_sim.Grid, 3, 3, ResourceType.WildGame, 500f, 0f);
            GridBuilder.AddResource(_sim.Grid, 4, 3, ResourceType.Berries, 500f, 0f);
            var body  = new FakeCharacterBody(new GridPos(2, 2));
            var agent = new BrainAgent(Sheet().Age(30).Job(JobType.Hunter).Build(), body, _sim);
            var work  = new WorkBehaviour(agent);

            Assert.That(work.TryStart(), Is.True);
            Assert.That(agent.CurrentTask.resource, Is.EqualTo(ResourceType.WildGame), "room at the butchery: hunt");

            agent.ClearTask();
            shop.AddStored(ResourceType.WildGame, _sim.Stockpiles.Capacity(shop));
            Assert.That(work.TryStart(), Is.True);
            Assert.That(agent.CurrentTask.resource, Is.Not.EqualTo(ResourceType.WildGame), "full: help with other work");
        }

        [Test]
        public void RawMeat_IsCookedAtHome_WithFirewood_WhenSomeoneIsIn()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            _sim.Construction.Complete(hut);
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2), withBrain: false);   // a tenant who is out
            _sim.Housing.AssignHomes();
            hut.AddStored(ResourceType.RawMeat, 10f);
            hut.AddStored(ResourceType.Wood, 10f);

            _sim.Housing.Cook(hut);
            Assert.That(hut.GetStored(ResourceType.CookedMeat), Is.EqualTo(0f), "nobody home");

            var home = _sim.Tribe.Spawn(Sheet().Age(30).Build(), hut.position, withBrain: false);
            _sim.Housing.AssignHomes();
            Assert.That(hut.occupantIds.Contains(home.Id), Is.True);
            _sim.Housing.Cook(hut);

            float cooked = hut.GetStored(ResourceType.CookedMeat);
            Assert.That(cooked, Is.GreaterThan(0f));
            Assert.That(hut.GetStored(ResourceType.RawMeat), Is.EqualTo(10f - cooked).Within(1e-3f));
            Assert.That(hut.GetStored(ResourceType.Wood), Is.LessThan(10f));
        }

        [Test]
        public void Homes_FetchRawMeatFirst_AndKeepCookingWood()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            _sim.Construction.Complete(hut);
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(2, 2), withBrain: false);
            _sim.Housing.AssignHomes();
            _sim.Dump.Add(ResourceType.RawMeat, 50f);
            _sim.Dump.Add(ResourceType.Berries, 50f);
            _sim.Dump.Add(ResourceType.Wood, 50f);

            Assert.That(_sim.Housing.HomeFoods(hut)[0], Is.EqualTo(ResourceType.RawMeat));
            Assert.That(_sim.Housing.WoodTarget(hut), Is.GreaterThanOrEqualTo(_sim.Config.Individuals.housing.cookingWood),
                        "cooking wood even when no heating is needed");

            var cargo = new Cargo();
            _sim.Housing.PickUp(hut, cargo, t => 100f, wood: false, food: true);
            Assert.That(cargo.Get(ResourceType.RawMeat), Is.GreaterThan(0f));
        }
    }
}
