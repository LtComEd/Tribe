using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>When the foes have won, they send an emissary and the game stands still.</summary>
    [TestFixture]
    public class EmissaryModuleTests : CoreTestBase
    {
        SimulationContext _sim;
        FightsConfig Cfg { get { return _sim.Config.Dungeon.fights; } }

        [SetUp]
        public void SetUp()
        {
            _sim = new SimulationContext(TestConfig.LoadFresh(), 60, 60, new SeededRandom(5));
            _sim.Grid.FillEmpty(TileType.Grass);
            _sim.DriveOnly(_sim.Tribe, _sim.Fights, _sim.Emissary);
            while (_sim.Calendar.Hour != 12) _sim.AdvanceHours(1);
        }

        Character Person(int x, int y, float age = 30f)
        {
            var s = Sheet().Age(age).Build();
            s.Wisdom = s.Strength = s.Dexterity = s.Constitution = 12;
            s.CurrentHP = s.MaxHP; s.Rest = 95f; s.Hunger = 90f;
            return _sim.Tribe.Spawn(s, new GridPos(x, y));
        }

        AttackConfig Of(EntranceType t) { return _sim.Fights.AttackOf((int)t); }

        [Test]
        public void Power_GrowsWithHealthDamageAndAim()
        {
            float one = FightRules.Power(0.5f, 3f, 8f);
            Assert.That(FightRules.Power(0.8f, 3f, 8f), Is.GreaterThan(one));
            Assert.That(FightRules.Power(0.5f, 5f, 8f), Is.GreaterThan(one));
            Assert.That(FightRules.Power(0.5f, 3f, 16f), Is.GreaterThan(one));
            Assert.That(FightRules.HitChance(0, 11), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(FightRules.HitChance(0, 99), Is.EqualTo(0.05f).Within(0.001f));
        }

        [Test]
        public void AFairFight_BringsNoEmissary()
        {
            for (int i = 0; i < 4; i++) Person(20 + i, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(28, 20), 3);
            _sim.AdvanceMinutes(5);
            Assert.That(_sim.Fights.IsOn, Is.True);
            Assert.That(_sim.Emissary.IsHere, Is.False);
        }

        [Test]
        public void FoesTwiceAsStrongAsAllDefenders_SendOne_AndTheGameStandsStill()
        {
            for (int i = 0; i < 4; i++) Person(20 + i, 20);
            Of(EntranceType.OldGraveyard).hp = 200;
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(28, 20), 3);
            _sim.AdvanceMinutes(5);
            var e = _sim.Emissary;
            Assert.That(e.IsHere, Is.True);
            Assert.That(e.Why, Is.EqualTo(EmissaryWhy.TooStrong));
            Assert.That(e.FoePower, Is.GreaterThanOrEqualTo(2f * e.VillagePower));
            Assert.That(e.VillagePower, Is.GreaterThan(0f));
            Assert.That(_sim.EventLog.Entries.Count(x => x.code == "raid.emissary"), Is.EqualTo(1));
            Assert.That(_sim.EventLog.Entries.Any(x => x.text.Contains("restless dead")), Is.False, "nobody knows their name");
            long hour = _sim.Calendar.TotalHours;
            _sim.AdvanceHours(5);
            Assert.That(_sim.Calendar.TotalHours, Is.EqualTo(hour));
        }

        [Test]
        public void StrongFoesNobodyHasSeen_SendNobodyYet()
        {
            Of(EntranceType.OldGraveyard).hp = 2000;
            Person(5, 5);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(50, 50), 6);
            _sim.AdvanceMinutes(1);
            Assert.That(_sim.Emissary.IsHere, Is.False);
        }

        [Test]
        public void DefendersFarAway_CountToo()
        {
            for (int i = 0; i < 2; i++) Person(20 + i, 20);
            for (int i = 0; i < 12; i++) Person(50 + i % 4, 50 + i / 4);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 6);
            _sim.AdvanceMinutes(1);
            Assert.That(_sim.Fights.IsOn, Is.True);
            Assert.That(_sim.Emissary.IsHere, Is.False);
        }

        [Test]
        public void HalfThePeopleKilledByFoes_BringsIt_LessDoesNot()
        {
            Cfg.deathChance = 1f; Cfg.emissaryPower = 1e6f;
            var a = Of(EntranceType.OldGraveyard); a.attack = 50; a.damage = 40; a.hp = 100000;
            foreach (var e in _sim.Config.Dungeon.entrances) e.attack.dread = -100;
            for (int i = 0; i < 6; i++) Person(20 + i, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(23, 24), 1);
            for (int i = 0; i < 600 && !_sim.Emissary.IsHere; i++)
            {
                _sim.AdvanceMinutes(1);
                if (_sim.Tribe.Population > 3) Assert.That(_sim.Emissary.IsHere, Is.False);
            }
            Assert.That(_sim.Emissary.IsHere, Is.True);
            Assert.That(_sim.Emissary.Why, Is.EqualTo(EmissaryWhy.HalfKilled));
            Assert.That(_sim.Emissary.Killed, Is.EqualTo(3));
            Assert.That(_sim.Tribe.Population, Is.EqualTo(3));
        }

        [TestCase(EmissaryAnswer.Fight)] [TestCase(EmissaryAnswer.Submit)]
        public void TheAnswer_IsGivenOnce_Told_AndSaved(EmissaryAnswer answer)
        {
            Person(20, 20);
            _sim.Emissary.Reply(answer);
            Assert.That(_sim.Emissary.Answer, Is.EqualTo(EmissaryAnswer.None), "nobody asked");
            _sim.Emissary.Send((int)EntranceType.AncientGate, EmissaryWhy.TooStrong);
            _sim.Emissary.Reply(answer);
            _sim.Emissary.Reply(answer == EmissaryAnswer.Fight ? EmissaryAnswer.Submit : EmissaryAnswer.Fight);
            Assert.That(_sim.Emissary.Answer, Is.EqualTo(answer));
            Assert.That(_sim.EventLog.Entries.Count(x => x.code == "raid.answer"), Is.EqualTo(1));

            var json = new TestJsonSerializer();
            string save = json.ToJson(SaveGameMapper.Capture(_sim, "end", new System.DateTime(2026, 1, 1)));
            var loaded = SaveGameMapper.Restore(json.FromJson<SaveGame>(save), _sim.Config, Log);
            Assert.That(loaded.Emissary.IsHere, Is.True);
            Assert.That(loaded.Emissary.Answer, Is.EqualTo(answer));
            Assert.That(loaded.Emissary.Crowd, Is.EqualTo(_sim.Emissary.Crowd));
        }

        [Test]
        public void Dismissed_TheGameGoesOn()
        {
            Person(20, 20);
            _sim.Emissary.Send((int)EntranceType.AncientGate, EmissaryWhy.HalfKilled);
            _sim.Emissary.Dismiss();
            long hour = _sim.Calendar.TotalHours;
            _sim.AdvanceHours(2);
            Assert.That(_sim.Calendar.TotalHours, Is.EqualTo(hour + 2));
        }

        [Test]
        public void AFormat13Save_HasNoEmissary()
        {
            var save = SaveGameMapper.Capture(_sim, "old", new System.DateTime(2026, 1, 1));
            save.formatVersion = 13; save.emissary = null;
            SaveMigrations.Upgrade(save);
            Assert.That(save.formatVersion, Is.EqualTo(SaveGame.CurrentFormatVersion));
            Assert.That(SaveGameMapper.Restore(save, _sim.Config, Log).Emissary.IsHere, Is.False);
        }
    }
}
