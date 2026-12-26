using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class DungeonPlacerTests : CoreTestBase
    {
        static readonly GridPos Camp = new GridPos(200, 200);

        static DungeonConfig Cfg() { return SpeechBookTests.Load<DungeonConfig>("dungeon.json"); }

        // Forest, grass, a desert, a swamp, a mountain ridge and a river with a ford.
        WorldGrid Land(int size = 400)
        {
            var g = new WorldGrid(size, size, Config);
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    var t = TileType.Grass;
                    if ((x / 40 + y / 40) % 3 == 0) t = TileType.Forest;
                    if (x > size * 3 / 4 && y < size / 4) t = TileType.Desert;
                    if (x < size / 4 && y < size / 4) t = TileType.Swamp;
                    if (y > size * 0.85f && y < size * 0.88f) t = TileType.Mountain;
                    if (y == size * 0.7f && x != size / 2) t = TileType.DeepWater;
                    g.CreateTile(x, y, t);
                }
            return g;
        }

        [Test]
        public void HalfOfTheKinds_OneOfEach_AreOnEveryMap()
        {
            var land = Land();
            var cfg = Cfg();
            Assert.That(cfg.entrances.Length, Is.EqualTo(8));
            for (int seed = 0; seed < 6; seed++)
            {
                var e = DungeonPlacer.Place(land, Camp, seed, cfg);
                Assert.That(e.Count, Is.EqualTo(4), "seed " + seed);
                Assert.That(e.Select(x => x.type).Distinct().Count(), Is.EqualTo(4));
            }
        }

        [Test]
        public void MapsDiffer_AndEveryKindTurnsUpSomewhere()
        {
            var land = Land();
            var seen = new HashSet<EntranceType>();
            var mixes = new HashSet<string>();
            for (int seed = 0; seed < 14; seed++)
            {
                var e = DungeonPlacer.Place(land, Camp, seed, Cfg());
                foreach (var x in e) seen.Add(x.type);
                mixes.Add(string.Join(",", e.Select(x => x.type.ToString()).OrderBy(x => x).ToArray()));
            }
            Assert.That(seen.Count, Is.EqualTo(8));
            Assert.That(mixes.Count, Is.GreaterThan(5));
        }

        [Test]
        public void TheyAreSpreadOut_OnTheirGround_AwayFromTheCamp()
        {
            var land = Land();
            var cfg = Cfg();
            for (int seed = 0; seed < 6; seed++)
            {
                var e = DungeonPlacer.Place(land, Camp, seed, cfg);
                Assert.That(GridPos.Distance(e[0].position, Camp), Is.LessThanOrEqualTo(cfg.firstWithin));
                for (int i = 0; i < e.Count; i++)
                {
                    Assert.That(e[i].config.ground, Has.Member(land.GetTile(e[i].position).type.ToString()));
                    Assert.That(GridPos.Distance(e[i].position, Camp), Is.GreaterThanOrEqualTo(cfg.minFromCamp));
                    for (int j = 0; j < i; j++)
                        Assert.That(GridPos.Distance(e[i].position, e[j].position), Is.GreaterThanOrEqualTo(400 * cfg.minApartShare));
                }
            }
        }

        [Test]
        public void WorkedOutAgain_TheyAreInTheSamePlaces()
        {
            var a = DungeonPlacer.Place(Land(), Camp, 7, Cfg());
            var b = DungeonPlacer.Place(Land(), Camp, 7, Cfg());
            Assert.That(b.Select(x => x.type + " " + x.position).ToArray(), Is.EqualTo(a.Select(x => x.type + " " + x.position).ToArray()));
        }

        [Test]
        public void NoneLiesWhereNobodyCanWalk()
        {
            var land = Land();
            land.SetTileType(new GridPos(200, 280), TileType.DeepWater);   // the ford is gone: the north is cut off
            for (int seed = 0; seed < 6; seed++)
                foreach (var e in DungeonPlacer.Place(land, Camp, seed, Cfg()))
                    Assert.That(e.position.y, Is.LessThan(280));
        }

        [Test]
        public void WithoutTheirGround_TheyStandOnAnyLand()
        {
            var g = new WorldGrid(400, 400, Config);
            g.FillEmpty(TileType.Sand);
            Assert.That(DungeonPlacer.Place(g, Camp, 3, Cfg()).Count, Is.EqualTo(4));
        }

        [Test]
        public void Rumours_StartWithTheNearest_AndSomeAreWrong()
        {
            var cfg = Cfg();
            var land = Land();
            int wrong = 0, all = 0;
            for (int seed = 0; seed < 15; seed++)
            {
                var e = DungeonPlacer.Place(land, Camp, seed, cfg);
                Assert.That(RumourMill.At(0, e, Camp, seed, cfg), Is.Empty);
                Assert.That(RumourMill.At(cfg.rumourFirstDay * 24, e, Camp, seed, cfg).Count, Is.EqualTo(1));
                foreach (var r in RumourMill.At(100000, e, Camp, seed, cfg))
                {
                    all++;
                    if (r.wrong) wrong++;
                    Assert.That(r.direction == DungeonPlacerTests.Real(r), Is.EqualTo(!r.wrong));
                }
            }
            Assert.That(all, Is.EqualTo(60));
            Assert.That(wrong / (float)all, Is.EqualTo(cfg.rumourWrongShare).Within(0.2f));
        }

        static string Real(Rumour r) { return RumourMill.DirectionName(Camp, r.entrance.position); }
    }
}
