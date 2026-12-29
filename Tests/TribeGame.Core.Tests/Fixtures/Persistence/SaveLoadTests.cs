using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Saving and loading, end to end. The key promise: a game saved at any
    /// moment and loaded again plays on exactly as if it had never stopped.
    /// </summary>
    [TestFixture]
    public class SaveLoadTests : CoreTestBase
    {
        static readonly DateTime FixedTime = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

        // Day 4, 22:02 — just after the hourly decisions: people are walking
        // home or to the fire, the hut's tenants sleep by a burning fire, and
        // the cold has just woken those outside.
        // The save point: from 06:00 on day 4 (searching up to two days), the first minute when someone is
        // walking and a hut is heated, stocked and lived in (a busy moment, so the
        // round trip proves something; tuning walking or work moves it).
        const int SearchFromMinutes = 3 * 24 * 60;
        const int SearchForMinutes  = 2 * 24 * 60;

        static void AdvanceToSavePoint(SimulationContext sim)
        {
            sim.AdvanceMinutes(SearchFromMinutes);
            for (int m = 0; m < SearchForMinutes && !Busy(sim); m++) sim.Tick();
        }

        static bool Busy(SimulationContext sim)
        {
            bool walking = false;
            foreach (var c in sim.Tribe.Members) if (c.Body.IsMoving && c.Brain.CurrentTask != null) walking = true;
            var hut = sim.Housing.Homes().Find(h => h.heatingC > 0f);
            return walking && hut != null && hut.occupantIds.Count > 0
                && hut.GetStored(ResourceType.Wood) > 0f && sim.Housing.FoodStored(hut) > 0f;
        }

        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "tribe-saves-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        /// A small generated world with a settled tribe, some jobs and a hut being
        /// built (tenants move in, stock it and heat it), starting in December so
        /// cold nights wake people (restlessness, comfort seeking, alarms) — the
        /// save must carry all of that.
        SimulationContext NewGame(int seed)
        {
            var sim = new SimBuilder(Config).Size(40, 40).Calendar(new GameCalendar(6, 1, 12, 900))
                                            .Random(new SeededRandom(seed)).Log(Log).Build();
            var gen = new WorldGenerationAlgorithm(new WorldGenSettings { startSearchRadius = 8, startScanRadius = 3 },
                                                   new PerlinNoise(seed), seed, Log);
            gen.GenerateAll(sim.Grid);
            for (int i = 0; i < 20; i++)
                GridBuilder.AddResource(sim.Grid, gen.StartPosition.x - 10 + i, gen.StartPosition.y + 2, ResourceType.Berries, 150f, 2f);

            sim.Tribe.Settle(gen.StartPosition, 8, new Dictionary<ResourceType, float>
            {
                { ResourceType.Berries, 30f }, { ResourceType.Wood, 60f }, { ResourceType.Clay, 20f }
            });
            sim.Construction.PlaceBuilding(BuildingType.Hut, sim.Grid.FindBuildableTile(gen.StartPosition, 6).Position);
            sim.Tribe.Members[0].Sheet.currentJob = JobType.Carpenter;
            sim.Tribe.Members[1].Sheet.currentJob = JobType.Woodcutter;
            sim.Senses.AddScent(gen.StartPosition, ScentType.Food, 3f, "roasting meat");
            return sim;
        }

        /// Full state as JSON, with the wall-clock time fixed so it compares.
        string StateOf(SimulationContext sim)
        {
            return new TestJsonSerializer().ToJson(SaveGameMapper.Capture(sim, "compare", FixedTime));
        }

        SimulationContext RoundTrip(SimulationContext sim, SaveCodecOptions options)
        {
            var json  = new TestJsonSerializer();
            var bytes = SaveCodec.Encode(json.ToJson(SaveGameMapper.Capture(sim, "rt", FixedTime)), options);
            var save  = json.FromJson<SaveGame>(SaveCodec.Decode(bytes, options.Passphrase));
            return SaveGameMapper.Restore(save, Config, Log);
        }

        // ── The core promise ─────────────────────────────────────────────────

        [Test]
        public void LoadedGame_ContinuesExactlyLikeTheOriginal()
        {
            var original = NewGame(6);   // a seed where the save point is busy (ScenarioIsRichEnough)
            AdvanceToSavePoint(original);

            var loaded = RoundTrip(original, new SaveCodecOptions());
            Assert.That(StateOf(loaded), Is.EqualTo(StateOf(original)), "state right after loading");

            original.AdvanceHours(20 * 24);
            loaded.AdvanceHours(20 * 24);

            Assert.That(StateOf(loaded), Is.EqualTo(StateOf(original)), "state after 20 more days");
            Assert.That(loaded.EventLog.History, Is.EqualTo(original.EventLog.History));
        }

        [Test]
        public void ScenarioIsRichEnoughToMeanSomething()
        {
            // Guards the test above: it only proves something if the game state
            // at the save point is busy (wake-ups, walking, tasks, a heated home).
            var sim = NewGame(6);
            AdvanceToSavePoint(sim);
            var homes = sim.Housing.Homes();
            Assert.That(homes.Count, Is.GreaterThan(0), "no hut was finished");
            var hut = homes.Find(h => h.heatingC > 0f);
            Assert.That(hut, Is.Not.Null, "no hut is heated");
            Assert.That(hut.occupantIds.Count, Is.GreaterThan(0), "nobody lives in the hut");
            Assert.That(hut.GetStored(ResourceType.Wood), Is.GreaterThan(0f), "the hut has no firewood");
            Assert.That(sim.Housing.FoodStored(hut), Is.GreaterThan(0f), "the hut has no food");
            int woken = 0, walking = 0, withTask = 0;
            foreach (var e in sim.EventLog.History) if (e.Contains("was woken")) woken++;
            foreach (var c in sim.Tribe.Members)
            {
                if (c.Body.IsMoving) walking++;
                if (c.Brain.CurrentTask != null) withTask++;
            }
            Assert.That(woken,    Is.GreaterThan(0), "nobody was woken");
            Assert.That(walking,  Is.GreaterThan(0), "nobody is walking");
            Assert.That(withTask, Is.GreaterThan(0), "nobody has a task");
        }

        [Test]
        public void SaveDuringSleepAndWalking_KeepsTasksAndActivityLocks()
        {
            var sim = NewGame(3);
            sim.AdvanceMinutes(16 * 60 + 23);   // into the night, 22:23
            var loaded = RoundTrip(sim, new SaveCodecOptions());

            for (int i = 0; i < sim.Tribe.Population; i++)
            {
                var a = sim.Tribe.Members[i];
                var b = loaded.Tribe.Members[i];
                Assert.That(b.Brain.IsSleeping, Is.EqualTo(a.Brain.IsSleeping));
                Assert.That(b.Body.IsBusy,      Is.EqualTo(a.Body.IsBusy));
                Assert.That(b.Body.WorldX,      Is.EqualTo(a.Body.WorldX));
                Assert.That(b.Brain.CurrentTask == null, Is.EqualTo(a.Brain.CurrentTask == null));
            }
        }

        [Test]
        public void EveryCodecOption_RoundTrips()
        {
            var sim = NewGame(11);
            sim.AdvanceHours(30);
            string expected = StateOf(sim);
            foreach (var options in new[]
            {
                new SaveCodecOptions(),
                new SaveCodecOptions { Encrypt = false },
                new SaveCodecOptions { Compress = false },
                SaveCodecOptions.ReadableJson()
            })
            {
                Assert.That(StateOf(RoundTrip(sim, options)), Is.EqualTo(expected));
            }
        }

        // ── Every field survives (independent of what a scenario happens to hit) ──

        [Test]
        public void BrainSnapshot_EveryFieldRoundTrips()
        {
            var sim   = Sim().Size(6, 6).Build();
            var json  = new TestJsonSerializer();
            var input = new BrainSnapshot
            {
                state = (int)BrainState.RaisingAlarm, decisionPending = false,
                hasTask = true, task = BrainTask.Shake(new GridPos(2, 3), 77),
                isSleeping = true, sleepHoursLeft = 4, restlessUntil = 123,
                alarmActive = true, alarmHasShouted = true,
                hasLastWakeCause = true,
                lastWakeCause = new Stimulus(StimulusKind.Smell, new GridPos(1, 1), 0.6f, "blood", alarming: true, sourceId: 5),
                unreachable = new[] { new UnreachableSnapshot { x = 4, y = 5, untilHour = 99 } },
                cargo = new[] { new ResourceAmountSnapshot { resource = (int)ResourceType.Wood, amount = 7.5f },
                                new ResourceAmountSnapshot { resource = (int)ResourceType.Berries, amount = 2f } },
                cargoLots = new[] { new LotSnapshot { resource = (int)ResourceType.Wood, amount = 7.5f, spoilsOnDay = -1 },
                                    new LotSnapshot { resource = (int)ResourceType.Berries, amount = 2f, spoilsOnDay = 40 } },
                meals = new[] { new ResourceAmountSnapshot { resource = (int)ResourceType.Bread, amount = 3f } },
                mealLots = new[] { new LotSnapshot { resource = (int)ResourceType.Bread, amount = 3f, spoilsOnDay = 41 } },
                workMinutesToday = 301, workDay = 12345,
                hasActiveTask = true,
                activeTask = new GameTask { kind = GameTaskKind.Eat, origin = TaskOrigin.Need, priority = 80,
                                            status = GameTaskStatus.Active, createdHour = 7 },
                pausedTasks = new[] { new GameTask { kind = GameTaskKind.Work, origin = TaskOrigin.Routine, priority = 40,
                                                     status = GameTaskStatus.Paused, pausedHour = 6,
                                                     Step = BrainTask.Haul(new GridPos(2, 3), 9) } }
            };
            System.Array.Sort(input.cargo, (x, y) => x.resource.CompareTo(y.resource));
            System.Array.Sort(input.cargoLots, (x, y) => x.resource.CompareTo(y.resource));

            var brain = new Brain(Sheet().Build(), new FakeCharacterBody(), sim);
            brain.Restore(input);
            Assert.That(json.ToJson(brain.Capture()), Is.EqualTo(json.ToJson(input)));
        }

        [Test]
        public void HomeState_RoundTrips()
        {
            var sim = Sim().Size(10, 10).Build();
            var hut = sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(4, 4), skipResourceCheck: true);
            sim.Construction.Complete(hut);
            hut.occupantIds.Add(3); hut.occupantIds.Add(8);
            hut.AddStored(ResourceType.Wood, 12.5f);
            hut.AddStored(ResourceType.Berries, 7f);
            hut.heatingC = 9.25f;

            var loaded = RoundTrip(sim, new SaveCodecOptions());
            var b = loaded.Grid.GetBuilding(hut.id);
            Assert.That(b.occupantIds, Is.EqualTo(new List<int> { 3, 8 }));
            Assert.That(b.GetStored(ResourceType.Wood),    Is.EqualTo(12.5f));
            Assert.That(b.GetStored(ResourceType.Berries), Is.EqualTo(7f));
            Assert.That(b.heatingC, Is.EqualTo(9.25f));
            Assert.That(loaded.Housing.HomeOf(8), Is.SameAs(b));
        }

        [Test]
        public void SheetSnapshot_EveryFieldRoundTrips()
        {
            var json  = new TestJsonSerializer();
            var sheet = Sheet().Named("Ada", "Ashwood").Female().Age(27).Stats(11, 12, 13, 14, 15, 16, 17)
                               .Hunger(41).Rest(42).Social(43).Stamina(44).HP(5)
                               .Skill(SkillType.Fishing, 12.5f).Skill(SkillType.Carpentry, 3f)
                               .Job(JobType.Hunter).Pregnant(0.25f, fatherId: 9).Build();
            sheet.Safety = 45; sheet.Fulfillment = 46; sheet.jobPriority = 2;
            sheet.Aggression = 0.1f; sheet.Ambition = 0.2f; sheet.Loyalty = 0.3f;
            sheet.Curiosity = 0.4f; sheet.Empathy = 0.5f; sheet.Caution = 0.6f;
            sheet.spouseId = 9; sheet.motherId = 3; sheet.fatherId = 4; sheet.childIds.Add(12);
            sheet.lastBirthHour = 1000; sheet.mourningUntilHour = 2000; sheet.Affections[9] = 80f;
            sheet.AddStatus(StatusEffect.Pregnant); sheet.AddStatus(StatusEffect.Grieving);
            sheet.speciesId = "human"; sheet.isAlive = false; sheet.tool = ToolType.Spear; sheet.carriedById = 0;

            var first  = SaveGameMapper.CaptureSheet(sheet);
            var second = SaveGameMapper.CaptureSheet(SaveGameMapper.RestoreSheet(first, Config));
            Assert.That(json.ToJson(second), Is.EqualTo(json.ToJson(first)));
        }

        [Test]
        public void BodySnapshot_EveryFieldRoundTrips()
        {
            var sim  = Sim().Size(10, 10).Build();
            var json = new TestJsonSerializer();
            var body = new CharacterBody(Sheet().Build(), sim.Pathfinder, new GridPos(1, 1));
            body.MoveTo(new GridPos(8, 6));
            body.SpeedFactor = 0.55f;
            body.Tick(0.3f);
            body.BeginActivity();

            var first = body.Capture();
            var copy  = new CharacterBody(Sheet().Build(), sim.Pathfinder, GridPos.Zero);
            copy.Restore(first);
            Assert.That(json.ToJson(copy.Capture()), Is.EqualTo(json.ToJson(first)));
        }

        // ── File protection ──────────────────────────────────────────────────

        [Test]
        public void EditedOrDamagedFile_IsRejected()
        {
            var bytes = SaveCodec.Encode("{\"formatVersion\":1}", new SaveCodecOptions());
            bytes[bytes.Length / 2] ^= 0x40;
            Assert.Throws<SaveFormatException>(() => SaveCodec.Decode(bytes));
        }

        [Test]
        public void WrongPassphrase_IsRejected()
        {
            var bytes = SaveCodec.Encode("{}", new SaveCodecOptions { Passphrase = "one" });
            Assert.Throws<SaveFormatException>(() => SaveCodec.Decode(bytes, "two"));
        }

        [Test]
        public void EncryptedFile_DoesNotContainReadableJson()
        {
            var bytes = SaveCodec.Encode("{\"firstName\":\"Bran\"}", new SaveCodecOptions { Compress = false });
            Assert.That(System.Text.Encoding.UTF8.GetString(bytes).Contains("Bran"), Is.False);
        }

        [Test]
        public void SavesOlderThanTheOldestLoadableFormat_AreRejected()
        {
            var save = SaveGameMapper.Capture(NewGame(1), "v", FixedTime);
            save.formatVersion = SaveMigrations.OldestLoadable - 1;
            var e = Assert.Throws<SaveFormatException>(() => SaveGameMapper.Restore(save, Config, Log));
            Assert.That(e.Message.Contains("older version"), Is.True, e.Message);
        }

        [Test]
        public void TheMonitor_OnlyWatches_TheGameRunsTheSameWithoutIt()
        {
            var watched = NewGame(6);
            watched.AdvanceHours(5 * 24);
            var unwatched = NewGame(6);
            Config.Individuals.monitor.enabled = false;
            try { unwatched.AdvanceHours(5 * 24); }
            finally { Config.Individuals.monitor.enabled = true; }
            Assert.That(unwatched.Diagnostics.Entries, Is.Empty);
            Assert.That(StateOf(unwatched), Is.EqualTo(StateOf(watched)));
        }

        [Test]
        public void Speech_OnlyWatches_TheGameRunsTheSameWithoutIt()
        {
            // Much talk, and entrances that fit on this small map, so that every kind of line is tried.
            var talk = TestConfig.LoadFresh();
            talk.Speech.linesPerHour = 5f;
            talk.Speech.rumourPauseHours = 0;
            talk.Dungeon.minFromCamp = 5;
            talk.Dungeon.edgeMargin = 2;
            talk.Dungeon.rumourFirstDay = 0;

            Config = talk;   // for both games: the entrances are part of the game
            var heard = NewGame(6);
            var speech = new SpeechSystem(heard, talk.Speech);
            var topics = new HashSet<string>();
            int answers = 0;
            speech.Said += u => { topics.Add(u.topic); if (u.isReply) answers++; };
            heard.AdvanceHours(5 * 24);
            var silent = NewGame(6);
            silent.AdvanceHours(5 * 24);

            Assert.That(topics, Has.Member("rumour"));
            Assert.That(topics.Count, Is.GreaterThan(5), "little was said: the test proves nothing");
            Assert.That(answers, Is.GreaterThan(0));
            // The elder's book is the one thing speech leaves in a save; nothing in the game reads it.
            Assert.That(heard.ElderBook.Capture(), Is.Not.Empty);
            heard.ElderBook.Restore(new ElderNote[0]);
            Assert.That(StateOf(heard), Is.EqualTo(StateOf(silent)));
        }

        [Test]
        public void AFormat7Save_GetsItsTextLogAsEntries()
        {
            var save = new SaveGame
            {
                formatVersion = 7,
                eventLog = new[] { "[Day 3, April 900 AD  |  08:00  [Spring]] Bran gathered 5x Wood.", "No date here." }
            };
            SaveMigrations.Upgrade(save);
            Assert.That(save.formatVersion, Is.EqualTo(SaveGame.CurrentFormatVersion));
            Assert.That(save.eventLog, Is.Null);
            Assert.That(save.log.Length, Is.EqualTo(2));
            Assert.That(save.log[0].date, Is.EqualTo("Day 3, April 900 AD  |  08:00  [Spring]"));
            Assert.That(save.log[0].text, Is.EqualTo("Bran gathered 5x Wood."));
            Assert.That(save.log[0].ToString(), Is.EqualTo("[Day 3, April 900 AD  |  08:00  [Spring]] Bran gathered 5x Wood."));
            Assert.That(save.log[1].text, Is.EqualTo("No date here."));
            Assert.That(save.log[1].category, Is.EqualTo(LogCategory.General));
        }

        /// A config with entrances close enough for the small map and foes from day 2, with a sign most nights.
        static ConfigDatabase RestlessConfig()
        {
            var cfg = TestConfig.LoadFresh();
            cfg.Dungeon.minFromCamp = 5;
            cfg.Dungeon.edgeMargin = 2;
            cfg.Dungeon.foes.firstDay = 2;
            cfg.Dungeon.foes.quietDaysFirst = 1f;
            cfg.Dungeon.foes.quietDaysLast = 1f;
            cfg.Dungeon.foes.theftShareFirst = 0.05f;
            cfg.Dungeon.foes.blightFrom = 5;
            cfg.Dungeon.foes.blightTo = 20;
            return cfg;
        }

        [Test]
        public void WithFoesAbout_ALoadedGame_ContinuesExactlyLikeTheOriginal()
        {
            Config = RestlessConfig();
            var original = NewGame(6);
            original.AdvanceHours(5 * 24);
            var active = original.Dungeon.Entrances[0];
            Assert.That(active.signs, Is.GreaterThan(0), "no signs yet: the test proves little");
            // Something hidden at the save point: a theft nobody has noticed, and a trace.
            BuildingData pile = null;
            for (int i = 0; i < 40 * 40 && pile == null; i++)
            {
                var at = new GridPos(i % 40, i / 40);
                if (original.Grid.CanPlace(at, 3, 3, allowTrees: true))
                    pile = original.Construction.PlaceBuilding(BuildingType.GrainStore, at, skipResourceCheck: true, allowTrees: true);
            }
            Assert.That(pile, Is.Not.Null);
            original.Construction.Complete(pile);
            pile.AddStored(ResourceType.Wheat, 500f);
            Assert.That(original.Dungeon.Give(active, new SignConfig { parsedKind = SignKind.Theft, texts = new[] { "Gone." }, parsedGoods = new[] { ResourceType.Wheat } }), Is.True);
            Assert.That(original.Dungeon.Give(active, new SignConfig { parsedKind = SignKind.Trace, texts = new[] { "a feather" } }), Is.True);
            // Land that has begun to die, and something the elder heard.
            Assert.That(original.Planner.CampCentre.HasValue, Is.True);
            var camp = original.Planner.CampCentre.Value;
            for (int dx = -20; dx <= 20; dx++)
                for (int dy = -20; dy <= 20; dy++)
                {
                    var t = original.Grid.GetTile(camp.x + dx, camp.y + dy);
                    if (t != null && Math.Max(Math.Abs(dx), Math.Abs(dy)) > 7 && t.IsStandable && t.buildingId < 0 && t.resources.Count == 0)
                        t.resources.Add(PlantRules.NewTree(20f, Config.Plants.trees));
                }
            Assert.That(original.Dungeon.Give(active, new SignConfig { parsedKind = SignKind.Blight, texts = new[] { "Grey leaves." } }), Is.True);
            original.ElderBook.Hear(new Utterance { topic = "rumour", speaker = "Edda", text = "There is a cave.", hour = 5, date = "x" });

            // A foe standing about, and someone half healed.
            if (original.Dungeon.Lurkers.Count == 0)
                Assert.That(original.Dungeon.Give(active, new SignConfig { parsedKind = SignKind.Sighting, texts = new[] { "a shape" } }), Is.True);
            original.AdvanceMinutes(7);
            original.Tribe.Members[0].Sheet.CurrentHP = 2;
            original.Tribe.Members[0].Sheet.Healing = 0.4f;

            var loaded = RoundTrip(original, new SaveCodecOptions());
            Assert.That(StateOf(loaded), Is.EqualTo(StateOf(original)), "state right after loading");
            Assert.That(loaded.Dungeon.Lurkers.Count, Is.EqualTo(1));
            Assert.That(loaded.Tribe.Members[0].Sheet.Healing, Is.EqualTo(0.4f));
            Assert.That(loaded.Dungeon.Unnoticed(pile.id, ResourceType.Wheat), Is.GreaterThan(0f));
            Assert.That(loaded.Dungeon.Blights.Count, Is.GreaterThan(0));
            Assert.That(loaded.ElderBook.Capture()[0].speaker, Is.EqualTo("Edda"));
            original.AdvanceHours(8 * 24);
            loaded.AdvanceHours(8 * 24);
            Assert.That(StateOf(loaded), Is.EqualTo(StateOf(original)), "state after 8 more days");
        }

        [Test]
        public void AFormat8Save_GetsTheEntrancesItAlreadyHad()
        {
            Config = RestlessConfig();
            Config.Dungeon.foes.enabled = false;
            var original = NewGame(6);
            original.AdvanceHours(24);
            Assert.That(original.Dungeon.Entrances, Is.Not.Empty);

            var save = SaveGameMapper.Capture(original, "old", FixedTime);
            save.formatVersion = 8;
            save.dungeon = null;
            save.elderBook = null;
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            loaded.AdvanceHours(1);
            Assert.That(loaded.Dungeon.Entrances.Count, Is.EqualTo(original.Dungeon.Entrances.Count));
            for (int i = 0; i < loaded.Dungeon.Entrances.Count; i++)
            {
                Assert.That(loaded.Dungeon.Entrances[i].type, Is.EqualTo(original.Dungeon.Entrances[i].type));
                Assert.That(loaded.Dungeon.Entrances[i].position, Is.EqualTo(original.Dungeon.Entrances[i].position));
            }
            Assert.That(loaded.Dungeon.Entrances[0].active, Is.True);
        }

        [Test]
        public void AFormat9Save_HasNoDyingLand_AndAnEmptyElderBook()
        {
            Config = RestlessConfig();
            var original = NewGame(6);
            original.AdvanceHours(4 * 24);
            var save = SaveGameMapper.Capture(original, "old", FixedTime);
            save.formatVersion = 9;
            save.dungeon.blights = null;
            save.elderBook = null;
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            Assert.That(loaded.Dungeon.Blights, Is.Empty);
            Assert.That(loaded.ElderBook.Capture(), Is.Empty);
            Assert.That(loaded.Dungeon.Entrances[0].signs, Is.EqualTo(original.Dungeon.Entrances[0].signs));
            loaded.AdvanceHours(24);
        }

        [Test]
        public void AFormat10Save_HasSeenNoFoes()
        {
            Config = RestlessConfig();
            var original = NewGame(6);
            original.AdvanceHours(24);
            var save = SaveGameMapper.Capture(original, "old", FixedTime);
            save.formatVersion = 10;
            save.dungeon.lurkers = null;
            save.dungeon.sightings = null;
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            Assert.That(loaded.Dungeon.Lurkers, Is.Empty);
            Assert.That(loaded.Dungeon.Sightings, Is.Empty);
            loaded.AdvanceHours(24);
        }

        [Test]
        public void BeforeTheFirstDay_TheFoesChangeNothing()
        {
            Config = RestlessConfig();
            Config.Dungeon.foes.firstDay = 100;
            var with = NewGame(6);
            with.AdvanceHours(5 * 24);
            Config.Dungeon.foes.enabled = false;
            var without = NewGame(6);
            without.AdvanceHours(5 * 24);
            Assert.That(StateOf(with), Is.EqualTo(StateOf(without)));
        }

        [Test]
        public void TheEventLog_IsSavedAsEntries()
        {
            var sim = NewGame(6);
            sim.AdvanceHours(24);
            var loaded = RoundTrip(sim, new SaveCodecOptions());
            Assert.That(loaded.EventLog.Count, Is.EqualTo(sim.EventLog.Count));
            var a = sim.EventLog.Entries[sim.EventLog.Count - 1];
            var b = loaded.EventLog.Entries[loaded.EventLog.Count - 1];
            Assert.That(b.code, Is.EqualTo(a.code));
            Assert.That(b.category, Is.EqualTo(a.category));
            Assert.That(b.creatureId, Is.EqualTo(a.creatureId));
            Assert.That(b.hour, Is.EqualTo(a.hour));
        }

        [Test]
        public void EveryLoadableFormat_HasAnUpgradeStepToTheCurrentOne()
        {
            Assert.That(SaveMigrations.OldestLoadable, Is.LessThanOrEqualTo(SaveGame.CurrentFormatVersion));
            Assert.That(SaveMigrations.CoversAllVersions(), Is.True,
                        "bumping CurrentFormatVersion needs a step in SaveMigrations");
        }

        [Test]
        public void NewerFormatVersion_IsRejected()
        {
            var save = SaveGameMapper.Capture(NewGame(1), "v", FixedTime);
            save.formatVersion = SaveGame.CurrentFormatVersion + 1;
            Assert.Throws<SaveFormatException>(() => SaveGameMapper.Restore(save, Config, Log));
        }

        // ── Slots on disk ────────────────────────────────────────────────────

        [Test]
        public void FileStore_SavesListsLoadsAndDeletes()
        {
            var store = new SaveFileStore(_dir, new TestJsonSerializer());
            var sim = NewGame(5);
            sim.AdvanceHours(10);

            var summary = store.SaveSimulation(sim, "slot_1");
            Assert.That(summary.population, Is.EqualTo(sim.Tribe.Population));
            Assert.That(store.Exists("slot_1"), Is.True);
            Assert.That(store.List().Count, Is.EqualTo(1));

            var loaded = store.LoadSimulation("slot_1", Config, Log);
            Assert.That(StateOf(loaded), Is.EqualTo(StateOf(sim)));

            store.Delete("slot_1");
            Assert.That(store.Exists("slot_1"), Is.False);
        }

        [Test]
        public void FileStore_RecoversFromInterruptedWrite()
        {
            var store = new SaveFileStore(_dir, new TestJsonSerializer());
            var sim = NewGame(5);
            store.SaveSimulation(sim, "slot");

            // Simulate a crash between "move old to .bak" and "move new into place".
            File.Move(store.PathFor("slot"), store.PathFor("slot") + ".bak");
            Assert.That(() => store.LoadSimulation("slot", Config, Log), Throws.Nothing);
        }

        [Test]
        public void FileStore_RejectsUnsafeSlotNames()
        {
            var store = new SaveFileStore(_dir, new TestJsonSerializer());
            Assert.Throws<ArgumentException>(() => store.Save("../evil", new SaveGame()));
            Assert.That(SaveFileStore.IsValidSlotName("Autumn_900-2"), Is.True);
        }

        // ── The time bug ─────────────────────────────────────────────────────

        [Test]
        public void Runner_SameGameAtAnySpeedOrFrameRate()
        {
            var steady = NewGame(9);
            var bursty = NewGame(9);

            // Steady: 60 fps at 1x for 2 game days (1 s per game hour).
            var r1 = new SimulationRunner(steady) { TimeScale = 1f };
            for (int i = 0; i < 48 * 60; i++) r1.Advance(1f / 60f);

            // Bursty: 20x speed with uneven frame times, then exactly the remaining ticks.
            var r2 = new SimulationRunner(bursty) { TimeScale = 20f };
            var rng = new Random(1);
            long target = steady.Calendar.TotalHours * 60 + steady.Calendar.Minute;
            while (bursty.Calendar.TotalHours * 60 + bursty.Calendar.Minute + 100 < target)
                r2.Advance((float)(0.005 + rng.NextDouble() * 0.05));
            long left = target - (bursty.Calendar.TotalHours * 60 + bursty.Calendar.Minute);
            bursty.AdvanceMinutes((int)left);

            Assert.That(StateOf(bursty), Is.EqualTo(StateOf(steady)));
        }

        [Test]
        public void PlantStagesAndAges_AreSaved()
        {
            var sim = Sim().Size(6, 6).Build();
            sim.Grid.GetTile(1, 1).resources.Add(PlantRules.NewTree(70f, Config.Plants.trees));
            sim.Grid.GetTile(2, 2).resources.Add(PlantRules.NewBush(1f, Config.Plants.bushes));
            var loaded = SaveGameMapper.Restore(SaveGameMapper.Capture(sim, "p", FixedTime), Config, Log);
            var tree = loaded.Grid.GetTile(1, 1).resources[0];
            var bush = loaded.Grid.GetTile(2, 2).resources[0];
            Assert.That(tree.stage, Is.EqualTo(PlantStage.OldTree));
            Assert.That(tree.ageDays, Is.EqualTo(70f * PlantRules.DaysPerYear).Within(0.01f));
            Assert.That(bush.stage, Is.EqualTo(PlantStage.YoungBush));
        }

        [Test]
        public void PlantAges_KeepTheirYears_WhenTheYearsLengthChanged()
        {
            // Plant ages count played days. A save made while every day was played
            // (calendar.playedDaysPerYear 360 in config) loads with its trees as many years old.
            var sim = Sim().Size(6, 6).Build();
            var tree = PlantRules.NewTree(30f, Config.Plants.trees);
            sim.Grid.GetTile(1, 1).resources.Add(tree);
            var save = SaveGameMapper.Capture(sim, "p", FixedTime);
            Assert.That(save.world.playedDaysPerYear, Is.EqualTo(GameCalendar.PlayedDaysPerYear));

            save.world.playedDaysPerYear = 360;          // saved with 360 played days a year
            var loaded = SaveGameMapper.Restore(save, Config, Log);
            float years = loaded.Grid.GetTile(1, 1).resources[0].ageDays / PlantRules.DaysPerYear;
            Assert.That(years, Is.EqualTo(30f * PlantRules.DaysPerYear / 360f).Within(0.01f),
                        "30 × 150 played days were 12.5 years when every day was played");
        }

        [Test]
        public void Runner_TicksPerSecondFollowsTimeScale()
        {
            var runner = new SimulationRunner(Sim().Size(5, 5).Build()) { SecondsPerGameHour = 1f, TimeScale = 20f };
            Assert.That(runner.Advance(1f), Is.EqualTo(20 * 60));
            runner.Paused = true;
            Assert.That(runner.Advance(1f), Is.EqualTo(0));
        }
    }
}
