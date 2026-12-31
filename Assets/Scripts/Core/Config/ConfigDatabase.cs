using System;
using System.Collections.Generic;

/// <summary>
/// Parsed, validated, indexed game configuration.
///
/// Built once from JSON. Lookups by enum are plain array reads, so it is cheap
/// to call from hot paths such as the pathfinder. Anything missing or misspelt
/// in the JSON is recorded in <see cref="Problems"/> and replaced by a safe
/// default, so a typo never crashes the simulation — it shows up as a warning.
/// </summary>
public class ConfigDatabase
{
    // ── Whole sections ───────────────────────────────────────────────────────

    public IndividualsConfig   Individuals   { get; private set; }
    public PathfindingConfig   Pathfinding   { get; private set; }
    public PlantsConfig        Plants        { get; private set; }
    public SkillLearningConfig SkillLearning { get; private set; }
    public ConstructionConfig  Construction  { get; private set; }
    public WorldTemperatureConfig Temperature { get; private set; }
    public SpeechConfig        Speech        { get; private set; }
    public DungeonConfig       Dungeon       { get; private set; }
    public ClassesConfig       Classes       { get; private set; }

    /// Edible items, highest nutrition first. Used when eating (at home, the dump or a pile).
    public IList<ItemConfig> FoodsByNutrition { get { return _foods.AsReadOnly(); } }

    /// Hash of all config JSON text. Saves store it to warn when a game is
    /// loaded with different config.
    public string Fingerprint { get; private set; }

    /// Human-readable list of everything that was missing or invalid.
    public IList<string> Problems { get { return _problems.AsReadOnly(); } }

    // ── Indexed lookups ──────────────────────────────────────────────────────

    private TileTypeConfig[] _tiles;      // index = (int)TileType
    private ItemConfig[]     _items;      // index = (int)ResourceType
    private SkillConfig[]    _skills;     // index = (int)SkillType
    private BuildingConfig[] _buildings;  // index = (int)BuildingType, null = use fallback
    private BuildingConfig   _buildingFallback;
    private ScentConfig[]    _scents;     // index = (int)ScentType
    private ToolConfig[]     _tools;      // index = (int)ToolType
    private readonly Dictionary<string, SpeciesConfig> _species = new Dictionary<string, SpeciesConfig>();
    private readonly List<ItemConfig> _foods    = new List<ItemConfig>();
    private readonly List<string>     _problems = new List<string>();
    private readonly List<RecipeConfig> _recipes = new List<RecipeConfig>();

    public TileTypeConfig GetTile(TileType type)        { return _tiles[(int)type]; }
    public ItemConfig     GetItem(ResourceType type)    { return _items[(int)type]; }
    /// Every item type, by ResourceType (also those missing in items.json, with defaults).
    public IList<ItemConfig> Items { get { return Array.AsReadOnly(_items); } }
    public SkillConfig    GetSkill(SkillType type)      { return _skills[(int)type]; }
    public ToolConfig     GetTool(ToolType type)        { return _tools[(int)type]; }

    /// All recipes from items.json.
    public IList<RecipeConfig> Recipes { get { return _recipes.AsReadOnly(); } }

    /// Recipes done at this kind of building.
    public List<RecipeConfig> RecipesAt(BuildingType type)
    {
        var list = new List<RecipeConfig>();
        foreach (var r in _recipes) if (r.parsedBuilding == type) list.Add(r);
        return list;
    }

    /// The tool a job is handed, or ToolType.None.
    public ToolType ToolForJob(JobType job)
    {
        for (int i = 1; i < _tools.Length; i++)
            if (_tools[i].parsedJob == job && !string.IsNullOrEmpty(_tools[i].job)) return (ToolType)i;
        return ToolType.None;
    }
    public ScentConfig    GetScent(ScentType type)      { return _scents[(int)type]; }

    public BuildingConfig GetBuilding(BuildingType type)
    {
        var b = _buildings[(int)type];
        return b ?? _buildingFallback;
    }

    public SpeciesConfig GetSpecies(string id)
    {
        SpeciesConfig s;
        if (id != null && _species.TryGetValue(id, out s)) return s;
        // Unknown id: fall back to the first species so the game keeps running.
        foreach (var any in _species.Values) return any;
        return null;
    }

    // ── Construction ─────────────────────────────────────────────────────────

    private ConfigDatabase() { }

    /// Parse and validate all config files. Never throws on bad content.
    public static ConfigDatabase FromJson(ConfigSources src, IJsonSerializer parser)
    {
        var db = new ConfigDatabase();
        db.Fingerprint = ComputeFingerprint(src);
        db.BuildSpecies(Parse<SpeciesFile>(src.species, "species.json", db, parser));
        db.BuildIndividuals(Parse<IndividualsConfig>(src.individuals, "individuals.json", db, parser));
        db.BuildTiles(Parse<TilesFile>(src.tiles, "tiles.json", db, parser));
        db.BuildItems(Parse<ItemsFile>(src.items, "items.json", db, parser));
        db.BuildSkills(Parse<SkillsFile>(src.skills, "skills.json", db, parser));
        db.BuildBuildings(Parse<BuildingsFile>(src.buildings, "buildings.json", db, parser));
        db.BuildSenses(Parse<SensesFile>(src.senses, "senses.json", db, parser));
        db.BuildSpeech(Parse<SpeechConfig>(src.speech, "speech.json", db, parser));
        db.BuildDungeon(Parse<DungeonConfig>(src.dungeon, "dungeon.json", db, parser));
        db.BuildClasses(Parse<ClassesConfig>(src.classes, "classes.json", db, parser));
        return db;
    }

    static T Parse<T>(string json, string fileName, ConfigDatabase db, IJsonSerializer parser) where T : class, new()
    {
        if (string.IsNullOrEmpty(json))
        {
            db._problems.Add(fileName + " is missing or empty — using defaults.");
            return new T();
        }
        try
        {
            var result = parser.FromJson<T>(json);
            return result ?? new T();
        }
        catch (Exception e)
        {
            db._problems.Add(fileName + " could not be parsed: " + e.Message);
            return new T();
        }
    }

    // ── Section builders ─────────────────────────────────────────────────────

