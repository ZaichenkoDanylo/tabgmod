using System;
using System.Collections.Generic;

namespace HungerGames.Vehicles
{
    public struct P3
    {
        public float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator *(P3 a, float f) => new P3(a.X * f, a.Y * f, a.Z * f);
        public static float Dot(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static P3 Cross(P3 a, P3 b) => new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(Dot(this, this));
        public P3 Unit => Length > 1e-9f ? this * (1f / Length) : new P3(0, 1, 0);
    }

    public enum Paint : byte { Iron, DarkIron, Steel, Wood, Leather, Blood, Red, Green, Brass, Black, Grey, White, Orange, Pink, Teal, Cyan, Gold, Navy, Blue, Purple, Lilac, Honey, Lime, DarkWood, PaleWood, Olive, Rubber, Army, ArmyDark, ArmyPale, Glass, Lamp, Count }

    /// <summary>A low-poly model built from boxes and tubes: x right, y up, z towards the target, metres, the ground at the origin.</summary>
    public sealed class Shape
    {
        public readonly List<P3> Points = new List<P3>();
        /// <summary>One colour for every three points.</summary>
        public readonly List<Paint> Paints = new List<Paint>();
        /// <summary>Where the shot leaves the model.</summary>
        public P3 Muzzle;

        public static readonly byte[,] Colours =
        {
            { 118, 112, 106 }, { 62, 60, 60 }, { 176, 182, 190 }, { 112, 70, 38 }, { 74, 48, 34 }, { 142, 18, 16 },
            { 196, 44, 32 }, { 70, 232, 84 }, { 198, 152, 62 }, { 28, 28, 32 }, { 134, 140, 146 }, { 232, 232, 226 },
            { 226, 132, 44 }, { 240, 150, 160 }, { 20, 96, 84 }, { 120, 226, 240 }, { 236, 186, 60 },
            { 34, 48, 82 }, { 58, 122, 206 }, { 92, 60, 148 }, { 186, 150, 236 }, { 246, 158, 34 }, { 172, 220, 62 }, { 74, 44, 26 }, { 170, 120, 72 }, { 88, 98, 62 }, { 46, 46, 50 }, { 82, 98, 58 }, { 56, 68, 42 }, { 116, 128, 84 }, { 96, 150, 172 }, { 255, 236, 170 }
        };

        /// <summary>Adds a triangle that faces away from the given point inside the solid.</summary>
        private void Face(P3 a, P3 b, P3 c, P3 inside, Paint paint)
        {
            P3 n = P3.Cross(b - a, c - a);
            if (n.Length < 1e-12f)
                return;
            bool outward = P3.Dot(n, (a + b + c) * (1f / 3f) - inside) > 0;
            Points.Add(a); Points.Add(outward ? b : c); Points.Add(outward ? c : b);
            Paints.Add(paint);
        }

        public Shape Box(float x0, float y0, float z0, float x1, float y1, float z1, Paint paint, float slant = 0f)
        {
            // slant moves the top along z, for grips and stocks.
            var v = new P3[8];
            for (int i = 0; i < 8; i++)
                v[i] = new P3((i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, ((i & 4) == 0 ? z0 : z1) + ((i & 2) == 0 ? 0f : slant));
            P3 middle = (v[0] + v[7]) * 0.5f;
            int[] quads = { 0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5 };
            for (int i = 0; i < quads.Length; i += 4)
            {
                Face(v[quads[i]], v[quads[i + 1]], v[quads[i + 2]], middle, paint);
                Face(v[quads[i]], v[quads[i + 2]], v[quads[i + 3]], middle, paint);
            }
            return this;
        }

        /// <summary>
        /// A box whose bottom and top differ: half widths, and where each begins and ends along z. For armour plates.
        /// </summary>
        public Shape Wedge(float y0, float half0, float back0, float front0, float y1, float half1, float back1, float front1, Paint paint, float x = 0f)
        {
            var v = new[]
            {
                new P3(x - half0, y0, back0), new P3(x + half0, y0, back0), new P3(x - half1, y1, back1), new P3(x + half1, y1, back1),
                new P3(x - half0, y0, front0), new P3(x + half0, y0, front0), new P3(x - half1, y1, front1), new P3(x + half1, y1, front1)
            };
            var middle = new P3();
            foreach (P3 p in v)
                middle += p * 0.125f;
            int[] quads = { 0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5 };
            for (int i = 0; i < quads.Length; i += 4)
            {
                Face(v[quads[i]], v[quads[i + 1]], v[quads[i + 2]], middle, paint);
                Face(v[quads[i]], v[quads[i + 2]], v[quads[i + 3]], middle, paint);
            }
            return this;
        }

        /// <summary>Adds another model, turned around the y axis by so many degrees.</summary>
        public Shape Take(Shape other, float degrees)
        {
            double a = degrees * Math.PI / 180;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            foreach (P3 p in other.Points)
                Points.Add(new P3(p.X * cos + p.Z * sin, p.Y, p.Z * cos - p.X * sin));
            Paints.AddRange(other.Paints);
            return this;
        }

        /// <summary>A tube or cone from one point to another, closed at both ends.</summary>
        public Shape Tube(P3 from, P3 to, float r0, float r1, Paint paint, int sides = 10)
        {
            P3 axis = (to - from).Unit;
            P3 u = P3.Cross(axis, Math.Abs(axis.Y) < 0.9f ? new P3(0, 1, 0) : new P3(1, 0, 0)).Unit;
            P3 w = P3.Cross(axis, u);
            P3 middle = (from + to) * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                P3 d0 = Round(u, w, i, sides), d1 = Round(u, w, i + 1, sides);
                P3 a = from + d0 * r0, b = from + d1 * r0, c = to + d1 * r1, d = to + d0 * r1;
                Face(a, b, c, middle, paint);
                Face(a, c, d, middle, paint);
                Face(from, a, b, middle, paint);
                Face(to, c, d, middle, paint);
            }
            return this;
        }

