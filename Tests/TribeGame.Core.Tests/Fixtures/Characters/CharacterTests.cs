using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="Character"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class CharacterTests : CoreTestBase
    {
        Character _sut;
        FakeCharacterBody _body;

        [SetUp]
        public void SetUp()
        {
            _body = new FakeCharacterBody();
            _sut  = new Character(Sheet().Build(), _body, Random, Events);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.OnHour(), Throws.Nothing);
        }

        // Ideas for targeted tests:
        //   - needs applied each hour
        //   - death at 0 HP raises Died once
        //   - BirthDue when pregnancy completes
        //   - old age death roll
    }
}
