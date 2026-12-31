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
            Config.Individuals.troubles.waitDays = 100000;    // telling what is held up only fills the chronicle
            var start = sim.Planner.ChooseStart();
            sim.Tribe.Settle(start, 12, Config.Individuals.generation.parsedStartingStock);
            sim.AdvanceHours(Days * GameCalendar.HoursPerDay);

            var save = SaveGameMapper.Capture(sim, "fingerprint", new System.DateTime(2026, 1, 1));
            // The save also holds a hash of the config text. Here it is always the one of the first
            // baseline (25 Dec), so that a new sentence or comment in a JSON file doesn't count as a change.
            save.configFingerprint = "6fd3b5f59fb39d2a";
            string json = new TestJsonSerializer().ToJson(save);
            // The same game as a format 8 save, without the dungeon and the elder's book: comparable with the baseline of
            // 25 Dec as long as no foe has stirred (dungeon.json foes.firstDay is after these 60 days).
            save.dungeon = null;
            save.elderBook = null;
            save.fights = null;
            foreach (var m in save.tribe.members) m.sheet.career = null;
            foreach (var s in save.tribe.departed ?? new SheetSnapshot[0]) s.career = null;
            save.emissary = null;
            save.troubles = null;
            save.formatVersion = save.summary.formatVersion = 8;
            string json8 = new TestJsonSerializer().ToJson(save).Replace(",\"dungeon\":null", "").Replace("\"dungeon\":null,", "")
                .Replace(",\"elderBook\":null", "").Replace("\"elderBook\":null,", "")
                .Replace(",\"healing\":0", "").Replace("\"healing\":0,", "")
                .Replace(",\"fights\":null", "").Replace("\"fights\":null,", "")
                .Replace(",\"battleExperience\":0", "").Replace("\"battleExperience\":0,", "")
                .Replace(",\"career\":null", "").Replace("\"career\":null,", "")
                .Replace(",\"emissary\":null", "").Replace("\"emissary\":null,", "")
                .Replace(",\"troubles\":null", "").Replace("\"troubles\":null,", "");
            System.Console.WriteLine("Q seed " + seed + " start " + start + " hash " + Hash(json) + " len " + json.Length
                + " format8 " + Hash(json8) + " len " + json8.Length
                + " alive " + sim.Tribe.Members.Count(m => m.IsAlive)
                + " buildings " + sim.Grid.Buildings.Count()
                + " diag " + sim.Diagnostics.Entries.Count);
        }

        static string Hash(string text)
        {
            ulong h = 14695981039346656037UL;                 // FNV-1a 64
            foreach (char c in text) { h ^= c; h *= 1099511628211UL; }
            return h.ToString("x16");
        }
    }
}
