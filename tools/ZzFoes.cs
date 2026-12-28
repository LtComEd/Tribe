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
        [TestCase(3)] [TestCase(7)] [TestCase(11)]
        public void SecondYear(int seed)
        {
            System.Console.WriteLine("start");
            var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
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
                on.EventLog.Added += e => { if (e.category == LogCategory.Strange || e.code == "life.death") System.Console.WriteLine("Q seed " + seed + " " + (foes ? "FOES " : "none ") + e); };
                on.Diagnostics.Added += e => { if (e.code.StartsWith("sign.")) System.Console.WriteLine("Q seed " + seed + " truth " + e); };
                for (int k = 1; k <= 12; k++) { on.AdvanceHours(year / 12); Line(seed, foes ? "FOES" : "none", k, on); }
                foreach (var g in on.EventLog.Entries.Where(e => e.code == "person.woken").GroupBy(e => e.code))
                    System.Console.WriteLine("Q seed " + seed + " " + foes + " " + g.Key + " " + g.Count() + " (last " + on.EventLog.Count + " entries)");
            }
            Config.Dungeon.foes.enabled = true;
        }

        static void Line(int seed, string what, int step, SimulationContext sim)
        {
            System.Console.WriteLine("Q seed " + seed + " " + what + " step " + step + " " + sim.Calendar.GetDateString()
                + " | alive " + sim.Tribe.Members.Count(m => m.IsAlive) + " graves " + sim.Burials.Graves.Count
                + " rest " + (int)sim.Tribe.Members.Average(m => m.Sheet.Rest)
                + " | food shown " + (int)sim.Stocks.Measure().food + " days " + (int)sim.Food.Days
                + " | stolen value share " + (sim.Dungeon.Stolen.Sum(s => s.value) / (sim.Food.Total + sim.Dungeon.Stolen.Sum(s => s.value))).ToString("F2")
                + " units " + (int)sim.Dungeon.Stolen.Sum(s => s.amount) + " | herds " + sim.Herds.Positions.Count);
        }
    }
}
