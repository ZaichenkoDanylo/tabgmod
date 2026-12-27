using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>A box of blocks cut out of a world. Its own coordinates begin at zero; add X0, Y0 and Z0 for the world's.</summary>
    public sealed class Grid
    {
        public int X0, Y0, Z0, SizeX, Height, SizeZ;
        /// <summary>Which of <see cref="Kinds"/>; index with <see cref="At"/>.</summary>
        public ushort[] Cells;
        /// <summary>Sorted by name, so that the same world always becomes the same file.</summary>
        public Block[] Kinds;

        public int At(int x, int y, int z) => (x * SizeZ + z) * Height + y;
        public Block Block(int x, int y, int z) => Kinds[Cells[(x * SizeZ + z) * Height + y]];
        public int Columns => SizeX * SizeZ;

        /// <summary>Reads the blocks from (x0, z0) up to, not including, (x1, z1); all of these are multiples of 16.</summary>
        public static Grid Load(World world, int x0, int x1, int z0, int z1)
        {
            var chunks = new List<(int X, int Z, List<Section> Sections)>();
            world.Read(x0 >> 4, x1 >> 4, z0 >> 4, z1 >> 4, (x, z, s) =>
            {
                lock (chunks)
                    chunks.Add((x, z, s));
            });
            if (chunks.Count == 0)
                throw new UserException("У цій частині світу нічого немає. Вибери інший центр.");
            int low = chunks.Min(c => c.Sections.Min(s => s.Y)), high = chunks.Max(c => c.Sections.Max(s => s.Y));
            // Some air on top, so that light gets in everywhere.
            var g = new Grid { X0 = x0, Z0 = z0, Y0 = low * 16, SizeX = x1 - x0, SizeZ = z1 - z0, Height = (high - low + 1) * 16 + 8 };
            g.Cells = new ushort[(long)g.Columns * g.Height];
            Parallel.ForEach(chunks, c =>
            {
                foreach (Section s in c.Sections)
                    for (int i = 0; i < 4096; i++)
                        g.Cells[g.At((c.X << 4) - x0 + (i & 15), (s.Y - low << 4) + (i >> 8), (c.Z << 4) - z0 + (i >> 4 & 15))] = s.Blocks[i];
            });
            g.Finish(world.Palette);
            return g;
        }

        private void Finish(Palette palette)
        {
            Complete(palette);
            List<string> keys = palette.Keys;
            var used = new bool[keys.Count];
            int top = 0;
            for (int c = 0; c < Columns; c++)
                for (int y = 0; y < Height; y++)
                    if (Cells[c * Height + y] is ushort k && k != 0)
                    {
                        used[k] = true;
                        if (y > top) top = y;
                    }
            used[0] = false;
            int[] order = Enumerable.Range(1, keys.Count - 1).Where(i => used[i]).OrderBy(i => keys[i], StringComparer.Ordinal).ToArray();
            var number = new ushort[keys.Count];
            Kinds = new Block[order.Length + 1];
            Kinds[0] = Catalogue.Of("air");
            for (int i = 0; i < order.Length; i++)
            {
                number[order[i]] = (ushort)(i + 1);
                Kinds[i + 1] = Catalogue.Of(keys[order[i]]);
            }
            int height = Math.Min(Height, top + 5);
            var cells = height == Height ? Cells : new ushort[(long)Columns * height];
            for (int c = 0; c < Columns; c++)
                for (int y = 0; y < height; y++)
                    cells[c * height + y] = number[Cells[c * Height + y]];
            Cells = cells;
            Height = height;
        }

        /// <summary>Old worlds don't say what newer ones do: which flower the upper half belongs to, and where grass is under snow.</summary>
        private void Complete(Palette palette)
        {
            List<string> keys = palette.Keys;
            var tall = new Dictionary<ushort, int>();
            var snowy = new Dictionary<ushort, ushort>();
            var snow = new HashSet<ushort>();
            for (int i = 1; i < keys.Count; i++)
            {
                string key = keys[i];
                if (key.StartsWith("#175:", StringComparison.Ordinal))
                    tall[(ushort)i] = int.Parse(key.Substring(5));
                else if (key.StartsWith("#2:", StringComparison.Ordinal))
                    snowy[(ushort)i] = palette.Number("grass_block[snowy=true]");
                else if (key.StartsWith("#110:", StringComparison.Ordinal))
                    snowy[(ushort)i] = palette.Number("mycelium[snowy=true]");
                else if (key == "#3:2")
                    snowy[(ushort)i] = palette.Number("podzol[snowy=true]");
                else if (key.StartsWith("#78:", StringComparison.Ordinal) || key.StartsWith("#80:", StringComparison.Ordinal))
                    snow.Add((ushort)i);
            }
            if (tall.Count == 0 && snowy.Count == 0)
                return;
            var upper = Enumerable.Range(0, 8).Select(d => palette.Number("#175:" + (d | 8))).ToArray();
            Parallel.For(0, Columns, c =>
            {
                for (int y = Height - 2; y >= 0; y--)
                {
                    int i = c * Height + y;
                    ushort k = Cells[i];
                    if (k == 0)
                        continue;
                    if (snowy.TryGetValue(k, out ushort white) && snow.Contains(Cells[i + 1]))
                        Cells[i] = white;
                    else if (tall.TryGetValue(k, out int d) && d >= 8 && y > 0 && tall.TryGetValue(Cells[i - 1], out int below) && below < 8)
                        Cells[i] = upper[below];
                }
            });
        }
    }

    /// <summary>The same row of numbers on every computer, unlike System.Random, which only promises it within one version.</summary>
    internal sealed class Dice
    {
        private ulong _state;

        public Dice(ulong seed) => _state = seed * 0x9E3779B97F4A7C15UL + 1;

        public int Next(int below)
        {
            _state ^= _state << 13;
            _state ^= _state >> 7;
            _state ^= _state << 17;
            return (int)((_state >> 33) % (ulong)below);
        }

        public int[] Order(int count)
        {
            var order = new int[count];
            for (int i = 0; i < count; i++)
            {
                int j = Next(i + 1);
                order[i] = order[j];
                order[j] = i;
            }
            return order;
        }
    }
}
