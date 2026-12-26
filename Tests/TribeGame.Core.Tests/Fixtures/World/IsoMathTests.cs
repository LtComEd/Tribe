using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// <see cref="IsoMath"/>: the isometric projection (camera at 30°, 2:1 tiles).
    /// </summary>
    [TestFixture]
    public class IsoMathTests
    {
        [Test]
        public void TileCorners_FormA2To1Diamond()
        {
            float sx, sy;
            IsoMath.TileToScreen(0f, 0f, out sx, out sy);
            Assert.That(sx, Is.EqualTo(0f));   Assert.That(sy, Is.EqualTo(0f));
            IsoMath.TileToScreen(1f, 0f, out sx, out sy);
            Assert.That(sx, Is.EqualTo(0.5f)); Assert.That(sy, Is.EqualTo(0.25f));   // +x: up-right
            IsoMath.TileToScreen(0f, 1f, out sx, out sy);
            Assert.That(sx, Is.EqualTo(-0.5f)); Assert.That(sy, Is.EqualTo(0.25f));  // +y: up-left
            IsoMath.TileToScreen(1f, 1f, out sx, out sy);
            Assert.That(sx, Is.EqualTo(0f));   Assert.That(sy, Is.EqualTo(0.5f));    // top corner
        }

        [Test]
        public void ScreenToTile_UndoesTileToScreen()
        {
            for (int i = 0; i < 50; i++)
            {
                float tx = i * 7.3f % 400f, ty = i * 13.1f % 400f, sx, sy, bx, by;
                IsoMath.TileToScreen(tx, ty, out sx, out sy);
                IsoMath.ScreenToTile(sx, sy, out bx, out by);
                Assert.That(bx, Is.EqualTo(tx).Within(1e-3f));
                Assert.That(by, Is.EqualTo(ty).Within(1e-3f));
            }
        }

        [Test]
        public void TileAt_FindsTheTileWhoseCentreWasDrawnThere()
        {
            float sx, sy;
            IsoMath.TileCentre(123, 45, out sx, out sy);
            Assert.That(IsoMath.TileAt(sx, sy), Is.EqualTo(new GridPos(123, 45)));
            // Just inside each corner of the diamond.
            Assert.That(IsoMath.TileAt(sx + 0.45f, sy), Is.EqualTo(new GridPos(123, 45)));
            Assert.That(IsoMath.TileAt(sx, sy + 0.2f),  Is.EqualTo(new GridPos(123, 45)));
            // Just past the right corner: the tile down-right of it (x + 1, y - 1).
            Assert.That(IsoMath.TileAt(sx + 0.55f, sy), Is.EqualTo(new GridPos(124, 44)));
        }

        [Test]
        public void TileBounds_CoverEveryTileInTheRectangle()
        {
            int x0, y0, x1, y1;
            IsoMath.TileBoundsOfScreenRect(-3f, 48f, 5f, 52f, out x0, out y0, out x1, out y1);
            for (float sx = -3f; sx <= 5f; sx += 0.1f)
            for (float sy = 48f; sy <= 52f; sy += 0.1f)
            {
                var t = IsoMath.TileAt(sx, sy);
                Assert.That(t.x, Is.InRange(x0, x1));
                Assert.That(t.y, Is.InRange(y0, y1));
            }
        }

        [Test]
        public void ClampToMap_KeepsPointsOnTheMapAndMovesOthersOnto()
        {
            float cx, cy, tx, ty;
            IsoMath.TileToScreen(200f, 100f, out cx, out cy);
            float ox, oy;
            IsoMath.ClampToMap(cx, cy, 400, 400, out ox, out oy);
            Assert.That(ox, Is.EqualTo(cx).Within(1e-4f));
            Assert.That(oy, Is.EqualTo(cy).Within(1e-4f));

            IsoMath.ClampToMap(1000f, -50f, 400, 400, out ox, out oy);
            IsoMath.ScreenToTile(ox, oy, out tx, out ty);
            Assert.That(tx, Is.InRange(-1e-3f, 400.001f));
            Assert.That(ty, Is.InRange(-1e-3f, 400.001f));
        }
    }
}