    void BuildSpecies(SpeciesFile file)
    {
        if (file.species == null || file.species.Length == 0)
        {
            _problems.Add("species.json defines no species.");
            return;
        }
        foreach (var s in file.species)
        {
            if (string.IsNullOrEmpty(s.id)) { _problems.Add("species.json: a species has no id."); continue; }
            if (s.ageGroups == null || s.ageGroups.Length == 0)
                _problems.Add("species '" + s.id + "' has no ageGroups.");
            else
                foreach (var g in s.ageGroups)
                    g.parsed = ParseEnum<AgeGroup>(g.group, "species '" + s.id + "' ageGroups", AgeGroup.YoungAdult);
            if (s.names == null || s.names.male == null || s.names.male.Length == 0
                || s.names.female == null || s.names.female.Length == 0
                || s.names.family == null || s.names.family.Length == 0)
                _problems.Add("species '" + s.id + "' needs male, female and family names.");
            if (s.body == null || s.body.tilesPerHourPerSpeed <= 0f)
                _problems.Add("species '" + s.id + "' needs body.tilesPerHourPerSpeed > 0 — characters would not move.");
            if (s.body != null && (s.body.carryKg <= 0f || s.body.carryLitres <= 0f || s.body.adultWeightKg <= 0f))
                _problems.Add("species '" + s.id + "' needs body.carryKg, carryLitres and adultWeightKg > 0 — nobody could carry anything.");
            if (s.body != null && s.body.overloadMax < 1f)
            {
                _problems.Add("species '" + s.id + "' body.overloadMax must be at least 1 — using 1.");
                s.body.overloadMax = 1f;
            }
            var r = s.reproduction;
            if (r == null || r.femaleFertileAge == null || r.femaleFertileAge.max <= 0f
                || r.maleFertileAge == null || r.maleFertileAge.max <= 0f)
                _problems.Add("species '" + s.id + "' needs reproduction.femaleFertileAge / maleFertileAge.");
            if (s.senses == null || s.senses.hearingRange <= 0f || s.senses.comfortMaxC <= s.senses.comfortMinC)
                _problems.Add("species '" + s.id + "' needs a senses section (hearingRange, comfortMinC/MaxC).");
            _species[s.id] = s;
        }
    }

