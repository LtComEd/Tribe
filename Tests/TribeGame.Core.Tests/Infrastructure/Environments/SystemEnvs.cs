using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    // Module environments on a SimulationContext: each drives only its module.
    // See ModuleEnv for the shared helpers.

    /// <summary>FarmSystem: fields grow, ripen, freeze and wait to be sown.</summary>
    public class FarmEnv : ModuleEnv
    {
        public FarmEnv(ConfigDatabase config, int month = 3, int day = 1)
            : base(config, s => new object[] { s.Farms }, calendar: new GameCalendar(6, day, month, 900))
        {
            // Fields need fertile ground.
            for (int x = 0; x < Sim.Grid.Width; x++)
                for (int y = 0; y < Sim.Grid.Height; y++) Sim.Grid.GetTile(x, y).fertility = 0.9f;
        }

        public FarmingConfig Cfg { get { return Config.Individuals.farming; } }

        /// A field, laid out (fields are "built" by sowing).
        public BuildingData Field(int x = 4, int y = 4) { return Site(BuildingType.FarmPlot, new GridPos(x, y)); }

        /// A field sown `daysAgo` growing days ago.
        public BuildingData Sown(float daysAgo, int x = 4, int y = 4)
        {
            var f = Field(x, y);
            Sim.Construction.Complete(f);
            f.cropState = CropState.Growing;
            f.cropDays = daysAgo;
            return f;
        }

        public float Wheat(BuildingData field) { return Sim.Farms.WheatLeft(field); }
    }

    /// <summary>SpoilageSystem: food spoils batch by batch wherever it lies.</summary>
    public class SpoilageEnv : ModuleEnv
    {
        public SpoilageEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Spoilage }) { }

        public int ShelfLife(ResourceType type) { return Config.GetItem(type).shelfLifeDays; }
        public float AtCamp(ResourceType type) { return Sim.Dump.GetAmount(type); }
    }

    /// <summary>FireSystem: fires burn their wood hour by hour.</summary>
    public class FireEnv : ModuleEnv
    {
        public FireEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Fires }) { }

        public BuildingDefinition Def(BuildingType type) { return Sim.Construction.Catalog.Get(type); }

        public BuildingData CampFire(float wood)
        {
            var f = Built(BuildingType.CampFire, new GridPos(10, 10));
            f.AddStored(ResourceType.Wood, wood);
            return f;
        }
    }

    /// <summary>WaterSystem: thirst, flasks, wells, rivers and home water.</summary>
    public class WaterEnv : ModuleEnv
    {
        public WaterEnv(ConfigDatabase config, string[] map = null)
            : base(config, s => new object[] { s.Water }, map: map) { }

        public WaterConfig Cfg { get { return Config.Individuals.water; } }

        /// An adult with this much in the flask and this thirst.
        public Character Drinker(GridPos at, float flaskL, float thirst = 0f, float age = 30f)
        {
            var c = Person(at, age);
            c.Sheet.FlaskL = flaskL;
            c.Sheet.Thirst = thirst;
            return c;
        }
    }

    /// <summary>HousingSystem: who lives where, heating and home cooking.</summary>
    public class HousingEnv : ModuleEnv
    {
        public HousingEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Housing }) { }

        public BuildingData Hut(int x, int y) { return Built(BuildingType.Hut, new GridPos(x, y)); }
        public BuildingData HomeOf(Character c) { return Sim.Housing.HomeOf(c.Id); }
    }

    /// <summary>LabourSystem: jobs by quota, settler jobs, builders.</summary>
    public class LabourEnv : ModuleEnv
    {
        public LabourEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Labour }) { }

        public List<Character> Adults(int n)
        {
            var list = new List<Character>();
            for (int i = 0; i < n; i++) list.Add(Person(new GridPos(2 + i % 10, 2 + i / 10)));
            return list;
        }

        public int Holding(JobType job)
        {
            int n = 0;
            foreach (var c in Sim.Tribe.Members) if (c.Sheet.currentJob == job) n++;
            return n;
        }
    }

    /// <summary>TaskBoard: posting, claiming, expiry, finishing and matching.</summary>
    public class TaskBoardEnv : ModuleEnv
    {
        public TaskBoardEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Tasks }) { }

        public TaskBoard Board { get { return Sim.Tasks; } }

        public GameTask GoTo(int x, int y, int assignee = -1) { return Board.Order(GameTaskKind.GoTo, new GridPos(x, y), assignee); }
    }

    /// <summary>SettlementPlanner: what is laid out where, from the goods at hand.</summary>
    public class PlannerEnv : ModuleEnv
    {
        public PlannerEnv(ConfigDatabase config, int size = 40, string[] map = null)
            : base(config, s => new object[] { s.Planner }, size, size, map: map) { }

        /// The camp: its fire where the settlers arrive, plus goods.
        public GridPos Camp(int x, int y)
        {
            var at = Sim.Planner.PrepareStart(new GridPos(x, y));
            Sim.Planner.OnSettled(at);
            return at;
        }

        public List<BuildingData> Sites()
        {
            var list = new List<BuildingData>();
            foreach (var b in Sim.Grid.Buildings) if (!b.isConstructed) list.Add(b);
            return list;
        }
    }

    /// <summary>BurialSystem: the dead are laid down, buried and remembered.</summary>
    public class BurialEnv : ModuleEnv
    {
        public BurialEnv(ConfigDatabase config, int size = 20, string[] map = null)
            : base(config, s => new object[] { s.Burials }, size, size, map: map) { }

        public Character Dies(GridPos at, string cause = "old age")
        {
            var c = Person(at, 70f);
            c.Die(cause);
            return c;
        }

        public GameTask Task(GameTaskKind kind) { return Sim.Tasks.Find(t => t.kind == kind); }
    }

    /// <summary>Tribe: needs, ageing, births and deaths — people with brains, nothing else running.</summary>
    public class TribeEnv : ModuleEnv
    {
        public TribeEnv(ConfigDatabase config, GameCalendar calendar = null)
            : base(config, s => new object[] { s.Tribe }, calendar: calendar) { }
    }

    /// <summary>StockHistory: readings of wood, food and clay for the graph.</summary>
    public class StockEnv : ModuleEnv
    {
        public StockEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Stocks }, calendar: new GameCalendar(0)) { }

        public StatisticsConfig Cfg { get { return Config.Individuals.statistics; } }
    }

    /// <summary>SimulationMonitor: strange behaviour reported behind the scenes.</summary>
    public class MonitorEnv : ModuleEnv
    {
        public MonitorEnv(ConfigDatabase config)
            : base(config, s => new object[] { s.Monitor }, calendar: new GameCalendar(12)) { }

        public MonitorConfig Cfg { get { return Config.Individuals.monitor; } }
    }

    /// <summary>
    /// DungeonSystem: entrances, and the signs of what lives below. A camp fire
    /// in the middle of a 40x40 meadow, entrances allowed close by, foes from
    /// the first day. Give it a config of its own (TestConfig.LoadFresh).
    /// </summary>
    public class DungeonEnv : ModuleEnv
    {
        public static readonly GridPos Camp = new GridPos(20, 20);

        public DungeonEnv(ConfigDatabase config)
            : base(Near(config), s => new object[] { s.Dungeon }, 40, 40)
        {
            Built(BuildingType.CampFire, Camp);
        }

        static ConfigDatabase Near(ConfigDatabase config)
        {
            config.Dungeon.minFromCamp = 8;
            config.Dungeon.edgeMargin = 2;
            config.Dungeon.foes.firstDay = 0;
            return config;
        }

        public FoesConfig Foes { get { return Config.Dungeon.foes; } }
        public DungeonSystem Dungeon { get { return Sim.Dungeon; } }

        /// The active entrance (placed in the first hour).
        public DungeonEntrance Active
        {
            get
            {
                if (Dungeon.Entrances.Count == 0) Hours(1);
                return Dungeon.Entrances[0];
            }
        }

        public bool Give(SignKind kind, string text = "a sign", params ResourceType[] goods)
        {
            return Dungeon.Give(Active, new SignConfig { kind = kind.ToString(), parsedKind = kind, texts = new[] { text }, parsedGoods = goods });
        }

        public BuildingData GrainStore(float wheat, int x = 26, int y = 26)
        {
            var b = Built(BuildingType.GrainStore, new GridPos(x, y));
            b.AddStored(ResourceType.Wheat, wheat);
            return b;
        }

        /// Someone fast asleep, light enough to be woken.
        public Character Sleeper(GridPos at)
        {
            var c = Person(at, brain: true, setup: s => s.Rest(Config.Individuals.sleep.collapseAtRest));
            c.OnHour();            // falls asleep
            c.Sheet.Rest = 95f;    // almost rested: sleeps lightly
            return c;
        }
    }
}
