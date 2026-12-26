using System;
using System.Collections.Generic;

namespace TribeGame.Core.Tests
{
    /// <summary>
    /// Builds a WorldGrid from an ASCII picture. The first row is the TOP of
    /// the map (highest y), so the picture looks like the game view.
    ///
    ///   var grid = GridBuilder.FromAscii(config,
    ///       "..^..",
    ///       ".f^w.",
    ///       ".....");
    ///
    /// Legend:  .  Grass       f  Forest     ~  DeepWater   w  ShallowWater
    ///          ^  Mountain    s  Sand       *  Snow        %  Swamp
    ///          d  Desert      =  Farmland
    ///
    /// Tiles get a mild climate (DefaultClimate ≈ 13°C by day, 7°C at night in
    /// spring), so test sleepers are not woken by cold unless you set it.
    /// </summary>
    public static class GridBuilder
    {
        /// Tile temperature (0-1) given to every built tile. 0.6 → about 13°C.
        public const float DefaultClimate = 0.6f;

        public static readonly Dictionary<char, TileType> Legend = new Dictionary<char, TileType>
        {
            { '.', TileType.Grass },    { 'f', TileType.Forest },   { '~', TileType.DeepWater },
            { 'w', TileType.ShallowWater }, { '^', TileType.Mountain }, { 's', TileType.Sand },
            { '*', TileType.Snow },     { '%', TileType.Swamp },    { 'd', TileType.Desert },
            { '=', TileType.Farmland },
        };

        public static WorldGrid FromAscii(ConfigDatabase config, params string[] rows)
        {
            int height = rows.Length;
            int width  = height > 0 ? rows[0].Length : 0;
            var grid   = new WorldGrid(width, height, config);
            Paint(grid, rows);
            return grid;
        }

        /// Paint rows onto an existing grid, top row = highest y.
        public static void Paint(WorldGrid grid, params string[] rows)
        {
            if (rows.Length != grid.Height)
                throw new ArgumentException("Expected " + grid.Height + " rows, got " + rows.Length + ".");

            for (int r = 0; r < rows.Length; r++)
            {
                if (rows[r].Length != grid.Width)
                    throw new ArgumentException("Row " + r + " has " + rows[r].Length + " characters, expected " + grid.Width + ".");

                int y = grid.Height - 1 - r;
                for (int x = 0; x < grid.Width; x++)
                {
                    TileType type;
                    if (!Legend.TryGetValue(rows[r][x], out type))
                        throw new ArgumentException("Unknown map character '" + rows[r][x] + "' at row " + r + ", column " + x + ".");
                    grid.CreateTile(x, y, type).temperature = DefaultClimate;
                }
            }
        }

        /// Grid of one terrain type.
        public static WorldGrid Filled(ConfigDatabase config, int width, int height, TileType type = TileType.Grass)
        {
            var grid = new WorldGrid(width, height, config);
            grid.FillEmpty(type);
            SetClimate(grid, DefaultClimate);
            return grid;
        }

        /// Set every tile's temperature (0 = coldestC, 1 = hottestC in senses.json).
        public static void SetClimate(WorldGrid grid, float climate)
        {
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                {
                    var t = grid.GetTile(x, y);
                    if (t != null) t.temperature = climate;
                }
        }

        /// Put a resource on a tile. Returns the node for further tweaking.
        public static ResourceNode AddResource(WorldGrid grid, int x, int y, ResourceType type,
                                               float amount = 50f, float regenPerDay = 0f)
        {
            var node = new ResourceNode(type, amount, regenPerDay);
            grid.GetTile(x, y).resources.Add(node);
            return node;
        }
    }
}
