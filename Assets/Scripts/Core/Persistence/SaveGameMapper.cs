using System;
using System.Collections.Generic;
using System.IO;

/// <summary>
/// Turns a running simulation into a SaveGame and back.
///
/// Capture reads everything that changes during play: calendar, random state,
/// tiles and resources, buildings, store, scents, every character (sheet,
/// body and path, brain and task), the dead (for family history), id counters
/// and the event log. Config is not saved — it is reloaded from JSON, and a
/// fingerprint warns if it changed.
///
/// Restore builds a fresh SimulationContext from a SaveGame. Continuing a
/// restored game gives exactly the same results as never having stopped.
/// </summary>
public static class SaveGameMapper
{
    // ── Capture ──────────────────────────────────────────────────────────────

    public static SaveGame Capture(SimulationContext ctx, string slot, DateTime utcNow)
    {
        var random = ctx.Random as IPersistentRandom;
        if (random == null)
            throw new InvalidOperationException("Cannot save: the simulation's IRandom cannot save its state.");
        int nextTaskId;

        string savedAt = utcNow.ToString("o");
        var save = new SaveGame
        {
            savedAtUtc        = savedAt,
            configFingerprint = ctx.Config.Fingerprint,
            worldSeed         = ctx.WorldSeed,
            calendar          = ctx.Calendar.Capture(),
            randomState       = random.SaveState(),
            world             = CaptureWorld(ctx.Grid),
            inventory         = CaptureAmounts(ctx.Dump.GetAll()),
            inventoryLots     = ctx.Dump.Lots.Capture(),
            groundPiles       = ctx.Ground.Capture(),
            plannerMissing    = CaptureAmounts(ctx.Planner.MissingMaterials ?? new Dictionary<ResourceType, float>()),
            graves            = ctx.Burials.Capture(),
            hasGraveyard      = ctx.Burials.CaptureHasGraveyard,
            graveyard         = ctx.Burials.Graveyard ?? GridPos.Zero,
            scents            = ctx.Senses.CaptureScents(),
            tasks             = ctx.Tasks.Capture(out nextTaskId),
            nextTaskId        = nextTaskId,
            tribe             = CaptureTribe(ctx.Tribe),
            log               = ctx.EventLog.Capture(),
            stockHistory      = ctx.Stocks.Capture(),
            zones             = ctx.Zones.Capture(),
            dungeon           = ctx.Dungeon.Capture(),
            fights            = ctx.Fights.Capture(),
            emissary          = ctx.Emissary.Capture(),
            troubles          = ctx.Troubles.Capture(),
            elderBook         = ctx.ElderBook.Capture(),
        };
        save.summary = new SaveSummary
        {
            slot          = slot,
            savedAtUtc    = savedAt,
            gameDate      = ctx.Calendar.GetDateString(),
            population    = ctx.Tribe.Population,
            formatVersion = save.formatVersion
        };
        return save;
    }

