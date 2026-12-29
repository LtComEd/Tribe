using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for the small fixes of 20 Dec 2026: healing clears
    /// Wounded, Safety recovers, one seed for world and run, no repeated first
    /// names, sites built in plan order, shelf lives for fish, mushrooms and herbs.
    /// </summary>
    [TestFixture]
    public class SmallFixesTests : CoreTestBase
    {
        [Test]
        public void Healing_ClearsWounded_OnceHealthIsFull()
        {
            var s = Sheet().Age(25).Build();
            s.AddStatus(StatusEffect.Wounded);
            s.Hunger = 90f; s.Rest = 90f; s.Thirst = 0f;
            s.CurrentHP = s.MaxHP - 1;
            int days = 0;
            while (s.CurrentHP < s.MaxHP && days < 100) { LifecycleRules.ApplyDailyHealing(s, s.Species); days++; }
            Assert.That(s.CurrentHP, Is.EqualTo(s.MaxHP));
            Assert.That(s.HasStatus(StatusEffect.Wounded), Is.False);
        }

        [Test]
        public void Healing_GivesBackATenthOfFullHealth_AWeek()
        {
            var s = Sheet().Age(25).Build();
            s.Hunger = 90f; s.Rest = 90f; s.Thirst = 0f;
            s.CurrentHP = 1;
            for (int day = 0; day < 5 * 7; day++) LifecycleRules.ApplyDailyHealing(s, s.Species);
            Assert.That(s.CurrentHP + s.Healing, Is.EqualTo(1f + s.MaxHP * 0.5f).Within(0.01f));
            s.Hunger = 10f;
            float before = s.CurrentHP + s.Healing;
            LifecycleRules.ApplyDailyHealing(s, s.Species);
            Assert.That(s.CurrentHP + s.Healing, Is.EqualTo(before), "the hungry don't heal");
        }

        [Test]
        public void Safety_Recovers_HourByHour()
        {
            var s = Sheet().Age(25).Build();
            s.Safety = 40f;
            NeedsRules.ApplyHour(s, false, false, s.Species, Config.Individuals.thresholds);
            Assert.That(s.Safety, Is.EqualTo(40f + s.Species.needsDecay.safetyRecover).Within(0.001f));
            Assert.That(s.Species.needsDecay.safetyRecover, Is.GreaterThan(0f));
        }

        [Test]
        public void TheWorldSeed_AlsoSeedsTheRun()
        {
            var a = Sim().Size(5, 5).Random(new SeededRandom(42)).Build(); a.SeedFromWorld(1234);
            var b = Sim().Size(5, 5).Random(new SeededRandom(7)).Build();  b.SeedFromWorld(1234);
            var c = Sim().Size(5, 5).Random(new SeededRandom(42)).Build(); c.SeedFromWorld(99);
            var ra = (SeededRandom)a.Random; var rb = (SeededRandom)b.Random; var rc = (SeededRandom)c.Random;
            uint x = ra.NextUInt();
            Assert.That(rb.NextUInt(), Is.EqualTo(x));
            Assert.That(rc.NextUInt(), Is.Not.EqualTo(x));
            Assert.That(a.WorldSeed, Is.EqualTo(1234));
        }

        [Test]
        public void Settlers_HaveFirstNamesOfTheirOwn()
        {
            var sim = Sim().Size(40, 40).Build();
            sim.Tribe.Settle(new GridPos(20, 20), 12);
            var names = sim.Tribe.Members.Select(m => m.Sheet.firstName).ToList();
            Assert.That(names.Distinct().Count(), Is.EqualTo(names.Count), string.Join(", ", names.ToArray()));
        }

        [Test]
        public void ANewborn_IsNotNamedAfterALivingMember()
        {
            var sim = Sim().Size(20, 20).Build();
            var mother = sim.Tribe.Spawn(Sheet().Age(25).Female().Build(), new GridPos(5, 5));
            var girls = mother.Sheet.Species.names.female;
            for (int i = 0; i < girls.Length - 1; i++)   // every girl's name but the last is taken
                sim.Tribe.Spawn(Sheet().Age(30).Female().Named(girls[i]).Build(), new GridPos(6 + i % 5, 6 + i / 5));
            var taken = new HashSet<string>(sim.Tribe.Members.Select(m => m.Sheet.firstName));
            for (int i = 0; i < 20; i++)
            {
                var baby = sim.Tribe.Factory.CreateNewborn(mother.Sheet, null);
                if (baby.gender == Gender.Female) Assert.That(baby.firstName, Is.EqualTo(girls[girls.Length - 1]));
                Assert.That(taken.Contains(baby.firstName), Is.False, baby.firstName + " is taken");
            }
        }

        [Test]
        public void SitesAreBuiltInPlanOrder_NotNearestFirst()
        {
            var sim = Sim().Size(40, 40).Build();
            var first  = sim.Construction.PlaceBuilding(BuildingType.Woodpile, new GridPos(30, 30), skipResourceCheck: true);
            var second = sim.Construction.PlaceBuilding(BuildingType.Butchery, new GridPos(4, 4), skipResourceCheck: true);
            first.awaitingMaterials = second.awaitingMaterials = false;
            sim.BuildingTasks.Refresh();
            var t1 = sim.Tasks.All.First(t => t.kind == GameTaskKind.Build && t.targetBuildingId == first.id);
            var t2 = sim.Tasks.All.First(t => t.kind == GameTaskKind.Build && t.targetBuildingId == second.id);
            var carpenter = Sheet().Age(30).Build();
            var at = new GridPos(5, 5);   // right next to the later site, 35 tiles from the first
            float far = GridPos.Distance(at, first.position) - GridPos.Distance(at, second.position);
            Assert.That(t1.priority - t2.priority, Is.EqualTo(Config.Individuals.tasks.siteOrderPenalty).Within(0.001f));
            Assert.That(sim.Tasks.Score(t1, carpenter, at) > sim.Tasks.Score(t2, carpenter, at),
                        Is.EqualTo(Config.Individuals.tasks.siteOrderPenalty > far * Config.Individuals.tasks.distancePenalty));
        }

        [Test]
        public void EveryKindOfLand_HasSomeLooseStone()
        {
            var sim = Sim().Size(200, 200).Build();
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(5), 5, Log).GenerateAll(sim.Grid);
            var tiles = new Dictionary<TileType, int>(); var stony = new Dictionary<TileType, int>();
            for (int x = 0; x < 200; x++)
                for (int y = 0; y < 200; y++)
                {
                    var t = sim.Grid.GetTile(x, y);
                    int n; tiles.TryGetValue(t.type, out n); tiles[t.type] = n + 1;
                    if (t.resources.Any(r => r.resourceType == ResourceType.Stone && r.quantity <= 10f))
                    { stony.TryGetValue(t.type, out n); stony[t.type] = n + 1; }
                }
            foreach (var t in new[] { TileType.Grass, TileType.Forest, TileType.Sand, TileType.Swamp, TileType.Desert, TileType.Snow })
            {
                int all; if (!tiles.TryGetValue(t, out all) || all < 300) continue;   // too rare on this map to count
                int some; stony.TryGetValue(t, out some);
                Assert.That(some, Is.GreaterThan(0), t + " has no loose stone (" + all + " tiles)");
            }
            int grass; stony.TryGetValue(TileType.Grass, out grass);
            Assert.That(grass / (float)tiles[TileType.Grass], Is.EqualTo(0.04f).Within(0.015f), "about 4 % of grass tiles");
        }

        [Test]
        public void TheSettlersBringSomeStone()
        {
            var stock = Config.Individuals.generation.parsedStartingStock;
            Assert.That(stock[ResourceType.Stone], Is.GreaterThanOrEqualTo(12f), "enough for the well");
            Assert.That(stock[ResourceType.Stone], Is.LessThanOrEqualTo(30f), "but not much more");
        }

        [Test]
        public void Fish_Mushrooms_AndHerbs_Spoil()
        {
            Assert.That(Config.GetItem(ResourceType.Fish).shelfLifeDays, Is.GreaterThan(0));
            Assert.That(Config.GetItem(ResourceType.Mushrooms).shelfLifeDays, Is.GreaterThan(Config.GetItem(ResourceType.Fish).shelfLifeDays));
            Assert.That(Config.GetItem(ResourceType.Herbs).shelfLifeDays, Is.GreaterThan(Config.GetItem(ResourceType.Mushrooms).shelfLifeDays));
        }
    }
}
