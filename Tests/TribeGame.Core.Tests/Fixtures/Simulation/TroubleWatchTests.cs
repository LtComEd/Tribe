using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>What the village can't get done is noticed, explained, said aloud, and kept for the elder.</summary>
    [TestFixture]
    public class TroubleWatchTests : CoreTestBase
    {
        SimulationContext _sim;
        SpeechSystem _speech;
        Character _smith;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimBuilder(TestConfig.LoadFresh()).Log(Log).Size(120, 12).Random(new SeededRandom(4)).AtHour(8).Build();
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(5, 5), skipResourceCheck: true);
            _sim.Construction.Complete(fire);
            _smith = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(6, 6));
            _smith.Sheet.currentJob = JobType.Carpenter;
            _smith.Sheet.Dexterity = 10;
            _sim.DriveOnly(_sim.Troubles);
            _speech = new SpeechSystem(_sim, _sim.Config.Speech);
            _sim.Config.Speech.linesPerHour = 0f;       // only news
        }

        void Days(int n) { _sim.AdvanceHours(24 * n); }

        // (The hut also waits for wood: another matter.)
        LogEntry[] Told(string code) { return _sim.EventLog.Entries.Where(e => e.code == code && !e.text.StartsWith("No wood")).ToArray(); }

        BuildingData SiteWithoutClay()
        {
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8));
            Assert.That(_sim.Construction.Lacking(hut).ContainsKey(ResourceType.Clay), Is.True);
            GridBuilder.AddResource(_sim.Grid, 10, 5, ResourceType.Wood, 500f, 0f);
            return hut;
        }

        [Test]
        public void NoClayAnywhere_IsToldAfterSomeDays_ByTheCarpenter_AndReachesTheElder()
        {
            SiteWithoutClay();
            Days(3);
            Assert.That(Told("trouble.material"), Is.Empty, "not at once");
            Days(1);
            var told = Told("trouble.material").Single();
            Assert.That(told.text, Is.EqualTo("No clay for the hut: there is none on this land."));
            Assert.That(told.creatureId, Is.EqualTo(_smith.Id));
            _sim.AdvanceHours(1);
            var line = _speech.Log.First(u => !u.isReply);
            Assert.That(line.topic, Is.EqualTo("want"));
            Assert.That(line.text, Is.StringContaining("clay"));
            var subject = _sim.ElderBook.Subjects.First(s => s.topics.Contains("want"));
            Assert.That(_sim.ElderBook.About(subject).Count, Is.EqualTo(1));
            Assert.That(_sim.Troubles.Known.Count, Is.EqualTo(1));
            // Not every day again.
            Days(10);
            Assert.That(Told("trouble.material").Length, Is.EqualTo(1));
        }

        [TestCase(20, null)] [TestCase(65, null)] [TestCase(110, "it is too far for a day. The nearest is 105 tiles to the east.")]
        public void ClayFarOff_SaysHowFarAndWhere(int tiles, string text)
        {
            SiteWithoutClay();
            GridBuilder.AddResource(_sim.Grid, tiles, 5, ResourceType.Clay, 500f, 0f);
            Days(5);
            if (text == null) { Assert.That(Told("trouble.material"), Is.Empty, "it can be fetched: patience first"); return; }
            Assert.That(Told("trouble.material").Single().text, Is.StringEnding(text));
        }

        [Test]
        public void WhatCouldBeDone_IsToldOnlyAfterLonger()
        {
            SiteWithoutClay();
            GridBuilder.AddResource(_sim.Grid, 20, 5, ResourceType.Clay, 500f, 0f);
            Days(11);
            Assert.That(Told("trouble.material").Single().text, Is.StringContaining("nobody has got round to it"));
        }

        [Test]
        public void OnceItMoves_ItIsOver()
        {
            var hut = SiteWithoutClay();
            Days(5);
            var cargo = new Cargo(); cargo.Add(ResourceType.Clay, 10f);
            _sim.Construction.Deliver(hut, cargo);
            Days(1);
            Assert.That(Told("trouble.over").Single().text, Is.EqualTo("There is clay again for the hut.").Or.EqualTo("There is wood again for the hut."));
            Assert.That(_sim.Troubles.Known.Any(t => t.hasResource && t.Resource == ResourceType.Clay), Is.False);
        }

        [Test]
        public void WithoutACarpenter_TheVillageSaysSo()
        {
            SiteWithoutClay();
            _smith.Sheet.currentJob = JobType.Hunter;
            Days(5);
            Assert.That(Told("trouble.material").First().text, Is.StringEnding("the village has no carpenter."));
        }

        [Test]
        public void AnOrderThatFails_IsAnsweredAtOnce()
        {
            GridBuilder.AddResource(_sim.Grid, 100, 5, ResourceType.Stone, 50f, 0f);
            var order = _sim.Tasks.Order(GameTaskKind.Gather, new GridPos(100, 5), _smith.Id);
            _sim.Tasks.Fail(order);
            Assert.That(Told("trouble.order").Single().text, Is.EqualTo("An order wasn't carried out, to fetch the stone (95 tiles to the east): nobody finds a way there."));
            _sim.AdvanceHours(1);
            Assert.That(_speech.Log.First(u => !u.isReply).text, Is.StringContaining("fetch the stone"));
            Assert.That(_sim.Troubles.Known.Count, Is.EqualTo(1));
            Days(4);
            Assert.That(_sim.Troubles.Known, Is.Empty, "an old order is forgotten");
        }

        [Test]
        public void WhoeverSleeps_TellsItInTheMorning()
        {
            _smith.Sheet.Rest = 5f; _smith.OnHour();
            Assert.That(SensoryWorld.IsAsleep(_smith), Is.True);
            GridBuilder.AddResource(_sim.Grid, 100, 5, ResourceType.Stone, 50f, 0f);
            _sim.Tasks.Fail(_sim.Tasks.Order(GameTaskKind.Gather, new GridPos(100, 5), _smith.Id));
            _sim.AdvanceHours(3);
            Assert.That(_speech.Log, Is.Empty);
            _smith.Brain.WakeUp(new Stimulus(StimulusKind.Touch, new GridPos(6, 6), 1f, "a shake"));
            _sim.AdvanceHours(1);
            Assert.That(_speech.Log.Count(u => u.topic == "want"), Is.EqualTo(1));
        }

        [Test]
        public void EveryHoldUp_HasWordsForThePeople()
        {
            // What TroubleWatch can come up with, and nothing left without a line.
            var cases = new[] {
                "material far", "material none", "material unreachable", "material noworker", "material slow", "building noworker", "building clearing",
                "building slow", "harvest full", "harvest slow", "work noworker", "order unreachable", "order slow" };
            var words = new[] { "goods", "building", "work", "job", "direction" };
            foreach (var c in cases)
            {
                var f = new SpeechFacts().Tag("trouble").Tag("adult");
                foreach (var t in c.Split(' ')) f.Tag("trouble." + t);
                foreach (var w in words) f.Word("trouble." + w, w);
                f.words.Remove(c == "work noworker" ? "trouble.goods" : "x");
                Assert.That(_speech.Book.Fitting(f).Any(l => l.topic == "want"), Is.True, c + " (someone else's)");
                f.Tag("trouble.own");
                Assert.That(_speech.Book.Fitting(f).Any(l => l.topic == "want"), Is.True, c);
            }
        }

        [Test]
        public void AfterLoading_ItIsNotToldAgain()
        {
            SiteWithoutClay();
            Days(5);
            var json = new TestJsonSerializer();
            var loaded = SaveGameMapper.Restore(json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(_sim, "x", new System.DateTime(2026, 1, 1)))), _sim.Config, Log);
            loaded.DriveOnly(loaded.Troubles);
            loaded.AdvanceHours(24 * 5);
            Assert.That(loaded.EventLog.Entries.Count(e => e.code == "trouble.material"), Is.EqualTo(Told("trouble.material").Length));
            Assert.That(loaded.Troubles.Known.Count, Is.EqualTo(_sim.Troubles.Known.Count));
        }
    }
}
