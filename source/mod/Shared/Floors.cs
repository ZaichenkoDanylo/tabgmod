using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames
{
    /// <summary>
    /// Where something as big as a slot machine can stand: open, level ground that players get to on foot. Found in the
    /// map's own mesh, a metre at a time, which is the size of a block. Pure, so it can be tested.
    /// </summary>
    public sealed class Floors
    {
        private const float StepUp = 1.1f, Drop = 3f, Player = 1.9f, Room = 2.6f;

        private struct Hit { public float Y; public bool Up; }

        private readonly int _half;
        private readonly List<Hit>[] _hits;
        // Water, and leaves: nobody looks for things on top of a tree.
        private readonly List<float>[] _bad;
        private readonly Dictionary<int, List<float>> _reached = new Dictionary<int, List<float>>();
        private readonly List<V3> _open = new List<V3>();

        private Floors(float radius)
        {
            _half = (int)Math.Ceiling(radius) + 1;
            int all = (_half * 2 + 1) * (_half * 2 + 1);
            _hits = new List<Hit>[all];
            _bad = new List<float>[all];
        }

        public static Floors Of(MapMesh map)
        {
            var f = new Floors(map.Spots.Radius);
            foreach (QuadGroup g in map.Solid)
                f.Add(g, false);
            foreach (QuadGroup g in map.Seen)
                if (!g.Far && (map.Looks[g.Key].Pattern == Pattern.Water || map.Looks[g.Key].Pattern == Pattern.Leaf))
                    f.Add(g, true);
            f.Search(map.Spots);
            return f;
        }

        public static Floors Of(Arena arena)
        {
            var f = new Floors(Arena.Radius);
            foreach (Part p in arena.World.Parts)
            {
                bool bad = p.Mat == Mat.Water || p.Mat == Mat.Leaves || p.Mat == Mat.Pine;
                for (int i = 0; i + 2 < p.Triangles.Count; i += 3)
                {
                    V3 a = p.Vertices[p.Triangles[i]], b = p.Vertices[p.Triangles[i + 1]], c = p.Vertices[p.Triangles[i + 2]];
                    if (bad)
                        f.Triangle(a, b, c, true);
                    if (p.Kind != Kind.Soft && p.Mat != Mat.Barrier)
                        f.Triangle(a, b, c, false);
                }
            }
            f.Search(arena);
            return f;
        }

        /// <summary>Random places on the ground inside this radius, at most so many.</summary>
        public List<V3> Pick(int count, float radius, Random random)
        {
            List<V3> places = _open.Where(p => p.X * p.X + p.Z * p.Z <= radius * radius).ToList();
            count = Math.Max(0, Math.Min(count, places.Count));
            for (int i = 0; i < count; i++)
            {
                int k = random.Next(i, places.Count);
                V3 p = places[k];
                places[k] = places[i];
                places[i] = p;
            }
            return places.GetRange(0, count);
        }

        public int Count => _open.Count;

        private void Add(QuadGroup g, bool bad)
        {
            for (int q = 0; q < g.Count; q++)
            {
                V3 a = g.Corner(q * 4), b = g.Corner(q * 4 + 2);
                Triangle(a, g.Corner(q * 4 + 1), b, bad);
                Triangle(a, b, g.Corner(q * 4 + 3), bad);
            }
        }

        private int Cell(int x, int z) => (z + _half) * (_half * 2 + 1) + x + _half;
        private bool Inside(int x, int z) => x >= -_half && x <= _half && z >= -_half && z <= _half;

        private void Triangle(V3 a, V3 b, V3 c, bool bad)
        {
            // Negative when it faces up. Walls have no area from above.
            float d = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
            if (Math.Abs(d) < 1e-6f || bad && d > 0f)
                return;
            // A little off the middle of the block, so that no point lies on the line between two triangles.
            const float ox = 0.013f, oz = 0.017f;
            int x0 = Math.Max(-_half, (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) - ox)), x1 = Math.Min(_half, (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) - ox));
            int z0 = Math.Max(-_half, (int)Math.Ceiling(Math.Min(a.Z, Math.Min(b.Z, c.Z)) - oz)), z1 = Math.Min(_half, (int)Math.Floor(Math.Max(a.Z, Math.Max(b.Z, c.Z)) - oz));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + ox, pz = z + oz;
                    float v = ((px - a.X) * (c.Z - a.Z) - (c.X - a.X) * (pz - a.Z)) / d, w = ((b.X - a.X) * (pz - a.Z) - (px - a.X) * (b.Z - a.Z)) / d;
                    if (v < 0f || w < 0f || v + w > 1f)
                        continue;
                    float y = a.Y + v * (b.Y - a.Y) + w * (c.Y - a.Y);
                    int cell = Cell(x, z);
                    if (bad)
                        (_bad[cell] ?? (_bad[cell] = new List<float>())).Add(y);
                    else
                        (_hits[cell] ?? (_hits[cell] = new List<Hit>())).Add(new Hit { Y = y, Up = d < 0f });
                }
        }

        /// <summary>How far it is from this floor to whatever is above it.</summary>
        private float Free(int cell, float y)
        {
            float free = 100f;
            foreach (Hit h in _hits[cell])
                if (h.Y > y + 0.05f)
                    free = Math.Min(free, h.Y - y);
            return free;
        }

        // On leaves, or under water.
        private bool Bad(int cell, float y) => _bad[cell] != null && _bad[cell].Any(b => b > y - 0.3f && b < y + 12f && (b > y + 0.05f ? Free(cell, y) > b - y : true));

        private void Search(ILayout map)
        {
            var next = new Queue<KeyValuePair<int, V3>>();
            void Reach(int x, int z, float from)
            {
                if (!Inside(x, z))
                    return;
                int cell = Cell(x, z);
                if (_hits[cell] == null)
                    return;
                foreach (Hit h in _hits[cell])
                {
                    if (!h.Up || h.Y > from + StepUp || h.Y < from - Drop || Free(cell, h.Y) < Player)
                        continue;
                    if (!_reached.TryGetValue(cell, out List<float> floors))
                        _reached[cell] = floors = new List<float>();
                    if (floors.Any(y => Math.Abs(y - h.Y) < 0.05f))
                        continue;
                    floors.Add(h.Y);
                    next.Enqueue(new KeyValuePair<int, V3>(cell, new V3(x, h.Y, z)));
                }
            }
            // Loot lies only where players get to, also over ladders, which this search doesn't climb.
            foreach (V3 at in map.Starts.Concat(map.Loot.Select(l => l.At)))
                Reach((int)Math.Round(at.X), (int)Math.Round(at.Z), at.Y);
            while (next.Count > 0)
            {
                V3 p = next.Dequeue().Value;
                int x = (int)p.X, z = (int)p.Z;
                Reach(x + 1, z, p.Y); Reach(x - 1, z, p.Y); Reach(x, z + 1, p.Y); Reach(x, z - 1, p.Y);
            }
            foreach (KeyValuePair<int, List<float>> cell in _reached)
            {
                int wide = _half * 2 + 1, x = cell.Key % wide - _half, z = cell.Key / wide - _half;
                foreach (float y in cell.Value)
                    if (Wide(x, z, y) && Away(map, x, y, z))
                        _open.Add(new V3(x, y, z));
            }
            // The order must not depend on the dictionary.
            _open.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.Y.CompareTo(b.Y));
        }

        /// <summary>Level for a metre around, and with room to walk past on most sides.</summary>
        private bool Wide(int x, int z, float y)
        {
            int open = 0;
            for (int i = -2; i <= 2; i++)
                for (int k = -2; k <= 2; k++)
                {
                    bool near = Math.Abs(i) < 2 && Math.Abs(k) < 2, ok = false;
                    if (Inside(x + i, z + k) && _reached.TryGetValue(Cell(x + i, z + k), out List<float> floors))
                        foreach (float f in floors)
                            ok |= Math.Abs(f - y) < (near ? 0.3f : 1.1f) && !(near && (Free(Cell(x + i, z + k), f) < Room || Bad(Cell(x + i, z + k), f)));
                    if (near && !ok)
                        return false;
                    if (ok)
                        open++;
                }
            return open >= 21;
        }

        private static bool Away(ILayout map, float x, float y, float z)
        {
            bool Near(V3 p, float metres) => (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < metres * metres && Math.Abs(p.Y - y) < 4f;
            return !map.Starts.Any(s => Near(s, 5f)) && !map.Chests.Any(c => Near(c.At, c.Centre ? 6f : 3f));
        }
    }
}
