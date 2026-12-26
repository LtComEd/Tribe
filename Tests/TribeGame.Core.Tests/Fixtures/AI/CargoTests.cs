using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="Cargo"/>.</summary>
    [TestFixture]
    public class CargoTests : CoreTestBase
    {
        [Test]
        public void AddTakeTotal()
        {
            var c = new Cargo();
            c.Add(ResourceType.Wood, 5f);
            c.Add(ResourceType.Berries, 3f);
            Assert.That(c.Total, Is.EqualTo(8f));
            Assert.That(c.Take(ResourceType.Wood, 10f), Is.EqualTo(5f));
            Assert.That(c.Get(ResourceType.Wood), Is.EqualTo(0f));
            Assert.That(c.Types, Is.EqualTo(new[] { ResourceType.Berries }));
        }

        [Test]
        public void RoundingLeftovers_AreDropped()
        {
            var c = new Cargo();
            c.Add(ResourceType.Wood, 1f);
            c.Take(ResourceType.Wood, 0.9999f);
            Assert.That(c.IsEmpty, Is.True);
        }

        [Test]
        public void CaptureRestore_RoundTrips()
        {
            var c = new Cargo();
            c.Add(ResourceType.Berries, 3f);
            c.Add(ResourceType.Wood, 5f);
            var d = new Cargo();
            d.Restore(c.Capture());
            Assert.That(d.ToString(), Is.EqualTo(c.ToString()));
            Assert.That(d.Capture()[0].resource, Is.EqualTo((int)ResourceType.Wood), "stable order");
        }
    }
}