    void BuildIndividuals(IndividualsConfig cfg)
    {
        Individuals = cfg;

        if (cfg.foraging != null && cfg.foraging.targets != null)
            foreach (var t in cfg.foraging.targets)
                t.parsed = ParseEnum<ResourceType>(t.resource, "individuals.json foraging", ResourceType.Berries);

        if (cfg.waking == null || cfg.waking.deepSleepThreshold <= 0f)
            _problems.Add("individuals.json: waking section missing — sleepers will wake from anything.");

        if (cfg.relationships == null || cfg.relationships.partnerThreshold <= 0f)
            _problems.Add("individuals.json: relationships section missing — nobody will pair up.");

        var h = cfg.housing;
        if (h == null || h.homeSearchRadius <= 0 || h.homeRadius <= 0)
        {
            _problems.Add("individuals.json: housing section missing — nobody will move into homes.");
            cfg.housing = new HousingConfig();
        }
        else if (h.restockBelow < 0f || h.restockBelow > 1f)
        {
            _problems.Add("individuals.json: housing.restockBelow must be between 0 and 1 — using 0.5.");
            h.restockBelow = 0.5f;
        }

        var lab = cfg.labour;
        if (lab == null || lab.jobHoursPerDay <= 0f || lab.quotas == null)
        {
            _problems.Add("individuals.json: labour section missing — nobody is given a job.");
            cfg.labour = new LabourConfig { jobHoursPerDay = 9f, childWorkAge = 8f, quotas = new JobQuotaConfig[0] };
        }
        else
        {
            foreach (var q in lab.quotas)
            {
                if (q.roles == null) q.roles = new JobRoleConfig[0];
                foreach (var r in q.roles)
                {
                    r.parsedJob   = ParseEnum<JobType>(r.job, "individuals.json labour", JobType.Gatherer);
                    r.parsedSkill = ParseEnum<SkillType>(r.skill, "individuals.json labour", SkillType.Foraging);
                }
            }
            if (lab.settlerJobs == null) lab.settlerJobs = new JobRoleConfig[0];
            foreach (var r in lab.settlerJobs)
            {
                r.parsedJob   = ParseEnum<JobType>(r.job, "individuals.json labour.settlerJobs", JobType.Gatherer);
                r.parsedSkill = ParseEnum<SkillType>(r.skill, "individuals.json labour.settlerJobs", SkillType.Foraging);
            }
        }
        if (cfg.tasks == null || cfg.tasks.priorities == null)
        {
            _problems.Add("individuals.json: tasks section missing — using the built-in priority order.");
            cfg.tasks = new TasksConfig
            {
                priorities = new TaskPrioritiesConfig { alarm = 90, eat = 80, careForChild = 75, sleep = 70,
                                                        order = 60, jobTask = 55, housekeeping = 50, haul = 45,
                                                        work = 40, chat = 12, wander = 10, idle = 5, clean = 42 },
                preemptMargin = 10, urgentHunger = 15, urgentRest = 10, maxPaused = 3, pausedHours = 24,
                distancePenalty = 0.2f, siteOrderPenalty = 2f, skillBonus = 0.05f, claimedBonus = 5,
                standingSearchRadius = 3, cleanAtSpoiled = 10, haulMaxWalkHours = 2f
            };
        }
        var tm = cfg.tasks.timing;
        if (tm == null)
        {
            _problems.Add("individuals.json: tasks.timing missing — using the built-in timings.");
            tm = cfg.tasks.timing = new TaskTimingConfig
            {
                alarm = "DayRound", eat = "DayRound", sleep = "DayRound", careForChild = "DayRound", order = "DayRound",
                work = "Work", jobTask = "Work", haul = "Work", housekeeping = "Recreation", wander = "Recreation",
                unload = "DayRound", chat = "DayRound", idle = "DayRound", clean = "Work"
            };
        }
        const string tctx = "individuals.json tasks.timing";
        tm.alarmTiming        = ParseEnum<TaskTiming>(tm.alarm,        tctx, TaskTiming.DayRound);
        tm.eatTiming          = ParseEnum<TaskTiming>(tm.eat,          tctx, TaskTiming.DayRound);
        tm.sleepTiming        = ParseEnum<TaskTiming>(tm.sleep,        tctx, TaskTiming.DayRound);
        tm.careForChildTiming = ParseEnum<TaskTiming>(tm.careForChild, tctx, TaskTiming.DayRound);
        tm.orderTiming        = ParseEnum<TaskTiming>(tm.order,        tctx, TaskTiming.DayRound);
        tm.workTiming         = ParseEnum<TaskTiming>(tm.work,         tctx, TaskTiming.Work);
        tm.jobTaskTiming      = ParseEnum<TaskTiming>(tm.jobTask,      tctx, TaskTiming.Work);
        tm.haulTiming         = ParseEnum<TaskTiming>(tm.haul,         tctx, TaskTiming.Work);
        tm.housekeepingTiming = ParseEnum<TaskTiming>(tm.housekeeping, tctx, TaskTiming.Recreation);
        tm.wanderTiming       = ParseEnum<TaskTiming>(tm.wander,       tctx, TaskTiming.Recreation);
        tm.unloadTiming       = ParseEnum<TaskTiming>(tm.unload,       tctx, TaskTiming.DayRound);
        tm.chatTiming         = ParseEnum<TaskTiming>(tm.chat,         tctx, TaskTiming.DayRound);
        tm.idleTiming         = ParseEnum<TaskTiming>(tm.idle,         tctx, TaskTiming.DayRound);
        tm.cleanTiming        = ParseEnum<TaskTiming>(tm.clean,        tctx, TaskTiming.Work);
        if (cfg.farming == null || cfg.farming.growDays <= 0 || cfg.farming.peoplePerField <= 0
            || cfg.farming.sowingMonths == null || cfg.farming.sowingMonths.Length == 0)
        {
            _problems.Add("individuals.json: farming section missing — using defaults.");
            cfg.farming = new FarmingConfig { growDays = 90, sowingMonths = new[] { 3, 4, 8, 9 }, frostMonth = 12, frostLoss = 0.5f, seedPerField = 60,
                                              wheatPerHarvest = 1125, peoplePerField = 5, grainStorageDays = 180 };
        }
        if (cfg.troubles == null) { cfg.troubles = new TroublesConfig(); _problems.Add("individuals.json: troubles section missing — using defaults."); }
        cfg.troubles.hour       = MathUtil.Clamp(cfg.troubles.hour, 0, 23);
        cfg.troubles.waitDays   = AtLeast(cfg.troubles.waitDays, 1, "individuals.json: troubles.waitDays");
        cfg.troubles.slowDays   = AtLeast(cfg.troubles.slowDays, 1, "individuals.json: troubles.slowDays");
        cfg.troubles.remindDays = AtLeast(cfg.troubles.remindDays, 1, "individuals.json: troubles.remindDays");
        cfg.troubles.orderDays  = AtLeast(cfg.troubles.orderDays, 1, "individuals.json: troubles.orderDays");
        if (cfg.monitor == null)
        {
            _problems.Add("individuals.json: monitor section missing — using defaults.");
            cfg.monitor = new MonitorConfig { enabled = true, remindEveryHours = 24, resolveAfterHours = 3, staleClaimHours = 4, staleOpenHours = 72,
                                              claimChurnPerDay = 12, failedTasksPerDay = 8, taskBacklog = 150, stuckHours = 2,
                                              stepChangesPerHour = 40, starvingHours = 3, starvingWithFood = 20, parchedHours = 6,
                                              stalledSiteDays = 5, waitingSiteDays = 10 };
        }
        if (cfg.thresholds != null && cfg.thresholds.eatUntil <= cfg.thresholds.seekFood)
        {
            _problems.Add("individuals.json: thresholds.eatUntil missing or below seekFood — using 90.");
            cfg.thresholds.eatUntil = 90f;
        }
        if (cfg.meals == null)
        {
            _problems.Add("individuals.json: meals section missing — nobody packs food.");
            cfg.meals = new MealsConfig { carryDays = 0f, startingFood = "Bread", homeOrFireWithinHours = 1f, homeOrFireWithinHoursWorking = 0.25f };
        }
        if (cfg.burial == null)
        {
            _problems.Add("individuals.json: burial section missing — the dead are buried with default settings.");
            cfg.burial = new BurialConfig { graveDistance = 20f, graveSearchRadius = 10, digHours = 2f, buryPriority = 58f,
                buryTiming = "DayRound", gravestoneStone = 5, carveHours = 3f, ceremonyHour = 18, ceremonyHours = 1f,
                gatherLeadHours = 2f, mournPriority = 72f, friendAffection = 30f, socialPerCeremonyHour = 20f };
        }
        cfg.burial.parsedBuryTiming = ParseEnum<TaskTiming>(cfg.burial.buryTiming, "individuals.json burial.buryTiming", TaskTiming.DayRound);
        cfg.meals.parsedStartingFood = ParseEnum<ResourceType>(cfg.meals.startingFood, "individuals.json meals.startingFood", ResourceType.Bread);
        if (cfg.generation != null && cfg.generation.families == null)
        {
            _problems.Add("individuals.json: generation.families missing — settlers arrive as unrelated adults.");
            cfg.generation.families = new SettlerFamiliesConfig { enabled = false };
        }
        if (cfg.calendar == null || cfg.calendar.playedDaysPerYear <= 0)
        {
            _problems.Add("individuals.json: calendar.playedDaysPerYear missing — every day of the year is played (360).");
            cfg.calendar = new CalendarConfig { playedDaysPerYear = GameCalendar.DaysPerYear };
        }
        if (cfg.water == null || cfg.water.flaskLitres <= 0f)
        {
            _problems.Add("individuals.json: water section missing — defaults are used.");
            cfg.water = new WaterConfig
            {
                homeLitresPerDay = 10f, outsideLitresPerDay = 2f, flaskLitres = 4f, refillFlaskBelowL = 1f,
                seekWaterAtThirst = 30f, urgentThirst = 70f, thirstPerHourDry = 3f, thirstRecoverPerHour = 25f,
                dehydrationPerHour = 3, bucketLitres = 20f, homeRefillBelowShare = 0.6f, searchRadius = 40
            };
        }
        if (cfg.foodSupply == null || cfg.foodSupply.limits == null)
        {
            _problems.Add("individuals.json: foodSupply section missing — food is gathered without limits.");
            cfg.foodSupply = new FoodSupplyConfig { shortageDays = 30, limits = new FoodLimitConfig[0] };
        }
        foreach (var lim in cfg.foodSupply.limits)
        {
            var items = new List<ResourceType>();
            foreach (var name in lim.items ?? new string[0])
                items.Add(ParseEnum<ResourceType>(name, "individuals.json foodSupply " + lim.name, ResourceType.Berries));
            lim.parsedItems = items.ToArray();
        }
        if (cfg.statistics == null || cfg.statistics.sampleEveryHours <= 0 || cfg.statistics.samplesKept <= 0)
        {
            _problems.Add("individuals.json: statistics section missing — using defaults.");
            cfg.statistics = new StatisticsConfig { sampleEveryHours = 6, samplesKept = 240 };
        }
        if (cfg.idle == null)
        {
            _problems.Add("individuals.json: idle section missing — nobody chats.");
            cfg.idle = new IdleConfig { chatBelowSocial = 0f, loiterChance = 0f };
        }

        if (cfg.labour.workplaces == null) cfg.labour.workplaces = new WorkplaceConfig[0];
        foreach (var w in cfg.labour.workplaces)
        {
            w.parsedBuilding = ParseEnum<BuildingType>(w.building, "individuals.json labour.workplaces", BuildingType.Butchery);
            w.parsedJob      = ParseEnum<JobType>(w.job, "individuals.json labour.workplaces", JobType.Butcher);
            w.parsedSkill    = ParseEnum<SkillType>(w.skill, "individuals.json labour.workplaces", SkillType.Cooking);
        }

        ParseJobTasks(cfg.jobs,      "individuals.json jobs");
        ParseJobTasks(cfg.idleTasks, "individuals.json idleTasks");

        var gen = cfg.generation;
        if (gen != null)
        {
            gen.parsedStartingStock = new Dictionary<ResourceType, float>();
            foreach (var a in gen.startingStock ?? new ResourceAmount[0])
            {
                var r = ParseEnum<ResourceType>(a.resource, "individuals.json generation.startingStock", ResourceType.Wood);
                float have; gen.parsedStartingStock.TryGetValue(r, out have);
                gen.parsedStartingStock[r] = have + a.amount;
            }
        }
        if (gen != null && gen.startingSkillPool != null)
        {
            gen.parsedSkillPool = new SkillType[gen.startingSkillPool.Length];
            for (int i = 0; i < gen.startingSkillPool.Length; i++)
                gen.parsedSkillPool[i] = ParseEnum<SkillType>(gen.startingSkillPool[i],
                    "individuals.json startingSkillPool", SkillType.Foraging);
        }
    }

