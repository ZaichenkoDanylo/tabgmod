using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HungerGames.Updater;

namespace HungerGames.MapImport
{
    /// <summary>Writes the mod's .hgmap (see FORMAT.md), in the scattered style and in steps of 1/128 m.</summary>
    public static class MapWriter
    {
        public const int Steps = 128;
        private const double Part = 48;

        public struct Climb
        {
            public Vec Low, High;
            public int WallX, WallZ;
        }

        public static byte[] Write(string title, double radius, List<Vec> starts, List<Vec> loot, List<Surface> looks,
            List<Picture> pictures, List<Triangle> seen, List<Triangle> solid, List<Climb> ladders)
        {
            var plain = new MemoryStream();
            using (var w = new BinaryWriter(plain))
            {
                w.Write(new[] { (byte)'H', (byte)'G', (byte)'M', (byte)'4', (byte)1, (byte)Steps });
                w.Write(title);
                w.Write("");
                w.Write((float)radius);
                var heights = solid.Where(t => Math.Abs(t.A.X) < radius && Math.Abs(t.A.Z) < radius).SelectMany(t => new[] { t.A.Y, t.B.Y, t.C.Y }).ToList();
                w.Write((float)heights.Min());
                w.Write((float)heights.Max());
                Points(w, starts, 0, false);
                Points(w, loot, 0.3, true);
                w.Write((ushort)looks.Count);
                foreach (Surface s in looks)
                {
                    w.Write(s.R); w.Write(s.G); w.Write(s.B); w.Write(s.Pattern);
                    w.Write((ushort)(pictures.FindIndex(p => p.File == s.Texture && p.Holes == s.Holes) + 1));
                }
                w.Write((ushort)pictures.Count);
                foreach (Picture p in pictures)
                {
                    w.Write((ushort)p.Width); w.Write((ushort)p.Height); w.Write((byte)(p.Holes ? 1 : 0)); w.Write(p.Data.Length); w.Write(p.Data);
                }
                Groups(w, seen, t => t.Look, radius, true);
                Groups(w, solid, t => { Vec c = t.Cross; return c.Y > 0.6 * c.Length ? 0 : 1; }, radius, false);
                w.Write((ushort)ladders.Count);
                foreach (Climb l in ladders)
                {
                    w.Write(Step((l.Low.X + l.High.X) / 2)); w.Write(Step(l.Low.Y)); w.Write(Step((l.Low.Z + l.High.Z) / 2)); w.Write(Step(l.High.Y));
                    w.Write((sbyte)l.WallX); w.Write((sbyte)l.WallZ);
                }
                w.Write(0); // No water to swim in.
            }
            byte[] bytes = plain.ToArray();
            var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal))
                deflate.Write(bytes, 0, bytes.Length);
            return packed.ToArray();
        }

        private static void Points(BinaryWriter w, List<Vec> points, double up, bool kind)
        {
            w.Write((ushort)points.Count);
            foreach (Vec p in points)
            {
                w.Write((float)p.X); w.Write((float)(p.Y + up)); w.Write((float)p.Z);
                if (kind)
                    w.Write((byte)3);
            }
        }

        private static short Step(double v) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v * Steps)));

        public static bool Fits(Triangle t)
        {
            const double limit = short.MaxValue / (double)Steps;
            return new[] { t.A, t.B, t.C }.All(v => Math.Abs(v.X) < limit && Math.Abs(v.Y) < limit && Math.Abs(v.Z) < limit);
        }

        private static void Groups(BinaryWriter w, List<Triangle> triangles, Func<Triangle, int> key, double radius, bool textured)
        {
            var groups = triangles.Where(Fits)
                .GroupBy(t => (key: key(t), far: Math.Sqrt(t.A.X * t.A.X + t.A.Z * t.A.Z) > radius + 8, x: (int)Math.Floor(t.A.X / Part), z: (int)Math.Floor(t.A.Z / Part)))
                .OrderBy(g => g.Key.key).ThenBy(g => g.Key.far).ThenBy(g => g.Key.x).ThenBy(g => g.Key.z)
                .Select(g => new { g.Key, quads = Quads(g.Where(t => !t.Back).ToList()).Concat(Quads(g.Where(t => t.Back).ToList())).ToList() }).ToList();
            if (groups.Count > ushort.MaxValue)
                throw new UserException("Карта завелика для мода.");
            w.Write((ushort)groups.Count);
            foreach (var g in groups)
            {
                w.Write((ushort)g.Key.key); w.Write((byte)(g.Key.far ? 1 : 0)); w.Write(g.quads.Count);
                foreach (Func<Vec, double> axis in new Func<Vec, double>[] { v => v.X, v => v.Y, v => v.Z })
                    foreach (Quad q in g.quads)
                        foreach (Vec v in q.At)
                            w.Write(Step(axis(v)));
                if (textured)
                    Coordinates(w, g.quads);
            }
        }

        /// <summary>In steps that let the group's widest quad fit; textures repeat, so every quad begins near zero.</summary>
        private static void Coordinates(BinaryWriter w, List<Quad> quads)
        {
            float widest = 1;
            foreach (Quad q in quads)
            {
                var from = new Uv(Math.Floor(q.On.Min(c => c.U)), Math.Floor(q.On.Min(c => c.V)));
                for (int i = 0; i < 4; i++)
                {
                    q.On[i] = new Uv(q.On[i].U - from.U, q.On[i].V - from.V);
                    widest = Math.Max(widest, Math.Max(q.On[i].U, q.On[i].V));
                }
            }
            float step = widest / short.MaxValue;
            w.Write(step);
            foreach (Quad q in quads)
                foreach (Uv c in q.On)
                    w.Write((short)Math.Min(short.MaxValue, Math.Round(c.U / step)));
            foreach (Quad q in quads)
                foreach (Uv c in q.On)
                    w.Write((short)Math.Min(short.MaxValue, Math.Round(c.V / step)));
        }

        public sealed class Quad
        {
            public Vec[] At;
            public Uv[] On;
        }

        private static Uv On(Triangle t, Vec corner) => t.A.Equals(corner) ? t.UvA : t.B.Equals(corner) ? t.UvB : t.UvC;

        /// <summary>Joins two triangles that make a flat convex quad; the others repeat their last corner.</summary>
        public static List<Quad> Quads(List<Triangle> triangles)
        {
            var edges = new Dictionary<(Vec, Vec), int>();
            for (int i = 0; i < triangles.Count; i++)
            {
                Triangle t = triangles[i];
                edges[(t.A, t.B)] = i; edges[(t.B, t.C)] = i; edges[(t.C, t.A)] = i;
            }
            var used = new bool[triangles.Count];
            var quads = new List<Quad>();
            for (int i = 0; i < triangles.Count; i++)
            {
                if (used[i])
                    continue;
                used[i] = true;
                Triangle t = triangles[i];
                Quad quad = null;
                foreach (var (a, b, c) in new[] { (t.A, t.B, t.C), (t.B, t.C, t.A), (t.C, t.A, t.B) })
                {
                    // The neighbour over the edge from c to a, with its own fourth corner.
                    if (!edges.TryGetValue((a, c), out int j) || used[j])
                        continue;
                    Triangle n = triangles[j];
                    if (!On(n, a).Near(On(t, a)) || !On(n, c).Near(On(t, c)))
                        continue; // The texture has a seam here.
                    Vec d = !n.A.Equals(a) && !n.A.Equals(c) ? n.A : !n.B.Equals(a) && !n.B.Equals(c) ? n.B : n.C;
                    Vec up = Vec.Cross(b - a, c - a), one = Vec.Cross(c - b, d - c), two = Vec.Cross(a - d, b - a);
                    bool flat = Math.Abs(Vec.Dot(up, d - a)) < 1e-6 * Math.Max(1, up.Length);
                    if (flat && Vec.Dot(up, one) > 0 && Vec.Dot(up, two) > 0)
                    {
                        quad = new Quad { At = new[] { a, b, c, d }, On = new[] { On(t, a), On(t, b), On(t, c), On(n, d) } };
                        used[j] = true;
                        break;
                    }
                }
                quads.Add(quad ?? new Quad { At = new[] { t.A, t.B, t.C, t.C }, On = new[] { t.UvA, t.UvB, t.UvC, t.UvC } });
            }
            return quads;
        }
    }
}
