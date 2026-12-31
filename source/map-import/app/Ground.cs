using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MapImport
{
    /// <summary>Where a player can walk on a map: floors found in its collision, half a metre apart.</summary>
    public sealed class Ground
    {
        public const double Cell = 0.5, Jump = 1.1, Tall = 1.8;
        private const double Block = 2;

        public struct Place
        {
            public int X, Z;
            public double Y;
            public Vec At => new Vec((X + 0.5) * Cell, Y, (Z + 0.5) * Cell);
        }

        private readonly List<Triangle> _solid;
        private readonly Dictionary<long, List<int>> _blocks = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, double[]> _floors = new Dictionary<long, double[]>();

        public Ground(List<Triangle> solid)
        {
            _solid = solid;
            for (int i = 0; i < solid.Count; i++)
            {
                Triangle t = solid[i];
                int x1 = Of(Math.Max(t.A.X, Math.Max(t.B.X, t.C.X)), Block), z1 = Of(Math.Max(t.A.Z, Math.Max(t.B.Z, t.C.Z)), Block);
                for (int x = Of(Math.Min(t.A.X, Math.Min(t.B.X, t.C.X)), Block); x <= x1; x++)
                    for (int z = Of(Math.Min(t.A.Z, Math.Min(t.B.Z, t.C.Z)), Block); z <= z1; z++)
                    {
                        if (!_blocks.TryGetValue(Key(x, z), out List<int> list))
                            _blocks[Key(x, z)] = list = new List<int>();
                        list.Add(i);
                    }
            }
        }

        private static int Of(double v, double size) => (int)Math.Floor(v / size);
        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>Heights at one point, lowest first, and whether each faces up like a floor.</summary>
        private List<KeyValuePair<double, bool>> Column(double x, double z)
        {
            var hits = new List<KeyValuePair<double, bool>>();
            if (!_blocks.TryGetValue(Key(Of(x, Block), Of(z, Block)), out List<int> near))
                return hits;
            foreach (int i in near)
            {
                Triangle t = _solid[i];
                double d = (t.B.X - t.A.X) * (t.C.Z - t.A.Z) - (t.C.X - t.A.X) * (t.B.Z - t.A.Z);
                if (Math.Abs(d) < 1e-9)
                    continue;
                double v = ((x - t.A.X) * (t.C.Z - t.A.Z) - (t.C.X - t.A.X) * (z - t.A.Z)) / d;
                double w = ((t.B.X - t.A.X) * (z - t.A.Z) - (x - t.A.X) * (t.B.Z - t.A.Z)) / d;
                if (v < -1e-9 || w < -1e-9 || v + w > 1 + 1e-9)
                    continue;
                Vec cross = t.Cross;
                hits.Add(new KeyValuePair<double, bool>(t.A.Y + v * (t.B.Y - t.A.Y) + w * (t.C.Y - t.A.Y), cross.Y > 0.6 * cross.Length));
            }
            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            return hits;
        }

        private double[] Floors(int x, int z)
        {
            if (_floors.TryGetValue(Key(x, z), out double[] known))
                return known;
            List<KeyValuePair<double, bool>> hits = Column((x + 0.5) * Cell + 0.0031, (z + 0.5) * Cell + 0.0017);
            var floors = new List<double>();
            for (int i = 0; i < hits.Count; i++)
                if (hits[i].Value && !hits.Skip(i + 1).Any(h => h.Key > hits[i].Key + 0.05 && h.Key < hits[i].Key + Tall))
                    if (floors.Count == 0 || hits[i].Key - floors[floors.Count - 1] > 0.05)
                        floors.Add(hits[i].Key);
            return _floors[Key(x, z)] = floors.ToArray();
        }

        /// <summary>Whether something stands between two points.</summary>
        public bool Blocked(Vec from, Vec to)
        {
            Vec way = to - from;
            // Both ends: the points are closer together than a block is wide.
            long first = Key(Of(from.X, Block), Of(from.Z, Block)), last = Key(Of(to.X, Block), Of(to.Z, Block));
            return Hits(first, from, way) || last != first && Hits(last, from, way);
        }

        private bool Hits(long block, Vec from, Vec way)
        {
            if (!_blocks.TryGetValue(block, out List<int> near))
                return false;
            foreach (int i in near)
            {
                Triangle t = _solid[i];
                Vec ab = t.B - t.A, ac = t.C - t.A, p = Vec.Cross(way, ac);
                double d = Vec.Dot(ab, p);
                if (Math.Abs(d) < 1e-12)
                    continue;
                Vec s = from - t.A;
                double u = Vec.Dot(s, p) / d;
                if (u < 0 || u > 1)
                    continue;
                Vec q = Vec.Cross(s, ab);
                double v = Vec.Dot(way, q) / d, at = Vec.Dot(ac, q) / d;
                if (v >= 0 && u + v <= 1 && at >= 0 && at <= 1)
                    return true;
            }
            return false;
        }

        /// <summary>The floor under a point that lies on it or a little over it.</summary>
        private bool Under(Vec at, out Place place)
        {
            place = new Place { X = Of(at.X, Cell), Z = Of(at.Z, Cell) };
            foreach (double y in Floors(place.X, place.Z).Reverse())
                if (y < at.Y + 0.6 && y > at.Y - 2)
                {
                    place.Y = y;
                    return true;
                }
            return false;
        }

        /// <summary>All that can be walked to, and back, from the given points. The largest such part of the map.</summary>
        public List<Place> Walk(IEnumerable<Vec> from)
        {
            var best = new List<Place>();
            var seen = new HashSet<(int, int, int)>();
            foreach (Vec start in from)
            {
                if (!Under(start, out Place first) || !seen.Add(Id(first)))
                    continue;
                var part = new List<Place> { first };
                for (int k = 0; k < part.Count; k++)
                {
                    Place p = part[k];
                    for (int side = 0; side < 4; side++)
                    {
                        int x = p.X + (side == 0 ? 1 : side == 1 ? -1 : 0), z = p.Z + (side == 2 ? 1 : side == 3 ? -1 : 0);
                        foreach (double y in Floors(x, z))
                        {
                            if (Math.Abs(y - p.Y) > Jump)
                                continue;
                            var next = new Place { X = x, Z = z, Y = y };
                            if (seen.Contains(Id(next)))
                                continue;
                            double floor = Math.Max(y, p.Y);
                            Vec a = p.At, b = next.At;
                            a.Y = b.Y = floor + 0.35;
                            Vec up = new Vec(0, 1.2, 0);
                            if (Blocked(a, b) || Blocked(a + up, b + up))
                                continue;
                            seen.Add(Id(next));
                            part.Add(next);
                        }
                    }
                }
                if (part.Count > best.Count)
                    best = part;
            }
            return best;
        }

        private static (int, int, int) Id(Place p) => (p.X, p.Z, (int)Math.Round(p.Y * 10));

        /// <summary>Random places with even floor all around, at least so far from each other.</summary>
        public static List<Place> Pick(List<Place> places, double apart, int limit, Random random)
        {
            var levels = places.GroupBy(p => Key(p.X, p.Z)).ToDictionary(g => g.Key, g => g.Select(p => p.Y).ToArray());
            var order = places.Select(p => new { p, r = random.Next() }).OrderBy(e => e.r).ThenBy(e => e.p.X).ThenBy(e => e.p.Z).ThenBy(e => e.p.Y).Select(e => e.p);
            var picked = new List<Place>();
            foreach (Place p in order)
            {
                if (picked.Count >= limit)
                    break;
                bool open = true;
                for (int x = -1; x <= 1 && open; x++)
                    for (int z = -1; z <= 1 && open; z++)
                        open = levels.TryGetValue(Key(p.X + x, p.Z + z), out double[] ys) && ys.Any(y => Math.Abs(y - p.Y) < 0.3);
                // Another floor counts as farther.
                if (open && picked.All(q => { Vec d = q.At - p.At; d.Y *= 3; return d.Length >= apart; }))
                    picked.Add(p);
            }
            return picked;
        }
    }
}
