using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// <see cref="GroundTransitions"/>: layers of a drawn cell, and edges that
    /// meet their neighbours whatever variant each cell shows.
    /// </summary>
    [TestFixture]
    public class GroundTransitionsTests
    {
        static readonly TransitionStyle[] Styles =
        {
            TransitionStyle.Soft, TransitionStyle.Wave, TransitionStyle.Straight,
            TransitionStyle.Jagged, TransitionStyle.Reedy
        };

        [Test]
        public void OneTerrain_IsOneFullLayer()
        {
            var layers = new GroundLayer[GroundTransitions.MaxLayers];
            int n = GroundTransitions.Layers(TileType.Grass, TileType.Grass, TileType.Grass, TileType.Grass, layers);
            Assert.That(n, Is.EqualTo(1));
            Assert.That(layers[0].type, Is.EqualTo(TileType.Grass));
            Assert.That(layers[0].mask, Is.EqualTo(15));
        }

        [Test]
        public void HigherTerrain_DrawsOverLower_OnItsCorners()
        {
            var layers = new GroundLayer[GroundTransitions.MaxLayers];
            // Grass at the top corner (bit 3), sand elsewhere: sand is the base.
            int n = GroundTransitions.Layers(TileType.Sand, TileType.Sand, TileType.Sand, TileType.Grass, layers);
            Assert.That(n, Is.EqualTo(2));
            Assert.That(layers[0].type, Is.EqualTo(TileType.Sand));
            Assert.That(layers[0].mask, Is.EqualTo(15));
            Assert.That(layers[1].type, Is.EqualTo(TileType.Grass));
            Assert.That(layers[1].mask, Is.EqualTo(8));
        }

        [Test]
        public void FourTerrains_StackByPriority_AndCoverHigherCornersToo()
        {
            var layers = new GroundLayer[GroundTransitions.MaxLayers];
            int n = GroundTransitions.Layers(TileType.Mountain, TileType.DeepWater, TileType.Grass, TileType.Sand, layers);
            Assert.That(n, Is.EqualTo(4));
            Assert.That(layers[0].type, Is.EqualTo(TileType.DeepWater)); Assert.That(layers[0].mask, Is.EqualTo(15));
            Assert.That(layers[1].type, Is.EqualTo(TileType.Sand));      Assert.That(layers[1].mask, Is.EqualTo(1 | 4 | 8));
            Assert.That(layers[2].type, Is.EqualTo(TileType.Grass));     Assert.That(layers[2].mask, Is.EqualTo(1 | 4));
            Assert.That(layers[3].type, Is.EqualTo(TileType.Mountain));  Assert.That(layers[3].mask, Is.EqualTo(1));
        }

        [Test]
        public void Corner_IsTheFourTilesAroundTheCellsCentre_KeptOnTheMap()
        {
            Assert.That(GroundTransitions.Corner(5, 7, 0, 400, 400), Is.EqualTo(new GridPos(4, 6)));
            Assert.That(GroundTransitions.Corner(5, 7, 1, 400, 400), Is.EqualTo(new GridPos(5, 6)));
            Assert.That(GroundTransitions.Corner(5, 7, 2, 400, 400), Is.EqualTo(new GridPos(4, 7)));
            Assert.That(GroundTransitions.Corner(5, 7, 3, 400, 400), Is.EqualTo(new GridPos(5, 7)));
            Assert.That(GroundTransitions.Corner(0, 0, 0, 400, 400),     Is.EqualTo(new GridPos(0, 0)));
            Assert.That(GroundTransitions.Corner(400, 400, 3, 400, 400), Is.EqualTo(new GridPos(399, 399)));
        }

        [Test]
        public void Field_IsOneOnCoveredCorners_AndZeroOnOthers()
        {
            for (int mask = 0; mask < 16; mask++)
            {
                Assert.That(GroundTransitions.Field(mask, 0f, 0f), Is.EqualTo((float)(mask & 1)));
                Assert.That(GroundTransitions.Field(mask, 1f, 0f), Is.EqualTo((float)((mask >> 1) & 1)));
                Assert.That(GroundTransitions.Field(mask, 0f, 1f), Is.EqualTo((float)((mask >> 2) & 1)));
                Assert.That(GroundTransitions.Field(mask, 1f, 1f), Is.EqualTo((float)((mask >> 3) & 1)));
            }
        }

        [Test]
        public void Edge_OnTheCellsBorder_IsTheSameForEveryVariantAndStyle()
        {
            // Neighbouring cells share a border and the two corners on it; the
            // edge must cross it at the same place whatever each cell shows.
            foreach (var style in Styles)
            for (int mask = 1; mask < 15; mask++)
            for (int k = 0; k <= 20; k++)
            {
                float a = k / 20f;
                float[] s = { a, a, 0f, 1f }, t = { 0f, 1f, a, a };
                for (int e = 0; e < 4; e++)
                {
                    float plain = GroundTransitions.Field(mask, s[e], t[e]) - 0.5f;
                    for (int v = 0; v < GroundTransitions.EdgeVariants; v++)
                        Assert.That(GroundTransitions.Edge(style, mask, v, s[e], t[e]), Is.EqualTo(plain).Within(1e-5f));
                }
            }
        }

        [Test]
        public void Edge_CoversTheCoveredCornersAndNotTheOthers()
        {
            foreach (var style in Styles)
            for (int mask = 1; mask < 15; mask++)
            for (int v = 0; v < GroundTransitions.EdgeVariants; v++)
            {
                // Just inside each corner of the cell.
                float[] s = { 0.02f, 0.98f, 0.02f, 0.98f }, t = { 0.02f, 0.02f, 0.98f, 0.98f };
                for (int bit = 0; bit < 4; bit++)
                {
                    bool covered = GroundTransitions.Edge(style, mask, v, s[bit], t[bit]) > 0f;
                    Assert.That(covered, Is.EqualTo((mask & (1 << bit)) != 0), style + " mask " + mask + " corner " + bit);
                }
            }
        }

        [Test]
        public void Variants_DifferInside()
        {
            int differ = 0;
            for (int k = 1; k < 20; k++)
            {
                float a = GroundTransitions.Edge(TransitionStyle.Soft, 3, 0, k / 20f, 0.5f);
                float b = GroundTransitions.Edge(TransitionStyle.Soft, 3, 1, k / 20f, 0.5f);
                if (System.Math.Abs(a - b) > 1e-3f) differ++;
            }
            Assert.That(differ, Is.GreaterThan(10));
        }

        [Test]
        public void EdgeVariant_IsStableAndInRange()
        {
            for (int i = 0; i < 50; i++)
            {
                int v = GroundTransitions.EdgeVariant(i, 3 * i, TileType.Grass);
                Assert.That(v, Is.InRange(0, GroundTransitions.EdgeVariants - 1));
                Assert.That(GroundTransitions.EdgeVariant(i, 3 * i, TileType.Grass), Is.EqualTo(v));
            }
        }

        [Test]
        public void WaterIsLowest_SoShoresDrawLandOverWater()
        {
            foreach (TileType type in System.Enum.GetValues(typeof(TileType)))
                if (!GroundTransitions.IsWater(type))
                    Assert.That(GroundTransitions.Priority(type), Is.GreaterThan(GroundTransitions.Priority(TileType.ShallowWater)));
            Assert.That(GroundTransitions.StyleOf(TileType.DeepWater), Is.EqualTo(TransitionStyle.None));
        }
    }
}
