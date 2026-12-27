using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Quads in 1/16 m of the grid's coordinates, grouped by what they show and by the part of the map.</summary>
    internal sealed class Mesh
    {
        public const int Part = 144;

        /// <summary>Twelve numbers to a quad: x, y and z of each corner.</summary>
        public readonly Dictionary<long, List<short>> Groups = new Dictionary<long, List<short>>();
        private readonly Dictionary<(long, int, int, int), List<Rect>> _later = new Dictionary<(long, int, int, int), List<Rect>>();

        public struct Rect : IEquatable<Rect>
        {
            public int U0, V0, U1, V1;
            public Rect(int u0, int v0, int u1, int v1) { U0 = u0; V0 = v0; U1 = u1; V1 = v1; }
            public bool Equals(Rect r) => U0 == r.U0 && V0 == r.V0 && U1 == r.U1 && V1 == r.V1;
            public override int GetHashCode() => ((U0 * 31 + V0) * 31 + U1) * 31 + V1;
        }

        /// <summary>Sorts by look, then by place, then what is near before what is far.</summary>
        public static long Key(int look, int x, int z, bool far) => (long)look << 32 | (long)(x / Part) << 20 | (long)(z / Part) << 8 | (far ? 1L : 0);
        public static int LookOf(long key) => (int)(key >> 32);
        public static bool IsFar(long key) => (key & 1) != 0;

        public int Quads => Groups.Values.Sum(q => q.Count / 12);

        private List<short> Group(long key)
        {
            if (!Groups.TryGetValue(key, out List<short> quads))
                Groups[key] = quads = new List<short>();
            return quads;
        }

        public void Quad(long key, int[] a, int[] b, int[] c, int[] d)
        {
            List<short> q = Group(key);
            foreach (int[] p in new[] { a, b, c, d })
            {
                q.Add((short)p[0]);
                q.Add((short)p[1]);
                q.Add((short)p[2]);
            }
        }

        /// <summary>A rectangle across an axis; u and v are the two others in the order x, y, z. It is seen from the side where the sign points.</summary>
        public void Add(long key, int axis, int sign, int plane, int u0, int v0, int u1, int v1)
        {
            List<short> q = Group(key);
            void P(int u, int v)
            {
                q.Add((short)(axis == 0 ? plane : u));
                q.Add((short)(axis == 1 ? plane : axis == 0 ? u : v));
                q.Add((short)(axis == 2 ? plane : v));
            }
            P(u0, v0);
            if (sign > 0 == (axis != 1)) { P(u1, v0); P(u1, v1); P(u0, v1); }
            else { P(u0, v1); P(u1, v1); P(u1, v0); }
        }

        /// <summary>Like <see cref="Add"/>, but joined with its neighbours by <see cref="Flush"/>.</summary>
        public void Later(long key, int axis, int sign, int plane, int u0, int v0, int u1, int v1)
        {
            var side = (key, axis, sign, plane);
            if (!_later.TryGetValue(side, out List<Rect> rects))
                _later[side] = rects = new List<Rect>();
            rects.Add(new Rect(u0, v0, u1, v1));
        }

        public void Flush()
        {
            foreach (KeyValuePair<(long, int, int, int), List<Rect>> side in _later)
                foreach (Rect r in Join(side.Value))
                    Add(side.Key.Item1, side.Key.Item2, side.Key.Item3, side.Key.Item4, r.U0, r.V0, r.U1, r.V1);
            _later.Clear();
        }

        /// <summary>Joins rectangles that share a whole edge, first along u, then along v.</summary>
        private static List<Rect> Join(List<Rect> rects)
        {
            if (rects.Count < 2)
                return rects;
            rects = rects.Distinct().OrderBy(r => r.V0).ThenBy(r => r.V1).ThenBy(r => r.U0).ThenBy(r => r.U1).ToList();
            var across = new List<Rect>();
            foreach (Rect r in rects)
            {
                Rect last = across.Count > 0 ? across[across.Count - 1] : default(Rect);
                if (across.Count > 0 && last.V0 == r.V0 && last.V1 == r.V1 && last.U1 == r.U0)
                    across[across.Count - 1] = new Rect(last.U0, last.V0, r.U1, last.V1);
                else
                    across.Add(r);
            }
            var joined = new List<Rect>();
            foreach (Rect r in across.OrderBy(r => r.U0).ThenBy(r => r.U1).ThenBy(r => r.V0).ThenBy(r => r.V1))
            {
                Rect last = joined.Count > 0 ? joined[joined.Count - 1] : default(Rect);
                if (joined.Count > 0 && last.U0 == r.U0 && last.U1 == r.U1 && last.V1 == r.V0)
                    joined[joined.Count - 1] = new Rect(last.U0, last.V0, last.U1, r.V1);
                else
                    joined.Add(r);
            }
            return joined;
        }

        public void Take(Mesh other)
        {
            foreach (KeyValuePair<long, List<short>> g in other.Groups)
                Group(g.Key).AddRange(g.Value);
        }

        /// <summary>Covers equal numbers over zero with rectangles that don't cross the borders between parts.</summary>
        public static void Cover(int[] labels, int sizeU, int sizeV, Action<int, int, int, int, int> rect)
        {
            for (int v = 0; v < sizeV; v++)
                for (int u = 0; u < sizeU; u++)
                {
                    int k = labels[u * sizeV + v];
                    if (k == 0)
                        continue;
                    int endU = Math.Min(sizeU, (u / Part + 1) * Part), endV = Math.Min(sizeV, (v / Part + 1) * Part), w = 1, h = 1;
                    while (u + w < endU && labels[(u + w) * sizeV + v] == k)
                        w++;
                    for (; v + h < endV; h++)
                    {
                        bool all = true;
                        for (int a = u; a < u + w && all; a++)
                            all = labels[a * sizeV + v + h] == k;
                        if (!all)
                            break;
                    }
                    for (int a = u; a < u + w; a++)
                        for (int b = v; b < v + h; b++)
                            labels[a * sizeV + b] = 0;
                    rect(u, v, w, h, k);
                }
        }
    }
}
