namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Fluent CharacterSheet builder with neutral defaults: adult (25), all
    /// stats 10 (modifier 0), starting needs from config, alive, no job.
    ///
    ///   var sheet = new SheetBuilder(config).Age(70).Stats(con: 16).Hunger(10).Build();
    /// </summary>
    public class SheetBuilder
    {
        private static int _nextId = 1000;
        private readonly CharacterSheet _s;

        public SheetBuilder(ConfigDatabase config)
        {
            _s = new CharacterSheet(config)
            {
                id        = _nextId++,
                firstName = "Test",
                lastName  = "Person",
                gender    = Gender.Male,
                age       = 25f,
                Strength = 10, Dexterity = 10, Constitution = 10, Intelligence = 10,
                Wisdom   = 10, Charisma  = 10, Comeliness   = 10,
            };
            _s.CurrentHP = _s.MaxHP;
        }

        public SheetBuilder Id(int id)                 { _s.id = id; return this; }
        public SheetBuilder Named(string first, string last = "Person") { _s.firstName = first; _s.lastName = last; return this; }
        public SheetBuilder Female()                   { _s.gender = Gender.Female; return this; }
        public SheetBuilder Male()                     { _s.gender = Gender.Male; return this; }
        public SheetBuilder Age(float years)           { _s.age = years; _s.CurrentHP = _s.MaxHP; return this; }
        public SheetBuilder Species(string speciesId)  { _s.speciesId = speciesId; return this; }

        /// Set any subset of stats; the rest stay as they are.
        public SheetBuilder Stats(int str = -1, int dex = -1, int con = -1, int intel = -1,
                                  int wis = -1, int cha = -1, int com = -1)
        {
            if (str   >= 0) _s.Strength     = str;
            if (dex   >= 0) _s.Dexterity    = dex;
            if (con   >= 0) _s.Constitution = con;
            if (intel >= 0) _s.Intelligence = intel;
            if (wis   >= 0) _s.Wisdom       = wis;
            if (cha   >= 0) _s.Charisma     = cha;
            if (com   >= 0) _s.Comeliness   = com;
            _s.CurrentHP = _s.MaxHP;
            return this;
        }

        public SheetBuilder Hunger(float v)   { _s.Hunger  = v; return this; }
        public SheetBuilder Rest(float v)     { _s.Rest    = v; return this; }
        public SheetBuilder Social(float v)   { _s.Social  = v; return this; }
        public SheetBuilder Stamina(float v)  { _s.Stamina = v; return this; }
        public SheetBuilder HP(int v)         { _s.CurrentHP = v; return this; }

        public SheetBuilder Skill(SkillType skill, float value) { _s.Skills[skill] = value; return this; }
        public SheetBuilder Job(JobType job)                    { _s.currentJob = job; return this; }
        public SheetBuilder Pregnant(float progress = 0f, int fatherId = -1)
        {
            _s.isPregnant = true; _s.pregnancyProgress = progress; _s.pregnancyFatherId = fatherId;
            return this;
        }
        public SheetBuilder Dead() { _s.isAlive = false; return this; }

        public CharacterSheet Build() { return _s; }

        public static implicit operator CharacterSheet(SheetBuilder b) { return b.Build(); }
    }
}
