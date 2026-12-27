using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Looks over a world: what it is like from above, and where the game on it takes place.</summary>
    public sealed class Finder
    {
        /// <summary>A bigger world is only looked at this far around the spawn point.</summary>
        private const int MostChunks = 128;
        public const int SmallestRadius = 40, BiggestRadius = 250;

        private struct Pillar
        {
            public int X, Y, Z;
            /// <summary>Of stone or earth, so it may just be a bump in the ground.</summary>
            public bool Natural;
        }

        /// <summary>World coordinates of the view's first pixel; one pixel is one block.</summary>
        public int X0 { get; private set; }
        public int Z0 { get; private set; }
        public int Width { get; private set; }
        public int Depth { get; private set; }
        /// <summary>0xRRGGBB from above, north at the top, row by row; -1 where there is nothing.</summary>
        public int[] View { get; private set; }
        private short[] _tops;
        /// <summary>For every chunk, how many blocks somebody built.</summary>
        private int[] _built;
        private int _chunksX, _chunksZ;
        /// <summary>Blocks that this program doesn't know, with how often they come up.</summary>
        public List<string> Unknown { get; private set; }
        /// <summary>The plan found; the player may change it.</summary>
        public Plan Plan { get; private set; }
        public bool FoundPedestals { get; private set; }

        private readonly World _world;
        // What was found at first, for when the player changes the middle and then puts it back.
        private readonly List<Place> _ring;
        private readonly double _ringX, _ringZ;
        private readonly int _ringFloor;

        public Finder(World world, Action<string> log)
        {
            _world = world;
            log("Оглядаю світ «" + world.Name + "»…");
            Frame();
            List<IGrouping<(int, int), Pillar>> pillars = Survey();
            log("Шукаю п'єдестали…");
            Plan = new Plan { Title = world.Name, Id = IdOf(world.Name) };
            List<Place> ring = FindRing(pillars, out double cx, out double cz);
            FoundPedestals = ring != null;
            if (ring != null)
            {
                Plan.CentreX = cx;
                Plan.CentreZ = cz;
                Plan.Pedestals = ring;
                Plan.Floor = ring[0].Y;
            }
            else
                ChooseMiddle();
            log("Шукаю межі карти…");
            Measure(ring == null);
            _ring = ring;
            _ringX = Plan.CentreX;
            _ringZ = Plan.CentreZ;
            _ringFloor = Plan.Floor;
        }

        /// <summary>Letters and digits only, since it becomes a file name that the mod accepts.</summary>
        public static string IdOf(string title)
        {
            const string cyrillic = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюяыэёъ";
            string[] latin = "a b v h g d e ie zh z y i i i k l m n o p r s t u f kh ts ch sh shch . iu ia y e io .".Split(' ');
            title = string.Concat(title.Select(c => cyrillic.IndexOf(char.ToLowerInvariant(c)) is int i && i >= 0 ? latin[i].Replace(".", "") : c.ToString()));
            var id = new System.Text.StringBuilder();
            bool start = true;
            foreach (char c in title)
            {
                bool good = c < 128 && char.IsLetterOrDigit(c);
                if (good)
                    id.Append(start ? char.ToUpperInvariant(c) : c);
                start = !good && c != '\'';
            }
            return id.Length == 0 ? "MinecraftMap" : id.ToString(0, Math.Min(id.Length, 40));
        }

        // ------------------------------------------------------------------ the whole world

        private void Frame()
        {
            if (_world.Regions.Count == 0)
                throw new UserException("Світ порожній.");
            int x0 = _world.Regions.Min(r => r.X) * 32, x1 = _world.Regions.Max(r => r.X) * 32 + 32, z0 = _world.Regions.Min(r => r.Z) * 32, z1 = _world.Regions.Max(r => r.Z) * 32 + 32;
            (int X, int Y, int Z) spawn = _world.Spawn ?? (0, 64, 0);
            void Cut(ref int from, ref int to, int around)
            {
                if ((long)to - from <= MostChunks)
                    return;
                around = Math.Max(from + MostChunks / 2, Math.Min(to - MostChunks / 2, around >> 4));
                from = around - MostChunks / 2;
                to = from + MostChunks;
            }
            Cut(ref x0, ref x1, spawn.X);
            Cut(ref z0, ref z1, spawn.Z);
            X0 = x0 << 4;
            Z0 = z0 << 4;
            _chunksX = x1 - x0;
            _chunksZ = z1 - z0;
            Width = _chunksX * 16;
            Depth = _chunksZ * 16;
        }

        /// <summary>Kinds by their numbers, which grow while the world is read.</summary>
        private sealed class Kinds
        {
            private readonly Palette _palette;
            private volatile Block[] _kinds = new Block[0];
            private readonly Dictionary<string, int> _materials = new Dictionary<string, int>();
            private volatile int[] _material = new int[0];

            public Kinds(Palette palette) => _palette = palette;

            public Block this[int k]
            {
                get
                {
                    if (k >= _kinds.Length)
                        lock (_materials)
                            Grow();
                    return _kinds[k];
                }
            }

            /// <summary>The same number for blocks that differ only in their colour or direction.</summary>
            public int Material(int k) => _material[k];
            public string Name(int material) => _materials.First(m => m.Value == material).Key;

            private void Grow()
            {
                List<string> keys = _palette.Keys;
                if (keys.Count == _kinds.Length)
                    return;
                Block[] kinds = _kinds.Concat(keys.Skip(_kinds.Length).Select(Catalogue.Of)).ToArray();
                _material = kinds.Select(b =>
                {
                    string name = b.Sides[2].Texture ?? "";
                    foreach (string dye in new[] { "light_blue_", "light_gray_", "white_", "orange_", "magenta_", "yellow_", "lime_", "pink_", "gray_", "cyan_", "purple_", "blue_", "brown_", "green_", "red_", "black_" })
                        if (name.StartsWith(dye, StringComparison.Ordinal))
                        {
                            name = name.Substring(dye.Length);
                            break;
                        }
                    name = b.Form + " " + name.Split('|')[0];
                    if (!_materials.TryGetValue(name, out int n))
                        _materials[name] = n = _materials.Count;
                    return n;
                }).ToArray();
                _kinds = kinds;
            }
        }

        private List<IGrouping<(int, int), Pillar>> Survey()
        {
            View = new int[Width * Depth];
            _tops = new short[Width * Depth];
            for (int i = 0; i < View.Length; i++)
            {
                View[i] = -1;
                _tops[i] = short.MinValue;
            }
            _built = new int[_chunksX * _chunksZ];
            var kinds = new Kinds(_world.Palette);
            var pillars = new List<KeyValuePair<(int, int), Pillar>>();
            var unknown = new Dictionary<string, int>();
            int cx0 = X0 >> 4, cz0 = Z0 >> 4;
            _world.Read(cx0, cx0 + _chunksX, cz0, cz0 + _chunksZ, (cx, cz, sections) =>
            {
                int low = sections.Min(s => s.Y) * 16, height = (sections.Max(s => s.Y) + 1) * 16 - low + 3, built = 0;
                var cells = new ushort[256 * height];
                foreach (Section s in sections)
                    for (int i = 0; i < 4096; i++)
                        cells[(i & 255) * height + s.Y * 16 - low + (i >> 8)] = s.Blocks[i];
                var found = new List<KeyValuePair<(int, int), Pillar>>();
                var strange = new Dictionary<string, int>();
                for (int c = 0; c < 256; c++)
                {
                    int x = c & 15, z = c >> 4, at = ((cz - cz0) * 16 + z) * Width + (cx - cx0) * 16 + x;
                    bool top = false;
                    for (int y = height - 3; y >= 0; y--)
                    {
                        ushort k = cells[c * height + y];
                        if (k == 0)
                            continue;
                        Block b = kinds[k];
                        if (b.Built)
                            built++;
                        if (b.Unknown)
                        {
                            strange.TryGetValue(b.Key, out int n);
                            strange[b.Key] = n + 1;
                        }
                        if (!top && b.Form != Form.None && b.Form != Form.Barrier && b.Form != Form.Glass && b.Form != Form.Plant)
                        {
                            top = true;
                            View[at] = b.Sides[2].Colour;
                            _tops[at] = (short)(y + low);
                        }
                        // A pedestal: one block of its kind, with room for a player on it.
                        if (!(b.Closed || b.Partial && b.Solid) || !kinds[cells[c * height + y + 1]].Passable || !kinds[cells[c * height + y + 2]].Passable)
                            continue;
                        // Out of the chunk nobody looks, so there it passes.
                        bool Same(int dx, int dz, bool outside)
                        {
                            int u = x + dx, v = z + dz;
                            if (u < 0 || v < 0 || u > 15 || v > 15)
                                return outside;
                            ushort n = cells[(v * 16 + u) * height + y];
                            return n != 0 && kinds[n] != null && kinds.Material(n) == kinds.Material(k);
                        }
                        bool Rim(int d, bool same) => Same(d, 0, same) == same && Same(-d, 0, same) == same && Same(0, d, same) == same && Same(0, -d, same) == same;
                        // Or the middle of nine alike.
                        bool alone = Rim(1, false) || Rim(1, true) && Rim(2, false) && Same(1, 1, true) && Same(-1, -1, true) && Same(1, -1, true) && Same(-1, 1, true);
                        if (alone)
                            found.Add(new KeyValuePair<(int, int), Pillar>((kinds.Material(k), y + low + 1), new Pillar { X = cx * 16 + x, Y = y + low + 1, Z = cz * 16 + z, Natural = b.Natural }));
                    }
                }
                _built[(cz - cz0) * _chunksX + cx - cx0] = built;
                lock (pillars)
                {
                    pillars.AddRange(found);
                    foreach (KeyValuePair<string, int> s in strange)
                    {
                        unknown.TryGetValue(s.Key, out int n);
                        unknown[s.Key] = n + s.Value;
                    }
                }
            });
            if (_tops.All(t => t == short.MinValue))
                throw new UserException(_world.BadChunks > 0 ? "Не вдалося прочитати жодної частини світу: файли пошкоджені або записані в невідомому форматі." : "У світі немає жодного блока.");
            Shade();
            Unknown = unknown.OrderByDescending(u => u.Value).ThenBy(u => u.Key, StringComparer.Ordinal).Select(u => u.Key + " × " + u.Value).ToList();
            return pillars.GroupBy(p => p.Key, p => p.Value).ToList();
        }

        /// <summary>Light from the north-west, so that heights can be told apart.</summary>
        private void Shade()
        {
            var shaded = (int[])View.Clone();
            for (int z = 1; z < Depth; z++)
                for (int x = 1; x < Width; x++)
                {
                    int i = z * Width + x;
                    if (View[i] < 0 || _tops[i - 1] == short.MinValue || _tops[i - Width] == short.MinValue)
                        continue;
                    int light = 100 + Math.Max(-35, Math.Min(25, (_tops[i] * 2 - _tops[i - 1] - _tops[i - Width]) * 9));
                    int L(int shift) => Math.Min(255, (View[i] >> shift & 255) * light / 100) << shift;
                    shaded[i] = L(16) | L(8) | L(0);
                }
            View = shaded;
        }

        // ------------------------------------------------------------------ pedestals

        /// <summary>
        /// Pedestals are alike and stand in a ring, all at one height. Opposite ones share a midpoint, so the
        /// middle of the ring is where the midpoints of many pairs fall together.
        /// </summary>
        private static List<Place> FindRing(List<IGrouping<(int, int), Pillar>> groups, out double cx, out double cz)
        {
            var results = new List<(double Score, double X, double Z, List<Place> Ring)>();
            Parallel.ForEach(groups.Where(g => g.Count() >= 8 && g.Count() <= 1500), group =>
            {
                Pillar[] all = group.OrderBy(p => p.X).ThenBy(p => p.Z).ToArray();
                var votes = new Dictionary<(int, int), int>();
                for (int i = 0; i < all.Length; i++)
                    for (int j = i + 1; j < all.Length && all[j].X - all[i].X <= 130; j++)
                    {
                        int dx = all[j].X - all[i].X, dz = all[j].Z - all[i].Z, d = dx * dx + dz * dz;
                        if (d < 100 || d > 130 * 130)
                            continue;
                        var middle = (all[i].X + all[j].X, all[i].Z + all[j].Z);
                        votes.TryGetValue(middle, out int n);
                        votes[middle] = n + 1;
                    }
                foreach (KeyValuePair<(int, int), int> vote in votes.Where(v => v.Value >= 4).OrderByDescending(v => v.Value).ThenBy(v => v.Key).Take(40))
                {
                    double x = vote.Key.Item1 / 2.0, z = vote.Key.Item2 / 2.0;
                    List<Place> ring = Ring(all, x, z, out double score);
                    if (ring != null)
                        lock (results)
                            results.Add((score, x, z, ring));
                }
            });
            cx = cz = 0;
            if (results.Count == 0)
                return null;
            var best = results.OrderByDescending(r => r.Score).ThenBy(r => r.X).ThenBy(r => r.Z).ThenBy(r => r.Ring[0].Y).First();
            // Block numbers name a block's corner; the middle of the block is half a metre on.
            cx = Math.Floor(best.X + .5) + .5;
            cz = Math.Floor(best.Z + .5) + .5;
            return best.Ring;
        }

        private static List<Place> Ring(Pillar[] all, double x, double z, out double score)
        {
            score = 0;
            var near = all.Select(p => (P: p, D: Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)), A: Math.Atan2(p.X - x, p.Z - z))).Where(p => p.D >= 5 && p.D <= 65).OrderBy(p => p.D).ToArray();
            List<Place> best = null;
            for (int from = 0, to = 0; from < near.Length; from++)
            {
                while (to < near.Length && near[to].D - near[from].D <= 1.6)
                    to++;
                int count = to - from;
                if (count < 8 || count > 64)
                    continue;
                double[] angles = near.Skip(from).Take(count).Select(p => p.A).OrderBy(a => a).ToArray();
                double even = 0, widest = 0, step = 2 * Math.PI / count;
                for (int i = 0; i < count; i++)
                {
                    double gap = i + 1 < count ? angles[i + 1] - angles[i] : angles[0] + 2 * Math.PI - angles[i];
                    widest = Math.Max(widest, gap);
                    even += Math.Abs(gap - step);
                }
                even = 1 - even / (2 * Math.PI);
                // A few may be missing, but not half of the ring, and they are spaced evenly.
                if (even < (all[0].Natural ? .85 : .6) || widest > step * 2.6)
                    continue;
                double s = Math.Min(count, 24) * even * even * (all[0].Natural ? .6 : 1);
                if (s <= score)
                    continue;
                score = s;
                best = near.Skip(from).Take(count).OrderBy(p => p.A).Select(p => new Place(p.P.X, p.P.Y, p.P.Z)).ToList();
            }
            return best;
        }

        // ------------------------------------------------------------------ middle and border

        /// <summary>No pedestals: the spawn point, if something is built around it, or else where the most is built.</summary>
        private void ChooseMiddle()
        {
            int Around(int cx, int cz)
            {
                int n = 0;
                for (int z = Math.Max(0, cz - 4); z <= Math.Min(_chunksZ - 1, cz + 4); z++)
                    for (int x = Math.Max(0, cx - 4); x <= Math.Min(_chunksX - 1, cx + 4); x++)
                        n += _built[z * _chunksX + x];
                return n;
            }
            int best = 0, bx = _chunksX / 2, bz = _chunksZ / 2;
            for (int z = 0; z < _chunksZ; z++)
                for (int x = 0; x < _chunksX; x++)
                    if (Around(x, z) is int n && n > best)
                    {
                        best = n;
                        bx = x;
                        bz = z;
                    }
            if (best == 0)
            {
                // Nothing is built: the piece of land nearest to the spawn point.
                (int X, int Y, int Z) from = _world.Spawn ?? (X0 + Width / 2, 0, Z0 + Depth / 2);
                int nearest = Enumerable.Range(0, _chunksX * _chunksZ).Where(c => _tops[(c / _chunksX * 16 + 8) * Width + c % _chunksX * 16 + 8] != short.MinValue).DefaultIfEmpty(bz * _chunksX + bx)
                    .OrderBy(c => Math.Pow(X0 + c % _chunksX * 16 + 8 - from.X, 2) + Math.Pow(Z0 + c / _chunksX * 16 + 8 - from.Z, 2)).First();
                bx = nearest % _chunksX;
                bz = nearest / _chunksX;
            }
            Plan.CentreX = X0 + bx * 16 + 8.5;
            Plan.CentreZ = Z0 + bz * 16 + 8.5;
            if (_world.Spawn is (int X, int Y, int Z) s && InView(s.X, s.Z, out int top) && top != short.MinValue && Around((s.X - X0) >> 4, (s.Z - Z0) >> 4) >= best / 3)
            {
                Plan.CentreX = s.X + .5;
                Plan.CentreZ = s.Z + .5;
            }
            FindFloor();
        }

        /// <summary>The player chose another middle.</summary>
        public void Moved()
        {
            List<Place> ring = _ring;
            bool same = ring != null && Math.Abs(Plan.CentreX - _ringX) < 3 && Math.Abs(Plan.CentreZ - _ringZ) < 3;
            Plan.Pedestals = same ? ring : new List<Place>();
            if (same)
            {
                Plan.CentreX = _ringX;
                Plan.CentreZ = _ringZ;
                Plan.Floor = _ringFloor;
            }
            else
                FindFloor();
        }

        private bool InView(int x, int z, out int top)
        {
            top = short.MinValue;
            if (x < X0 || z < Z0 || x >= X0 + Width || z >= Z0 + Depth)
                return false;
            top = _tops[(z - Z0) * Width + x - X0];
            return true;
        }

        /// <summary>The height at which the ground round the middle mostly lies.</summary>
        public void FindFloor()
        {
            var heights = new List<int>();
            for (int dx = -12; dx <= 12; dx++)
                for (int dz = -12; dz <= 12; dz++)
                    if (InView((int)Math.Floor(Plan.CentreX) + dx, (int)Math.Floor(Plan.CentreZ) + dz, out int top) && top != short.MinValue)
                        heights.Add(top + 1);
            if (heights.Count == 0)
                throw new UserException("Тут порожньо. Вибери центр на самій карті.");
            heights.Sort();
            Plan.Floor = heights[heights.Count / 2];
        }

        private void Measure(bool chooseStyle)
        {
            Plan.Scattered = chooseStyle;
            Plan.Radius = BiggestRadius;
            Grid grid = Converter.Load(_world, Plan);
            var converter = new Converter(grid, Plan, s => { });
            Walker walker = converter.Walk();
            float[] distance = converter.Distances;
            bool[] inside = distance.Select(d => d < BiggestRadius).ToArray();
            List<int> starts = Plan.Pedestals.Select(p => walker.Nearest(p.X - grid.X0, p.Z - grid.Z0, (p.Y - grid.Y0) * 16, 16)).Where(l => l >= 0).ToList();
            bool[] go = starts.Count > 0 ? walker.Reach(starts, false, inside) : FromTheMiddle(grid, walker, distance, inside);

            int[] all = new int[BiggestRadius], reached = new int[BiggestRadius], built = new int[BiggestRadius];
            var floors = new Dictionary<int, int>();
            for (int c = 0; c < distance.Length; c++)
            {
                if (!inside[c])
                    continue;
                int d = (int)distance[c];
                all[d]++;
                bool any = false;
                for (int l = c * Walker.Levels; l < (c + 1) * Walker.Levels; l++)
                    if (go[l])
                    {
                        any = true;
                        int floor = (walker.Height(l) + 8) / 16 + grid.Y0;
                        if (d < Math.Max(8, Plan.Ring * .7) && Math.Abs(floor - Plan.Floor) <= 8)
                            floors[floor] = floors.TryGetValue(floor, out int n) ? n + 1 : 1;
                    }
                if (any)
                    reached[d]++;
                for (int y = 0; y < grid.Height; y++)
                    if (grid.Kinds[grid.Cells[c * grid.Height + y]].Built)
                    {
                        built[d]++;
                        break;
                    }
            }
            if (floors.Count > 0)
                Plan.Floor = floors.OrderByDescending(f => f.Value).ThenBy(f => f.Key).First().Key;

            // Walls end the map: from there on hardly anything can be reached.
            const int band = 6;
            for (int d = Math.Max(SmallestRadius, (int)Plan.Ring + 15); d + band <= BiggestRadius; d++)
                if (reached.Skip(d).Take(band).Sum() * 4 < all.Skip(d).Take(band).Sum())
                {
                    Plan.Radius = d;
                    return;
                }
            // Open country: up to where nearly all buildings are.
            int total = built.Sum(), sum = 0, at = 0;
            while (at < BiggestRadius - 1 && (sum += built[at]) < total * .95)
                at++;
            Plan.Radius = Math.Max(80, Math.Min(BiggestRadius - 10, at + 10));
        }

        private bool[] FromTheMiddle(Grid grid, Walker walker, float[] distance, bool[] inside)
        {
            bool[] best = new bool[grid.Columns * Walker.Levels];
            int most = 0, tried = 0;
            foreach (int c in Enumerable.Range(0, distance.Length).Where(c => distance[c] < 30).OrderBy(c => distance[c]))
            {
                int level = walker.Nearest(c / grid.SizeZ, c % grid.SizeZ, (Plan.Floor - grid.Y0) * 16, 8 * 16);
                if (level < 0 || best[level])
                    continue;
                bool[] go = walker.Reach(new[] { level }, false, inside);
                int n = go.Count(g => g);
                if (n > most)
                {
                    most = n;
                    best = go;
                }
                if (++tried == 12)
                    break;
            }
            return best;
        }
    }
}
