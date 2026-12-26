using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary><see cref="BuildingLook"/>: fill levels and chimney smoke.</summary>
    [TestFixture]
    public class BuildingLookTests
    {
        [Test]
        public void Empty_IsLevelZero()
        {
            Assert.That(BuildingLook.FillLevel(0f, 100f), Is.EqualTo(0));
        }

        [Test]
        public void AnythingAtAll_IsAtLeastLevelOne()
        {
            Assert.That(BuildingLook.FillLevel(0.5f, 1000f), Is.EqualTo(1));
        }

        [TestCase(25f, 1)]
        [TestCase(25.5f, 2)]
        [TestCase(50f, 2)]
        [TestCase(74f, 3)]
        [TestCase(99f, 4)]
        [TestCase(100f, 4)]
        [TestCase(250f, 4)]
        public void Quarters_GiveTheLevels(float stored, int level)
        {
            Assert.That(BuildingLook.FillLevel(stored, 100f), Is.EqualTo(level));
        }

        [Test]
        public void NoCapacityLimit_CountsFullAtTheSetAmount()
        {
            Assert.That(BuildingLook.FillLevel(BuildingLook.UnlimitedFullAt, 0f), Is.EqualTo(4));
            Assert.That(BuildingLook.FillLevel(BuildingLook.UnlimitedFullAt * 0.3f, 0f), Is.EqualTo(2));
        }

        [Test]
        public void Smoke_OnlyFromAFinishedBuildingWhoseFireWarmed()
        {
            var b = new BuildingData(new BuildingDefinition(), new GridPos(0, 0));
            b.heatingC = 5f;
            Assert.That(BuildingLook.Smokes(b), Is.False, "a site");
            b.isConstructed = true;
            Assert.That(BuildingLook.Smokes(b), Is.True);
            b.heatingC = 0f;
            Assert.That(BuildingLook.Smokes(b), Is.False, "fire out");
            Assert.That(BuildingLook.Smokes(null), Is.False);
        }
    }
}
