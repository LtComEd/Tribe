using System;
using System.Collections.Generic;

/// <summary>Which clock step a system is driven by (SimulationContext.Hooks).</summary>
public enum ClockStep { Hour, Day, Month }

/// <summary>
/// Everything one simulation needs, created and wired in one place:
/// config, randomness, time, world, pathfinding, the dump, construction, tribe,
/// senses, housing, stockpiles, labour, settlement planning, carrying children,
/// the task board and what buildings ask of people, plants and herds,
/// spoiling, farming, what food is worth gathering and the stock graph.
///
/// Time advances only through Tick() — one game minute — so the simulation
/// plays out the same at every speed and frame rate. Unity's SimulationManager
/// (via SimulationRunner) decides how many ticks to run per frame.
///
/// Unity builds one through GameRoot; tests build small ones directly; a save
/// game is restored into a fresh one (SaveGameMapper). Nothing in here is
/// static except the year's length: the constructor sets
/// GameCalendar.PlayedDaysPerYear from the config, so simulations side by
/// side must use the same calendar settings.
/// </summary>
public class SimulationContext
{
    /// Length of one tick in game hours (one game minute).
    public const float TickHours = 1f / GameCalendar.MinutesPerHour;

    public ConfigDatabase      Config       { get; private set; }
    public IRandom             Random       { get; private set; }
    public PlantSystem         Plants       { get; private set; }
    public StandingSpots       Standing     { get; private set; }
    public StockHistory        Stocks       { get; private set; }
    public SpoilageSystem      Spoilage     { get; private set; }
    public FarmSystem          Farms        { get; private set; }
    public FoodSupply          Food         { get; private set; }
    public FireSystem          Fires        { get; private set; }
    public HerdSystem          Herds        { get; private set; }
    public ILog                Log          { get; private set; }
    public GameEventLog        EventLog     { get; private set; }
    /// The log behind the scenes (not shown to the player, not saved).
    public DiagnosticsLog      Diagnostics  { get; private set; }
    /// Watches for strange behaviour and reports it to Diagnostics.
    public SimulationMonitor   Monitor      { get; private set; }
    public GameCalendar        Calendar     { get; private set; }
    public WorldGrid           Grid         { get; private set; }
    public Pathfinder          Pathfinder   { get; private set; }
    /// The settlers' goods, put down by the camp fire when they arrived; only
    /// ever taken from (Goods).
    public ResourceInventory   Dump         { get; private set; }
    /// Goods lying loose on the ground, a pile per tile.
    public GroundGoods         Ground       { get; private set; }
    public Goods               Goods        { get; private set; }
    public ConstructionService Construction { get; private set; }
    public Tribe               Tribe        { get; private set; }
    public SensoryWorld        Senses       { get; private set; }
    public HousingSystem       Housing      { get; private set; }
    public BurialSystem        Burials      { get; private set; }
    public StockpileRegistry   Stockpiles   { get; private set; }
    public LabourSystem        Labour       { get; private set; }
    public SettlementPlanner   Planner      { get; private set; }
    public CarrySystem         Carrying     { get; private set; }
    public TaskBoard           Tasks        { get; private set; }
    public BuildingTasks       BuildingTasks { get; private set; }
    public ZoneMap             Zones        { get; private set; }
    public DemolitionSystem    Demolition   { get; private set; }
    public RoadSystem          Roads        { get; private set; }
    public WaterSystem         Water        { get; private set; }
    /// The dungeon's entrances and the signs of what lives below.
    public DungeonSystem       Dungeon      { get; private set; }
    /// Raids by those foes, and who stands against them.
    public FightSystem         Fights       { get; private set; }
    public EmissarySystem      Emissary     { get; private set; }
    /// What the village can't get done, and why.
    public TroubleWatch        Troubles     { get; private set; }
    /// What the elder has heard people say. Written by SpeechSystem, read only by the view.
    public ElderBook           ElderBook    { get; private set; }

    /// Seed the world was generated from (informational; stored in saves).
    public int WorldSeed;

    /// A new game: the world's seed also seeds the simulation, so one number
    /// reproduces a whole run (a loaded game keeps its saved random state).
    public void SeedFromWorld(int worldSeed)
    {
        WorldSeed = worldSeed;
        var r = Random as SeededRandom;
        if (r != null) r.Reseed(worldSeed ^ 0x5EED);
    }

