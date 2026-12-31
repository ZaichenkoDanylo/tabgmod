using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.MapImport
{
    /// <summary>Fewer triangles: corners snap to a grid, coarser where a mesh is finer than the mod needs.</summary>
    public static class Thinner
    {
        private static readonly double[] Grids = { 1 / 128.0, 1 / 64.0, 1 / 32.0, 1 / 16.0, 1 / 8.0, 1 / 4.0 };

        public static List<Triangle> Thin(List<List<Triangle>> meshes, int budget)
        {
            var levels = meshes.AsParallel().AsOrdered().Select(m => Grids.Select(g => Snap(m, g)).ToArray()).ToList();
            double[] area = meshes.Select(m => m.Sum(t => t.Cross.Length) / 2).ToArray();
            // How many triangles a square metre may have, lowered until all fits.
            for (double dense = 400; ; dense /= 1.5)
            {
                var chosen = levels.Select((of, i) => of.FirstOrDefault(l => l.Count <= Math.Max(60, area[i] * dense)) ?? of[of.Length - 1]).ToList();
                if (chosen.Sum(l => l.Count) <= budget || dense < 0.05)
                    return chosen.SelectMany(l => l).ToList();
            }
        }

        public static List<Triangle> Snap(List<Triangle> mesh, double grid)
        {
            Vec To(Vec v) => new Vec(Math.Round(v.X / grid) * grid, Math.Round(v.Y / grid) * grid, Math.Round(v.Z / grid) * grid);
            var seen = new HashSet<(Vec, Vec, Vec)>();
            var result = new List<Triangle>();
            foreach (Triangle t in mesh)
            {
                var n = new Triangle { A = To(t.A), B = To(t.B), C = To(t.C), UvA = t.UvA, UvB = t.UvB, UvC = t.UvC, Look = t.Look, Back = t.Back };
                if (n.Cross.Length < 1e-9)
                    continue;
                // The same triangle whichever corner comes first.
                var id = Less(n.A, n.B) && Less(n.A, n.C) ? (n.A, n.B, n.C) : Less(n.B, n.C) && Less(n.B, n.A) ? (n.B, n.C, n.A) : (n.C, n.A, n.B);
                if (seen.Add(id))
                    result.Add(n);
            }
            return result;
        }

        private static bool Less(Vec a, Vec b) => a.X != b.X ? a.X < b.X : a.Y != b.Y ? a.Y < b.Y : a.Z < b.Z;
    }
}
