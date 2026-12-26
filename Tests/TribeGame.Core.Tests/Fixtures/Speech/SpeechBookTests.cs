using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class SpeechBookTests
    {
        /// A config file, from where TestConfig finds the others.
        public static T Load<T>(string file) where T : class
        {
            return new TestJsonSerializer().FromJson<T>(File.ReadAllText(Path.Combine(TestConfig.FindConfigDirectory(), file)));
        }

        static SpeechConfig Cfg() { return Load<SpeechConfig>("speech.json"); }

        static readonly string[] Words = { "partner", "childname", "listener", "goods", "site", "rumour", "direction" };

        [Test]
        public void EveryNameInTheSentences_IsAFragmentOrAKnownWord()
        {
            var cfg = Cfg();
            var known = new HashSet<string>(Words);
            foreach (var f in cfg.fragments) known.Add(f.name);
            foreach (var e in cfg.events) { known.Add(e.tag + ".who"); known.Add(e.tag + ".building"); }
            foreach (var t in cfg.lines.Select(l => l.text).Concat(cfg.fragments.SelectMany(f => f.options)))
                foreach (var k in SpeechBook.Keys(t)) Assert.That(known.Contains(k), "{" + k + "} in: " + t);
        }

        [Test]
        public void EveryAnswer_AnswersATopic()
        {
            var cfg = Cfg();
            var topics = new HashSet<string>(cfg.lines.Select(l => l.topic));
            foreach (var l in cfg.lines) if (l.replyTo != "") Assert.That(topics.Contains(l.replyTo), l.text);
        }

        [Test]
        public void EverySentence_ComesOutWhole()
        {
            var cfg = Cfg();
            var book = new SpeechBook(cfg);
            var rng = new SeededRandom(1);
            foreach (var l in cfg.lines)
            {
                var f = Everything(l, cfg);
                Assert.That(book.Fitting(f, l.replyTo), Has.Member(l), l.text);
                for (int i = 0; i < 10; i++)
                {
                    var s = book.Fill(l.text, f, rng);
                    Assert.That(s, Is.Not.Empty);
                    Assert.That(s.Contains("{") || s.Contains("}") || s.Contains("  "), Is.False, s);
                    Assert.That(char.IsUpper(s[0]), s);
                }
            }
        }

        // Exactly what this line asks for, and every word.
        static SpeechFacts Everything(SpeechLine l, SpeechConfig cfg)
        {
            var f = new SpeechFacts();
            foreach (var c in l.when) if (c[0] != '!') f.Tag(c);
            foreach (var w in Words) f.Word(w, "x");
            foreach (var e in cfg.events) f.Word(e.tag + ".who", "x").Word(e.tag + ".building", "x");
            return f;
        }

        [Test]
        public void ALineWithoutItsWord_IsNotSaid()
        {
            var book = new SpeechBook(new SpeechConfig { lines = new[] { new SpeechLine { text = "Where is {partner}?" } } });
            Assert.That(book.Fitting(new SpeechFacts()), Is.Empty);
            Assert.That(book.Fitting(new SpeechFacts().Word("partner", "Edda")).Count, Is.EqualTo(1));
        }

        [Test]
        public void Conditions_MustAllHold()
        {
            var book = new SpeechBook(new SpeechConfig { lines = new[] { new SpeechLine { when = new[] { "hungry", "!child" }, text = "Bread." } } });
            Assert.That(book.Fitting(new SpeechFacts().Tag("hungry")).Count, Is.EqualTo(1));
            Assert.That(book.Fitting(new SpeechFacts().Tag("hungry").Tag("child")), Is.Empty);
            Assert.That(book.Fitting(new SpeechFacts()), Is.Empty);
        }

        [Test]
        public void AStarvingPerson_MostlyTalksOfFood()
        {
            var book = new SpeechBook(Cfg());
            var rng = new SeededRandom(5);
            var f = new SpeechFacts().Tag("adult").Tag("hungry").Tag("starving").Tag("content").Tag("summer").Tag("alone");
            var fit = book.Fitting(f);
            int food = 0;
            for (int i = 0; i < 500; i++) if (book.Pick(fit, rng).topic == "hunger") food++;
            Assert.That(food, Is.GreaterThan(400));
        }

        [Test]
        public void EveryoneHasSomethingToSay_InEverySeason()
        {
            var book = new SpeechBook(Cfg());
            foreach (var age in new[] { "child", "youth", "adult", "elder" })
                foreach (var mood in new[] { "cheerful", "content", "gloomy" })
                    Assert.That(book.Fitting(new SpeechFacts().Tag(age).Tag(mood).Tag("alone")), Is.Not.Empty, age + " " + mood);
        }
    }
}