        private static P3 Round(P3 u, P3 w, int i, int sides)
        {
            double angle = 2 * Math.PI * (i % sides) / sides;
            return u * (float)Math.Cos(angle) + w * (float)Math.Sin(angle);
        }

        /// <summary>A bent bar through the points, its thickness going from r0 to r1.</summary>
        public Shape Bend(P3[] path, float r0, float r1, Paint paint, Paint last, int sides = 8)
        {
            for (int i = 0; i + 1 < path.Length; i++)
            {
                float a = r0 + (r1 - r0) * i / (path.Length - 1), b = r0 + (r1 - r0) * (i + 1) / (path.Length - 1);
                Tube(path[i], path[i + 1], a, b, i >= path.Length - 3 ? last : paint, sides);
            }
            return this;
        }

        /// <summary>A ring around the x axis (or, turned, around the y axis).</summary>
        public Shape Ring(P3 centre, float radius, float thickness, Paint paint, bool turned = false, float stretch = 1f, int parts = 10)
        {
            for (int i = 0; i < parts; i++)
                Tube(centre + On(i, parts, radius, turned, stretch), centre + On(i + 1, parts, radius, turned, stretch), thickness, thickness, paint, 6);
            return this;
        }

        /// <summary>Adds a triangle that faces along the given direction.</summary>
        private void Facing(P3 a, P3 b, P3 c, P3 way, Paint paint) => Face(a, b, c, (a + b + c) * (1f / 3f) - way, paint);

        /// <summary>
        /// A solid turned on a lathe: pairs of distance along the axis and radius. Going back along the axis makes the
        /// inside of a hollow, so barrels are really open.
        /// </summary>
        public Shape Lathe(P3 from, P3 axis, Paint paint, int sides, params float[] profile)
        {
            axis = axis.Unit;
            P3 u = P3.Cross(axis, Math.Abs(axis.Y) < 0.9f ? new P3(0, 1, 0) : new P3(1, 0, 0)).Unit;
            P3 w = P3.Cross(axis, u);
            for (int k = 0; k + 3 < profile.Length; k += 2)
            {
                float z0 = profile[k], r0 = profile[k + 1], z1 = profile[k + 2], r1 = profile[k + 3];
                for (int i = 0; i < sides; i++)
                {
                    P3 d0 = Round(u, w, i, sides), d1 = Round(u, w, i + 1, sides);
                    P3 a = from + axis * z0 + d0 * r0, b = from + axis * z0 + d1 * r0, c = from + axis * z1 + d1 * r1, d = from + axis * z1 + d0 * r1;
                    P3 way = (d0 + d1) * (0.5f * (z1 - z0)) - axis * (r1 - r0);
                    Facing(a, b, c, way, paint);
                    Facing(a, c, d, way, paint);
                }
            }
            return this;
        }

