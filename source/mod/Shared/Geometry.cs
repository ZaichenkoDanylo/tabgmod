using System;
using System.Collections.Generic;

namespace HungerGames
{
    /// <summary>Minimal vector, so the arena can be generated and tested without Unity.</summary>
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, float f) => new V3(a.X * f, a.Y * f, a.Z * f);
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Normalized { get { float l = Length; return l < 1e-6f ? new V3(0, 1, 0) : this * (1f / l); } }
    }

    public enum Mat { Grass, DarkGrass, Dirt, Sand, Stone, Bricks, Log, Planks, Leaves, Pine, Gold, Hay, Cloth, Water, Roof, Crop, Glass, Barrier,
        Snow, SnowPath, SnowBrick, Ice, Red, Green, Blue, White, Coal, Carrot, Deer, Wire,
        /// <summary>These shine by themselves; the coloured ones twinkle.</summary>
        GlowRed, GlowGold, GlowGreen, GlowBlue, GlowWarm }

    /// <summary>What a surface is for: the ground, something solid on it, or decoration you walk through.</summary>
    public enum Kind { Ground, Solid, Soft }

    /// <summary>Flat-shaded triangles of one material and kind.</summary>
    public sealed class Part
    {
        public Mat Mat;
        public Kind Kind;
        public readonly List<V3> Vertices = new List<V3>();
        public readonly List<V3> Normals = new List<V3>();
        public readonly List<float> Uv = new List<float>();
        public readonly List<int> Triangles = new List<int>();
    }

    public sealed class Builder
    {
        public readonly List<Part> Parts = new List<Part>();

        private Part Get(Mat mat, Kind kind)
        {
            foreach (Part p in Parts)
                if (p.Mat == mat && p.Kind == kind)
                    return p;
            var part = new Part { Mat = mat, Kind = kind };
            Parts.Add(part);
            return part;
        }

        /// <summary>A quad whose front is where Cross(b - a, c - a) points. UVs are metres.</summary>
        public void Quad(Mat mat, Kind kind, V3 a, V3 b, V3 c, V3 d)
        {
            float u = (b - a).Length, v = (d - a).Length;
            Tri(mat, kind, a, b, c, 0, 0, u, 0, u, v);
            Tri(mat, kind, a, c, d, 0, 0, u, v, 0, v);
        }

        public void Tri(Mat mat, Kind kind, V3 a, V3 b, V3 c, float ua, float va, float ub, float vb, float uc, float vc)
        {
            V3 n = V3.Cross(b - a, c - a);
            if (n.Length < 1e-6f)
                return;
            n = n.Normalized;
            Add(mat, kind, a, b, c, n, n, n, ua, va, ub, vb, uc, vc);
        }

        /// <summary>A piece of a round surface, with the direction of each corner. The texture lies on it from above.</summary>
        public void Smooth(Mat mat, Kind kind, V3 a, V3 b, V3 c, V3 na, V3 nb, V3 nc)
        {
            if (V3.Cross(b - a, c - a).Length > 1e-6f)
                Add(mat, kind, a, b, c, na, nb, nc, a.X, a.Z, b.X, b.Z, c.X, c.Z);
        }

        private void Add(Mat mat, Kind kind, V3 a, V3 b, V3 c, V3 na, V3 nb, V3 nc, float ua, float va, float ub, float vb, float uc, float vc)
        {
            Part p = Get(mat, kind);
            int i = p.Vertices.Count;
            p.Vertices.Add(a); p.Vertices.Add(b); p.Vertices.Add(c);
            p.Normals.Add(na); p.Normals.Add(nb); p.Normals.Add(nc);
            p.Uv.Add(ua); p.Uv.Add(va); p.Uv.Add(ub); p.Uv.Add(vb); p.Uv.Add(uc); p.Uv.Add(vc);
            p.Triangles.Add(i); p.Triangles.Add(i + 1); p.Triangles.Add(i + 2);
        }

        /// <summary>A box of full size (w, h, d), turned by yaw, then tilted by pitch (degrees, + lifts the +z end).</summary>
        public void Box(Mat mat, Kind kind, V3 centre, float w, float h, float d, float yaw = 0, float pitch = 0)
        {
            Frame f = new Frame(centre, yaw, pitch);
            V3 x = f.Right * (w / 2), y = f.Up * (h / 2), z = f.Forward * (d / 2);
            Face(mat, kind, centre + z, x, y); Face(mat, kind, centre - z, y, x);
            Face(mat, kind, centre + x, y, z); Face(mat, kind, centre - x, z, y);
            Face(mat, kind, centre + y, z, x); Face(mat, kind, centre - y, x, z);
        }

        private void Face(Mat mat, Kind kind, V3 c, V3 u, V3 v) => Quad(mat, kind, c - u - v, c + u - v, c + u + v, c - u + v);

        /// <summary>An upright prism from radius r0 at the base to r1 at the top.</summary>
        public void Prism(Mat mat, Kind kind, V3 at, float r0, float r1, float height, int sides, bool top = true)
        {
            for (int i = 0; i < sides; i++)
            {
                V3 a = Round(at, r0, 0, i, sides), b = Round(at, r0, 0, i + 1, sides);
                V3 c = Round(at, r1, height, i + 1, sides), d = Round(at, r1, height, i, sides);
                Quad(mat, kind, a, b, c, d);
                if (top && r1 > 0.01f)
                    Tri(mat, kind, new V3(at.X, at.Y + height, at.Z), d, c, 0, 0, r1, 0, 0, r1);
            }
        }

        /// <summary>A wall around a circle, seen (and solid) from both sides.</summary>
        public void Tube(Mat mat, Kind kind, V3 at, float r, float height, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                V3 a = Round(at, r, 0, i, sides), b = Round(at, r, 0, i + 1, sides);
                V3 c = Round(at, r, height, i + 1, sides), d = Round(at, r, height, i, sides);
                Quad(mat, kind, a, d, c, b);
                Quad(mat, kind, a, b, c, d);
            }
        }

        /// <summary>The glass tube that holds a player on a pedestal until the start.</summary>
        public void Cage(V3 top)
        {
            // A pedestal is narrower than the tube, so the tube has a floor of its own, thick enough that no limb slips
            // through, and its walls reach below that. Its top is a little lower than the pedestal's.
            const float deep = 0.6f;
            var under = new V3(top.X, top.Y - deep, top.Z);
            Tube(Mat.Glass, Kind.Solid, under, 1.25f, 3.6f + deep, 10);
            Tube(Mat.Barrier, Kind.Solid, under, 1.4f, 3.6f + deep, 10);
            foreach (float down in new[] { 0.03f, 0.3f, deep })
                for (int i = 0; i < 10; i++)
                {
                    var middle = new V3(top.X, top.Y - down, top.Z);
                    V3 a = Round(middle, 1.4f, 0, i, 10), b = Round(middle, 1.4f, 0, i + 1, 10);
                    Mat mat = down < 0.1f ? Mat.Glass : Mat.Barrier;
                    Tri(mat, Kind.Solid, middle, a, b, 0, 0, 1, 0, 1, 1);
                    Tri(mat, Kind.Solid, middle, b, a, 0, 0, 1, 0, 1, 1);
                }
            Prism(Mat.Glass, Kind.Solid, new V3(top.X, top.Y + 3.6f, top.Z), 1.25f, 1.25f, 0.1f, 10);
        }

        /// <summary>Clockwise from north (+z), like Unity's yaw.</summary>
        public static V3 Round(V3 at, float r, float up, int i, int n)
        {
            double a = i * Math.PI * 2 / n;
            return new V3(at.X + (float)Math.Sin(a) * r, at.Y + up, at.Z + (float)Math.Cos(a) * r);
        }
    }

    public struct Frame
    {
        public V3 Origin, Right, Up, Forward;
        public float Yaw;

        public Frame(V3 origin, float yaw, float pitch = 0)
        {
            double a = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
            Yaw = yaw;
            Origin = origin;
            Right = new V3((float)Math.Cos(a), 0, -(float)Math.Sin(a));
            var flat = new V3((float)Math.Sin(a), 0, (float)Math.Cos(a));
            Forward = flat * (float)Math.Cos(p) + new V3(0, (float)Math.Sin(p), 0);
            Up = V3.Cross(Forward, Right);
        }

        public V3 At(float x, float y, float z) => Origin + Right * x + Up * y + Forward * z;
    }

    /// <summary>Own generator: server and clients must build exactly the same arena from a seed.</summary>
    public sealed class Rng
    {
        private uint _s;
        public Rng(int seed) { _s = (uint)seed * 2654435761u ^ 0x9E3779B9u; if (_s == 0) _s = 1; }
        public uint Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
        public float Value => (Next() & 0xFFFFFF) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Value;
    }
}
