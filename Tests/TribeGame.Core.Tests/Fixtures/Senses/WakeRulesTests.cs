using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="WakeRules"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class WakeRulesTests : CoreTestBase
    {
        CharacterSheet _sleeper;

        [SetUp]
        public void SetUp()
        {
            _sleeper = Sheet().Rest(40).Build();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => WakeRules.ShouldWake(_sleeper, 0.5f, Config.Individuals.waking), Throws.Nothing);
        }

        [Test]
        public void ColdCantWake_SomeoneTooTiredToNotice()
        {
            var w = Config.Individuals.waking;
            float freezing = _sleeper.Species.senses.comfortMinC - 30f;
            var worn  = Sheet().Rest(w.thermalWakeMinRest - 1f).Build();
            var fresh = Sheet().Rest(w.thermalWakeMinRest + 1f).Build();
            Assert.That(WakeRules.ThermalDiscomfort(worn,  freezing, w), Is.EqualTo(0f));
            Assert.That(WakeRules.ThermalDiscomfort(fresh, freezing, w), Is.GreaterThan(0f));
        }

        // Ideas for targeted tests:
        //   - depth grows with missing rest, exhausted bonus, clamped to 1
        //   - threshold slides light → deep
        //   - hearing falls off linearly to 0 at hearingRange
        //   - WIS raises perception
        //   - food scent ignored when not hungry
        //   - discomfort 0 inside the comfort band, scales per degree outside
    }
}