    public SimulationContext(ConfigDatabase config, int worldWidth, int worldHeight,
                             IRandom random = null, ILog log = null, GameCalendar calendar = null)
    {
        Config   = config;
        GameCalendar.PlayedDaysPerYear = config.Individuals.calendar.playedDaysPerYear;   // the year's length in play
        Random   = random   ?? new SeededRandom(42);
        Log      = log      ?? NullLog.Instance;
        Calendar = calendar ?? new GameCalendar();

        EventLog = new GameEventLog { Calendar = Calendar, Mirror = Log };
        Diagnostics = new DiagnosticsLog { Calendar = Calendar, Mirror = Log };

        Grid         = new WorldGrid(worldWidth, worldHeight, config);
        Pathfinder   = new Pathfinder(Grid, config.Pathfinding);
        Dump         = new ResourceInventory();
        Ground       = new GroundGoods();
        Construction = new ConstructionService(Grid, new BuildingCatalog(config),
                                               config.Construction, EventLog);
        Zones        = new ZoneMap(Construction.Catalog);
        Zones.Attach(Grid);
        Tribe        = new Tribe(this);
        Tasks        = new TaskBoard(this);
        Standing     = new StandingSpots(this);
        Stocks       = new StockHistory(this);
        Spoilage     = new SpoilageSystem(this);
        Farms        = new FarmSystem(this);
        Food         = new FoodSupply(this);
        Fires        = new FireSystem(this);
        Senses       = new SensoryWorld(config, new TemperatureModel(Grid, Calendar, config), () => Tribe.Members);
        Housing      = new HousingSystem(this);
        Stockpiles   = new StockpileRegistry(Grid, Construction.Catalog, config);
        Goods        = new Goods(this);
        Labour       = new LabourSystem(this);
        Planner      = new SettlementPlanner(this);
        Carrying     = new CarrySystem(this);
        BuildingTasks = new BuildingTasks(this);
        Burials      = new BurialSystem(this);
        Plants       = new PlantSystem(Grid, Random, config.Plants);
        Herds        = new HerdSystem(Grid, Random, config.Plants.herds);
        Demolition   = new DemolitionSystem(this);   // listens for finished replacements
        Roads        = new RoadSystem(this);         // listens for finished road tiles
        Water        = new WaterSystem(this);
        Dungeon      = new DungeonSystem(this);
        Fights       = new FightSystem(this);
        Emissary     = new EmissarySystem(this);
        Troubles     = new TroubleWatch(this);
        ElderBook    = new ElderBook(config.Speech.elder);
        Monitor      = new SimulationMonitor(this);   // only reads; reports to Diagnostics

        // Time drives everything else (in this order).
        Hook(ClockStep.Hour, Water,         Water.OnHour);        // drink, before the needs and the death check
        Hook(ClockStep.Hour, Tribe,         Tribe.OnHour);
        Hook(ClockStep.Hour, Carrying,      Carrying.OnHour);     // pick up, nurse and rock the little ones
        Hook(ClockStep.Hour, Planner,       Planner.OnHour);      // lay out what the tribe has materials for
        Hook(ClockStep.Hour, BuildingTasks, BuildingTasks.OnHour); // what the buildings need done
        Hook(ClockStep.Hour, Burials,       Burials.OnHour);      // bodies laid down or carried, gravestones asked for, funerals
        Hook(ClockStep.Hour, Tasks,         Tasks.OnHour);        // expire, finish, free tasks of the dead; match open ones
        Hook(ClockStep.Hour, Fires,         Fires.OnHour);        // the camp fire burns its wood
        Hook(ClockStep.Hour, Housing,       Housing.OnHour);      // fires burn and pots cook for whoever is home now
        Hook(ClockStep.Hour, Senses,        Senses.OnHour);       // after needs/sleep/heating, so sleepers are current
        Hook(ClockStep.Hour, Herds,         Herds.OnHour);        // game wanders
        Hook(ClockStep.Hour, Dungeon,       Dungeon.OnHour);      // the foes' signs: after everyone has gone to bed or got up
        Hook(ClockStep.Hour, Fights,        Fights.OnHour);       // does a foe dare to attack?
        Hook(ClockStep.Hour, Troubles,      Troubles.OnHour);     // once a day: what is held up
        Hook(ClockStep.Hour, Stocks,        Stocks.OnHour);       // readings for the stock graph
        Hook(ClockStep.Hour, Monitor,       Monitor.OnHour);      // last: look for strange behaviour
        Hook(ClockStep.Day,  Tribe,         Tribe.OnDay);
        Hook(ClockStep.Day,  Housing,       Housing.OnDay);       // after births, so newborns get a home
        Hook(ClockStep.Day,  Labour,        Labour.OnDay);        // builders for new sites, jobs for new adults
        Hook(ClockStep.Day,  Plants,        Plants.OnDay);        // trees and bushes grow, seed, die; the rest regrows
        Hook(ClockStep.Day,  Spoilage,      Spoilage.OnDay);      // perishable food spoils batch by batch
        Hook(ClockStep.Day,  Farms,         Farms.OnDay);         // wheat grows, ripens; harvested fields wait to be sown
        Hook(ClockStep.Month, Construction, Construction.DecayBuildings);
    }

