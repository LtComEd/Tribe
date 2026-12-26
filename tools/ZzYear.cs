using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture, Explicit("tool: a played year, for normal ranges")]
    public class ZzYear : CoreTestBase
    {
        [TestCase(3)] [TestCase(7)] [TestCase(11)]
        public void Year(int seed)
        {
            System.Console.WriteLine("start");
            var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
            var start = sim.Planner.ChooseStart();
            sim.Tribe.Settle(start, 12, Config.Individuals.generation.parsedStartingStock);
            int steps = 12, hours = GameCalendar.PlayedDaysPerYear * GameCalendar.HoursPerDay / steps;
            for (int k = 1; k <= steps; k++)
            {
                sim.AdvanceHours(hours);
                var st = sim.Stocks.Measure();
                var built = sim.Grid.Buildings.Where(b => b.isConstructed).GroupBy(b => b.buildingType)
                               .Select(g => g.Key + " " + g.Count());
                System.Console.WriteLine("Q seed " + seed + " step " + k + " " + sim.Calendar
                    + " | alive " + sim.Tribe.Members.Count(m => m.IsAlive)
                    + " children " + sim.Tribe.Members.Count(m => m.IsAlive && !m.Sheet.IsAdult)
                    + " graves " + sim.Burials.Graves.Count
                    + " | food " + (int)st.food + " wood " + (int)st.wood + " clay " + (int)st.clay
                    + " | built " + string.Join(", ", built));
            }
            foreach (var g in sim.EventLog.Entries.GroupBy(e => e.code).OrderByDescending(g => g.Count()).Take(25))
                System.Console.WriteLine("Q seed " + seed + " chronicle " + g.Key + " " + g.Count());
            foreach (var g in sim.Diagnostics.Entries.GroupBy(e => e.level + " " + e.code).OrderByDescending(g => g.Count()))
                System.Console.WriteLine("Q seed " + seed + " diag " + g.Key + " " + g.Count());
        }
    }
}
