// How the first fights go: one village after some days, played on from the same
// save with a raid by each kind of foe, several times. Copy into the tests of a
// throwaway copy, run with -run:TribeGame.Core.Tests.ZzFights and the grep "^Q".
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture, Explicit("tool: raids on a real village")]
    public class ZzFights : CoreTestBase
    {
        [TestCase(7, 25, 12)] [TestCase(11, 60, 12)]
        public void Raids(int seed, int days, int times)
        {
            var sim = Sim().Size(200, 200).Random(new SeededRandom(seed)).AtHour(6).Build();
            sim.WorldSeed = seed;
            new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null).GenerateAll(sim.Grid);
            sim.Tribe.Settle(sim.Planner.ChooseStart(), 12, Config.Individuals.generation.parsedStartingStock);
            // The village is kept in /tmp/tribe-raids: the first run takes minutes, the next ones seconds.
            string kept = "/tmp/tribe-raids/" + SaveGame.CurrentFormatVersion + "-" + seed + "-" + days + ".json";
            var json = new TestJsonSerializer();
            string save;
            if (System.IO.File.Exists(kept)) save = System.IO.File.ReadAllText(kept);
            else
            {
                sim.AdvanceHours(24 * days);
                save = json.ToJson(SaveGameMapper.Capture(sim, "x", new System.DateTime(2026, 1, 1)));
                System.IO.Directory.CreateDirectory("/tmp/tribe-raids");
                System.IO.File.WriteAllText(kept, save);
            }
            sim = SaveGameMapper.Restore(json.FromJson<SaveGame>(save), Config, Log);
            foreach (var kind in Config.Dungeon.entrances)
            {
                int come = 0, felled = 0, hurt = 0, down = 0, died = 0, seen = 0, blows = 0, hits = 0, fought = 0, fled = 0, astray = 0, minutes = 0, back = 0, fighting = 0, emissaries = 0;
                var why = new SortedDictionary<string, int>();
                float stolen = 0;
                for (int n = 0; n < times; n++)
                {
                    var on = SaveGameMapper.Restore(json.FromJson<SaveGame>(save), Config, Log);
                    (on.Random as SeededRandom).Reseed(seed * 1000 + n);
                    int late = (kind.attack.hourFrom + n % 3 - on.Calendar.Hour + 24) % 24;
                    on.AdvanceHours(late);
                    var e = on.Dungeon.Entrances[0]; e.type = kind.parsedType; e.config = kind; e.signs = 6;
                    int pop = on.Tribe.Members.Count(c => c.IsAlive);
                    float food = on.Food.Total;
                    int m = 0, first = -1, last = -1;
                    on.Fights.Struck += b => { blows++; if (b.damage > 0) hits++; if (first < 0) first = m; last = m; };
                    on.Diagnostics.Added += d =>
                    {
                        if (d.code != "raid.runs") return;
                        string w = d.text.Contains("hurt") ? "hurt" : d.text.Contains("one fell") ? "one fell" : "outnumbered";
                        int x; why.TryGetValue(w, out x); why[w] = x + 1;
                    };
                    if (!on.Fights.Start(e)) { System.Console.WriteLine("Q could not start " + kind.foe); continue; }
                    var raid = on.Fights.Raids[0]; come += raid.count;
                    var did = new HashSet<int>(); var ran = new HashSet<int>(); var lost = new HashSet<int>();
                    for (m = 0; m < 720 && !raid.over && !on.Emissary.IsHere; m++) { on.AdvanceMinutes(1); foreach (var f in on.Fights.Fighters) (f.Stance == Stance.Fight ? did : f.Stance == Stance.Astray ? lost : ran).Add(f.id); }
                    if (on.Emissary.IsHere) { emissaries++; on.Emissary.Dismiss(); }
                    minutes += m; if (first >= 0) fighting += last - first; fought += did.Count; fled += ran.Count(x => !did.Contains(x)); astray += lost.Count;
                    if (raid.seen) seen++;
                    felled += on.Fights.Foes.Count(f => !f.IsAlive); hurt += raid.wounded.Length;
                    down += on.EventLog.Entries.Count(x => x.code == "raid.down");
                    foreach (var g in on.Dungeon.Stolen) stolen += g.value;
                    on.AdvanceHours(12);
                    died += pop - on.Tribe.Members.Count(c => c.IsAlive);
                    back += on.Fights.Fighters.Count;
                    if (n == 0) foreach (var x in on.EventLog.Entries.Where(x => x.code != null && (x.code.StartsWith("raid.") || x.code == "life.death"))) System.Console.WriteLine("Q    " + x);
                    foreach (var i in on.Monitor.OpenIssues()) if (i.level != LogLevel.Info) System.Console.WriteLine("Q  ISSUE " + i.text);
                }
                float t = times;
                System.Console.WriteLine("Q " + seed + " " + kind.foe.PadRight(18) + " come " + come / t + " seen " + seen + "/" + times + " fought " + fought / t + " fled " + fled / t + " astray " + astray / t + " felled " + felled / t
                    + " hurt " + hurt / t + " down " + down / t + " died " + died + " blows " + blows / t + " hits " + hits / t + " stolen " + (stolen / t).ToString("F0") + " of " + sim.Food.Total.ToString("F0") + " min " + minutes / t + " fighting " + fighting / t + " stuck " + back + " emissaries " + emissaries + " | ran: " + string.Join(", ", why.Select(x => x.Key + " " + x.Value).ToArray()));
            }
        }
    }
}
