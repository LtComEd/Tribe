using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// <see cref="GroundLook"/>: tile variants and tints come from the position
    /// alone, use all 16 variants about evenly, and stay in range.
    /// </summary>
    [TestFixture]
    public class GroundLookTests
    {
        static TileData Tile(int x, int y, TileType type, float moisture = 0.5f, float temperature = 0.5f, float fertility = 0.7f)
        {
            var t = new TileData(x, y, type, null);
            t.moisture = moisture; t.temperature = temperature; t.fertility = fertility;
            return t;
        }

        [Test]
        public void Variant_IsTheSameEveryTime()
        {
            for (int i = 0; i < 100; i++)
                Assert.That(GroundLook.Variant(i, 400 - i, GroundLook.SaltGround),
                            Is.EqualTo(GroundLook.Variant(i, 400 - i, GroundLook.SaltGround)));
        }

        [Test]
        public void Variant_UsesAll16AboutEvenly()
        {
            var counts = new int[GroundLook.Variants];
            for (int x = 0; x < 200; x++)
            for (int y = 0; y < 200; y++)
            {
                int v = GroundLook.Variant(x, y, GroundLook.SaltGround);
                Assert.That(v, Is.InRange(0, GroundLook.Variants - 1));
                counts[v]++;
            }
            int expected = 200 * 200 / GroundLook.Variants;   // 2500
            foreach (var c in counts) Assert.That(c, Is.InRange(expected * 9 / 10, expected * 11 / 10));
        }

        [Test]
        public void Variant_NeighboursRarelyRepeat()
        {
            int same = 0, n = 0;
            for (int x = 0; x < 100; x++)
            for (int y = 0; y < 100; y++, n++)
                if (GroundLook.Variant(x, y, GroundLook.SaltGround) == GroundLook.Variant(x + 1, y, GroundLook.SaltGround)) same++;
            Assert.That(same / (float)n, Is.LessThan(0.1f));   // 1 in 16 by chance
        }

        [Test]
        public void Variant_DiffersBySalt()
        {
            int same = 0;
            for (int x = 0; x < 100; x++)
                if (GroundLook.Variant(x, 7, GroundLook.SaltGround) == GroundLook.Variant(x, 7, GroundLook.SaltGround + 1)) same++;
            Assert.That(same, Is.LessThan(20));
        }

        [Test]
        public void Patch_IsSmooth()
        {
            float worst = 0f;
            for (int i = 0; i < 400; i++)
            {
                float a = GroundLook.Patch(i * 0.08f, 3.3f, GroundLook.SaltPatch);
                float b = GroundLook.Patch((i + 1) * 0.08f, 3.3f, GroundLook.SaltPatch);
                Assert.That(a, Is.InRange(0f, 1f));
                worst = System.Math.Max(worst, System.Math.Abs(a - b));
            }
            Assert.That(worst, Is.LessThan(0.2f));
        }

        [Test]
        public void Tint_StaysInRange_ForEveryTerrainAndClimate()
        {
            var s = new GroundLookSettings();
            foreach (TileType type in System.Enum.GetValues(typeof(TileType)))
            for (int i = 0; i < 200; i++)
            {
                var tint = GroundLook.Tint(Tile(i, i * 3, type, (i % 11) / 10f, (i % 7) / 6f, (i % 5) / 4f), s);
                Assert.That(tint.r, Is.InRange(0f, 1f));
                Assert.That(tint.g, Is.InRange(0f, 1f));
                Assert.That(tint.b, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Tint_AveragesNearOne_SoTheArtKeepsItsColour()
        {
            var s = new GroundLookSettings();
            float sum = 0f; int n = 0;
            for (int x = 0; x < 100; x++)
            for (int y = 0; y < 100; y++, n++)
                sum += GroundLook.Tint(Tile(x, y, TileType.Sand), s).g / s.averageTint;
            Assert.That(sum / n, Is.EqualTo(1f).Within(0.05f));
        }

        [Test]
        public void Tint_DryGrassIsYellowerThanWetGrass()
        {
            var s = new GroundLookSettings { brightnessJitter = 0f, warmthJitter = 0f, patchAmount = 0f };
            var dry = GroundLook.Tint(Tile(5, 5, TileType.Grass, moisture: 0.1f, temperature: 0.9f), s);
            var wet = GroundLook.Tint(Tile(5, 5, TileType.Grass, moisture: 0.9f, temperature: 0.4f), s);
            Assert.That(dry.r / dry.g, Is.GreaterThan(wet.r / wet.g));
            Assert.That(dry.b,         Is.LessThan(wet.b));
        }

        [Test]
        public void Tint_IgnoresClimateOnRockAndWater()
        {
            var s = new GroundLookSettings();
            var a = GroundLook.Tint(Tile(9, 9, TileType.Mountain, moisture: 0.1f), s);
            var b = GroundLook.Tint(Tile(9, 9, TileType.Mountain, moisture: 0.9f), s);
            Assert.That(a.r, Is.EqualTo(b.r)); Assert.That(a.g, Is.EqualTo(b.g)); Assert.That(a.b, Is.EqualTo(b.b));
        }

        [Test]
        public void Tint_OfNothingIsWhite()
        {
            var t = GroundLook.Tint(null, new GroundLookSettings());
            Assert.That(t.r, Is.EqualTo(1f)); Assert.That(t.g, Is.EqualTo(1f)); Assert.That(t.b, Is.EqualTo(1f));
        }
    }
}