    void ParseJobTasks(JobTaskConfig[] tasks, string context)
    {
        if (tasks == null) return;
        foreach (var t in tasks)
        {
            t.parsedJob      = ParseEnum<JobType>(t.job, context, JobType.Idle);
            t.parsedResource = ParseEnum<ResourceType>(t.resource, context, ResourceType.Berries);
            t.parsedSkill    = ParseEnum<SkillType>(t.skill, context, SkillType.Foraging);
        }
    }

    void BuildPlants(PlantsConfig p)
    {
        // JsonUtility creates empty nested objects instead of null, so check key values.
        if (p == null) p = new PlantsConfig();
        if (p.trees == null || p.trees.matureAtYears <= 0f)
        {
            _problems.Add("tiles.json: plants.trees missing — using defaults.");
            p.trees = new TreeConfig
            {
                growsOn = new[] { "Grass", "Forest" },
                youngAtYears = 3, matureAtYears = 12, oldAtYears = 60, oldDeathChancePerYear = 0.05f,
                saplingWood = 5, youngWood = 40, treeWood = 150, oldWood = 200,
                woodRegrowPerYear = 20, felledBelowWood = 5, deadWoodShare = 0.6f,
                deadRotYears = 8, stumpRotYears = 4, sproutChance = 0.3f,
                offspringChancePerYear = 0.1f, offspringRadius = 3
            };
        }
        if (p.bushes == null || p.bushes.oldAtYears <= 0f)
        {
            _problems.Add("tiles.json: plants.bushes missing — using defaults.");
            p.bushes = new BushConfig
            {
                growsOn = new[] { "Grass" }, oldAtYears = 4,
                youngBerries = 30, youngRegrowPerDay = 0.4f, oldBerries = 120, oldRegrowPerDay = 1f,
                spreadChancePerYear = 0.1f, spreadRadius = 1, deadRotYears = 1f
            };
        }
        if (p.herds == null || p.herds.roamsOn == null || p.herds.roamsOn.Length == 0)
        {
            _problems.Add("tiles.json: plants.herds missing — using defaults.");
            p.herds = new HerdConfig { roamsOn = new[] { "Grass", "Forest" }, moveChancePerHour = 0.3f };
        }
        p.trees.parsedGrowsOn  = ParseTileSet(p.trees.growsOn,  "plants.trees.growsOn");
        p.bushes.parsedGrowsOn = ParseTileSet(p.bushes.growsOn, "plants.bushes.growsOn");
        p.herds.parsedRoamsOn  = ParseTileSet(p.herds.roamsOn,  "plants.herds.roamsOn");
        Plants = p;
    }

    bool[] ParseTileSet(string[] names, string context)
    {
        var set = new bool[EnumCount<TileType>()];
        if (names != null)
            foreach (var n in names)
            {
                TileType t;
                if (TryParseEnum(n, out t)) set[(int)t] = true;
                else _problems.Add("tiles.json: " + context + ": unknown tile type '" + n + "'.");
            }
        return set;
    }

    void BuildTiles(TilesFile file)
    {
        // JsonUtility creates empty nested objects instead of null, so check a key value.
        Pathfinding = file.pathfinding;
        if (Pathfinding == null || Pathfinding.maxIterations <= 0)
        {
            _problems.Add("tiles.json: pathfinding section missing — using defaults.");
            Pathfinding = new PathfindingConfig { maxIterations = 4000, diagonalCostMultiplier = 1.414f };
        }

        BuildPlants(file.plants);

        _tiles = new TileTypeConfig[EnumCount<TileType>()];
        if (file.tiles != null)
            foreach (var t in file.tiles)
            {
                TileType type;
                if (TryParseEnum(t.type, out type)) _tiles[(int)type] = t;
                else _problems.Add("tiles.json: unknown tile type '" + t.type + "'.");
            }

        for (int i = 0; i < _tiles.Length; i++)
            if (_tiles[i] == null)
            {
                _problems.Add("tiles.json: no entry for " + (TileType)i + " — treating as open grass.");
                _tiles[i] = new TileTypeConfig { type = ((TileType)i).ToString(), passable = true, buildable = true, movementCost = 1f, standOn = true };
            }
    }

