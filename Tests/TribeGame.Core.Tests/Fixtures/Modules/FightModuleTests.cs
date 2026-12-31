using System.Linq;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Raids by weak foes and how people meet them. Only the fights and the tribe's steps run.</summary>
    [TestFixture]
    public class FightModuleTests : CoreTestBase
    {
        SimulationContext _sim;
        FightsConfig Cfg { get { return _sim.Config.Dungeon.fights; } }
        AttackConfig Of(EntranceType t) { return _sim.Fights.AttackOf((int)t); }

        [SetUp]
        public void SetUp()
        {
            _sim = new SimulationContext(TestConfig.LoadFresh(), 60, 60, new SeededRandom(5));
            _sim.Grid.FillEmpty(TileType.Grass);
            _sim.DriveOnly(_sim.Tribe, _sim.Fights);
            _sim.Calendar.AdvanceMinute();
            while (_sim.Calendar.Hour != 12) _sim.AdvanceHours(1);
            Cfg.deathChance = 0f;
        }

        /// A grown person; `heart` 1 is brave, 0 timid.
        Character Person(int x, int y, float heart = 1f, float age = 30f, int hp = 0)
        {
            var s = Sheet().Age(age).Build();
            s.Wisdom = s.Strength = s.Dexterity = s.Constitution = 12;
            s.Aggression = s.Loyalty = heart; s.Caution = 1f - heart;
            s.CurrentHP = hp > 0 ? hp : s.MaxHP;
            s.Rest = 95f; s.Hunger = 90f;
            return _sim.Tribe.Spawn(s, new GridPos(x, y));
        }

        void Dread(int dread) { foreach (var e in _sim.Config.Dungeon.entrances) e.attack.dread = dread; }

        int Logged(string code) { return _sim.EventLog.Entries.Count(e => e.code == code); }

        void RunUntilOver(Raid raid, int minutes = 900) { for (int i = 0; i < minutes && !raid.over; i++) _sim.AdvanceMinutes(1); Assert.That(raid.over, Is.True, "over"); }

        // ── The dice ─────────────────────────────────────────────────────────

        [TestCase(1, 30, 5, false)] [TestCase(20, 0, 99, true)] [TestCase(10, 1, 11, true)] [TestCase(9, 1, 11, false)]
        public void Hitting(int roll, int attack, int defence, bool hits) { Assert.That(FightRules.Hits(roll, attack, defence), Is.EqualTo(hits)); }

        [Test]
        public void FearRating_GrowsWithCourageAndBattleExperience()
        {
            var brave = Person(1, 1, 1f).Sheet; var timid = Person(2, 2, 0f).Sheet;
            Assert.That(FightRules.FearRating(brave, Cfg), Is.GreaterThan(FightRules.FearRating(timid, Cfg)));
            int before = FightRules.FearRating(timid, Cfg);
            timid.BattleExperience = Cfg.levels[1];
            Assert.That(FightRules.FightBonus(timid.BattleExperience, Cfg), Is.EqualTo(2));
            Assert.That(FightRules.FearRating(timid, Cfg), Is.EqualTo(before + 4));
        }

        [Test]
        public void Numbers_FollowTheFitAdults_WithinLimits()
        {
            Assert.That(FightRules.Numbers(1, 0f, 1f, Cfg), Is.EqualTo(Cfg.minFoes));
            Assert.That(FightRules.Numbers(10, 0f, 1f, Cfg), Is.EqualTo(3));
            Assert.That(FightRules.Numbers(10, 1f, 1f, Cfg), Is.EqualTo(5));
            Assert.That(FightRules.Numbers(100, 1f, 1f, Cfg), Is.EqualTo(Cfg.maxFoes));
        }

        // ── The alarm ────────────────────────────────────────────────────────

        [Test]
        public void SomeoneAwakeSeesThem_ShoutsTheAlarm_AndEveryoneNearTakesPart()
        {
            var a = Person(20, 20); var b = Person(24, 20); var far = Person(58, 58);
            var raid = _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(30, 20), 2);
            _sim.AdvanceMinutes(1);
            Assert.That(raid.seen, Is.True);
            Assert.That(Logged("raid.seen"), Is.EqualTo(1));
            Assert.That(_sim.Fights.FighterOf(a.Id), Is.Not.Null);
            Assert.That(_sim.Fights.FighterOf(b.Id), Is.Not.Null);
            Assert.That(_sim.Fights.FighterOf(far.Id), Is.Null);
            Assert.That(_sim.Dungeon.Sightings.Count, Is.EqualTo(1), "kept for the elder's screen");
            Assert.That(_sim.EventLog.Entries.Any(e => e.text.Contains("restless dead")), Is.False, "nobody knows their name");
        }

        [Test]
        public void ARaidNobodySees_IsNeverTold()
        {
            var raid = _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(30, 20), 2);
            RunUntilOver(raid);
            Assert.That(raid.seen, Is.False);
            Assert.That(_sim.EventLog.Entries.Any(e => e.code != null && e.code.StartsWith("raid.")), Is.False);
            _sim.AdvanceHours(6);
            Assert.That(_sim.Fights.Raids, Is.Empty);
            Assert.That(_sim.Fights.Foes, Is.Empty);
        }

        // ── Fear ─────────────────────────────────────────────────────────────

        [Test]
        public void WhoeverPassesTheRoll_Fights_AndWhoeverFails_Runs()
        {
            var c = Person(20, 20);
            Dread(-100);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(28, 20), 1);
            _sim.AdvanceMinutes(1);
            Assert.That(_sim.Fights.FighterOf(c.Id).Stance, Is.EqualTo(Stance.Fight));
            Assert.That(c.Brain.State, Is.EqualTo(BrainState.Fighting));
            _sim.Fights.Clear();
            Assert.That(c.Brain.InFight, Is.False);
            Dread(100);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(28, 20), 1);
            _sim.AdvanceMinutes(30);
            Assert.That(_sim.Fights.FighterOf(c.Id).Stance, Is.EqualTo(Stance.Flee));
            Assert.That(c.Body.TilePosition.x, Is.LessThan(20), "away from them");
        }

        [Test]
        public void Children_ThePregnant_AndTheBadlyHurt_NeverFight_AndChildrenAreLeftAlone()
        {
            Dread(-100);
            var child = Person(20, 20, age: 10f); var hurt = Person(21, 20, hp: 2); var mother = Person(22, 20);
            mother.Sheet.isPregnant = true;
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 3);
            int hits = 0;
            _sim.Fights.Struck += b => { if (b.personId == child.Id) hits++; };
            _sim.AdvanceMinutes(1);
            foreach (var c in new[] { child, hurt, mother }) Assert.That(_sim.Fights.FighterOf(c.Id).Stance, Is.EqualTo(Stance.Flee));
            _sim.AdvanceMinutes(240);
            Assert.That(hits, Is.EqualTo(0));
        }

        [Test]
        public void LedAstray_WhoeverLosesTheirNerve_FollowsTheLights()
        {
            Dread(100);
            var c = Person(20, 20);
            _sim.Fights.Place(EntranceType.StoneCircle, new GridPos(30, 20), 2);
            _sim.AdvanceMinutes(1);
            Assert.That(_sim.Fights.FighterOf(c.Id).Stance, Is.EqualTo(Stance.Astray));
            Assert.That(Logged("raid.astray"), Is.EqualTo(1));
        }

        // ── Blows ────────────────────────────────────────────────────────────

        [Test]
        public void ManyBraveSettlers_BeatAFewWeakFoes_AndLearnFromIt()
        {
            Dread(-100);
            var people = Enumerable.Range(0, 6).Select(i => Person(20 + i % 3, 20 + i / 3)).ToList();
            foreach (var p in people) p.Sheet.tool = ToolType.Axe;
            var raid = _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(26, 20), 2);
            RunUntilOver(raid);
            Assert.That(Logged("raid.over"), Is.EqualTo(1));
            _sim.AdvanceMinutes(2);
            Assert.That(people.All(p => p.IsAlive && !p.Brain.InFight || _sim.Fights.IsDown(p.Id)), Is.True);
            Assert.That(people.Count(p => p.Sheet.BattleExperience >= 1f), Is.GreaterThan(1), "those who were in it");
        }

        [Test]
        public void WhoeverLosesAllHealth_LiesForHours_AndGetsUpAgain()
        {
            Dread(-100);
            Of(EntranceType.OldGraveyard).attack = 50; Of(EntranceType.OldGraveyard).damage = 40; Of(EntranceType.OldGraveyard).hp = 500;
            var c = Person(20, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(22, 20), 1);
            _sim.AdvanceMinutes(90);
            Assert.That(c.IsAlive, Is.True);
            Assert.That(_sim.Fights.IsDown(c.Id), Is.True);
            Assert.That(c.Sheet.CurrentHP, Is.EqualTo(1));
            Assert.That(c.Sheet.HasStatus(StatusEffect.Wounded), Is.True);
            Assert.That(Logged("raid.down"), Is.EqualTo(1));
            _sim.AdvanceHours((int)Cfg.downHours + 1);
            Assert.That(_sim.Fights.IsDown(c.Id), Is.False);
            Assert.That(c.Brain.InFight, Is.False);
        }

        [Test]
        public void DeathInAFight_IsPossible_AndSaysWhy()
        {
            Cfg.deathChance = 1f; Dread(-100);
            Of(EntranceType.OldGraveyard).attack = 50; Of(EntranceType.OldGraveyard).damage = 40; Of(EntranceType.OldGraveyard).hp = 500;
            var c = Person(20, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(22, 20), 1);
            _sim.AdvanceMinutes(120);
            Assert.That(c.IsAlive, Is.False);
            Assert.That(_sim.EventLog.Entries.Any(e => e.code == "life.death" && e.text.Contains("killed by the grey figures")), Is.True);
            Assert.That(_sim.Fights.FighterOf(c.Id), Is.Null);
        }

        [Test]
        public void OnlyWhoeverStruckOrWasHit_LearnsFromIt()
        {
            Dread(-100);
            Of(EntranceType.OldGraveyard).hp = 1; Of(EntranceType.OldGraveyard).defence = -50; Of(EntranceType.OldGraveyard).attack = -50;
            var near = Person(20, 20); var late = Person(12, 20);
            var raid = _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(22, 20), 1);
            for (int i = 0; i < 300 && !raid.over; i++)
            {
                _sim.AdvanceMinutes(1);
                late.Body.StopMoving();       // stands ready, but never gets there
            }
            _sim.AdvanceMinutes(2);
            Assert.That(raid.over, Is.True);
            Assert.That(near.Sheet.BattleExperience, Is.EqualTo(2f), "one fight, one foe struck down");
            Assert.That(late.Sheet.BattleExperience, Is.EqualTo(0f));
        }

        [Test]
        public void BeingOutnumbered_IsOnlyWeighedOnce_AndNotTheNumbersThemselves()
        {
            Dread(-100);
            var a = Of(EntranceType.OldGraveyard);
            a.courage = 9; a.hp = 100000; a.attack = -50;     // a plain roll always passes; one lowered by the numbers would not
            for (int i = 0; i < 8; i++) Person(18 + i % 4, 20 + i / 4);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 1);
            _sim.AdvanceMinutes(200);
            Assert.That(_sim.Fights.Foes[0].Stands, Is.True);
            Assert.That(_sim.Fights.Foes[0].daunted, Is.True);
            a.courage = -100;                                 // it has weighed the numbers already
            _sim.AdvanceMinutes(30);
            Assert.That(_sim.Fights.Foes[0].Stands, Is.True);
        }

        [Test]
        public void AFoeThatRuns_SaysWhyInTheDiagnostics()
        {
            Dread(-100); Of(EntranceType.OldGraveyard).courage = -100; Of(EntranceType.OldGraveyard).hp = 1000;
            for (int i = 0; i < 4; i++) Person(20, 20 + i);
            RunUntilOver(_sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 1));
            Assert.That(_sim.Diagnostics.Entries.Count(e => e.code == "raid.runs" && e.text.Contains("outnumbered")), Is.EqualTo(1));
        }

        [TestCase(-100, true)] [TestCase(100, false)]
        public void WhoeverIsFurtherOff_ComesWhenCalled_IfTheyDare(int dread, bool comes)
        {
            Dread(dread);
            Person(20, 20); var far = Person(20, 50); var tooFar = Person(58, 58); var child = Person(22, 49, age: 9f);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 2);
            _sim.AdvanceMinutes(1);
            Assert.That(_sim.Fights.FighterOf(far.Id) != null, Is.EqualTo(comes));
            Assert.That(_sim.Fights.FighterOf(tooFar.Id), Is.Null);
            Assert.That(_sim.Fights.FighterOf(child.Id), Is.Null);
            if (!comes) return;
            _sim.AdvanceMinutes(60);
            Assert.That(far.Body.TilePosition.y, Is.LessThan(45), "on the way");
        }

        [Test]
        public void StruckFromTheFireside_AFoeThatFearsFire_StrikesBack()
        {
            Dread(-100);
            var a = Of(EntranceType.OldGraveyard); a.courage = 100; a.hp = 1000; a.attack = -50;     // it only ever misses
            var fire = _sim.Construction.PlaceBuilding(BuildingType.CampFire, new GridPos(20, 20), skipResourceCheck: true, quiet: true, allowTrees: true);
            _sim.Construction.Complete(fire);
            fire.AddStored(ResourceType.Wood, 50f);
            _sim.Fires.OnHour();
            var c = Person(22, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(24, 20), 1);
            int back = 0;
            _sim.Fights.Struck += b => { if (b.byFoe && b.personId == c.Id) back++; };
            _sim.AdvanceMinutes(120);
            Assert.That(back, Is.GreaterThan(3));
        }

        [Test]
        public void NotEveryoneStrikesInTheMinuteOfTheAlarm()
        {
            Dread(-100);
            Of(EntranceType.OldGraveyard).hp = 1000;
            for (int i = 0; i < 9; i++) if (i != 4) Person(19 + i % 3, 19 + i / 3);     // all round it
            var at = new System.Collections.Generic.HashSet<int>(); int m = 0;
            _sim.Fights.Struck += b => { if (!b.byFoe) at.Add(m); };
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(20, 20), 1);
            for (; m < 9; m++) _sim.AdvanceMinutes(1);
            Assert.That(at.Count, Is.GreaterThan(2));
        }

        [Test]
        public void WhoeverRunsHome_DoesNotRunThroughTheFoes()
        {
            Dread(100);
            var hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(30, 20), skipResourceCheck: true, quiet: true, allowTrees: true);
            _sim.Construction.Complete(hut);
            var c = Person(20, 20);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(22, 20), 1);
            _sim.AdvanceMinutes(12);
            Assert.That(c.Body.TilePosition.x, Is.LessThan(21), "away first, home later");
        }

        // ── Thieves ──────────────────────────────────────────────────────────

        BuildingData Store(float wheat)
        {
            var b = _sim.Construction.PlaceBuilding(BuildingType.GrainStore, new GridPos(40, 20), skipResourceCheck: true, quiet: true, allowTrees: true);
            _sim.Construction.Complete(b);
            b.AddStored(ResourceType.Wheat, wheat);
            return b;
        }

        [Test]
        public void Thieves_TakeFoodAndGo_WithinTheYearsLimit()
        {
            var store = Store(1000f);
            for (int n = 0; n < 8; n++)
            {
                var raid = _sim.Fights.Place(EntranceType.CaveMouth, new GridPos(34, 20), 6);
                RunUntilOver(raid);
                _sim.AdvanceHours(5);      // they get away with it
                Assert.That(_sim.Fights.Foes, Is.Empty);
            }
            Assert.That(store.GetStored(ResourceType.Wheat), Is.InRange(799f, 960f));
        }

        [Test]
        public void AThiefStruckDown_DropsTheFood()
        {
            Dread(-100);
            var store = Store(1000f);
            Of(EntranceType.CaveMouth).courage = 100;
            var raid = _sim.Fights.Place(EntranceType.CaveMouth, new GridPos(38, 20), 1);
            for (int i = 0; i < 200 && _sim.Fights.Foes[0].loot.Length == 0; i++) _sim.AdvanceMinutes(1);
            float gone = 1000f - store.GetStored(ResourceType.Wheat);
            Assert.That(gone, Is.GreaterThan(5f));
            Assert.That(_sim.Dungeon.Stolen.Sum(s => s.amount), Is.EqualTo(gone));
            _sim.Fights.Clear();
            Assert.That(_sim.Ground.Amount(ResourceType.Wheat), Is.EqualTo(gone));
            Assert.That(_sim.Dungeon.Stolen, Is.Empty);
        }

        // ── Saving ───────────────────────────────────────────────────────────

        [Test]
        public void AFight_GoesOnTheSame_AfterLoading()
        {
            for (int i = 0; i < 5; i++) Person(20 + i, 20, i / 4f);
            _sim.Fights.Place(EntranceType.OldGraveyard, new GridPos(30, 20), 4);
            _sim.AdvanceMinutes(40);
            var json = new TestJsonSerializer();
            string save = json.ToJson(SaveGameMapper.Capture(_sim, "fight", new System.DateTime(2026, 1, 1)));
            var loaded = SaveGameMapper.Restore(json.FromJson<SaveGame>(save), _sim.Config, Log);
            loaded.DriveOnly(loaded.Tribe, loaded.Fights);
            Assert.That(loaded.Fights.Foes.Count, Is.EqualTo(4));
            _sim.AdvanceMinutes(120); loaded.AdvanceMinutes(120);
            Assert.That(loaded.Fights.Foes.Select(f => f.Tile + " " + f.hp + " " + f.mood), Is.EqualTo(_sim.Fights.Foes.Select(f => f.Tile + " " + f.hp + " " + f.mood)));
            Assert.That(loaded.Tribe.Members.Select(c => c.Sheet.CurrentHP + " " + c.Body.TilePosition), Is.EqualTo(_sim.Tribe.Members.Select(c => c.Sheet.CurrentHP + " " + c.Body.TilePosition)));
        }

        [Test]
        public void EveryEntrance_HasAnAttackPeopleCanTalkAbout()
        {
            foreach (var e in _sim.Config.Dungeon.entrances)
            {
                Assert.That(e.attack.crowd, Is.Not.EqualTo("").And.Not.EqualTo("strange figures"), e.type);
                Assert.That(e.attack.crowd.Contains(e.foe), Is.False, e.type + " gives the name away");
                Assert.That(e.attack.parsedAim != RaidAim.Store || e.attack.parsedGoods.Length > 0, Is.True, e.type);
            }
        }
    }
}
