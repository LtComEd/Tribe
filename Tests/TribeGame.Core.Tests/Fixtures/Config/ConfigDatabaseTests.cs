using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Test wrapper for <see cref="ConfigDatabase"/>. The smoke test only checks that the
    /// fixture can build and call it; add targeted tests below.
    /// </summary>
    [TestFixture]
    public class ConfigDatabaseTests : CoreTestBase
    {
        ConfigDatabase _sut;

        [SetUp]
        public void SetUp()
        {
            _sut = TestConfig.LoadFresh();
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(_sut, Is.Not.Null);
            Assert.That(_sut.Individuals, Is.Not.Null);
        }

        // ── speech.json and dungeon.json ─────────────────────────────────────

        static void AssertProblem(ConfigDatabase db, string part)
        {
            foreach (var p in db.Problems) if (p.Contains(part)) return;
            Assert.Fail("No problem mentions \"" + part + "\". There are: " + string.Join(" | ", db.Problems));
        }

        // Change the text, and make sure that something was changed.
        static string Swap(string text, string from, string to)
        {
            Assert.That(text.Contains(from), from);
            return text.Replace(from, to);
        }

        [Test]
        public void SpeechAndEntrances_AreLoaded()
        {
            Assert.That(_sut.Speech.lines.Length, Is.GreaterThan(100));
            Assert.That(_sut.Speech.rumourPauseHours, Is.GreaterThan(0));
            Assert.That(_sut.Dungeon.entrances.Length, Is.EqualTo(8));
        }

        [Test]
        public void MistakesInTheEntrances_AreReported_AndLeftOut()
        {
            var db = TestConfig.LoadWith(s =>
            {
                s.dungeon = Swap(s.dungeon, "\"GiantTree\"", "\"GiantTurnip\"");
                s.dungeon = Swap(s.dungeon, "\"Swamp\"", "\"Swmap\"");
                s.dungeon = Swap(s.dungeon, "\"rumourWrongShare\": 0.3", "\"rumourWrongShare\": 3");
            });
            AssertProblem(db, "GiantTurnip");
            AssertProblem(db, "Swmap");
            AssertProblem(db, "rumourWrongShare");
            Assert.That(db.Dungeon.entrances.Length, Is.EqualTo(7));
            Assert.That(db.Dungeon.rumourWrongShare, Is.EqualTo(1f));
        }

        [Test]
        public void EveryEntrance_HasAFoe_WithSeveralSigns()
        {
            foreach (var e in _sut.Dungeon.entrances)
            {
                Assert.That(e.foe, Is.Not.Empty, e.type);
                var kinds = new System.Collections.Generic.HashSet<SignKind>();
                foreach (var s in e.signs) kinds.Add(s.parsedKind);
                Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(3), e.type);
            }
            Assert.That(_sut.Dungeon.foes.maxStolenShare, Is.LessThanOrEqualTo(0.2f), "the user's limit (28 Dec 2026)");
        }

        [Test]
        public void MistakesInTheSigns_AreReported_AndLeftOut()
        {
            var db = TestConfig.LoadWith(s =>
            {
                s.dungeon = Swap(s.dungeon, "\"Chill\"", "\"Chilli\"");
                s.dungeon = Swap(s.dungeon, "[\"Wheat\", \"Berries\", \"Bread\"]", "[\"Wheet\"]");
                s.dungeon = Swap(s.dungeon, "\"maxStolenShare\": 0.2", "\"maxStolenShare\": 2");
            });
            AssertProblem(db, "Chilli");
            AssertProblem(db, "Wheet");
            AssertProblem(db, "names no goods");
            AssertProblem(db, "maxStolenShare");
            Assert.That(System.Array.Find(db.Dungeon.entrances, e => e.type == "AncientGate").signs.Length, Is.EqualTo(5));
        }

        [Test]
        public void MistakesInTheSentences_AreReported()
        {
            var db = TestConfig.LoadWith(s =>
            {
                s.speech = Swap(s.speech, "{bigmeal}.", "{bigmael}.");
                s.speech = Swap(s.speech, "\"replyTo\": \"thirst\"", "\"replyTo\": \"thrist\"");
                s.speech = Swap(s.speech, "\"rumourPauseHours\": ", "\"rumourPauseHours\": -");
                s.speech = Swap(s.speech, "\"topics\": [\"rumour\", ", "\"topics\": [\"rumuor\", ");
            });
            AssertProblem(db, "bigmael");
            AssertProblem(db, "thrist");
            AssertProblem(db, "rumourPauseHours");
            AssertProblem(db, "rumuor");
            Assert.That(db.Speech.rumourPauseHours, Is.EqualTo(0));
        }

        [Test]
        public void WithoutTheTwoFiles_TheGameStillLoads()
        {
            var db = TestConfig.LoadWith(s => { s.speech = null; s.dungeon = "not json"; });
            AssertProblem(db, "speech.json is missing");
            AssertProblem(db, "dungeon.json could not be parsed");
            Assert.That(db.Speech.lines, Is.Empty);
            Assert.That(db.Dungeon.entrances, Is.Empty);
        }

        // Ideas for targeted tests:
        //   - missing tile entry → default + problem
        //   - unknown enum name → problem
        //   - foods sorted by nutrition
        //   - TryParseEnum rejects numbers
    }
}