    // ── What the clock drives ────────────────────────────────────────────────

    /// One system's hook on the clock: which step, which system, what it calls.
    public struct ClockHook
    {
        public ClockStep step;
        public object    system;
        public Action    action;
        public override string ToString() { return step + ": " + system.GetType().Name; }
    }

    readonly List<ClockHook> _hooks = new List<ClockHook>();
    bool _driveTribe = true, _driveCarrying = true, _driveMonitor = true, _driveDungeon = true, _driveFights = true, _driveEmissary = true;

    /// The systems the clock drives, in order (the game's wiring, for tests and tools).
    public IList<ClockHook> Hooks { get { return _hooks.AsReadOnly(); } }

    void Hook(ClockStep step, object system, Action action)
    {
        _hooks.Add(new ClockHook { step = step, system = system, action = action });
        Subscribe(step, action, true);
    }

    void Subscribe(ClockStep step, Action action, bool on)
    {
        if (step == ClockStep.Hour)     { if (on) Calendar.OnHourTick  += action; else Calendar.OnHourTick  -= action; }
        else if (step == ClockStep.Day) { if (on) Calendar.OnDayTick   += action; else Calendar.OnDayTick   -= action; }
        else                            { if (on) Calendar.OnMonthTick += action; else Calendar.OnMonthTick -= action; }
    }

    /// Tests: let the clock drive only these systems. Everything stays built
    /// and connected (a system may still call another), but only these run
    /// by themselves, so one module can be tested apart from the rest. Tribe
    /// also covers the people's minute steps (brains, walking), Carrying the
    /// carried children's, Dungeon noticing thefts, Fights the foes' steps and blows, Emissary its coming, Monitor its counting.
    public void DriveOnly(params object[] systems)
    {
        var keep = new HashSet<object>(systems);
        for (int i = _hooks.Count - 1; i >= 0; i--)
        {
            if (keep.Contains(_hooks[i].system)) continue;
            Subscribe(_hooks[i].step, _hooks[i].action, false);
            _hooks.RemoveAt(i);
        }
        _driveTribe    = keep.Contains(Tribe);
        _driveCarrying = keep.Contains(Carrying);
        _driveMonitor  = keep.Contains(Monitor);
        _driveDungeon  = keep.Contains(Dungeon);
        _driveFights   = keep.Contains(Fights);
        _driveEmissary = keep.Contains(Emissary);
    }

    /// One simulation step of one game minute: everyone moves and may act,
    /// then the clock advances (raising hour/day/... ticks when they roll over).
    /// Nothing happens any more once the foes' emissary is here.
    public void Tick()
    {
        if (Emissary.IsHere) return;
        if (_driveTribe)    Tribe.Update(TickHours);
        if (_driveCarrying) Carrying.Update();   // carried children go where their carriers went
        if (_driveDungeon)  Dungeon.Update();    // someone comes by a robbed store
        if (_driveFights)   Fights.Update();     // foes walk and strike, people fight or run
        if (_driveEmissary) Emissary.Update();   // have the foes won?
        if (_driveMonitor)  Monitor.Tick();      // counts step changes (reads only)
        Calendar.AdvanceMinute();
    }

    public void AdvanceMinutes(int minutes) { for (int i = 0; i < minutes; i++) Tick(); }
    public void AdvanceHours(int hours)     { AdvanceMinutes(hours * GameCalendar.MinutesPerHour); }

}
