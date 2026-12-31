// What the foes do to a village: the year after the first winter, played twice
// from the same day-150 save, once without foes and once with them. Copy into
// the tests, run, delete (as ZzYear.cs). Seeds 7 and 11 take about 30-60 minutes each.
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture, Explicit("tool: the second year with and without foes")]
    public class ZzFoes : CoreTestBase
    {
        // The foe is the map's own ("") or that of the kind named.
        [TestCase(3, "")] [TestCase(7, "CaveMouth")] [TestCase(11, "GiantTree")]
        [TestCase(7, "OldGraveyard")] [TestCase(11, "SunkenCrypt")]
        public void SecondYear(int seed, string foe)
        {
            System.Console.WriteLine("start");
            var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
            sim.WorldSeed = seed;     // the entrances depend on it
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
            sim.Tribe.Settle(sim.Planner.ChooseStart(), 12, Config.Individuals.generation.parsedStartingStock);
            int year = GameCalendar.PlayedDaysPerYear * GameCalendar.HoursPerDay;
            sim.AdvanceHours(year);
            Line(seed, "year 1", 0, sim);
            var json = new TestJsonSerializer();
            string save = json.ToJson(SaveGameMapper.Capture(sim, "foes", new System.DateTime(2026, 1, 1)));

            foreach (bool foes in new[] { false, true })
            {
                Config.Dungeon.foes.enabled = foes;
                var on = SaveGameMapper.Restore(json.FromJson<SaveGame>(save), Config, Log);
                if (foe != "") { var first = on.Dungeon.Entrances[0]; first.config = Config.Dungeon.entrances.First(x => x.type == foe); first.type = first.config.parsedType; }
                on.EventLog.Added += e => { if (e.category == LogCategory.Strange || e.code == "life.death") System.Console.WriteLine("Q seed " + seed + " " + (foes ? "FOES " : "none ") + e); };
                on.Diagnostics.Added += e => { if (e.code.StartsWith("sign.")) System.Console.WriteLine("Q seed " + seed + " truth " + e); };
                var speech = new SpeechSystem(on, Config.Speech);   // it only watches
                int said = 0, strange = 0;
                speech.Said += u =>
                {
                    said++;
                    if (Config.Speech.elder.subjects.Any(s => s.name == "Strange things" && s.topics.Contains(u.topic))) strange++;
                };
                for (int k = 1; k <= 12; k++) { on.AdvanceHours(year / 12); Line(seed, foes ? "FOES" : "none", k, on); }
                speech.Detach();
                System.Console.WriteLine("Q seed " + seed + " " + foes + " said " + said + " about strange things " + strange);
                foreach (var s in on.ElderBook.Subjects)
                {
                    System.Console.WriteLine("Q seed " + seed + " " + foes + " ELDER " + s.name + " " + on.ElderBook.About(s).Count);
                    foreach (var n in on.ElderBook.About(s)) System.Console.WriteLine("Q   [" + n.date + "] " + n.speaker + ": " + n.text + " / " + n.answer + " x" + n.times);
                }
                foreach (var g in on.EventLog.Entries.Where(e => e.code == "person.woken").GroupBy(e => e.code))
                    System.Console.WriteLine("Q seed " + seed + " " + foes + " " + g.Key + " " + g.Count() + " (last " + on.EventLog.Count + " entries)");
            }
            Config.Dungeon.foes.enabled = true;
        }

        /// The worst case: thieves from the first day, while food is lean before the first harvest.
        [TestCase(7)] [TestCase(11)]
        public void ThievesFromTheStart(int seed)
        {
            System.Console.WriteLine("start");
            Config = TestConfig.LoadFresh();
            Config.Dungeon.foes.firstDay = 0;
            foreach (var e in Config.Dungeon.entrances) e.signs = Config.Dungeon.entrances.First(x => x.type == "CaveMouth").signs;
            var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
            sim.WorldSeed = seed;
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
            sim.Tribe.Settle(sim.Planner.ChooseStart(), 12, Config.Individuals.generation.parsedStartingStock);
            sim.EventLog.Added += e => { if (e.code == "sign.theft" || e.code == "life.death") System.Console.WriteLine("Q seed " + seed + " " + e); };
            for (int k = 1; k <= 12; k++) { sim.AdvanceHours(GameCalendar.PlayedDaysPerYear * 2); Line(seed, "EARLY", k, sim); }
        }

        static void Line(int seed, string what, int step, SimulationContext sim)
        {
            System.Console.WriteLine("Q seed " + seed + " " + what + " step " + step + " " + sim.Calendar.GetDateString()
                + " | alive " + sim.Tribe.Members.Count(m => m.IsAlive) + " graves " + sim.Burials.Graves.Count
                + " rest " + (int)sim.Tribe.Members.Average(m => m.Sheet.Rest)
                + " | food shown " + (int)sim.Stocks.Measure().food + " days " + (int)sim.Food.Days
                + " | stolen value share " + (sim.Dungeon.Stolen.Sum(s => s.value) / (sim.Food.Total + sim.Dungeon.Stolen.Sum(s => s.value))).ToString("F2")
                + " units " + (int)sim.Dungeon.Stolen.Sum(s => s.amount) + " | battle " + string.Join(" ", sim.Tribe.Members.Where(m => m.Sheet.IsAdult).Select(m => m.Sheet.BattleExperience.ToString("0")).ToArray())
                + (System.Environment.GetEnvironmentVariable("CAREERS") == null ? "" : " | careers " + string.Join(", ", sim.Tribe.Members.Where(m => m.Sheet.IsAdult).Select(m => { var k = ClassRules.ClassOf(m.Sheet); return ClassRules.Level(m.Sheet) + " " + (k != null ? k.id : "settler") + " " + m.Sheet.Career.minutes / 60 + "h"; }).ToArray()))
                + (sim.Emissary.IsHere ? " | EMISSARY " + sim.Emissary.Why : "") + " | herds " + sim.Herds.Positions.Count + " | " + Plants(sim));
        }

        /// Trees and berry bushes within 45 tiles of the camp, living and dead.
        static string Plants(SimulationContext sim)
        {
            int trees = 0, bushes = 0, deadTrees = 0, deadBushes = 0;
            var c = sim.Planner.CampCentre.Value;
            for (int x = c.x - 45; x <= c.x + 45; x++)
                for (int y = c.y - 45; y <= c.y + 45; y++)
                {
                    var t = sim.Grid.GetTile(x, y);
                    if (t == null) continue;
                    foreach (var r in t.resources)
                        if (r.IsBush) bushes++; else if (r.IsLivingPlant) trees++;
                        else if (r.stage == PlantStage.DeadTree) deadTrees++; else if (r.stage == PlantStage.DeadBush) deadBushes++;
                }
            return "trees " + trees + " dead " + deadTrees + " bushes " + bushes + " dead " + deadBushes;
        }
    }
}
