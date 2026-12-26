using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    // Environments for modules that need no SimulationContext at all: each
    // builds only the module and what it is given in the game.

    /// <summary>GameCalendar alone: counts the ticks it raises.</summary>
    public class CalendarEnv
    {
        public readonly GameCalendar Calendar;
        public int HourTicks, DayTicks, MonthTicks, YearTicks;

        public CalendarEnv(int hour = 0, int day = 1, int month = 3, int year = 900)
        {
            Calendar = new GameCalendar(hour, day, month, year);
            Calendar.OnHourTick  += () => HourTicks++;
            Calendar.OnDayTick   += () => DayTicks++;
            Calendar.OnMonthTick += () => MonthTicks++;
            Calendar.OnYearTick  += () => YearTicks++;
        }

        public void Hours(int n) { for (int i = 0; i < n * GameCalendar.MinutesPerHour; i++) Calendar.AdvanceMinute(); }
    }

    /// <summary>Lots, ResourceInventory and GroundGoods: goods in batches with spoiling days.</summary>
    public class StoreEnv
    {
        public readonly ResourceInventory Store  = new ResourceInventory();
        public readonly GroundGoods       Ground = new GroundGoods();
        public readonly Cargo             Load   = new Cargo();
    }

    /// <summary>Pathfinder on an ASCII map (GridBuilder legend).</summary>
    public class PathEnv
    {
        public readonly WorldGrid Grid;
        public readonly Pathfinder Finder;

        public PathEnv(ConfigDatabase config, params string[] rows)
        {
            Grid = GridBuilder.FromAscii(config, rows);
            Finder = new Pathfinder(Grid, config.Pathfinding);
        }

        public List<GridPos> Path(int fx, int fy, int tx, int ty) { return Finder.FindPath(new GridPos(fx, fy), new GridPos(tx, ty)); }

        public bool Passes(List<GridPos> path, TileType type)
        {
            foreach (var p in path) if (Grid.GetTile(p).type == type) return true;
            return false;
        }
    }

    /// <summary>PlantSystem on a grid: trees and bushes day by day.</summary>
    public class PlantEnv
    {
        public readonly WorldGrid Grid;
        public readonly PlantSystem Plants;
        public readonly PlantsConfig Cfg;

        public PlantEnv(ConfigDatabase config, int size = 15, TileType fill = TileType.Grass, int seed = 7)
        {
            Grid = GridBuilder.Filled(config, size, size, fill);
            Cfg = config.Plants;
            Plants = new PlantSystem(Grid, new SeededRandom(seed), Cfg);
        }

        public ResourceNode Tree(int x, int y, float ageYears)
        {
            var n = PlantRules.NewTree(ageYears, Cfg.trees);
            Grid.GetTile(x, y).resources.Add(n);
            return n;
        }

        public ResourceNode Bush(int x, int y, float ageYears)
        {
            var n = PlantRules.NewBush(ageYears, Cfg.bushes);
            Grid.GetTile(x, y).resources.Add(n);
            return n;
        }

        public void Days(int n) { for (int i = 0; i < n; i++) Plants.OnDay(); }
        public void Years(float years) { Days((int)(years * PlantRules.DaysPerYear)); }

        public int Count(System.Func<ResourceNode, bool> match)
        {
            int n = 0;
            for (int x = 0; x < Grid.Width; x++)
                for (int y = 0; y < Grid.Height; y++)
                    foreach (var r in Grid.GetTile(x, y).resources) if (match(r)) n++;
            return n;
        }
    }

    /// <summary>HerdSystem on an ASCII map: game wanders hour by hour.</summary>
    public class HerdEnv
    {
        public readonly WorldGrid Grid;
        public readonly HerdSystem Herds;
        public readonly FakeRandom Random = new FakeRandom(3);

        public HerdEnv(ConfigDatabase config, params string[] rows)
        {
            Grid = GridBuilder.FromAscii(config, rows);
            Herds = new HerdSystem(Grid, Random, config.Plants.herds);
        }

        public ResourceNode Herd(int x, int y, float size = 20f) { return GridBuilder.AddResource(Grid, x, y, ResourceType.WildGame, size); }
        public void Hours(int n) { for (int i = 0; i < n; i++) Herds.OnHour(); }
    }

    /// <summary>ConstructionService, ZoneMap and StockpileRegistry on a grid, without a simulation.</summary>
    public class SiteEnv
    {
        public readonly WorldGrid Grid;
        public readonly GameEventLog Events = new GameEventLog();
        public readonly ConstructionService Construction;
        public readonly ZoneMap Zones;
        public readonly StockpileRegistry Piles;
        public readonly List<string> Raised = new List<string>();

        public SiteEnv(ConfigDatabase config, int size = 30, TileType fill = TileType.Grass)
        {
            Grid = GridBuilder.Filled(config, size, size, fill);
            var catalog = new BuildingCatalog(config);
            Construction = new ConstructionService(Grid, catalog, config.Construction, Events);
            Zones = new ZoneMap(catalog);
            Zones.Attach(Grid);
            Piles = new StockpileRegistry(Grid, catalog, config);
            Construction.BuildingPlaced    += b => Raised.Add("placed " + b.buildingType);
            Construction.BuildingCompleted += b => Raised.Add("completed " + b.buildingType);
            Construction.BuildingRemoved   += b => Raised.Add("removed " + b.buildingType);
        }

        public BuildingData Place(BuildingType type, int x, int y) { return Construction.PlaceBuilding(type, new GridPos(x, y), skipResourceCheck: true); }

        public BuildingData Finished(BuildingType type, int x, int y)
        {
            var b = Place(type, x, y);
            Construction.Complete(b);
            return b;
        }
    }
}
