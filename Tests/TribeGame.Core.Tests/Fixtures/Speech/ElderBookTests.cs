using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>What the elder's screen collects.</summary>
    [TestFixture]
    public class ElderBookTests
    {
        ElderSubject _rumours, _food;
        ElderBook    _book;

        [SetUp]
        public void SetUp()
        {
            _rumours = new ElderSubject { name = "Rumours", topics = new[] { "rumour" } };
            _food    = new ElderSubject { name = "Food", topics = new[] { "starving", "harvest" } };
            _book    = new ElderBook(new ElderConfig { keepPerSubject = 3, subjects = new[] { _rumours, _food } });
        }

        void Say(string topic, string text, string who = "Edda", bool reply = false, long hour = 1)
        {
            _book.Hear(new Utterance { topic = topic, text = text, speaker = who, isReply = reply, hour = hour, date = "day " + hour });
        }

        [Test]
        public void OnlyWhatMatters_IsKept_BySubject_NewestFirst()
        {
            Say("weather", "Fog.");
            Say("rumour", "A cave.");
            Say("harvest", "The grain is in.");
            Say("rumour", "A well.");
            Assert.That(_book.About(_rumours).Select(n => n.text), Is.EqualTo(new[] { "A well.", "A cave." }));
            Assert.That(_book.About(_food).Single().text, Is.EqualTo("The grain is in."));
            Assert.That(_book.Capture().Length, Is.EqualTo(3));
        }

        [Test]
        public void AnAnswer_StandsWithWhatItAnswers()
        {
            Say("rumour", "A cave.");
            Say("", "Not so loud.", "Bran", reply: true);
            Say("weather", "Fog.");
            Say("", "Aye.", "Bran", reply: true);
            Assert.That(_book.About(_rumours).Single().answer, Is.EqualTo("Bran: Not so loud."));
        }

        [Test]
        public void TheSameWordsAgain_AreOneNote_WithTheLastSpeaker()
        {
            Say("rumour", "A cave.", "Edda", hour: 1);
            Say("rumour", "A well.", "Edda", hour: 2);
            Say("rumour", "A cave.", "Bran", hour: 3);
            var first = _book.About(_rumours)[0];
            Assert.That(_book.About(_rumours).Count, Is.EqualTo(2));
            Assert.That(first.speaker + first.times + first.hour, Is.EqualTo("Bran23"));
        }

        [Test]
        public void TheOldestOfASubject_IsForgotten_OthersStay()
        {
            Say("harvest", "The grain is in.");
            for (int i = 1; i <= 5; i++) Say("rumour", "Rumour " + i);
            Assert.That(_book.About(_rumours).Select(n => n.text), Is.EqualTo(new[] { "Rumour 5", "Rumour 4", "Rumour 3" }));
            Assert.That(_book.About(_food).Count, Is.EqualTo(1));
        }
    }
}