        /// <summary>An outline seen from the side, as pairs of z and y, made into a plate with bevelled edges.</summary>
        public Shape Plate(float x, float half, float bevel, Paint paint, params float[] outline)
        {
            int n = outline.Length / 2;
            var full = new P3[n];
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                full[i] = new P3(0, outline[i * 2 + 1], outline[i * 2]);
                int j = (i + 1) % n;
                area += outline[i * 2] * outline[j * 2 + 1] - outline[j * 2] * outline[i * 2 + 1];
            }
            if (area < 0)
                Array.Reverse(full);
            var outer = new P3[n];
            for (int i = 0; i < n; i++)
            {
                P3 e = (full[(i + 1) % n] - full[i]).Unit;
                outer[i] = new P3(0, -e.Z, e.Y);
            }
            var small = new P3[n];
            for (int i = 0; i < n; i++)
            {
                P3 before = outer[(i + n - 1) % n], sum = before + outer[i];
                small[i] = full[i] - sum * (bevel / Math.Max(0.5f, 1f + P3.Dot(before, outer[i])));
            }
            P3 right = new P3(1, 0, 0), centre = new P3(x, 0, 0);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                P3 edge = right * (half - bevel);
                Quad(centre + full[i] - edge, centre + full[j] - edge, centre + full[j] + edge, centre + full[i] + edge, outer[i], paint);
                foreach (float side in new[] { -1f, 1f })
                    Quad(centre + full[i] + edge * side, centre + full[j] + edge * side, centre + small[j] + right * (half * side), centre + small[i] + right * (half * side), outer[i] + right * side, paint);
            }
            foreach (int[] t in Cut(small))
                foreach (float side in new[] { -1f, 1f })
                {
                    P3 away = centre + right * (half * side);
                    Facing(away + small[t[0]], away + small[t[1]], away + small[t[2]], right * side, paint);
                }
            return this;
        }

        private void Quad(P3 a, P3 b, P3 c, P3 d, P3 way, Paint paint)
        {
            Facing(a, b, c, way, paint);
            Facing(a, c, d, way, paint);
        }

        /// <summary>Cuts an outline that may have inward corners into triangles.</summary>
        private static List<int[]> Cut(P3[] p)
        {
            var left = new List<int>();
            for (int i = 0; i < p.Length; i++)
                left.Add(i);
            var cut = new List<int[]>();
            while (left.Count > 3)
            {
                int ear = -1;
                for (int i = 0; i < left.Count && ear < 0; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Turn(p[a], p[b], p[c]) <= 0)
                        continue;
                    bool free = true;
                    foreach (int k in left)
                        if (k != a && k != b && k != c && Turn(p[a], p[b], p[k]) >= 0 && Turn(p[b], p[c], p[k]) >= 0 && Turn(p[c], p[a], p[k]) >= 0)
                            free = false;
                    if (free)
                        ear = i;
                }
                if (ear < 0)
                    throw new InvalidOperationException("outline crosses itself");
                cut.Add(new[] { left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count] });
                left.RemoveAt(ear);
            }
            cut.Add(left.ToArray());
            return cut;
        }

        private static float Turn(P3 a, P3 b, P3 c) => (b.Z - a.Z) * (c.Y - a.Y) - (b.Y - a.Y) * (c.Z - a.Z);

        /// <summary>A smooth bar along a path in the plane x = const; wide is its thickness sideways against that in the plane.</summary>
        public Shape Sweep(P3[] path, float[] radius, float wide, Paint paint, int sides = 10)
        {
            P3 right = new P3(1, 0, 0);
            for (int k = 0; k + 1 < path.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    P3 a = path[k] + Rim(path, k, i, sides, radius, wide), b = path[k] + Rim(path, k, i + 1, sides, radius, wide);
                    P3 c = path[k + 1] + Rim(path, k + 1, i + 1, sides, radius, wide), d = path[k + 1] + Rim(path, k + 1, i, sides, radius, wide);
                    P3 middle = (path[k] + path[k + 1]) * 0.5f;
                    Face(a, b, c, middle, paint);
                    Face(a, c, d, middle, paint);
                    if (k == 0)
                        Face(path[0], a, b, middle, paint);
                    if (k + 2 == path.Length)
                        Face(path[k + 1], c, d, middle, paint);
                }
            return this;
        }

        private static P3 Rim(P3[] path, int k, int i, int sides, float[] radius, float wide)
        {
            P3 along = (path[Math.Min(k + 1, path.Length - 1)] - path[Math.Max(k - 1, 0)]).Unit;
            var across = new P3(0, along.Z, -along.Y);
            float r = radius[0] + (radius[radius.Length - 1] - radius[0]) * k / (path.Length - 1);
            if (radius.Length == path.Length)
                r = radius[k];
            double angle = 2 * Math.PI * (i % sides) / sides;
            return new P3(1, 0, 0) * (r * wide * (float)Math.Cos(angle)) + across * (r * (float)Math.Sin(angle));
        }

        private static P3 On(int i, int parts, float radius, bool turned, float stretch)
        {
            double angle = 2 * Math.PI * i / parts;
            float side = (float)Math.Sin(angle) * radius, along = (float)Math.Cos(angle) * radius * stretch;
            return turned ? new P3(side, 0, along) : new P3(0, side, along);
        }
    }
}