    void BuildItems(ItemsFile file)
    {
        _items = new ItemConfig[EnumCount<ResourceType>()];
        if (file.items != null)
            foreach (var item in file.items)
            {
                ResourceType type;
                if (!TryParseEnum(item.type, out type)) { _problems.Add("items.json: unknown item '" + item.type + "'."); continue; }
                item.parsedType = type;
                if (item.weightKg < 0f || item.volumeL < 0f)
                {
                    _problems.Add("items.json: " + item.type + " has a negative weightKg or volumeL — using 0.");
                    item.weightKg = Math.Max(0f, item.weightKg);
                    item.volumeL  = Math.Max(0f, item.volumeL);
                }
                if (!string.IsNullOrEmpty(item.gatherSkill))
                {
                    SkillType skill;
                    item.hasGatherSkill = TryParseEnum(item.gatherSkill, out skill);
                    item.parsedGatherSkill = skill;
                    if (!item.hasGatherSkill) _problems.Add("items.json: unknown gatherSkill '" + item.gatherSkill + "' on " + item.type + ".");
                }
                _items[(int)type] = item;
            }

        for (int i = 0; i < _items.Length; i++)
        {
            if (_items[i] == null)
            {
                _problems.Add("items.json: no entry for " + (ResourceType)i + ".");
                _items[i] = new ItemConfig { type = ((ResourceType)i).ToString(), parsedType = (ResourceType)i };
            }
            if (_items[i].nutrition > 0f) _foods.Add(_items[i]);
        }
        _foods.Sort((a, b) => b.nutrition.CompareTo(a.nutrition));

        _tools = new ToolConfig[EnumCount<ToolType>()];
        if (file.tools != null)
            foreach (var t in file.tools)
            {
                ToolType type;
                if (!TryParseEnum(t.tool, out type)) { _problems.Add("items.json: unknown tool '" + t.tool + "'."); continue; }
                t.parsedTool = type;
                t.parsedJob  = ParseEnum<JobType>(t.job, "items.json tools", JobType.Idle);
                var list = new System.Collections.Generic.List<ResourceType>();
                foreach (var r in t.resources ?? new string[0])
                    list.Add(ParseEnum<ResourceType>(r, "items.json tools", ResourceType.Wood));
                t.parsedResources = list.ToArray();
                if (t.efficiency <= 0f) t.efficiency = 1f;
                _tools[(int)type] = t;
            }
        foreach (var r in file.recipes ?? new RecipeConfig[0])
        {
            string ctx = "items.json recipe '" + r.name + "'";
            r.parsedBuilding = ParseEnum<BuildingType>(r.building, ctx, BuildingType.Hut);
            r.hasWorker      = !string.IsNullOrEmpty(r.worker);
            if (r.hasWorker) r.parsedWorker = ParseEnum<JobType>(r.worker, ctx, JobType.Idle);
            r.parsedInput    = ParseEnum<ResourceType>(r.input, ctx, ResourceType.RawMeat);
            r.parsedOutput   = ParseEnum<ResourceType>(r.output, ctx, ResourceType.CookedMeat);
            r.hasSkill       = !string.IsNullOrEmpty(r.skill);
            if (r.hasSkill) r.parsedSkill = ParseEnum<SkillType>(r.skill, ctx, SkillType.Cooking);
            if (r.inputPerHour <= 0f || r.outputPerInput <= 0f)
            {
                _problems.Add(ctx + " needs inputPerHour and outputPerInput > 0 — ignored.");
                continue;
            }
            _recipes.Add(r);
        }

        for (int i = 0; i < _tools.Length; i++)
            if (_tools[i] == null)
            {
                if (i != (int)ToolType.None) _problems.Add("items.json: no entry for tool " + (ToolType)i + ".");
                _tools[i] = new ToolConfig { tool = ((ToolType)i).ToString(), parsedTool = (ToolType)i,
                                             efficiency = 1f, parsedResources = new ResourceType[0] };
            }
    }

    void BuildClasses(ClassesConfig c)
    {
        Classes = c;
        if (c.levelHours == null || c.levelHours.Length == 0) c.levelHours = new[] { 0f };
        for (int i = 1; i < c.levelHours.Length; i++)
            if (c.levelHours[i] < c.levelHours[i - 1]) { _problems.Add("classes.json: levelHours must grow from level to level."); c.levelHours[i] = c.levelHours[i - 1]; }
        c.classLevel = AtLeast(c.classLevel, 2, "classes.json: classLevel");
        c.practiceHours = AtLeast(c.practiceHours, 0f, "classes.json: practiceHours");
        c.fightHours = AtLeast(c.fightHours, 0f, "classes.json: fightHours");
        if (c.tiers == null) c.tiers = new ClassTierConfig[0];
        if (c.classes == null) c.classes = new ClassConfig[0];

        var max = new int[EnumCount<ClassTier>()];
        foreach (var t in c.tiers)
        {
            ClassTier tier;
            if (TryParseEnum(t.tier, out tier)) max[(int)tier] = t.maxLevel;
            else _problems.Add("classes.json: unknown tier '" + t.tier + "'.");
        }
        var ids = new HashSet<string>();
        foreach (var k in c.classes)
        {
            if (string.IsNullOrEmpty(k.id) || !ids.Add(k.id)) _problems.Add("classes.json: a class without an id, or two with '" + k.id + "'.");
            if (!TryParseEnum(k.tier, out k.parsedTier)) _problems.Add("classes.json: class '" + k.id + "' has an unknown tier '" + k.tier + "'.");
            k.maxLevel = max[(int)k.parsedTier];
            if (k.maxLevel < c.classLevel) { _problems.Add("classes.json: tier " + k.parsedTier + " ends before level " + c.classLevel + "."); k.maxLevel = c.classLevel; }
            var jobs = new List<JobType>();
            foreach (var j in k.jobs ?? new string[0])
            {
                JobType job;
                if (TryParseEnum(j, out job)) jobs.Add(job);
                else _problems.Add("classes.json: class '" + k.id + "' has an unknown job '" + j + "'.");
            }
            k.parsedJobs = jobs.ToArray();
        }
    }

    void BuildSkills(SkillsFile file)
    {
        SkillLearning = file.learning;
        if (SkillLearning == null || SkillLearning.maxSkill <= 0f || SkillLearning.diminishCap <= 0f)
        {
            _problems.Add("skills.json: learning section missing — using defaults.");
            SkillLearning = new SkillLearningConfig
                { defaultGain = 0.5f, learningRatePerMod = 0.1f, diminishCap = 120f, minDiminish = 0.05f, maxSkill = 100f };
        }

        _skills = new SkillConfig[EnumCount<SkillType>()];
        if (file.skills != null)
            foreach (var s in file.skills)
            {
                SkillType type;
                if (TryParseEnum(s.skill, out type)) _skills[(int)type] = s;
                else _problems.Add("skills.json: unknown skill '" + s.skill + "'.");
            }

        for (int i = 0; i < _skills.Length; i++)
            if (_skills[i] == null)
            {
                _problems.Add("skills.json: no entry for " + (SkillType)i + " — no stat bonus.");
                _skills[i] = new SkillConfig { skill = ((SkillType)i).ToString() };
            }
    }

