using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="NeedsRules"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class NeedsRulesTests : CoreTestBase
    {
        CharacterSheet _sheet;

        [SetUp]
        public void SetUp()
        {
            _sheet = Sheet().Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => NeedsRules.ApplyHour(_sheet, false, false, _sheet.Species, Config.Individuals.thresholds), Throws.Nothing);
        }

        [Test]
        public void AwakeRest_FallsFasterWhenMoving()
        {
            var decay = _sheet.Species.needsDecay;
            var idle   = Sheet().Rest(50).Build();
            var moving = Sheet().Rest(50).Build();
            NeedsRules.ApplyHour(idle,   false, false, idle.Species,   Config.Individuals.thresholds);
            NeedsRules.ApplyHour(moving, true,  false, moving.Species, Config.Individuals.thresholds);
            Assert.That(idle.Rest,   Is.EqualTo(50f - decay.restIdle).Within(0.001f));
            Assert.That(moving.Rest, Is.EqualTo(50f - decay.restMoving).Within(0.001f));
        }

        [Test]
        public void ASleeper_LosesNoRest_AndIsNotHurtAtZero()
        {
            var s = Sheet().Rest(0).Build();
            int hp = s.CurrentHP;
            NeedsRules.ApplyHour(s, false, true, s.Species, Config.Individuals.thresholds);
            NeedsRules.SleepHour(s, Config.Individuals.sleep);
            Assert.That(s.Rest, Is.EqualTo(Config.Individuals.sleep.restPerHour).Within(0.001f));
            Assert.That(s.CurrentHP, Is.EqualTo(hp));
        }

        [Test]
        public void EightHoursOfSleep_TakeRestFromEmptyToFull()
        {
            var s = Sheet().Rest(0).Build();
            for (int h = 0; h < 8; h++)
            {
                NeedsRules.ApplyHour(s, false, true, s.Species, Config.Individuals.thresholds);
                NeedsRules.SleepHour(s, Config.Individuals.sleep);
            }
            Assert.That(s.Rest, Is.EqualTo(100f).Within(0.001f));
        }

        // Ideas for targeted tests:
        //   - decay rates (child / moving)
        //   - deprivation damage
        //   - hunger statuses
        //   - Eat caps at 100
        //   - SleepHour
    }
}
