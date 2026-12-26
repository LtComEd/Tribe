namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Builds a small, fully wired SimulationContext for tests.
    /// Default: 20×20 grass, seeded FakeRandom, recording log, calendar at 06:00.
    ///
    ///   var sim = new SimBuilder(config).Map("....", ".f..", "....").Build();
    ///   var bran = sim.Tribe.Spawn(new SheetBuilder(config), new GridPos(1, 1));
    ///   sim.Calendar.AdvanceHour();
    /// </summary>
    public class SimBuilder
    {
        private readonly ConfigDatabase _config;
        private string[]     _rows;
        private int          _width = 20, _height = 20;
        private TileType     _fill  = TileType.Grass;
        private IRandom      _random;
        private ILog         _log;
        private GameCalendar _calendar;
        private float        _climate = GridBuilder.DefaultClimate;

        public SimBuilder(ConfigDatabase config) { _config = config; }

        public SimBuilder Size(int width, int height, TileType fill = TileType.Grass)
        {
            _rows = null; _width = width; _height = height; _fill = fill;
            return this;
        }

        /// ASCII map, see GridBuilder for the legend. Top row = highest y.
        public SimBuilder Map(params string[] rows)
        {
            _rows = rows; _height = rows.Length; _width = rows.Length > 0 ? rows[0].Length : 0;
            return this;
        }

        public SimBuilder Random(IRandom random)          { _random = random; return this; }
        public SimBuilder Log(ILog log)                   { _log = log; return this; }
        public SimBuilder Calendar(GameCalendar calendar) { _calendar = calendar; return this; }

        /// Tile temperature for the whole map (0 = coldestC, 1 = hottestC).
        public SimBuilder Climate(float climate) { _climate = climate; return this; }

        /// Start the calendar at a given hour of day 1.
        public SimBuilder AtHour(int hour) { _calendar = new GameCalendar(hour); return this; }

        public SimulationContext Build()
        {
            var ctx = new SimulationContext(_config, _width, _height,
                                            _random ?? new FakeRandom(),
                                            _log ?? new RecordingLog(),
                                            _calendar ?? new GameCalendar());
            if (_rows != null) GridBuilder.Paint(ctx.Grid, _rows);
            else               ctx.Grid.FillEmpty(_fill);
            GridBuilder.SetClimate(ctx.Grid, _climate);
            return ctx;
        }
    }
}