    void BuildBuildings(BuildingsFile file)
    {
        Construction = file.construction;
        if (Construction == null || Construction.carpentrySpeedDivisor <= 0f)
        {
            _problems.Add("buildings.json: construction section missing — using defaults.");
            Construction = new ConstructionConfig
                { farmMinFertility = 0.4f, carpentrySpeedDivisor = 200f, carpentrySkillGainPerHour = 0.4f };
        }

        _buildingFallback = file.fallback;
        if (_buildingFallback == null || _buildingFallback.buildHours <= 0f)
            _buildingFallback = new BuildingConfig { occupantLimit = 2, buildHours = 4f, minBuilders = 1 };
        if (_buildingFallback.buildCost == null) _buildingFallback.buildCost = new ResourceAmount[0];
        if (_buildingFallback.stores == null)    _buildingFallback.stores    = new string[0];

        var sites = new System.Collections.Generic.List<BuildingType>();
        foreach (var name in Construction.settlementSites ?? new string[0])
        {
            BuildingType bt;
            if (TryParseEnum(name, out bt)) sites.Add(bt);
            else _problems.Add("buildings.json: unknown settlement site '" + name + "'.");
        }
        Construction.parsedSettlementSites = sites.ToArray();
        Construction.parsedCampBuilding    = ParseEnum<BuildingType>(Construction.campBuilding, "buildings.json campBuilding", BuildingType.CampFire);
        Construction.parsedHousingBuilding = ParseEnum<BuildingType>(Construction.housingBuilding, "buildings.json housingBuilding", BuildingType.Hut);

        _buildings = new BuildingConfig[EnumCount<BuildingType>()];
        if (file.buildings == null) return;
        foreach (var b in file.buildings)
        {
            BuildingType type;
            if (!TryParseEnum(b.type, out type)) { _problems.Add("buildings.json: unknown building '" + b.type + "'."); continue; }
            if (b.buildCost == null) b.buildCost = new ResourceAmount[0];
            foreach (var cost in b.buildCost)
            {
                ResourceType r;
                if (!TryParseEnum(cost.resource, out r))
                    _problems.Add("buildings.json: unknown resource '" + cost.resource + "' in " + b.type + " cost.");
            }
            if (b.buildHours <= 0f)
            {
                _problems.Add("buildings.json: " + b.type + " has buildHours <= 0 — using fallback.");
                b.buildHours = _buildingFallback.buildHours;
            }
            if (b.dwelling && (b.foodCapacity < 0f || b.woodCapacity < 0f || b.woodPerDegreeHour < 0f))
            {
                _problems.Add("buildings.json: " + b.type + " has a negative home capacity or wood use — using 0.");
                b.foodCapacity      = Math.Max(0f, b.foodCapacity);
                b.woodCapacity      = Math.Max(0f, b.woodCapacity);
                b.woodPerDegreeHour = Math.Max(0f, b.woodPerDegreeHour);
            }
            if (b.stores == null) b.stores = new string[0];
            foreach (var r in b.stores)
            {
                ResourceType rt;
                if (!TryParseEnum(r, out rt))
                    _problems.Add("buildings.json: unknown resource '" + r + "' in " + b.type + " stores.");
            }
            if (b.dwelling && b.warmthC != 0f)
                _problems.Add("buildings.json: " + b.type + " is a dwelling — its warmthC is ignored (use insulationC).");
            _buildings[(int)type] = b;
        }
    }

    void BuildSenses(SensesFile file)
    {
        Temperature = file.temperature;
        if (Temperature == null || Temperature.hottestC <= Temperature.coldestC)
        {
            _problems.Add("senses.json: temperature section missing — using defaults.");
            Temperature = new WorldTemperatureConfig
            {
                coldestC = -20f, hottestC = 35f, summerOffsetC = 6f, autumnOffsetC = -3f, winterOffsetC = -12f,
                nightDropC = 6f, nightStartHour = 21, nightEndHour = 6
            };
        }

        _scents = new ScentConfig[EnumCount<ScentType>()];
        if (file.scents != null)
            foreach (var sc in file.scents)
            {
                ScentType type;
                if (!TryParseEnum(sc.type, out type)) { _problems.Add("senses.json: unknown scent '" + sc.type + "'."); continue; }
                sc.parsed = type;
                _scents[(int)type] = sc;
            }

        for (int i = 0; i < _scents.Length; i++)
            if (_scents[i] == null)
            {
                _problems.Add("senses.json: no entry for scent " + (ScentType)i + " — it will never wake anyone.");
                _scents[i] = new ScentConfig { type = ((ScentType)i).ToString(), parsed = (ScentType)i, radius = 1f, decayPerHour = 1f };
            }
    }

    void BuildSpeech(SpeechConfig cfg)
    {
        Speech = cfg;
        if (cfg.lines     == null) cfg.lines     = new SpeechLine[0];
        if (cfg.fragments == null) cfg.fragments = new SpeechFragment[0];
        if (cfg.events    == null) cfg.events    = new SpeechEvent[0];
        if (cfg.words     == null) cfg.words     = new SpeechWord[0];
        if (cfg.lines.Length == 0) _problems.Add("speech.json has no lines — nobody speaks.");

        cfg.linesPerHour     = AtLeast(cfg.linesPerHour, 0f, "speech.json: linesPerHour");
        cfg.rumourPauseHours = AtLeast(cfg.rumourPauseHours, 0, "speech.json: rumourPauseHours");
        cfg.rememberLines    = AtLeast(cfg.rememberLines, 0, "speech.json: rememberLines");
        cfg.logSize          = AtLeast(cfg.logSize, 1, "speech.json: logSize");
        cfg.replyChance      = Share(cfg.replyChance, "speech.json: replyChance");

        // Everything a {name} may stand for.
        var known = new HashSet<string>(SpeechBook.SpeakerWords);
        foreach (var f in cfg.fragments)
        {
            known.Add(f.name);
            if (f.options == null) f.options = new string[0];
            if (f.options.Length == 0) _problems.Add("speech.json: fragment '" + f.name + "' has no options.");
        }
        foreach (var e in cfg.events)
        {
            if (string.IsNullOrEmpty(e.code) || string.IsNullOrEmpty(e.tag)) _problems.Add("speech.json: an event needs a code and a tag.");
            known.Add(e.tag + ".who");
            known.Add(e.tag + ".building");
            known.Add(e.tag + ".what");
        }

        var topics = new HashSet<string>();
        foreach (var l in cfg.lines) if (!string.IsNullOrEmpty(l.topic)) topics.Add(l.topic);
        foreach (var l in cfg.lines)
        {
            if (l.when == null) l.when = new string[0];
            if (string.IsNullOrEmpty(l.text)) { l.text = ""; l.weight = 0f; _problems.Add("speech.json: a line about '" + l.topic + "' has no text — never said."); }
            if (!string.IsNullOrEmpty(l.replyTo) && !topics.Contains(l.replyTo))
                _problems.Add("speech.json: no line has the topic '" + l.replyTo + "' that this answers: " + l.text);
            CheckSpeechNames(l.text, known);
        }
        foreach (var f in cfg.fragments) foreach (var o in f.options) CheckSpeechNames(o, known);

        // The elder's screen: every subject needs a name and topics people talk about.
        if (cfg.elder == null) cfg.elder = new ElderConfig();
        if (cfg.elder.subjects == null) cfg.elder.subjects = new ElderSubject[0];
        cfg.elder.keepPerSubject = AtLeast(cfg.elder.keepPerSubject, 1, "speech.json: elder.keepPerSubject");
        if (cfg.elder.subjects.Length == 0) _problems.Add("speech.json: elder has no subjects — the elder's screen stays empty.");
        var names = new HashSet<string>();
        foreach (var s in cfg.elder.subjects)
        {
            if (s.topics == null) s.topics = new string[0];
            if (string.IsNullOrEmpty(s.name) || !names.Add(s.name)) _problems.Add("speech.json: elder subject '" + s.name + "' needs a name of its own.");
            foreach (var t in s.topics)
                if (!topics.Contains(t)) _problems.Add("speech.json: elder subject '" + s.name + "' has the topic '" + t + "', which no line has.");
        }
    }

