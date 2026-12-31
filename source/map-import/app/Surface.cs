using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MapImport
{
    /// <summary>What a wall looks like: a texture with a tint, or a colour with one of the mod's drawn patterns.</summary>
    public struct Surface
    {
        public byte R, G, B, Pattern;
        /// <summary>The picture's file, or null.</summary>
        public string Texture;
        /// <summary>The texture has holes: leaves, fences.</summary>
        public bool Holes;
        /// <summary>The colour from afar, to find the most alike.</summary>
        public int FarR, FarG, FarB;
        public const byte Plain = 0, Planks = 1, Bricks = 2, Log = 3, Leaf = 4, Metal = 5, Smooth = 6, Cloth = 8, Glass = 9;

        private static readonly (string word, byte pattern)[] Words =
        {
            ("glass", Glass), ("window", Glass), ("brick", Bricks), ("trunk", Log), ("bark", Log), ("wood", Planks), ("plank", Planks),
            ("crate", Planks), ("foliage", Leaf), ("leaves", Leaf), ("palm", Leaf), ("hedge", Leaf), ("metal", Metal), ("steel", Metal),
            ("pipe", Metal), ("container", Metal), ("plaster", Smooth), ("concrete", Smooth), ("tile", Smooth), ("paint", Smooth),
            ("cloth", Cloth), ("carpet", Cloth), ("fabric", Cloth),
        };

        /// <summary>Null for what shouldn't be drawn: decals, and pictures that are mostly holes.</summary>
        public static Surface? Of(GlbMaterial material, double[] average)
        {
            string name = material.Name.ToLowerInvariant();
            byte pattern = Words.Where(w => name.Contains(w.word)).Select(w => w.pattern).DefaultIfEmpty(Plain).First();
            double opacity = average == null ? 1 : average[3] / 255;
            if (material.Alpha == "BLEND" && pattern != Glass || material.Alpha == "MASK" && opacity < 0.02)
                return null;
            if (pattern == Glass && material.Alpha == "OPAQUE")
                pattern = Smooth;
            double Channel(int i) => (average == null ? 150 : average[i]) * Math.Pow(Math.Max(0, Math.Min(1, material.Factor[i])), 1 / 2.2);
            // Steps of 8 let similar materials share one.
            byte Step(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v / 8) * 8));
            var surface = new Surface { R = Step(Channel(0)), G = Step(Channel(1)), B = Step(Channel(2)), Pattern = pattern };
            surface.FarR = surface.R; surface.FarG = surface.G; surface.FarB = surface.B;
            if (average != null && material.Alpha != "BLEND")
            {
                surface.Texture = material.Texture;
                surface.Holes = material.Alpha == "MASK";
                byte Tint(int i) => Step(255 * Math.Pow(Math.Max(0, Math.Min(1, material.Factor[i])), 1 / 2.2));
                surface.R = Tint(0); surface.G = Tint(1); surface.B = Tint(2);
            }
            return surface;
        }

        /// <summary>
        /// Joins the most alike surfaces until few enough are left: each one costs the game a draw call
        /// in every part of the map. Returns the surfaces kept and which of them stands for each given one.
        /// </summary>
        public static List<Surface> Reduce(List<Surface> all, double[] area, int limit, out int[] kept)
        {
            var alive = new List<int>();
            kept = new int[all.Count];
            foreach (var group in Enumerable.Range(0, all.Count).GroupBy(i => all[i]))
            {
                int first = group.First();
                area[first] = group.Sum(i => area[i]);
                foreach (int i in group)
                    kept[i] = first;
                alive.Add(first);
            }
            while (alive.Count > limit)
            {
                // The smallest one goes to its nearest neighbour.
                int gone = alive.OrderBy(i => area[i]).ThenBy(i => i).First();
                alive.Remove(gone);
                int into = alive.OrderBy(i => Distance(all[i], all[gone])).ThenBy(i => i).First();
                area[into] += area[gone];
                for (int i = 0; i < kept.Length; i++)
                    if (kept[i] == gone)
                        kept[i] = into;
            }
            for (int i = 0; i < kept.Length; i++)
                kept[i] = alive.IndexOf(kept[i]);
            return alive.Select(i => all[i]).ToList();
        }

        private static int Distance(Surface a, Surface b)
        {
            int r = a.FarR - b.FarR, g = a.FarG - b.FarG, l = a.FarB - b.FarB;
            // Glass never turns into a wall, nor a wall into glass.
            return r * r + g * g + l * l + (a.Pattern == b.Pattern ? 0 : 400) + (a.Texture == b.Texture ? 0 : 400)
                + ((a.Pattern == Glass) != (b.Pattern == Glass) || a.Holes != b.Holes ? 1 << 24 : 0);
        }
    }
}