    static WorldSnapshot CaptureWorld(WorldGrid grid)
    {
        int w = grid.Width, h = grid.Height, n = w * h;
        var types = new byte[n]; var fog = new byte[n]; var reserved = new byte[n]; var roads = new byte[n];
        var elev = new float[n]; var moist = new float[n]; var temp = new float[n]; var fert = new float[n];

        int resourceCount = 0;
        using (var ms = new MemoryStream())
        using (var bw = new BinaryWriter(ms))
        using (var pms = new MemoryStream())
        using (var pw = new BinaryWriter(pms))
        {
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    int i = x * h + y;
                    var t = grid.GetTile(x, y);
                    if (t == null) throw new InvalidOperationException("Cannot save: tile " + x + "," + y + " was never created.");
                    types[i] = (byte)t.type; fog[i] = (byte)t.fogState; reserved[i] = (byte)(t.isReserved ? 1 : 0);
                    roads[i] = (byte)(t.road ? 1 : 0);
                    elev[i] = t.elevation; moist[i] = t.moisture; temp[i] = t.temperature; fert[i] = t.fertility;
                    foreach (var r in t.resources)
                    {
                        bw.Write(i); bw.Write((byte)r.resourceType);
                        bw.Write(r.quantity); bw.Write(r.maxQuantity); bw.Write(r.regenRate);
                        pw.Write((byte)r.stage); pw.Write(r.ageDays);
                        resourceCount++;
                    }
                }
            bw.Flush();
            pw.Flush();

            var buildings = new List<BuildingSnapshot>();
            foreach (var b in grid.Buildings) buildings.Add(CaptureBuilding(b));
            buildings.Sort((a, c) => a.id.CompareTo(c.id));

            return new WorldSnapshot
            {
                width = w, height = h,
                tileTypes   = BinaryPacking.PackBytes(types),
                elevation   = BinaryPacking.PackFloats(elev),
                moisture    = BinaryPacking.PackFloats(moist),
                temperature = BinaryPacking.PackFloats(temp),
                fertility   = BinaryPacking.PackFloats(fert),
                fogStates   = BinaryPacking.PackBytes(fog),
                reserved    = BinaryPacking.PackBytes(reserved),
                roads       = BinaryPacking.PackBytes(roads),
                resources   = Convert.ToBase64String(ms.ToArray()),
                plants      = Convert.ToBase64String(pms.ToArray()),
                playedDaysPerYear = GameCalendar.PlayedDaysPerYear,
                resourceCount  = resourceCount,
                buildings      = buildings.ToArray(),
                nextBuildingId = grid.NextBuildingId
            };
        }
    }

    static BuildingSnapshot CaptureBuilding(BuildingData b)
    {
        return new BuildingSnapshot
        {
            id = b.id, buildingType = (int)b.buildingType, x = b.position.x, y = b.position.y,
            isConstructed = b.isConstructed, constructionProgress = b.constructionProgress,
            condition = b.condition,
            occupantLimit = b.occupantLimit, occupantIds = b.occupantIds.ToArray(),
            storage = CaptureAmounts(b.storage), lots = b.lots.Capture(), heatingC = b.heatingC,
            cropState = (int)b.cropState, cropDays = b.cropDays, spoiled = b.spoiled,
            awaitingMaterials = b.awaitingMaterials,
            replacedById = b.replacedById, replacesId = b.replacesId,
            demolish = b.demolish, demolishProgress = b.demolishProgress,
            waterL = b.waterL, seedSown = b.seedSown, frostBitten = b.frostBitten
        };
    }

    static TribeSnapshot CaptureTribe(Tribe tribe)
    {
        var members = new List<CharacterSnapshot>();
        foreach (var c in tribe.Members)
        {
            members.Add(new CharacterSnapshot
            {
                sheet    = CaptureSheet(c.Sheet),
                body     = c.Body.Capture(),
                hasBrain = c.Brain != null,
                brain    = c.Brain != null ? c.Brain.Capture() : new BrainSnapshot()
            });
        }
        var departed = new List<SheetSnapshot>();
        foreach (var s in tribe.Departed) departed.Add(CaptureSheet(s));

        return new TribeSnapshot
        {
            nextCharacterId = tribe.Factory.NextId,
            members  = members.ToArray(),
            departed = departed.ToArray()
        };
    }

    public static SheetSnapshot CaptureSheet(CharacterSheet s)
    {
        var skills = new List<SkillValueSnapshot>();
        foreach (var kv in s.Skills) skills.Add(new SkillValueSnapshot { skill = (int)kv.Key, value = kv.Value });
        skills.Sort((a, b) => a.skill.CompareTo(b.skill));

        var affections = new List<AffectionSnapshot>();
        foreach (var kv in s.Affections) affections.Add(new AffectionSnapshot { characterId = kv.Key, value = kv.Value });
        affections.Sort((a, b) => a.characterId.CompareTo(b.characterId));

        var status = new int[s.StatusEffects.Count];
        for (int i = 0; i < status.Length; i++) status[i] = (int)s.StatusEffects[i];

        return new SheetSnapshot
        {
            id = s.id, firstName = s.firstName, lastName = s.lastName, speciesId = s.speciesId,
            gender = (int)s.gender, age = s.age, isAlive = s.isAlive,
            strength = s.Strength, dexterity = s.Dexterity, constitution = s.Constitution,
            intelligence = s.Intelligence, wisdom = s.Wisdom, charisma = s.Charisma, comeliness = s.Comeliness,
            currentHP = s.CurrentHP, healing = s.Healing, battleExperience = s.BattleExperience, career = ClassRules.Copy(s.Career), skills = skills.ToArray(),
            aggression = s.Aggression, ambition = s.Ambition, loyalty = s.Loyalty,
            curiosity = s.Curiosity, empathy = s.Empathy, caution = s.Caution,
            hunger = s.Hunger, rest = s.Rest, safety = s.Safety, social = s.Social,
            thirst = s.Thirst, flaskL = s.FlaskL,
            fulfillment = s.Fulfillment, stamina = s.Stamina, statusEffects = status,
            currentJob = (int)s.currentJob, jobPriority = s.jobPriority, tool = (int)s.tool, carriedById = s.carriedById,
            spouseId = s.spouseId, motherId = s.motherId, fatherId = s.fatherId,
            childIds = s.childIds.ToArray(), isPregnant = s.isPregnant,
            pregnancyProgress = s.pregnancyProgress, pregnancyFatherId = s.pregnancyFatherId,
            lastBirthHour = s.lastBirthHour, mourningUntilHour = s.mourningUntilHour,
            birthDayOfYear = s.birthDayOfYear, lifespanYears = s.lifespanYears,
            affections = affections.ToArray()
        };
    }

    static ResourceAmountSnapshot[] CaptureAmounts(Dictionary<ResourceType, float> amounts)
    {
        var list = new List<ResourceAmountSnapshot>();
        foreach (var kv in amounts) list.Add(new ResourceAmountSnapshot { resource = (int)kv.Key, amount = kv.Value });
        list.Sort((a, b) => a.resource.CompareTo(b.resource));
        return list.ToArray();
    }

    // ── Restore ──────────────────────────────────────────────────────────────

    /// Build a new simulation from a save. Throws SaveFormatException if the
    /// save is incomplete, too old or newer than this code understands.
    /// Older (still loadable) formats are upgraded first (SaveMigrations).
    public static SimulationContext Restore(SaveGame save, ConfigDatabase config, ILog log = null)
    {
        log = log ?? NullLog.Instance;
        if (save == null) throw new SaveFormatException("The save file is empty.");
        SaveMigrations.Upgrade(save);
        Validate(save);

        if (save.configFingerprint != config.Fingerprint)
            log.Warning("[Save] This game was saved with different config JSON. It will load, but numbers may differ.");

        var random = new SeededRandom(0);
        random.LoadState(save.randomState);
        var calendar = new GameCalendar();
        calendar.Restore(save.calendar);

        var ctx = new SimulationContext(config, save.world.width, save.world.height, random, log, calendar);
        ctx.WorldSeed = save.worldSeed;

        RestoreWorld(save.world, ctx.Grid, config);
        foreach (var a in save.inventory ?? new ResourceAmountSnapshot[0])
            ctx.Dump.Add((ResourceType)a.resource, a.amount);
        ctx.Dump.Lots.Restore(save.inventoryLots);
        ctx.Ground.Restore(save.groundPiles);
        ctx.Planner.RestoreMissing(save.plannerMissing);
        ctx.Burials.Restore(save.graves, save.hasGraveyard, save.graveyard);
        ctx.Senses.RestoreScents(save.scents);
        ctx.Tasks.Restore(save.tasks, save.nextTaskId);
        RestoreTribe(save.tribe, ctx, config);
        ctx.EventLog.Restore(save.log);
        ctx.Stocks.Restore(save.stockHistory);
        ctx.Zones.Restore(save.zones);
        ctx.Dungeon.Restore(save.dungeon);
        ctx.Fights.Restore(save.fights);
        ctx.Emissary.Restore(save.emissary);
        ctx.Troubles.Restore(save.troubles);
        ctx.ElderBook.Restore(save.elderBook);
        return ctx;
    }

    static void Validate(SaveGame save)
    {
        if (save.calendar == null || save.world == null || save.tribe == null || save.dungeon == null || save.fights == null || save.emissary == null || save.troubles == null || save.elderBook == null || string.IsNullOrEmpty(save.randomState))
            throw new SaveFormatException("The save file is incomplete.");
        if (save.world.width <= 0 || save.world.height <= 0)
            throw new SaveFormatException("The save file has no world.");
    }

    static void RestoreWorld(WorldSnapshot ws, WorldGrid grid, ConfigDatabase config)
    {
        int w = ws.width, h = ws.height, n = w * h;
        var types    = BinaryPacking.UnpackBytes(ws.tileTypes, n);
        var fog      = BinaryPacking.UnpackBytes(ws.fogStates, n);
        var reserved = BinaryPacking.UnpackBytes(ws.reserved, n);
        var roads    = BinaryPacking.UnpackBytes(ws.roads, n);
        var elev     = BinaryPacking.UnpackFloats(ws.elevation, n);
        var moist    = BinaryPacking.UnpackFloats(ws.moisture, n);
        var temp     = BinaryPacking.UnpackFloats(ws.temperature, n);
        var fert     = BinaryPacking.UnpackFloats(ws.fertility, n);
        int typeCount = Enum.GetValues(typeof(TileType)).Length;

        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                int i = x * h + y;
                if (types[i] >= typeCount) throw new SaveFormatException("Unknown tile type " + types[i] + ".");
                var t = grid.CreateTile(x, y, (TileType)types[i]);
                t.fogState = (FogState)fog[i]; t.isReserved = reserved[i] != 0; t.road = roads[i] != 0;
                if (t.road) grid.RoadCount++;
                t.elevation = elev[i]; t.moisture = moist[i]; t.temperature = temp[i]; t.fertility = fert[i];
            }

        var resBytes   = string.IsNullOrEmpty(ws.resources) ? new byte[0] : Convert.FromBase64String(ws.resources);
        var plantBytes = string.IsNullOrEmpty(ws.plants) ? new byte[0] : Convert.FromBase64String(ws.plants);
        if (plantBytes.Length != ws.resourceCount * 5)
            throw new SaveFormatException("The save's plant data doesn't match its resources.");
        if (ws.playedDaysPerYear <= 0) throw new SaveFormatException("The save has no year length.");
        int stageCount = Enum.GetValues(typeof(PlantStage)).Length;
        // Plant ages are played days: rescale them if the year's length in config changed.
        float ageScale  = (float)GameCalendar.PlayedDaysPerYear / ws.playedDaysPerYear;
        using (var br = new BinaryReader(new MemoryStream(resBytes)))
        using (var pr = new BinaryReader(new MemoryStream(plantBytes)))
            for (int k = 0; k < ws.resourceCount; k++)
            {
                int i = br.ReadInt32();
                var type = (ResourceType)br.ReadByte();
                float qty = br.ReadSingle(), max = br.ReadSingle(), regen = br.ReadSingle();
                if (i < 0 || i >= n) throw new SaveFormatException("Resource on a tile outside the map.");
                var node = new ResourceNode(type, max, regen) { quantity = qty };
                byte stage = pr.ReadByte();
                if (stage >= stageCount) throw new SaveFormatException("Unknown plant stage " + stage + ".");
                node.stage = (PlantStage)stage; node.ageDays = pr.ReadSingle() * ageScale;
                grid.GetTile(i / h, i % h).resources.Add(node);
            }

        var catalog = new BuildingCatalog(config);
        foreach (var bs in ws.buildings ?? new BuildingSnapshot[0])
        {
            var b = new BuildingData(catalog.Get((BuildingType)bs.buildingType), new GridPos(bs.x, bs.y))
            {
                id = bs.id,
                isConstructed = bs.isConstructed, constructionProgress = bs.constructionProgress,
                condition = bs.condition,
                occupantLimit = bs.occupantLimit, heatingC = bs.heatingC,
                cropState = (CropState)bs.cropState, cropDays = bs.cropDays, spoiled = bs.spoiled,
                awaitingMaterials = bs.awaitingMaterials,
                replacedById = bs.replacedById, replacesId = bs.replacesId,
                demolish = bs.demolish, demolishProgress = bs.demolishProgress,
                waterL = bs.waterL, seedSown = bs.seedSown, frostBitten = bs.frostBitten,
                occupantIds = new List<int>(bs.occupantIds ?? new int[0])
            };
            foreach (var a in bs.storage ?? new ResourceAmountSnapshot[0])
                b.storage[(ResourceType)a.resource] = a.amount;
            b.lots.Restore(bs.lots);
            grid.RestoreBuilding(b);
        }
        grid.NextBuildingId = Math.Max(grid.NextBuildingId, ws.nextBuildingId);
    }

    static void RestoreTribe(TribeSnapshot ts, SimulationContext ctx, ConfigDatabase config)
    {
        foreach (var s in ts.departed ?? new SheetSnapshot[0])
            ctx.Tribe.RestoreDeparted(RestoreSheet(s, config));

        foreach (var c in ts.members ?? new CharacterSnapshot[0])
        {
            if (c.sheet == null || c.body == null || c.body.follower == null)
                throw new SaveFormatException("A character in the save file is incomplete.");
            ctx.Tribe.RestoreMember(RestoreSheet(c.sheet, config), c.body, c.hasBrain ? c.brain : null);
        }
        ctx.Tribe.Factory.NextId = ts.nextCharacterId;
    }

    public static CharacterSheet RestoreSheet(SheetSnapshot s, ConfigDatabase config)
    {
        var sheet = new CharacterSheet(config)
        {
            id = s.id, firstName = s.firstName, lastName = s.lastName,
            speciesId = s.speciesId,
            gender = (Gender)s.gender, age = s.age, isAlive = s.isAlive,
            Strength = s.strength, Dexterity = s.dexterity, Constitution = s.constitution,
            Intelligence = s.intelligence, Wisdom = s.wisdom, Charisma = s.charisma, Comeliness = s.comeliness,
            CurrentHP = s.currentHP, Healing = s.healing, BattleExperience = s.battleExperience, Career = ClassRules.Copy(s.career ?? new Career()),
            Aggression = s.aggression, Ambition = s.ambition, Loyalty = s.loyalty,
            Curiosity = s.curiosity, Empathy = s.empathy, Caution = s.caution,
            Hunger = s.hunger, Rest = s.rest, Safety = s.safety, Social = s.social,
            Thirst = s.thirst, FlaskL = s.flaskL,
            Fulfillment = s.fulfillment, Stamina = s.stamina,
            currentJob = (JobType)s.currentJob, jobPriority = s.jobPriority, tool = (ToolType)s.tool, carriedById = s.carriedById,
            spouseId = s.spouseId, motherId = s.motherId, fatherId = s.fatherId,
            isPregnant = s.isPregnant, pregnancyProgress = s.pregnancyProgress,
            pregnancyFatherId = s.pregnancyFatherId,
            lastBirthHour = s.lastBirthHour, mourningUntilHour = s.mourningUntilHour,
            birthDayOfYear = s.birthDayOfYear, lifespanYears = s.lifespanYears
        };
        foreach (var sk in s.skills ?? new SkillValueSnapshot[0]) sheet.Skills[(SkillType)sk.skill] = sk.value;
        foreach (var a in s.affections ?? new AffectionSnapshot[0]) sheet.Affections[a.characterId] = a.value;
        foreach (var e in s.statusEffects ?? new int[0]) sheet.StatusEffects.Add((StatusEffect)e);
        sheet.childIds.AddRange(s.childIds ?? new int[0]);
        return sheet;
    }
}