    void CheckSpeechNames(string text, HashSet<string> known)
    {
        foreach (var name in SpeechBook.Keys(text))
            if (!known.Contains(name)) _problems.Add("speech.json: unknown {" + name + "} — never said: " + text);
    }

    void BuildDungeon(DungeonConfig cfg)
    {
        Dungeon = cfg;
        cfg.shareOfTypes      = Share(cfg.shareOfTypes, "dungeon.json: shareOfTypes");
        cfg.minApartShare     = Share(cfg.minApartShare, "dungeon.json: minApartShare");
        cfg.rumourWrongShare  = Share(cfg.rumourWrongShare, "dungeon.json: rumourWrongShare");
        cfg.edgeMargin        = AtLeast(cfg.edgeMargin, 1, "dungeon.json: edgeMargin");
        cfg.minFromCamp       = AtLeast(cfg.minFromCamp, 0, "dungeon.json: minFromCamp");
        cfg.rumourFirstDay    = AtLeast(cfg.rumourFirstDay, 0, "dungeon.json: rumourFirstDay");
        cfg.rumourEveryDays   = AtLeast(cfg.rumourEveryDays, 0, "dungeon.json: rumourEveryDays");
        if (cfg.firstWithin < cfg.minFromCamp)
            _problems.Add("dungeon.json: firstWithin is below minFromCamp — the first entrance stands as near as it can.");

        // Entries that can't be used are left out.
        var good = new List<EntranceConfig>();
        var seen = new HashSet<EntranceType>();
        foreach (var e in cfg.entrances ?? new EntranceConfig[0])
        {
            EntranceType type;
            if (!TryParseEnum(e.type, out type)) { _problems.Add("dungeon.json: unknown entrance type '" + e.type + "'."); continue; }
            if (!seen.Add(type)) { _problems.Add("dungeon.json: " + e.type + " is there twice — the first one counts."); continue; }
            if (string.IsNullOrEmpty(e.displayName) || string.IsNullOrEmpty(e.rumour))
                _problems.Add("dungeon.json: " + e.type + " needs a displayName and a rumour.");
            var ground = new List<string>();
            foreach (var g in e.ground ?? new string[0])
            {
                TileType tile;
                if (TryParseEnum(g, out tile)) ground.Add(g);
                else _problems.Add("dungeon.json: unknown ground '" + g + "' on " + e.type + ".");
            }
            if (ground.Count == 0) _problems.Add("dungeon.json: " + e.type + " has no ground to stand on.");
            e.ground = ground.ToArray();
            e.parsedType = type;
            CheckSigns(e);
            CheckAttack(e);
            good.Add(e);
        }
        cfg.entrances = good.ToArray();
        if (good.Count == 0) _problems.Add("dungeon.json defines no entrances.");

        if (cfg.foes == null) { cfg.foes = new FoesConfig(); _problems.Add("dungeon.json: no foes section — using defaults."); }
        var f = cfg.foes;
        f.firstDay        = AtLeast(f.firstDay, 0, "dungeon.json: foes.firstDay");
        f.quietDaysFirst  = AtLeast(f.quietDaysFirst, 0f, "dungeon.json: foes.quietDaysFirst");
        f.quietDaysLast   = AtLeast(f.quietDaysLast, 0f, "dungeon.json: foes.quietDaysLast");
        f.growSigns       = AtLeast(f.growSigns, 1, "dungeon.json: foes.growSigns");
        f.nightFrom       = MathUtil.Clamp(f.nightFrom, 0, 23);
        f.nightTo         = MathUtil.Clamp(f.nightTo, 0, 23);
        f.maxStolenShare  = Share(f.maxStolenShare, "dungeon.json: foes.maxStolenShare");
        f.theftShareFirst = Share(f.theftShareFirst, "dungeon.json: foes.theftShareFirst");
        f.theftShareLast  = Share(f.theftShareLast, "dungeon.json: foes.theftShareLast");
        f.safetyLoss      = AtLeast(f.safetyLoss, 0f, "dungeon.json: foes.safetyLoss");
        f.blightRadiusFirst = AtLeast(f.blightRadiusFirst, 1, "dungeon.json: foes.blightRadiusFirst");
        f.blightRadiusLast  = AtLeast(f.blightRadiusLast, 1, "dungeon.json: foes.blightRadiusLast");
        f.blightDays        = AtLeast(f.blightDays, 1, "dungeon.json: foes.blightDays");
        f.blightDailyDeath  = Share(f.blightDailyDeath, "dungeon.json: foes.blightDailyDeath");
        f.sightTiles         = AtLeast(f.sightTiles, 1, "dungeon.json: foes.sightTiles");
        f.lurkTilesFirst     = AtLeast(f.lurkTilesFirst, 1, "dungeon.json: foes.lurkTilesFirst");
        f.lurkTilesLast      = AtLeast(f.lurkTilesLast, 1, "dungeon.json: foes.lurkTilesLast");
        f.retreatStepMinutes = AtLeast(f.retreatStepMinutes, 1, "dungeon.json: foes.retreatStepMinutes");
        if (f.duskFrom < 0 || f.duskTo > 23 || f.duskTo < f.duskFrom)
        {
            _problems.Add("dungeon.json: foes.duskFrom to duskTo must be hours of one day, 0 to 23 — using 17 to 21.");
            f.duskFrom = 17; f.duskTo = 21;
        }
        if (f.blightTo <= f.blightFrom) _problems.Add("dungeon.json: foes.blightTo is not beyond blightFrom — no land ever withers.");

        if (cfg.fights == null) { cfg.fights = new FightsConfig(); _problems.Add("dungeon.json: no fights section — using defaults."); }
        var w = cfg.fights;
        w.raidsAfter    = AtLeast(w.raidsAfter, 0, "dungeon.json: fights.raidsAfter");
        w.quietDays     = AtLeast(w.quietDays, 1f, "dungeon.json: fights.quietDays");
        w.minFoes       = AtLeast(w.minFoes, 1, "dungeon.json: fights.minFoes");
        w.maxFoes       = AtLeast(w.maxFoes, w.minFoes, "dungeon.json: fights.maxFoes");
        w.comeFromTiles = AtLeast(w.comeFromTiles, 5, "dungeon.json: fights.comeFromTiles");
        w.blowMinutes   = AtLeast(w.blowMinutes, 1, "dungeon.json: fights.blowMinutes");
        w.nerveMinutes  = AtLeast(w.nerveMinutes, 1, "dungeon.json: fights.nerveMinutes");
        w.leaveTiles    = AtLeast(w.leaveTiles, 5, "dungeon.json: fights.leaveTiles");
        w.callTiles     = AtLeast(w.callTiles, 0, "dungeon.json: fights.callTiles");
        w.emissaryPower = AtLeast(w.emissaryPower, 0.1f, "dungeon.json: fights.emissaryPower");
        w.emissaryKilledShare = Share(w.emissaryKilledShare, "dungeon.json: fights.emissaryKilledShare");
        w.emissaryKilledDays  = AtLeast(w.emissaryKilledDays, 1, "dungeon.json: fights.emissaryKilledDays");
        w.bareDamage    = AtLeast(w.bareDamage, 1, "dungeon.json: fights.bareDamage");
        w.haste         = AtLeast(w.haste, 0.5f, "dungeon.json: fights.haste");
        w.lootShare     = Share(w.lootShare, "dungeon.json: fights.lootShare");
        w.deathChance   = Share(w.deathChance, "dungeon.json: fights.deathChance");
        w.unfitBelow    = Share(w.unfitBelow, "dungeon.json: fights.unfitBelow");
        if (w.levels == null) w.levels = new float[0];
        if (w.foeLevel == null) w.foeLevel = new FoeLevelConfig();
        var arms = new List<WeaponConfig>();
        foreach (var x in w.weapons ?? new WeaponConfig[0])
        {
            if (!TryParseEnum(x.tool, out x.parsedTool)) { _problems.Add("dungeon.json: unknown tool '" + x.tool + "' in fights.weapons."); continue; }
            x.damage = AtLeast(x.damage, 1, "dungeon.json: damage of " + x.tool);
            arms.Add(x);
        }
        w.weapons = arms.ToArray();
    }

