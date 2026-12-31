using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Levels and classes: settlers, civilians to 5, soldiers to 10, heroes to 20, and the old self that stays.</summary>
    [TestFixture]
    public class ClassRulesTests : CoreTestBase
    {
        const int Hour = GameCalendar.MinutesPerHour;
        ClassesConfig Cfg { get { return Config.Classes; } }

        CharacterSheet Adult(float age = 25f) { return Sheet().Age(age).Build(); }
        static void Work(CharacterSheet s, JobType job, float hours) { ClassRules.Worked(s, job, (int)(hours * Hour)); }

        [Test]
        public void TheShippedClasses_AreSound()
        {
            Assert.That(Cfg.levelHours.Length, Is.EqualTo(20));
            Assert.That(Cfg.classes.Where(c => c.parsedTier == ClassTier.Civilian).All(c => c.maxLevel == 5), Is.True);
            Assert.That(Cfg.classes.Where(c => c.parsedTier == ClassTier.Soldier).All(c => c.maxLevel == 10), Is.True);
            Assert.That(Cfg.classes.Where(c => c.parsedTier == ClassTier.Hero).All(c => c.maxLevel == 20), Is.True);
            foreach (var q in Config.Individuals.labour.quotas.SelectMany(q => q.roles)) Assert.That(Cfg.ForJob(q.parsedJob), Is.Not.Null, q.job);
            Assert.That(Cfg.ForJob(JobType.Idle), Is.Null);
        }

        [Test]
        public void ASettler_IsAllround_AndGetsAClassAtLevel3_FromTheWorkTheyDidMost()
        {
            var s = Adult();
            Assert.That(ClassRules.Level(s), Is.EqualTo(1));
            Assert.That(ClassRules.ClassOf(s), Is.Null);
            Work(s, JobType.Woodcutter, 700f);
            Assert.That(ClassRules.Level(s), Is.EqualTo(2));
            Assert.That(ClassRules.ClassOf(s), Is.Null);
            Assert.That(ClassRules.Leaning(s).id, Is.EqualTo("woodcutter"));
            Work(s, JobType.Farmer, 1701f);
            Assert.That(ClassRules.ClassOf(s).id, Is.EqualTo("farmer"));
            Assert.That(ClassRules.Level(s), Is.EqualTo(3));
            Assert.That(s.Career.past, Is.Empty, "a settler is no former self");
        }

        [Test]
        public void WhoeverNeverHadATrade_StaysASettler_UntilTheyHaveOne()
        {
            var s = Adult();
            Work(s, JobType.Idle, 5000f);
            Assert.That(ClassRules.Level(s), Is.EqualTo(2));
            Work(s, JobType.Hunter, Cfg.practiceHours - 1f);
            Assert.That(ClassRules.ClassOf(s), Is.Null);
            Work(s, JobType.Hunter, 2f);
            Assert.That(ClassRules.ClassOf(s).id, Is.EqualTo("hunter"));
        }

        [Test]
        public void ACivilian_GrowsOnlyByTheirOwnWork_AndEndsAt5()
        {
            var s = Adult();
            Assert.That(ClassRules.Become(s, "farmer"), Is.True);
            int before = s.Career.minutes;
            Work(s, JobType.Woodcutter, 500f);
            ClassRules.Fought(s, 10f);
            Assert.That(s.Career.minutes, Is.EqualTo(before));
            Work(s, JobType.Farmer, 200000f);
            Assert.That(ClassRules.Level(s), Is.EqualTo(5));
            Assert.That(ClassRules.Progress(s), Is.EqualTo(-1f));
        }

        [TestCase("soldier", 10)] [TestCase("mage", 20)] [TestCase("smith", 5)]
        public void EveryTier_HasItsHighestLevel(string id, int max)
        {
            Assert.That(ClassRules.Level(Cfg, Cfg.Find(id), 300000 * Hour), Is.EqualTo(max));
            Assert.That(ClassRules.Level(Cfg, Cfg.Find(id), 0), Is.EqualTo(3));
        }

        [Test]
        public void WhoeverChanges_KeepsTheOldSelf_AndCanTakeItUpAgain()
        {
            var s = Adult(60f);
            ClassRules.Become(s, "mage");
            s.Career.minutes = (int)Cfg.levelHours[14] * Hour;
            Assert.That(ClassRules.Level(s), Is.EqualTo(15));
            Assert.That(ClassRules.Become(s, "shopkeeper"), Is.True);
            Assert.That(ClassRules.Level(s), Is.EqualTo(3));
            Assert.That(s.Career.past.Single().id, Is.EqualTo("mage"));
            Assert.That(ClassRules.Level(Cfg, Cfg.Find("mage"), s.Career.past[0].minutes), Is.EqualTo(15));
            Assert.That(ClassRules.Become(s, "shopkeeper"), Is.False);
            Assert.That(ClassRules.Become(s, "nonsense"), Is.False);
            ClassRules.Become(s, "mage");
            Assert.That(ClassRules.Level(s), Is.EqualTo(15));
            Assert.That(s.Career.past.Single().id, Is.EqualTo("shopkeeper"));
        }

        [Test]
        public void Settlers_StartAt1Or2_ChildrenEarnNothing()
        {
            var factory = new CharacterFactory(Config, new SeededRandom(3));
            Assert.That(ClassRules.Level(factory.CreateSettler(20, null)), Is.EqualTo(1));
            Assert.That(ClassRules.Level(factory.CreateSettler(64, null)), Is.EqualTo(2));
            var child = factory.CreateSettler(9, null);
            Work(child, JobType.Idle, 3000f);
            Assert.That(child.Career.minutes, Is.EqualTo(0));
        }

        [Test]
        public void AFightTeachesASettler_ALittle()
        {
            var s = Adult();
            ClassRules.Fought(s, 2f);
            Assert.That(s.Career.minutes, Is.EqualTo((int)(2f * Cfg.fightHours * Hour)));
        }

        [Test]
        public void Progress_RunsFrom0To1()
        {
            var s = Adult();
            Assert.That(ClassRules.Progress(s), Is.EqualTo(0f));
            Work(s, JobType.Idle, Cfg.levelHours[1] / 2f);
            Assert.That(ClassRules.Progress(s), Is.EqualTo(0.5f).Within(0.01f));
        }

        [Test]
        public void ClassAndLevel_ChangeNothingInWorkOrFights()
        {
            var a = Adult(); var b = Adult();
            ClassRules.Become(b, "mage"); b.Career.minutes = 249000 * Hour;
            var fights = Config.Dungeon.fights;
            Assert.That(b.MaxHP, Is.EqualTo(a.MaxHP));
            Assert.That(FightRules.Attack(b, fights), Is.EqualTo(FightRules.Attack(a, fights)));
            Assert.That(FightRules.Defence(b, fights), Is.EqualTo(FightRules.Defence(a, fights)));
            Assert.That(FightRules.FearRating(b, fights), Is.EqualTo(FightRules.FearRating(a, fights)));
        }

        [Test]
        public void ACareer_IsSaved()
        {
            var s = Adult();
            Work(s, JobType.Farmer, 2500f);
            ClassRules.Become(s, "soldier");
            var json = new TestJsonSerializer();
            var sim = Sim().Size(20, 20).Build();
            sim.Tribe.Spawn(s, new GridPos(5, 5));
            var loaded = SaveGameMapper.Restore(json.FromJson<SaveGame>(json.ToJson(SaveGameMapper.Capture(sim, "x", new System.DateTime(2026, 1, 1)))), Config, Log);
            var c = loaded.Tribe.Members[0].Sheet;
            Assert.That(ClassRules.ClassOf(c).id, Is.EqualTo("soldier"));
            Assert.That(c.Career.past.Single().id, Is.EqualTo("farmer"));
            Assert.That(c.Career.practice.Single().minutes, Is.EqualTo(2500 * Hour));
        }

        [Test]
        public void AFormat14Save_BeginsItsCareers()
        {
            var sim = Sim().Size(20, 20).Build();
            sim.Tribe.Spawn(Adult(50f), new GridPos(5, 5)); sim.Tribe.Spawn(Adult(20f), new GridPos(6, 5));
            var save = SaveGameMapper.Capture(sim, "old", new System.DateTime(2026, 1, 1));
            save.formatVersion = 14;
            foreach (var m in save.tribe.members) m.sheet.career = null;
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            Assert.That(loaded.Tribe.Members.Select(m => ClassRules.Level(m.Sheet)).ToArray(), Is.EqualTo(new[] { 2, 1 }));
        }

        [Test]
        public void AFoe_GrowsWithItsLevel_UpToItsHighest()
        {
            var per = Config.Dungeon.fights.foeLevel;
            foreach (var e in Config.Dungeon.entrances)
            {
                Assert.That(FightRules.AtLevel(e.attack, 1, per), Is.SameAs(e.attack), "level 1 is what the config says");
                var three = FightRules.AtLevel(e.attack, 3, per);
                Assert.That(three.hp, Is.GreaterThan(e.attack.hp));
                Assert.That(three.attack, Is.EqualTo(e.attack.attack + 2 * per.attack));
                Assert.That(FightRules.AtLevel(e.attack, 9, per).hp, Is.EqualTo(three.hp), "basic foes have 3 levels");
            }
        }
    }
}
