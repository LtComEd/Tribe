using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Rumours in people's talk: the same one isn't brought up again too soon.</summary>
    [TestFixture]
    public class SpeechSystemTests : CoreTestBase
    {
        const int Pause = 48;

        SimulationContext _sim;
        ConfigDatabase    _cfg;

        [SetUp]
        public void SetUp()
        {
            // Nothing to talk about but rumours, and someone who always answers.
            _cfg = TestConfig.LoadFresh();
            _cfg.Speech.lines = new[]
            {
                new SpeechLine { topic = "rumour", when = new[] { "rumour" }, text = "There is {rumour}." },
                new SpeechLine { topic = "rumour", when = new[] { "rumour" }, text = "Don't go {direction}." },
                new SpeechLine { replyTo = "rumour", when = new[] { "rumour" }, text = "Again {rumour}?" }
            };
            _cfg.Speech.linesPerHour = 0f;      // only when the test says so
            _cfg.Speech.rememberLines = 0;
            _cfg.Speech.replyChance = 1f;
            _cfg.Speech.hearingTiles = 1000;
            _cfg.Speech.rumourPauseHours = Pause;
            _cfg.Dungeon.minFromCamp = 5;
            _cfg.Dungeon.edgeMargin = 2;
            _cfg.Dungeon.rumourFirstDay = 0;
            _cfg.Dungeon.rumourEveryDays = 1000;

            _sim = new SimBuilder(_cfg).Log(Log).Size(40, 40).Random(new SeededRandom(3)).AtHour(8).Build();
            _sim.Tribe.Settle(new GridPos(20, 20), 4, new Dictionary<ResourceType, float> { { ResourceType.Bread, 200f } });
            _sim.AdvanceHours(1);
        }

        // Lines about a rumour that are no answers, over some days, one try an hour.
        List<Utterance> Told(int hours)
        {
            var speech = new SpeechSystem(_sim, _cfg.Speech);
            Assert.That(speech.Entrances, Is.Not.Empty);
            for (int h = 0; h < hours; h++) { speech.SomeoneSpeaks(); _sim.AdvanceHours(1); }
            speech.Detach();
            return speech.Log.Where(u => !u.isReply).ToList();
        }

        [Test]
        public void TheSameRumour_IsLeftAloneForAWhile_ThenComesBack()
        {
            var told = Told(5 * 24);
            Assert.That(told.Count, Is.InRange(2, 3));
            for (int i = 1; i < told.Count; i++)
                Assert.That(told[i].hour - told[i - 1].hour, Is.GreaterThanOrEqualTo(Pause));
        }

        [Test]
        public void WithoutAPause_TheSameRumourGoesOnAndOn()
        {
            _cfg.Speech.rumourPauseHours = 0;
            Assert.That(Told(24).Count, Is.GreaterThan(5));
        }

        [Test]
        public void AnotherRumour_MayBeToldMeanwhile()
        {
            _cfg.Dungeon.rumourEveryDays = 0;    // all are known from the start
            var speech = new SpeechSystem(_sim, _cfg.Speech);
            for (int i = 0; i < 20; i++) speech.SomeoneSpeaks();
            speech.Detach();
            Assert.That(speech.Entrances.Count, Is.GreaterThan(1));
            Assert.That(speech.Log.Count(u => !u.isReply), Is.EqualTo(speech.Entrances.Count));
        }

        [Test]
        public void TheListener_CanStillAnswerTheRumourJustTold()
        {
            var speech = new SpeechSystem(_sim, _cfg.Speech);
            Assert.That(speech.SomeoneSpeaks(), Is.Not.Null);
            speech.Detach();
            Assert.That(speech.Log.Count, Is.EqualTo(2));
            Assert.That(speech.Log[1].isReply && speech.Log[1].text.StartsWith("Again "), speech.Log[1].text);
        }

        // ── Signs ────────────────────────────────────────────────────────────

        SpeechFacts FactsAfter(string code, string text, Character who)
        {
            _sim.EventLog.Note(LogCategory.Strange, code, About.Creature(who.Id), text);
            var speech = new SpeechSystem(_sim, _cfg.Speech);
            var other = _sim.Tribe.Members.First(m => m != who);
            var f = speech.FactsOf(other, null);
            speech.Detach();
            return f;
        }

        [Test]
        public void ASign_IsSpokenOf_InItsOwnWords()
        {
            var sign = _sim.Dungeon.Entrances[0].config.signs.First(s => s.parsedKind != SignKind.Theft);
            var who = _sim.Tribe.Members[0];
            string words = sign.texts[sign.texts.Length - 1];
            string tag = sign.kind.ToLowerInvariant();
            var f = FactsAfter("sign." + tag, who.Sheet.FullName + " met " + words + " in the night.", who);
            Assert.That(f.Holds(tag) && f.Holds("strange") && !f.Holds(tag + ".own"), Is.True);
            Assert.That(f.words[tag + ".what"], Is.EqualTo(words));
            Assert.That(f.words[tag + ".who"], Is.EqualTo(who.Sheet.firstName));
        }

        [Test]
        public void EverySign_HasLinesForTheFinder_AndForOthers()
        {
            var speech = TestConfig.LoadFresh().Speech;
            var book = new SpeechBook(speech);
            foreach (SignKind kind in System.Enum.GetValues(typeof(SignKind)))
            {
                string code = "sign." + kind.ToString().ToLowerInvariant();
                var ev = speech.events.First(e => e.code == code && e.tag != "strange");
                var f = new SpeechFacts().Tag(ev.tag).Word(ev.tag + ".who", "Edda").Word(ev.tag + ".what", "x").Word(ev.tag + ".building", "store");
                Assert.That(book.Fitting(f).Count(l => l.when.Contains(ev.tag)), Is.GreaterThan(0), code + " told by others");
                f.words.Remove(ev.tag + ".who");
                f.Tag(ev.tag + ".own");
                Assert.That(book.Fitting(f).Count(l => l.when.Contains(ev.tag + ".own")), Is.GreaterThan(0), code + " told by the finder");
            }
        }
    }
}
