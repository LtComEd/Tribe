// Determinism fingerprint: a whole game, run headless, hashed.
//
// Use it around a change that must not alter behaviour (a refactor):
//   1. copy this file to Tests/TribeGame.Core.Tests/ZzFingerprint.cs
//   2. /tmp/runtests.sh "-run:TribeGame.Core.Tests.ZzFingerprint" 40 "^Q|Tests run"   → note the lines
//   3. make the change, run step 2 again: every Q line must be identical
//   4. delete the file again (it is a tool, not part of the suite)
//
// A change that is meant to alter behaviour changes the hash; then compare
// the other numbers (alive, buildings, diagnostics) for sense instead.
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture, Explicit("tool: determinism fingerprint")]
    public class ZzFingerprint : CoreTestBase
    {
        const int MapSize = 200;
        const int Days    = 60;

        [TestCase(7)]
        [TestCase(11)]
        public void Fingerprint(int seed)
        {
            System.Console.WriteLine("start");   // NUnit 2.6 prefixes a test's first line with "."
            var sim = Sim().Size(MapSize, MapSize).Random(new SeededRandom(seed)).AtHour(6).Build();
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
            var start = sim.Planner.ChooseStart();
            sim.Tribe.Settle(start, 12, Config.Individuals.generation.parsedStartingStock);
            sim.AdvanceHours(Days * GameCalendar.HoursPerDay);

            var save = SaveGameMapper.Capture(sim, "fingerprint", new System.DateTime(2026, 1, 1));
            // The save also holds a hash of the config text. Here it is always the one of the first
            // baseline (25 Dec), so that a new sentence or comment in a JSON file doesn't count as a change.
            save.configFingerprint = "6fd3b5f59fb39d2a";
            string json = new TestJsonSerializer().ToJson(save);
            ulong h = 14695981039346656037UL;                 // FNV-1a 64
            foreach (char c in json) { h ^= c; h *= 1099511628211UL; }
            System.Console.WriteLine("Q seed " + seed + " start " + start + " hash " + h.ToString("x16") + " len " + json.Length
                + " alive " + sim.Tribe.Members.Count(m => m.IsAlive)
                + " buildings " + sim.Grid.Buildings.Count()
                + " diag " + sim.Diagnostics.Entries.Count);
        }
    }
}
