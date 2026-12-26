using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class GroundGoodsTests
    {
        [Test]
        public void Piles_KeepTheirBatches_AndEmptyOnesAreGone()
        {
            var g = new GroundGoods();
            g.Drop(new GridPos(3, 4), ResourceType.Berries, 10f);
            g.Drop(new GridPos(3, 4), ResourceType.Wood, 5f);
            Assert.That(g.Count, Is.EqualTo(1));
            Assert.That(Lots.Sum(g.Take(new GridPos(3, 4), ResourceType.Berries, 25f)), Is.EqualTo(10f));
            Assert.That(g.Count, Is.EqualTo(1), "the wood is still there");
            g.Take(new GridPos(3, 4), ResourceType.Wood, 5f);
            Assert.That(g.Count, Is.EqualTo(0));
        }

        [Test]
        public void Piles_AreSavedAndRestored()
        {
            var g = new GroundGoods();
            g.Drop(new GridPos(1, 2), ResourceType.Berries, 10f);
            g.Drop(new GridPos(7, 7), ResourceType.Clay, 4f);
            g.Spoil(ResourceType.Berries, 30, 1);   // dates the berries

            var copy = new GroundGoods();
            copy.Restore(g.Capture());
            Assert.That(copy.AmountAt(new GridPos(1, 2), ResourceType.Berries), Is.EqualTo(10f));
            Assert.That(copy.AmountAt(new GridPos(7, 7), ResourceType.Clay), Is.EqualTo(4f));
            Assert.That(copy.PileAt(new GridPos(1, 2)).Lots.Of(ResourceType.Berries)[0].spoilsOnDay, Is.EqualTo(30));
        }

        [Test]
        public void FoodOnTheGround_Spoils()
        {
            var g = new GroundGoods();
            g.Drop(new GridPos(1, 2), ResourceType.Berries, 10f);
            g.Spoil(ResourceType.Berries, 5, 1);
            Assert.That(g.Spoil(ResourceType.Berries, 30, 5), Is.EqualTo(10f));
            Assert.That(g.Count, Is.EqualTo(0));
        }
    }
}
