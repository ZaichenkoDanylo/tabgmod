using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Turns a part of a Minecraft world into a map file for the mod (HGM6, see source/mod/converter/FORMAT.md).</summary>
    public sealed class Converter
    {
        private static readonly int[] X = { 1, -1, 0, 0, 0, 0 }, Y = { 0, 0, 1, -1, 0, 0 }, Z = { 0, 0, 0, 0, 1, -1 };

        private struct Slope
        {
            public int X, Y, Z, Way;
            public bool Stairs;
        }

        private readonly Plan _plan;
        private readonly Action<string> _log;
        private readonly Grid _grid;
        private readonly Block[] _kinds;
        private readonly int _sizeX, _height, _sizeZ;
        private readonly ushort[] _cells;
        /// <summary>From the centre, for every column.</summary>
        private readonly float[] _distance;
        private readonly List<Side> _sides = new List<Side>();
        private readonly Dictionary<Side, int> _sideNumbers = new Dictionary<Side, int>();
        private readonly Mesh _see = new Mesh(), _touch = new Mesh();
        private readonly List<Slope> _slopes = new List<Slope>();
        private readonly Dictionary<int, Walker.Partly> _partly = new Dictionary<int, Walker.Partly>();
        private readonly List<Place> _ladders = new List<Place>();
        private bool[] _seen;
        private int[,] _faces;
        private Spots _spots;

        /// <summary>What was put on the map, for the player to read.</summary>
        public Spots Result => _spots;
        public int SeenQuads => _see.Quads;
        public int SolidQuads => _touch.Quads;

        public static byte[] Convert(World world, Plan plan, Action<string> log, out Converter converter)
        {
            log("Читаю блоки…");
            Grid grid = Load(world, plan);
            converter = new Converter(grid, plan, log);
            byte[] map = converter.Run(true);
            if (map != null)
                return map;
            log("Під картою порожнечі, з яких не вибратися. Заповнюю їх каменем і починаю знову…");
            converter = new Converter(grid, plan, log);
            return converter.Run(false);
        }

        public static Grid Load(World world, Plan plan)
        {
            int far = plan.Scenery + 1;
            int Down(double v) => (int)Math.Floor(v / 16) * 16;
            return Grid.Load(world, Down(plan.CentreX - far), Down(plan.CentreX + far) + 16, Down(plan.CentreZ - far), Down(plan.CentreZ + far) + 16);
        }

        public Converter(Grid grid, Plan plan, Action<string> log)
        {
            _grid = grid;
            _plan = plan;
            _log = log;
            _kinds = grid.Kinds;
            _sizeX = grid.SizeX;
            _sizeZ = grid.SizeZ;
            _height = grid.Height;
            _cells = grid.Cells;
            _distance = new float[grid.Columns];
            for (int x = 0; x < _sizeX; x++)
                for (int z = 0; z < _sizeZ; z++)
                {
                    double dx = x + .5 + grid.X0 - plan.CentreX, dz = z + .5 + grid.Z0 - plan.CentreZ;
                    _distance[x * _sizeZ + z] = (float)Math.Sqrt(dx * dx + dz * dz);
                }
        }

        private int At(int x, int y, int z) => (x * _sizeZ + z) * _height + y;
        private Block Kind(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= _sizeX || y >= _height || z >= _sizeZ ? _kinds[0] : _kinds[_cells[At(x, y, z)]];
        private float Distance(int x, int z) => _distance[x * _sizeZ + z];
        private int Radius => _plan.Radius;
        private bool Inside(int x, int z) => Distance(x, z) <= Radius + 6;

        internal float[] Distances => _distance;

        private long Key(int look, int x, int z)
        {
            int cx = Math.Min(x, _sizeX - 1), cz = Math.Min(z, _sizeZ - 1);
            return Mesh.Key(look, x, z, Distance(cx, cz) > Radius + 8);
        }

        /// <summary>The number of a look; they are counted from 1.</summary>
        private int Look(Side side)
        {
            if (!_sideNumbers.TryGetValue(side, out int n))
            {
                _sides.Add(side);
                _sideNumbers[side] = n = _sides.Count;
            }
            return n;
        }

        /// <param name="fill">Fill hollows, if there are any, and return null: then it takes a new start.</param>
        private byte[] Run(bool fill)
        {
            Simplify();
            FillCrowns();
            _log("Шукаю, що видно гравцям…");
            Flood();
            Paint();
            _log("Будую карту…");
            Cubes();
            Pieces();
            Plants();
            List<int[]> pools = Water();
            FindSlopes();
            Slopes();
            _log("Ставлю старти, скрині й лут…");
            var walker = new Walker(_grid, _partly, _ladders.Where(l => Distance(l.X, l.Z) < Radius).ToList());
            _spots = new Spots(_grid, _plan, _distance, walker);
            if (fill && _spots.HasHollows)
            {
                Fill(walker);
                return null;
            }
            Chests();
            _log("Записую файл…");
            return Write(pools);
        }

        /// <summary>Where players can walk, without making the map: what <see cref="Finder"/> needs.</summary>
        internal Walker Walk()
        {
            Pieces(true);
            return new Walker(_grid, _partly, _ladders);
        }

        private void Fill(Walker walker)
        {
            int stone = Array.FindIndex(_kinds, k => k.Natural && k.Full && (k.Sides[2].Texture ?? "") == "stone");
            if (stone < 0)
            {
                stone = _kinds.Length;
                _grid.Kinds = _kinds.Concat(new[] { Catalogue.Of("stone") }).ToArray();
            }
            foreach (int level in _spots.Traps)
                if (walker.Roof(level) < _height * 16)
                    for (int y = walker.Height(level) / 16; y < walker.Roof(level) / 16; y++)
                        _cells[level / Walker.Levels * _height + y] = (ushort)stone;
        }

        // ------------------------------------------------------------------ blocks

        /// <summary>Scenery nobody can reach is made of bigger cubes, the farther the bigger.</summary>
        private void Simplify()
        {
            foreach ((int size, int beyond) in new[] { (2, 8), (4, 28) })
                Parallel.For(0, _sizeX / size, i =>
                {
                    int x = i * size;
                    for (int z = 0; z + size <= _sizeZ; z += size)
                    {
                        if (Distance(x, z) <= Radius + beyond)
                            continue;
                        for (int y = 0; y + size <= _height; y += size)
                        {
                            ushort k = _cells[At(x + size / 2, y + size / 2, z + size / 2)];
                            for (int a = 0; a < size; a++)
                                for (int b = 0; b < size; b++)
                                    for (int c = 0; c < size; c++)
                                        _cells[At(x + a, y + c, z + b)] = k;
                        }
                    }
                });
        }

        /// <summary>Small holes in the crowns of trees cost a lot of faces, and nobody misses them.</summary>
        private void FillCrowns()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var from = (ushort[])_cells.Clone();
                bool Leaves(int i) => _kinds[from[i]].Form == Form.Leaves;
                Parallel.For(1, _sizeX - 1, x =>
                {
                    for (int z = 1; z < _sizeZ - 1; z++)
                        for (int y = 1; y < _height - 1; y++)
                        {
                            int i = At(x, y, z);
                            if (from[i] != 0)
                                continue;
                            bool below = Leaves(i - 1), above = Leaves(i + 1);
                            if (!below && !above)
                                continue;
                            int n = (below ? 1 : 0) + (above ? 1 : 0) + (Leaves(i + _height) ? 1 : 0) + (Leaves(i - _height) ? 1 : 0) + (Leaves(i + _height * _sizeZ) ? 1 : 0) + (Leaves(i - _height * _sizeZ) ? 1 : 0);
                            if (n >= 4)
                                _cells[i] = from[below ? i - 1 : i + 1];
                        }
                });
            }
        }

        /// <summary>Everything that light from above gets to. Only what touches that is drawn.</summary>
        private void Flood()
        {
            int ground = _plan.Floor - 18 - _grid.Y0;
            var open = new bool[_cells.Length];
            Parallel.For(0, _grid.Columns, c =>
            {
                bool inside = _distance[c] <= Radius + 6;
                if (!inside && _distance[c] > _plan.Scenery)
                    return;
                for (int y = inside ? 0 : Math.Max(0, ground); y < _height; y++)
                    open[c * _height + y] = !_kinds[_cells[c * _height + y]].Full;
            });
            _seen = new bool[_cells.Length];
            var todo = new Stack<int>(1 << 16);
            void Go(int i)
            {
                if (!open[i] || _seen[i])
                    return;
                _seen[i] = true;
                todo.Push(i);
            }
            for (int c = 0; c < _grid.Columns; c++)
                Go(c * _height + _height - 1);
            int wide = _height * _sizeZ;
            while (todo.Count > 0)
            {
                int i = todo.Pop(), y = i % _height, c = i / _height, z = c % _sizeZ;
                if (y > 0) Go(i - 1);
                if (y < _height - 1) Go(i + 1);
                if (z > 0) Go(i - _height);
                if (z < _sizeZ - 1) Go(i + _height);
                if (c >= _sizeZ) Go(i - wide);
                if (c < _grid.Columns - _sizeZ) Go(i + wide);
            }
        }

        private void Paint()
        {
            _faces = new int[6, _kinds.Length];
            for (int k = 1; k < _kinds.Length; k++)
                if (_kinds[k].Form != Form.None && _kinds[k].Form != Form.Barrier)
                    for (int a = 0; a < 6; a++)
                        _faces[a, k] = Look(_kinds[k].Sides[a]);
        }

        /// <summary>Whole blocks, side by side.</summary>
        private void Cubes()
        {
            int plain = Look(new Side { Colour = 0xc8e6f0, Pattern = Pattern.Glass, Texture = "" });
            // Far away only the shape matters: one kind of rock merges into bigger pieces.
            int rock = Look(Catalogue.Of("stone").Sides[0]);
            bool[] rocks = _kinds.Select(b => b.Natural && b.Full && (b.Sides[2].Texture is string t) && (t.Contains("stone") && !t.Contains("sandstone") || t.Contains("ite") || t.Contains("gravel") || t.Contains("ore") || t.Contains("tuff") || t.Contains("deepslate"))).ToArray();
            var results = new Mesh[12];
            Parallel.For(0, 6, a =>
            {
                int axis = a / 2, sign = a % 2 == 0 ? 1 : -1;
                var see = results[a * 2] = new Mesh();
                var touch = results[a * 2 + 1] = new Mesh();
                int slices = axis == 0 ? _sizeX : axis == 1 ? _height : _sizeZ, sizeU = axis == 0 ? _height : _sizeX, sizeV = axis == 2 ? _height : _sizeZ;
                int[] looks = new int[sizeU * sizeV], solids = new int[sizeU * sizeV];
                for (int s = 0; s < slices; s++)
                {
                    if (s + sign < 0 || s + sign >= slices)
                        continue;
                    bool any = false, anySolid = false;
                    for (int u = 0; u < sizeU; u++)
                        for (int v = 0; v < sizeV; v++)
                        {
                            int x = axis == 0 ? s : u, y = axis == 0 ? u : axis == 1 ? s : v, z = axis == 2 ? s : v;
                            int i = At(x, y, z);
                            ushort k = _cells[i];
                            if (k == 0)
                                continue;
                            Block b = _kinds[k];
                            if (b.Form < Form.Cube || b.Form > Form.Glass)
                                continue;
                            int j = At(x + X[a], y + Y[a], z + Z[a]);
                            if (!_seen[j])
                                continue;
                            Block n = _kinds[_cells[j]];
                            float far = Distance(x, z);
                            if (b.Form != Form.Barrier && far <= _plan.Scenery - 1 && !(b.Form == Form.Leaves && n.Form == Form.Leaves) && !(b.Form == Form.Glass && n.Form == Form.Glass))
                            {
                                // The glass round the map stays plain: frames all over the sky would only disturb.
                                looks[u * sizeV + v] = b.Form == Form.Glass && far > Radius - 6 ? plain : far > Radius + 8 && rocks[k] ? rock : _faces[a, k];
                                any = true;
                            }
                            if (b.Closed && n.Form != Form.Glass && n.Form != Form.Barrier && Inside(x, z))
                            {
                                solids[u * sizeV + v] = b.Natural ? 1 : 2;
                                anySolid = true;
                            }
                        }
                    int plane = (s + (sign > 0 ? 1 : 0)) * 16;
                    for (int pass = 0; pass < 2; pass++)
                        if (pass == 0 ? any : anySolid)
                        {
                            Mesh mesh = pass == 0 ? see : touch;
                            Mesh.Cover(pass == 0 ? looks : solids, sizeU, sizeV, (u, v, w, h, k) =>
                                mesh.Add(Key(pass == 0 ? k : k - 1, axis == 0 ? s : u, axis == 2 ? s : v), axis, sign, plane, u * 16, v * 16, (u + w) * 16, (v + h) * 16));
                        }
                }
            });
            for (int a = 0; a < 6; a++)
            {
                _see.Take(results[a * 2]);
                _touch.Take(results[a * 2 + 1]);
            }
        }

        /// <summary>Everything smaller than a cube, box by box.</summary>
        /// <param name="onlyWalking">Don't draw, only find out where one can stand.</param>
        private void Pieces(bool onlyWalking = false)
        {
            var ladders = new HashSet<int>();
            for (int i = 0; i < _cells.Length; i++)
                if (_cells[i] != 0 && _kinds[_cells[i]].Form == Form.Ladder)
                {
                    ladders.Add(i);
                    int c = i / _height;
                    _ladders.Add(new Place(c / _sizeZ, i % _height, c % _sizeZ));
                }
            for (int x = 1; x < _sizeX - 1; x++)
                for (int z = 1; z < _sizeZ - 1; z++)
                {
                    if (Distance(x, z) > Radius + (onlyWalking ? 0 : 3))
                        continue;
                    for (int y = 0; y < _height; y++)
                    {
                        int i = At(x, y, z);
                        ushort k = _cells[i];
                        if (k == 0 || !_kinds[k].Partial || !onlyWalking && !_seen[i])
                            continue;
                        Piece(x, y, z, i, k, ladders, onlyWalking);
                    }
                }
            _see.Flush();
            _touch.Flush();
        }

        private void Piece(int x, int y, int z, int i, ushort k, HashSet<int> ladders, bool onlyWalking)
        {
            Block b = _kinds[k];
            bool ByLadder()
            {
                if (!b.Open)
                    return false;
                for (int dy = -2; dy <= 1; dy++)
                    foreach (int at in new[] { i, i + _height, i - _height, i + _height * _sizeZ, i - _height * _sizeZ })
                        if (y + dy >= 0 && y + dy < _height && ladders.Contains(at + dy))
                            return true;
                return false;
            }
            IList<int[]> boxes = Shapes.Of(b, side => Kind(x + Block.StepX[side], y, z + Block.StepZ[side]), ByLadder);
            bool solid = Shapes.Solid(b), slope = b.Form == Form.Stairs && !b.Upper, inside = Inside(x, z);
            if (slope)
            {
                _partly[i] = new Walker.Partly { Low = 0, High = 8, Slope = true };
                if (inside && !onlyWalking)
                    _slopes.Add(new Slope { X = x, Y = y, Z = z, Way = b.Direction, Stairs = true });
            }
            else if (solid && boxes.Count > 0)
                // Nobody jumps over a fence.
                _partly[i] = new Walker.Partly { Low = boxes.Min(q => q[1]), High = boxes.Max(q => q[4]) + (b.Form == Form.Fence || b.Form == Form.Wall ? 8 : 0) };
            if (onlyWalking)
                return;
            // The game builds the chests that players can get to, since those open.
            bool chest = b.Form == Form.Chest && Distance(x, z) <= Radius;
            foreach (int[] q in boxes)
                for (int a = 0; a < 6; a++)
                {
                    int axis = a / 2, sign = a % 2 == 0 ? 1 : -1, plane = sign > 0 ? q[axis + 3] : q[axis];
                    if (plane == (sign > 0 ? 16 : 0))
                    {
                        Block n = Kind(x + X[a], y + Y[a], z + Z[a]);
                        if (n.Full)
                            continue;
                        if (n.Form == b.Form && (b.Form == Form.Fence || b.Form == Form.Wall || b.Form == Form.Pane || b.Form == Form.Slab && axis != 1 && n.Upper == b.Upper))
                            continue;
                    }
                    int u = axis == 0 ? 1 : 0, v = axis == 2 ? 1 : 2;
                    int[] o = { x * 16, y * 16, z * 16 };
                    if (!chest)
                        _see.Later(Key(_faces[a, k], x, z), axis, sign, o[axis] + plane, o[u] + q[u], o[v] + q[v], o[u] + q[u + 3], o[v] + q[v + 3]);
                    if (solid && !slope && inside)
                        _touch.Later(Key(1, x, z), axis, sign, o[axis] + plane, o[u] + q[u], o[v] + q[v], o[u] + q[u + 3], o[v] + q[v + 3]);
                }
        }

        private void Plants()
        {
            for (int x = 0; x < _sizeX; x++)
                for (int z = 0; z < _sizeZ; z++)
                {
                    if (Distance(x, z) > Radius + 3)
                        continue;
                    for (int y = 0; y < _height; y++)
                    {
                        int i = At(x, y, z);
                        ushort k = _cells[i];
                        if (k == 0 || _kinds[k].Form != Form.Plant || !_seen[i])
                            continue;
                        long key = Key(_faces[0, k], x, z);
                        int x0 = x * 16, y0 = y * 16, z0 = z * 16, x1 = x0 + 16, y1 = y0 + 16, z1 = z0 + 16;
                        for (int s = 0; s < 2; s++)
                        {
                            int[] a = { x0, y0, s == 0 ? z0 : z1 }, b = { x1, y0, s == 0 ? z1 : z0 }, c = { x1, y1, b[2] }, d = { x0, y1, a[2] };
                            _see.Quad(key, a, b, c, d);
                            _see.Quad(key, d, c, b, a);
                        }
                    }
                }
        }

        /// <summary>The surface of water, and its columns for swimming: x, z, bottom, top.</summary>
        private List<int[]> Water()
        {
            var pools = new List<int[]>();
            bool Wet(int x, int y, int z) => y < _height && Distance(x, z) <= Radius + 3 && _kinds[_cells[At(x, y, z)]].Form == Form.Water && _seen[At(x, y, z)];
            for (int x = 0; x < _sizeX; x++)
                for (int z = 0; z < _sizeZ; z++)
                    for (int y = 0; y < _height; y++)
                    {
                        if (!Wet(x, y, z))
                            continue;
                        int bottom = y;
                        while (Wet(x, y + 1, z))
                            y++;
                        pools.Add(new[] { x, z, bottom * 16, y * 16 + 14 });
                    }
            foreach (IGrouping<int, int[]> level in pools.GroupBy(p => p[3]).OrderBy(g => g.Key))
            {
                var labels = new int[_grid.Columns];
                foreach (int[] p in level)
                {
                    int i = At(p[0], level.Key >> 4, p[1]);
                    if (_kinds[_cells[i + 1]].Form != Form.Water)
                        labels[p[0] * _sizeZ + p[1]] = _faces[2, _cells[i]];
                }
                Mesh.Cover(labels, _sizeX, _sizeZ, (u, v, w, h, k) => _see.Add(Key(k, u, v), 1, 1, level.Key, u * 16, v * 16, (u + w) * 16, (v + h) * 16));
            }
            return pools;
        }

        // ------------------------------------------------------------------ slopes

        /// <summary>Natural steps get an invisible slope, so that running uphill doesn't mean jumping on every block.</summary>
        private void FindSlopes()
        {
            bool Free(int i) => _kinds[_cells[i]] is Block b && b.Passable && b.Form != Form.Water;
            bool Rock(int i) => _kinds[_cells[i]] is Block b && b.Natural && b.Full;
            for (int x = 1; x < _sizeX - 1; x++)
                for (int z = 1; z < _sizeZ - 1; z++)
                {
                    if (!Inside(x, z))
                        continue;
                    for (int y = 1; y < _height - 2; y++)
                    {
                        int i = At(x, y, z);
                        if (!_seen[i] || !Rock(i - 1) || !Free(i) || !Free(i + 1) || !Free(i + 2))
                            continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int j = i + (Block.StepX[k] * _sizeZ + Block.StepZ[k]) * _height;
                            if (Rock(j) && Free(j + 1) && Free(j + 2))
                                _slopes.Add(new Slope { X = x, Y = y, Z = z, Way = k });
                        }
                    }
                }
        }

        private void Slopes()
        {
            Dictionary<int, int> stairs = _slopes.Where(s => s.Stairs).ToDictionary(s => At(s.X, s.Y, s.Z), s => s.Way);
            bool Closed(int x, int y, int z) => Kind(x, y, z).Closed;
            foreach (Slope s in _slopes.Where(s => s.Stairs))
            {
                int x0 = s.X * 16, y0 = s.Y * 16, z0 = s.Z * 16, x1 = x0 + 16, y1 = y0 + 16, z1 = z0 + 16, k = s.Way;
                long key = Key(1, s.X, s.Z);
                if (!Closed(s.X + Block.StepX[k], s.Y, s.Z + Block.StepZ[k]))
                {
                    if (k < 2) _touch.Later(key, 0, k == 0 ? 1 : -1, k == 0 ? x1 : x0, y0, z0, y1, z1);
                    else _touch.Later(key, 2, k == 2 ? 1 : -1, k == 2 ? z1 : z0, x0, y0, x1, y1);
                }
                if (s.Y > 0 && !Closed(s.X, s.Y - 1, s.Z))
                    _touch.Later(key, 1, -1, y0, x0, z0, x1, z1);
                for (int side = -1; side <= 1; side += 2)
                {
                    int nx = k < 2 ? s.X : s.X + side, nz = k < 2 ? s.Z + side : s.Z;
                    if (Closed(nx, s.Y, nz) || stairs.TryGetValue(At(nx, s.Y, nz), out int other) && other == k)
                        continue;
                    int[] a, b, c;
                    bool keep;
                    if (k < 2)
                    {
                        int low = k == 0 ? x0 : x1, high = k == 0 ? x1 : x0, at = side < 0 ? z0 : z1;
                        a = new[] { low, y0, at }; b = new[] { high, y0, at }; c = new[] { high, y1, at };
                        keep = side > 0 == (k == 0);
                    }
                    else
                    {
                        int low = k == 2 ? z0 : z1, high = k == 2 ? z1 : z0, at = side < 0 ? x0 : x1;
                        a = new[] { at, y0, low }; b = new[] { at, y0, high }; c = new[] { at, y1, high };
                        keep = side > 0 == (k == 3);
                    }
                    if (keep) _touch.Quad(key, a, b, c, c);
                    else _touch.Quad(key, a, c, c, b);
                }
            }
            _touch.Flush();
            // Those side by side become one.
            foreach (var row in _slopes.GroupBy(s => (stairs: s.Stairs, way: s.Way, along: s.Way < 2 ? s.X : s.Z, y: s.Y, part: (s.Way < 2 ? s.Z : s.X) / Mesh.Part)))
            {
                List<int> across = row.Select(s => s.Way < 2 ? s.Z : s.X).Distinct().OrderBy(v => v).ToList();
                for (int from = 0, i = 1; i <= across.Count; i++)
                {
                    if (i < across.Count && across[i] == across[i - 1] + 1)
                        continue;
                    int k = row.Key.way, a0 = row.Key.along * 16, a1 = a0 + 16, b0 = across[from] * 16, b1 = across[i - 1] * 16 + 16, low = row.Key.y * 16, high = low + 16;
                    int ya = k == 0 || k == 2 ? low : high, yb = low + high - ya;
                    long key = k < 2 ? Key(row.Key.stairs ? 1 : 0, row.Key.along, across[from]) : Key(row.Key.stairs ? 1 : 0, across[from], row.Key.along);
                    if (k < 2) _touch.Quad(key, new[] { a0, ya, b0 }, new[] { a0, ya, b1 }, new[] { a1, yb, b1 }, new[] { a1, yb, b0 });
                    else _touch.Quad(key, new[] { b0, ya, a0 }, new[] { b0, yb, a1 }, new[] { b1, yb, a1 }, new[] { b1, ya, a0 });
                    from = i;
                }
            }
        }

        // ------------------------------------------------------------------ the file

        private void Chests()
        {
            var opening = new HashSet<int>(_spots.Chests.Select(c => At(c.X, c.Y, c.Z)));
            // The world's own that nobody gets to are only decoration, so they are drawn like the rest.
            for (int c = 0; c < _grid.Columns; c++)
                for (int y = 0; _distance[c] <= Radius && y < _height; y++)
                {
                    int i = c * _height + y;
                    if (_cells[i] != 0 && _kinds[_cells[i]].Form == Form.Chest && _seen[i] && !opening.Contains(i))
                        ChestBox(_see, a => _faces[a, _cells[i]], c / _sizeZ, y, c % _sizeZ);
                }
            foreach (Spots.Chest c in _spots.Chests)
                if (Kind(c.X, c.Y, c.Z).Form != Form.Chest)
                    ChestBox(_touch, a => 1, c.X, c.Y, c.Z);
        }

        private void ChestBox(Mesh mesh, Func<int, int> look, int x, int y, int z)
        {
            int[] o = { x * 16, y * 16, z * 16 }, q = { 1, 0, 1, 15, 14, 15 };
            for (int a = 0; a < 6; a++)
            {
                int axis = a / 2, u = axis == 0 ? 1 : 0, v = axis == 2 ? 1 : 2;
                mesh.Add(Key(look(a), x, z), axis, a % 2 == 0 ? 1 : -1, o[axis] + q[a % 2 == 0 ? axis + 3 : axis], o[u] + q[u], o[v] + q[v], o[u] + q[u + 3], o[v] + q[v + 3]);
            }
        }

        private byte[] Write(List<int[]> pools)
        {
            double cx = _plan.CentreX - _grid.X0, cz = _plan.CentreZ - _grid.Z0;
            int cy = _plan.Floor - _grid.Y0;
            // Minecraft's south is +z and Unity's north is +z: flip it, which also turns the winding.
            int ox = (int)Math.Round(cx * 16), oy = cy * 16, oz = (int)Math.Round(cz * 16);
            var second = new MemoryStream();
            int low = 0, high = 0;
            using (var w = new BinaryWriter(second, Encoding.UTF8, true))
            {
                int[] used = _see.Groups.Keys.Select(Mesh.LookOf).Distinct().OrderBy(n => n).ToArray();
                if (used.Length > ushort.MaxValue || _see.Groups.Count > ushort.MaxValue || _touch.Groups.Count > ushort.MaxValue)
                    throw new UserException("Карта завелика для мода. Зменш радіус.");
                var number = new Dictionary<int, int>();
                w.Write((ushort)used.Length);
                foreach (int n in used)
                {
                    number[n] = number.Count;
                    Side s = _sides[n - 1];
                    w.Write((byte)(s.Colour >> 16)); w.Write((byte)(s.Colour >> 8)); w.Write((byte)s.Colour); w.Write(s.Pattern);
                    Text(w, s.Texture); Text(w, s.Over);
                    w.Write((byte)(s.Tint >> 16)); w.Write((byte)(s.Tint >> 8)); w.Write((byte)s.Tint); w.Write(s.Map); w.Write(s.Flags);
                }
                foreach (Mesh mesh in new[] { _see, _touch })
                {
                    w.Write((ushort)mesh.Groups.Count);
                    foreach (long key in mesh.Groups.Keys.OrderBy(k => k))
                    {
                        List<short> q = mesh.Groups[key];
                        bool far = Mesh.IsFar(key);
                        w.Write((ushort)(mesh == _see ? number[Mesh.LookOf(key)] : Mesh.LookOf(key))); w.Write((byte)(far ? 1 : 0)); w.Write(q.Count / 12);
                        for (int axis = 0; axis < 3; axis++)
                            for (int i = 0; i < q.Count; i += 12)
                                for (int corner = 3; corner >= 0; corner--)
                                {
                                    int v = q[i + corner * 3 + axis];
                                    v = axis == 0 ? v - ox : axis == 1 ? v - oy : oz - v;
                                    if (axis == 1 && !far) { low = Math.Min(low, v); high = Math.Max(high, v); }
                                    w.Write((short)v);
                                }
                    }
                }
                List<(Place From, int Top)> ladders = LadderRuns();
                w.Write((ushort)ladders.Count);
                foreach ((Place l, int top) in ladders)
                {
                    int wall = Kind(l.X, l.Y, l.Z).Direction ^ 1;
                    w.Write((short)(l.X * 16 + 8 - ox)); w.Write((short)(l.Y * 16 - oy)); w.Write((short)(oz - (l.Z * 16 + 8))); w.Write((short)(top * 16 - oy));
                    w.Write((sbyte)Block.StepX[wall]); w.Write((sbyte)-Block.StepZ[wall]);
                }
                w.Write(pools.Count);
                foreach (int[] p in pools)
                {
                    w.Write((short)(p[0] * 16 + 8 - ox)); w.Write((short)(oz - (p[1] * 16 + 8))); w.Write((short)(p[2] - oy)); w.Write((short)(p[3] - oy));
                }
            }

            // First what the server needs, so that it doesn't have to unpack the rest.
            var all = new MemoryStream();
            using (var w = new BinaryWriter(all, Encoding.UTF8, true))
            {
                w.Write(new[] { (byte)'H', (byte)'G', (byte)'M', (byte)'6', (byte)(_plan.Scattered ? 1 : 0), (byte)16 });
                Text(w, _plan.Title); Text(w, _plan.Author);
                w.Write((float)Radius); w.Write(low / 16f); w.Write(high / 16f);
                void Point(double x, double y, double z)
                {
                    w.Write((float)(x - cx)); w.Write((float)(y - cy)); w.Write((float)(cz - z));
                }
                w.Write((ushort)_spots.Starts.Count);
                foreach (Spots.Point p in _spots.Starts)
                    Point(p.X, p.Y, p.Z);
                w.Write((ushort)_spots.Loot.Count);
                foreach (Spots.Point p in _spots.Loot)
                {
                    Point(p.X, p.Y, p.Z);
                    w.Write((byte)p.Kind);
                }
                w.Write((ushort)_spots.Chests.Count);
                foreach (Spots.Chest c in _spots.Chests)
                {
                    Point(c.X + .5, c.Y, c.Z + .5);
                    w.Write((byte)(c.Front + (c.Middle ? 4 : 0)));
                    Point(c.Out.X, c.Out.Y, c.Out.Z);
                }
            }
            second.WriteTo(all);
            var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
                all.WriteTo(deflate);
            return packed.ToArray();
        }

        /// <summary>Texts in a map file have at most 127 bytes.</summary>
        private static void Text(BinaryWriter w, string text)
        {
            text = text ?? "";
            while (Encoding.UTF8.GetByteCount(text) > 127)
                text = text.Substring(0, text.Length - 1);
            w.Write(text);
        }

        private List<(Place, int)> LadderRuns()
        {
            var runs = new List<(Place, int)>();
            foreach (var column in _ladders.Where(l => Distance(l.X, l.Z) <= Radius).GroupBy(l => (l.X, l.Z)).OrderBy(g => g.Key.X).ThenBy(g => g.Key.Z))
            {
                List<Place> steps = column.OrderBy(l => l.Y).ToList();
                for (int from = 0, i = 1; i <= steps.Count; i++)
                    if (i == steps.Count || steps[i].Y != steps[i - 1].Y + 1 || Kind(steps[i].X, steps[i].Y, steps[i].Z).Direction != Kind(steps[from].X, steps[from].Y, steps[from].Z).Direction)
                    {
                        runs.Add((steps[from], steps[i - 1].Y + 1));
                        from = i;
                    }
            }
            return runs;
        }
    }
}
