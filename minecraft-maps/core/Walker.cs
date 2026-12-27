using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Where a player can stand and walk. Heights are in 1/16 m of the grid.</summary>
    internal sealed class Walker
    {
        /// <summary>At most this many floors over each other.</summary>
        public const int Levels = 14;
        private const int Tall = 29, None = -1, Open = 99999, Jump = 16;

        /// <summary>What a block that isn't a cube is to someone walking.</summary>
        public struct Partly
        {
            public int Low, High;
            public bool Slope;
        }

        private readonly Grid _grid;
        private readonly int[] _height, _roof;
        /// <summary>0 ground or cube, 1 a partial block, 2 stairs, 3 water.</summary>
        private readonly byte[] _kind;
        private readonly List<int[]> _ladders = new List<int[]>();
        private readonly Dictionary<int, List<int>> _laddersAt = new Dictionary<int, List<int>>();

        public Walker(Grid grid, Dictionary<int, Partly> partly, List<Place> ladders)
        {
            _grid = grid;
            int cells = grid.Columns * Levels;
            _height = new int[cells];
            _roof = new int[cells];
            _kind = new byte[cells];
            Parallel.For(0, grid.Columns, c => Surfaces(c, partly));
            foreach (Place l in ladders.OrderBy(l => l.X).ThenBy(l => l.Z).ThenBy(l => l.Y))
            {
                int[] last = _ladders.Count > 0 ? _ladders[_ladders.Count - 1] : null;
                if (last != null && last[0] == l.X && last[1] == l.Z && last[3] == l.Y * 16)
                    last[3] += 16;
                else
                    _ladders.Add(new[] { l.X, l.Z, l.Y * 16, l.Y * 16 + 16 });
            }
            for (int i = 0; i < _ladders.Count; i++)
                foreach (int c in Around(_ladders[i][0], _ladders[i][1]))
                {
                    if (!_laddersAt.TryGetValue(c, out List<int> list))
                        _laddersAt[c] = list = new List<int>();
                    list.Add(i);
                }
        }

        private void Surfaces(int c, Dictionary<int, Partly> partly)
        {
            int n = 0, last = -1, from = c * Levels;
            byte kind = 0;
            for (int k = 0; k < Levels; k++)
                _height[from + k] = None;
            for (int y = 0; y <= _grid.Height; y++)
            {
                int low, high;
                byte now = 0;
                if (y == _grid.Height)
                    low = high = Open;
                else
                {
                    int i = c * _grid.Height + y;
                    Block b = _grid.Kinds[_grid.Cells[i]];
                    if (b.Form == Form.None)
                        continue;
                    if (b.Closed) { low = y * 16; high = low + 16; }
                    else if (b.Form == Form.Water)
                    {
                        last = y * 16 + 14;
                        kind = 3;
                        continue;
                    }
                    else if (b.Partial && partly.TryGetValue(i, out Partly p))
                    {
                        low = y * 16 + p.Low;
                        high = y * 16 + p.High;
                        now = (byte)(p.Slope ? 2 : 1);
                    }
                    else
                        continue;
                }
                if (last >= 0 && low - last >= Tall && n < Levels)
                {
                    _height[from + n] = last;
                    _roof[from + n] = low;
                    _kind[from + n++] = kind;
                }
                last = high;
                kind = now;
            }
        }

        /// <summary>A column and its four neighbours.</summary>
        private IEnumerable<int> Around(int x, int z)
        {
            yield return x * _grid.SizeZ + z;
            for (int k = 0; k < 4; k++)
            {
                int u = x + Block.StepX[k], v = z + Block.StepZ[k];
                if (u >= 0 && v >= 0 && u < _grid.SizeX && v < _grid.SizeZ)
                    yield return u * _grid.SizeZ + v;
            }
        }

        public int Height(int level) => _height[level];
        public int Roof(int level) => _roof[level];
        public int Kind(int level) => _kind[level];

        /// <summary>The floor of a column nearest to this height, or -1.</summary>
        public int Nearest(int x, int z, int height, int within)
        {
            int best = -1;
            if (x < 0 || z < 0 || x >= _grid.SizeX || z >= _grid.SizeZ)
                return best;
            int from = (x * _grid.SizeZ + z) * Levels;
            for (int k = from; k < from + Levels && _height[k] != None; k++)
                if (Math.Abs(_height[k] - height) <= within && (best < 0 || Math.Abs(_height[k] - height) < Math.Abs(_height[best] - height)))
                    best = k;
            return best;
        }

        /// <summary>Everywhere one can walk to from there; or, backwards, everywhere from where one gets there.</summary>
        /// <param name="inside">Columns that count.</param>
        public bool[] Reach(IEnumerable<int> starts, bool backwards, bool[] inside, int jump = Jump, bool ladders = true)
        {
            var seen = new bool[_height.Length];
            var todo = new Stack<int>();
            foreach (int s in starts)
                if (!seen[s])
                {
                    seen[s] = true;
                    todo.Push(s);
                }
            while (todo.Count > 0)
            {
                int level = todo.Pop(), c = level / Levels, x = c / _grid.SizeZ, z = c % _grid.SizeZ, a = _height[level], roof = _roof[level];
                for (int k = 0; k < 4; k++)
                {
                    int u = x + Block.StepX[k], v = z + Block.StepZ[k];
                    if (u < 0 || v < 0 || u >= _grid.SizeX || v >= _grid.SizeZ || !inside[u * _grid.SizeZ + v])
                        continue;
                    int from = (u * _grid.SizeZ + v) * Levels;
                    for (int m = from; m < from + Levels && _height[m] != None; m++)
                    {
                        int b = _height[m];
                        if (seen[m] || (backwards ? a - b : b - a) > jump)
                            continue;
                        int head = Math.Max(a, b) + Tall;
                        if (head > roof || head > _roof[m])
                            continue;
                        seen[m] = true;
                        todo.Push(m);
                    }
                }
                if (!ladders || !_laddersAt.TryGetValue(c, out List<int> near))
                    continue;
                foreach (int i in near)
                {
                    int[] l = _ladders[i];
                    if (a < l[2] - 20 || a > l[3] + 16)
                        continue;
                    foreach (int d in Around(l[0], l[1]))
                        if (inside[d])
                            for (int m = d * Levels; m < d * Levels + Levels && _height[m] != None; m++)
                                if (!seen[m] && _height[m] >= l[2] - 20 && _height[m] <= l[3] + 16)
                                {
                                    seen[m] = true;
                                    todo.Push(m);
                                }
                }
            }
            return seen;
        }
    }
}