    // How an entrance's foe attacks.
    void CheckAttack(EntranceConfig e)
    {
        if (e.attack == null) e.attack = new AttackConfig();
        var a = e.attack;
        string what = "dungeon.json: the attack of " + e.type;
        if (string.IsNullOrEmpty(a.crowd)) { a.crowd = "strange figures"; _problems.Add(what + " has no crowd — 'strange figures'."); }
        if (!TryParseEnum(a.aim, out a.parsedAim)) { a.parsedAim = RaidAim.Village; _problems.Add(what + " has an unknown aim '" + a.aim + "' — using Village."); }
        var goods = new List<ResourceType>();
        foreach (var g in a.goods ?? new string[0])
        {
            ResourceType r;
            if (TryParseEnum(g, out r)) goods.Add(r); else _problems.Add(what + " names unknown goods '" + g + "'.");
        }
        a.parsedGoods = goods.ToArray();
        if (a.parsedAim == RaidAim.Store && goods.Count == 0) _problems.Add(what + " is after a store but names no goods.");
        a.hourFrom = MathUtil.Clamp(a.hourFrom, 0, 23);
        a.hourTo   = MathUtil.Clamp(a.hourTo, 0, 23);
        a.hp       = AtLeast(a.hp, 1, what + ": hp");
        a.damage   = AtLeast(a.damage, 1, what + ": damage");
        a.speed    = AtLeast(a.speed, 1f, what + ": speed");
    }

    // An entrance's signs; those that can't be used are left out.
    void CheckSigns(EntranceConfig e)
    {
        var good = new List<SignConfig>();
        foreach (var s in e.signs ?? new SignConfig[0])
        {
            SignKind kind;
            if (!TryParseEnum(s.kind, out kind)) { _problems.Add("dungeon.json: unknown sign '" + s.kind + "' on " + e.type + "."); continue; }
            s.parsedKind = kind;
            if (s.texts == null || s.texts.Length == 0 || Array.Exists(s.texts, string.IsNullOrEmpty)) { _problems.Add("dungeon.json: the " + s.kind + " of " + e.type + " has no text."); continue; }
            var goods = new List<ResourceType>();
            foreach (var g in s.goods ?? new string[0])
            {
                ResourceType r;
                if (TryParseEnum(g, out r)) goods.Add(r);
                else _problems.Add("dungeon.json: unknown goods '" + g + "' on " + e.type + ".");
            }
            s.parsedGoods = goods.ToArray();
            if (kind == SignKind.Theft && goods.Count == 0) { _problems.Add("dungeon.json: the Theft of " + e.type + " names no goods."); continue; }
            good.Add(s);
        }
        e.signs = good.ToArray();
        if (good.Count == 0) _problems.Add("dungeon.json: " + e.type + " has no signs — nothing ever comes from it.");
        if (string.IsNullOrEmpty(e.foe)) _problems.Add("dungeon.json: " + e.type + " has no foe.");
    }

    // ── Number checks ────────────────────────────────────────────────────────

    float AtLeast(float value, float least, string what)
    {
        if (value >= least) return value;
        _problems.Add(what + " must be at least " + least + " — using " + least + ".");
        return least;
    }

    int AtLeast(int value, int least, string what) { return (int)AtLeast((float)value, (float)least, what); }

    float Share(float value, string what)
    {
        if (value >= 0f && value <= 1f) return value;
        float used = value > 1f ? 1f : 0f;
        _problems.Add(what + " must be between 0 and 1 — using " + used + ".");
        return used;
    }

    // FNV-1a 64-bit over all sources, in a fixed order.
    static string ComputeFingerprint(ConfigSources src)
    {
        ulong h = 14695981039346656037UL;
        foreach (var text in new[] { src.species, src.individuals, src.tiles, src.items, src.skills, src.buildings, src.senses, src.speech, src.dungeon, src.classes })
        {
            string t = text ?? "";
            for (int i = 0; i < t.Length; i++)
            {
                h ^= t[i];
                h = unchecked(h * 1099511628211UL);
            }
            h ^= 0xFF;   // separator, so moving text between files changes the hash
            h = unchecked(h * 1099511628211UL);
        }
        return h.ToString("x16");
    }

    // ── Enum helpers ─────────────────────────────────────────────────────────

    /// Case-insensitive parse that rejects bare numbers ("3") and unknown names.
    public static bool TryParseEnum<T>(string text, out T value) where T : struct
    {
        value = default(T);
        if (string.IsNullOrEmpty(text)) return false;
        if (!Enum.TryParse(text, true, out value)) return false;
        return Enum.IsDefined(typeof(T), value);
    }

    T ParseEnum<T>(string text, string context, T fallback) where T : struct
    {
        T value;
        if (TryParseEnum(text, out value)) return value;
        _problems.Add(context + ": unknown " + typeof(T).Name + " '" + text + "', using " + fallback + ".");
        return fallback;
    }

    static int EnumCount<T>() { return Enum.GetValues(typeof(T)).Length; }
}
