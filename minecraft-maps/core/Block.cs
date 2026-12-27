using System;
using System.Collections.Generic;

namespace HungerGames.MinecraftMaps
{
    public enum Form : byte
    {
        /// <summary>Nothing to see and nothing to touch: air, and doors, which stand open.</summary>
        None,
        /// <summary>A whole cube that hides what is behind it.</summary>
        Cube,
        /// <summary>Stops players, but can't be seen.</summary>
        Barrier,
        Leaves, Glass, Water,
        /// <summary>Two sheets that cross.</summary>
        Plant,
        Slab, Stairs, Fence, Pane, Wall, Ladder, Chest, Trapdoor,
        /// <summary>One or more boxes, the same everywhere.</summary>
        Boxes,
    }

    /// <summary>What one side of a block shows. The mod draws the pattern if a player's texture pack lacks the texture.</summary>
    public struct Side : IEquatable<Side>
    {
        /// <summary>0xRRGGBB.</summary>
        public int Colour;
        public byte Pattern;
        /// <summary>"name|older name", as textures/block has it; or empty.</summary>
        public string Texture;
        /// <summary>Laid over the texture; then only this gets the tint.</summary>
        public string Over;
        public int Tint;
        /// <summary>1 grass, 2 leaves: the tint comes from the pack.</summary>
        public byte Map;
        public byte Flags;

        public const byte Holes = 1, Turn = 2, Filled = 8;

        public bool Equals(Side s) => Colour == s.Colour && Pattern == s.Pattern && Texture == s.Texture && Over == s.Over && Tint == s.Tint && Map == s.Map && Flags == s.Flags;
        public override bool Equals(object o) => o is Side s && Equals(s);
        public override int GetHashCode() => (Texture ?? "").GetHashCode() * 31 + Colour * 7 + Tint + Flags * 1024 + Pattern;
    }

    /// <summary>One state of one block. Directions: 0 east, 1 west, 2 south, 3 north.</summary>
    public sealed class Block
    {
        public string Key;
        public Form Form;
        /// <summary>East, west, up, down, south, north.</summary>
        public Side[] Sides = new Side[6];
        /// <summary>Players can stand on it. For everything that isn't a cube.</summary>
        public bool Solid;
        /// <summary>Ground, not something built: gets slopes to run up.</summary>
        public bool Natural;
        /// <summary>Players walk through it.</summary>
        public bool Passable;
        /// <summary>Stairs: up this way. Ladder, chest: where the front points. Open trapdoor: the wall it hangs on.</summary>
        public int Direction;
        /// <summary>Upside-down stairs, upper slabs, trapdoors near the ceiling.</summary>
        public bool Upper;
        public bool Open;
        /// <summary>{x0, y0, z0, x1, y1, z1} in 1/16 m.</summary>
        public int[][] Boxes = new int[0][];
        /// <summary>Fences and walls join it.</summary>
        public bool Joins;
        /// <summary>From a mod or from a version of Minecraft newer than this program; shown as a grey cube.</summary>
        public bool Unknown;
        /// <summary>Somebody put it there: not from Minecraft's own hills and forests.</summary>
        public bool Built;

        public bool Full => Form == Form.Cube;
        /// <summary>Everything drawn box by box.</summary>
        public bool Partial => Form >= Form.Slab;
        /// <summary>A whole block that stops players.</summary>
        public bool Closed => Form == Form.Cube || Form == Form.Glass || Form == Form.Barrier;

        public static readonly int[] StepX = { 1, -1, 0, 0 }, StepZ = { 0, 0, 1, -1 };
    }

    /// <summary>What the mod's own drawings are called in map files.</summary>
    internal static class Pattern
    {
        public const byte Plain = 0, Planks = 1, Bricks = 2, Log = 3, Leaf = 4, Metal = 5, Smooth = 6, Roof = 7, Cloth = 8, Glass = 9, Water = 10, Shelf = 11, Hay = 12, Cobble = 13;

        public static byte Of(string name)
        {
            bool Has(params string[] parts) => Array.Exists(parts, name.Contains);
            if (Has("leaves", "vine", "azalea")) return Leaf;
            if (name.EndsWith("_top", StringComparison.Ordinal) && Has("log", "stem")) return Smooth;
            if (Has("_log", "log_", "_stem", "bamboo_block")) return Log;
            if (Has("bookshelf")) return Shelf;
            if (Has("planks", "crafting_table", "ladder", "trapdoor", "barrel")) return name.Contains("iron") ? Metal : Planks;
            if (Has("cobble")) return Cobble;
            if (Has("brick", "tiles")) return Bricks;
            if (Has("wool")) return Cloth;
            if (Has("glass")) return Glass;
            if (Has("hay_")) return Hay;
            if (Has("iron_block", "iron_bars", "anvil", "cauldron", "hopper", "copper", "netherite")) return Metal;
            if (Has("quartz", "smooth", "polished", "sandstone", "ice", "snow", "concrete", "prismarine", "purpur", "calcite")) return Smooth;
            return Plain;
        }
    }
}
