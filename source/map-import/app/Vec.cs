using System;

namespace HungerGames.MapImport
{
    public struct Vec
    {
        public double X, Y, Z;
        public Vec(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec operator +(Vec a, Vec b) => new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec operator -(Vec a, Vec b) => new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec operator *(Vec a, double k) => new Vec(a.X * k, a.Y * k, a.Z * k);
        public static double Dot(Vec a, Vec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vec Cross(Vec a, Vec b) => new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public double Length => Math.Sqrt(Dot(this, this));
    }

    public struct Uv
    {
        public float U, V;
        public Uv(double u, double v) { U = (float)u; V = (float)v; }
        public bool Near(Uv o) => Math.Abs(U - o.U) < 0.002f && Math.Abs(V - o.V) < 0.002f;
    }

    /// <summary>
    /// A triangle in the mod's axes: metres, x east, y up, z north. It is seen, and solid, from the side
    /// where cross(B - A, C - A) points.
    /// </summary>
    public struct Triangle
    {
        public Vec A, B, C;
        /// <summary>Where the corners lie on the texture; v counts downwards from the picture's top.</summary>
        public Uv UvA, UvB, UvC;
        public int Look;
        /// <summary>The other side of a leaf or a fence, which are seen from both.</summary>
        public bool Back;
        public Triangle Turned => new Triangle { A = A, B = C, C = B, UvA = UvA, UvB = UvC, UvC = UvB, Look = Look, Back = !Back };
        public Vec Cross => Vec.Cross(B - A, C - A);
    }
}
