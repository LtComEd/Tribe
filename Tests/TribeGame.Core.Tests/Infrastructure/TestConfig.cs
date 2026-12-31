using System;
using System.IO;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Loads the real game config (Assets/Resources/Config/*.json) for tests.
    ///
    ///   TestConfig.Default            — shared, loaded once. Treat as read-only.
    ///   TestConfig.LoadFresh()        — a private copy you may modify.
    ///   TestConfig.LoadWith(edit)     — fresh copy after editing the raw JSON text.
    /// </summary>
    public static class TestConfig
    {
        private static ConfigDatabase _default;

        public static ConfigDatabase Default
        {
            get
            {
                if (_default == null) _default = LoadFresh();
                return _default;
            }
        }

        public static ConfigDatabase LoadFresh()
        {
            return ConfigDatabase.FromJson(ReadSources(), new TestJsonSerializer());
        }

        /// Load after changing the JSON text, e.g. to test a missing entry.
        public static ConfigDatabase LoadWith(Action<ConfigSources> edit)
        {
            var src = ReadSources();
            edit(src);
            return ConfigDatabase.FromJson(src, new TestJsonSerializer());
        }

        public static ConfigSources ReadSources()
        {
            string dir = FindConfigDirectory();
            return new ConfigSources
            {
                species     = Read(dir, "species"),
                individuals = Read(dir, "individuals"),
                tiles       = Read(dir, "tiles"),
                items       = Read(dir, "items"),
                skills      = Read(dir, "skills"),
                buildings   = Read(dir, "buildings"),
                senses      = Read(dir, "senses"),
                speech      = Read(dir, "speech"),
                dungeon     = Read(dir, "dungeon"),
                classes     = Read(dir, "classes"),
            };
        }

        static string Read(string dir, string name)
        {
            return File.ReadAllText(Path.Combine(dir, name + ".json"));
        }

        /// Prefer the copy next to the test assembly; otherwise walk up to the repo.
        public static string FindConfigDirectory()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;

            string copied = Path.Combine(baseDir, "Config");
            if (File.Exists(Path.Combine(copied, "species.json"))) return copied;

            var dir = new DirectoryInfo(baseDir);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "Resources", "Config");
                if (File.Exists(Path.Combine(candidate, "species.json"))) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException(
                "Could not find the config JSON. Looked in " + copied + " and in Assets/Resources/Config above " + baseDir);
        }
    }
}
