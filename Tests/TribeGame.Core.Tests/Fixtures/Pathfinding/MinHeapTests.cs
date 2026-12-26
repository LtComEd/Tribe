using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="MinHeap"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class MinHeapTests : CoreTestBase
    {
        MinHeap<Item> _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = new MinHeap<Item>();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            _sut.Push(new Item(3));
            Assert.That(_sut.Count, Is.EqualTo(1));
        }

        // Ideas for targeted tests:
        //   - Pop order
        //   - DecreaseKey moves item up
        //   - Contains after Pop

        class Item : IHeapItem<Item>
        {
            public int Key;
            public int HeapIndex { get; set; }
            public Item(int key) { Key = key; }
            public int CompareTo(Item other) { return Key.CompareTo(other.Key); }
        }
    }
}
