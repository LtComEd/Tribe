using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Which picture a person has.</summary>
    [TestFixture]
    public class CharacterLookTests : CoreTestBase
    {
        [Test]
        public void EveryAge_HasItsPicture()
        {
            float[] ages = { 1f, 12f, 15f, 25f, 50f, 60f };
            LifeStage[] looks = { LifeStage.SmallChild, LifeStage.SmallChild, LifeStage.Teenager, LifeStage.Adult, LifeStage.Adult, LifeStage.Old };
            for (int i = 0; i < ages.Length; i++)
                Assert.That(CharacterLook.StageOf(Sheet().Age(ages[i]).Build().AgeGroup), Is.EqualTo(looks[i]), "at " + ages[i]);
        }

        [Test]
        public void EightInARow_ShowAllFourVariants_OfBothGenders()
        {
            var even = new HashSet<int>(); var odd = new HashSet<int>();
            for (int id = 100; id < 108; id++) (id % 2 == 0 ? even : odd).Add(CharacterLook.VariantOf(id));
            Assert.That(even.Count, Is.EqualTo(4));
            Assert.That(odd.Count, Is.EqualTo(4));
            Assert.That(CharacterLook.VariantOf(-3), Is.InRange(0, 3));
        }

        [Test]
        public void Neighbours_NeverLookAlike()   // a couple is created one after the other
        {
            for (int id = 0; id < 40; id++)
                Assert.That(CharacterLook.VariantOf(id), Is.Not.EqualTo(CharacterLook.VariantOf(id + 1)), "at " + id);
        }
    }
}
