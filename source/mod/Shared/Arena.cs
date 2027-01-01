using System;
using System.Collections.Generic;

namespace HungerGames
{
    public enum Tier { Cornucopia, Chest, Ground, Scattered,
        /// <summary>On the floor of a building.</summary>
        Indoors }

    /// <summary>A chest that players open.</summary>
    public struct ChestSpot
    {
        /// <summary>The middle of its bottom.</summary>
        public V3 At;
        /// <summary>Where its front points: 0 east, 1 west, 2 south, 3 north.</summary>
        public int Facing;
        /// <summary>Where its things fall out: beside it, or on it if there is no room.</summary>
        public V3 Out;
        /// <summary>One of those in the middle, with the best things.</summary>
        public bool Centre;
    }

    public struct LootSpot
    {
        public V3 At;
        public Tier Tier;
    }

    /// <summary>
    /// The arena: a floating island with the Cornucopia in the middle, start pedestals around it and
    /// a landmark in every direction. Coordinates are relative to the arena's centre; +z is north.
    /// </summary>
    public sealed partial class Arena : ILayout
    {
        public const float Radius = 110f;
        public const int Pedestals = 32;
        public const float PedestalRing = 34f;
        public const float PedestalTop = 0.7f;
        private const float Edge = 114f;

        public readonly Builder World = new Builder();
        /// <summary>The glass tubes that hold players on their pedestals until the start.</summary>
        public readonly Builder Cages = new Builder();
        public List<V3> Starts { get; } = new List<V3>();
        public List<LootSpot> Loot { get; } = new List<LootSpot>();
        /// <summary>Those in the middle. The others are part of the mesh; their loot lies on them.</summary>
        public List<ChestSpot> Chests { get; } = new List<ChestSpot>();

        public MapStyle Style => MapStyle.HungerGames;

        private readonly Rng _rng;
        private readonly int _seed;
        private readonly float _ox, _oz;
        private readonly List<float[]> _flat = new List<float[]>();   // x, z, radius, height
        private readonly List<float[]> _taken = new List<float[]>();  // x, z, radius

        public Arena(int seed)
        {
            _seed = seed;
            _rng = new Rng(seed);
            _ox = _rng.Range(0, 500);
            _oz = _rng.Range(0, 500);

            Flatten(70, 2, 25);      // east: village
            Flatten(-70, 0, 17);     // west: castle ruin
            Flatten(0, 76, 14);      // north: camp in the forest
            Flatten(56, -56, 18);    // south-east: farm
            Flatten(52, 56, 11);     // north-east: stone circle
            Flatten(-54, 54, 10);    // north-west: lookout
            Flatten(-54, -56, 11);   // south-west: rocks
            Flatten(17, -62, 6, 2.2f); // south: fisher's hut

            Ground();
            Paths();
            Cornucopia();
            StartRing();
            Village();
            Ruin();
            Camp();
            Farm();
            StoneCircle();
            Lookout();
            Rocks();
            Lake();
            Border();
            Decorate();
            Forest();
            Drifts();
        }

        // ------------------------------------------------------------------ ground

        private void Flatten(float x, float z, float r, float highest = 99)
        {
            _flat.Add(new[] { x, z, r, Math.Min(highest, Math.Max(0.4f, Hills(x, z))) });
            _taken.Add(new[] { x, z, r });
        }

        private static float Smooth(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        private static float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)z * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private float Noise(float x, float z, float size)
        {
            x = x / size + _ox; z = z / size + _oz;
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float fx = Smooth(x - ix), fz = Smooth(z - iz);
            float a = Hash(ix, iz) + (Hash(ix + 1, iz) - Hash(ix, iz)) * fx;
            float b = Hash(ix, iz + 1) + (Hash(ix + 1, iz + 1) - Hash(ix, iz + 1)) * fx;
            return a + (b - a) * fz;
        }

        private float Hills(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            return (Noise(x, z, 34) * 7f + Noise(x, z, 13) * 1.6f - 1f) * Smooth((r - 38) / 26);
        }

        /// <summary>The ground's height at a point.</summary>
        public float Height(float x, float z)
        {
            if (_bare)
                return 0;
            float h = Hills(x, z);
            foreach (float[] f in _flat)
            {
                float d = Dist(x, z, f[0], f[1]);
                h += (f[3] - h) * (1 - Smooth((d - f[2]) / 9));
            }
            // The lake's bowl.
            float lake = Dist(x, z, -6, -72);
            h += (LakeY - 1.1f - h) * (1 - Smooth((lake - 12) / 9));
            // The shore meets the jetty.
            h += (LakeY + 0.35f - h) * (1 - Smooth((Dist(x, z, 13, -71.4f) - 3.2f) / 5f));
            return h;
        }

        private const float LakeY = 0.5f;

        private static float Dist(float x, float z, float x2, float z2) => (float)Math.Sqrt((x - x2) * (x - x2) + (z - z2) * (z - z2));

        private V3 On(float x, float z, float up = 0) => new V3(x, Height(x, z) + up, z);

        private bool OnPath(float x, float z, float width)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r < 12 || r > 100)
                return false;
            float wave = (float)Math.Sin(r / 9) * 1.5f;
            return Math.Abs(x + wave) < width && z > -52 || Math.Abs(z + wave) < width;
        }

        private Mat Surface(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            if (r < 13) return Mat.Stone;
            return Mat.Snow;
        }

        private void Ground()
        {
            const int sectors = 288;
            const float step = 1f;
            int rings = (int)(Edge / step);
            var at = new V3[rings + 1, sectors];
            var normal = new V3[rings + 1, sectors];
            for (int k = 0; k <= rings; k++)
                for (int i = 0; i < sectors; i++)
                {
                    at[k, i] = Polar(k * step, i, sectors);
                    normal[k, i] = GroundNormal(at[k, i].X, at[k, i].Z);
                }
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < sectors; i++)
                {
                    int j = (i + 1) % sectors;
                    V3 a = at[k, i], b = at[k + 1, i], c = at[k + 1, j], d = at[k, j];
                    Mat m = Surface((a.X + c.X) / 2, (a.Z + c.Z) / 2);
                    World.Smooth(m, Kind.Ground, a, b, c, normal[k, i], normal[k + 1, i], normal[k + 1, j]);
                    World.Smooth(m, Kind.Ground, a, c, d, normal[k, i], normal[k + 1, j], normal[k, j]);
                }
            // The island's underside, only to look at from below.
            float[] radii = { Edge, 98, 74, 42, 12, 0 };
            float[] depth = { 0, -14, -27, -48, -66, -72 };
            for (int k = 0; k + 1 < radii.Length; k++)
                for (int i = 0; i < 48; i++)
                {
                    V3 a = Under(radii[k], depth[k], i), b = Under(radii[k], depth[k], i + 1);
                    V3 c = Under(radii[k + 1], depth[k + 1], i + 1), d = Under(radii[k + 1], depth[k + 1], i);
                    World.Quad(k == 0 ? Mat.Dirt : Mat.Stone, Kind.Soft, a, d, c, b);
                }
        }

        private V3 Polar(float r, int i, int n)
        {
            V3 p = Builder.Round(new V3(0, 0, 0), r, 0, i % n, n);
            p.Y = Height(p.X, p.Z);
            return p;
        }

        private V3 Under(float r, float y, int i)
        {
            i %= 48;
            float wobble = r >= Edge || r <= 0 ? 0 : (Hash(i, (int)y) - 0.5f) * 10;
            V3 p = Builder.Round(new V3(0, 0, 0), r + wobble, y + wobble, i, 48);
            if (r >= Edge)
                p.Y = Height(p.X, p.Z);
            return p;
        }

        // ------------------------------------------------------------------ the middle

        private void Cornucopia()
        {
            _taken.Add(new float[] { 0, 0, 40 });
            World.Prism(Mat.Bricks, Kind.Solid, new V3(0, -0.5f, 0), 12.5f, 12.2f, 0.65f, 32);
            // The horn: rings along a curved spine, from the mouth (south) to the curled tail.
            const int n = 14, sides = 14;
            var outer = new V3[n + 1, sides + 1];
            var inner = new V3[n + 1, sides + 1];
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n;
                float r = 2.7f * (float)Math.Pow(1 - t, 0.75) + 0.12f;
                float z = -5.5f + 13f * t - 2.5f * t * t * t;
                float y = 1.9f + 4.6f * t * t * t;
                float slope = (float)Math.Atan2(13.8 * t * t, 13 - 7.5 * t * t);
                for (int i = 0; i <= sides; i++)
                {
                    double a = (i % sides) * Math.PI * 2 / sides;
                    float x = (float)Math.Sin(a), up = (float)Math.Cos(a);
                    V3 Ring(float rr) => new V3(x * rr, y + up * rr * (float)Math.Cos(slope), z - up * rr * (float)Math.Sin(slope));
                    outer[k, i] = Ring(r);
                    inner[k, i] = Ring(Math.Max(0.02f, r - 0.18f));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                for (int k = 0; k < n; k++)
                {
                    Mat m = k % 4 == 0 ? Mat.Hay : Mat.Gold;
                    World.Quad(m, Kind.Solid, outer[k, i], outer[k + 1, i], outer[k + 1, i + 1], outer[k, i + 1]);
                    World.Quad(Mat.Gold, Kind.Solid, inner[k, i], inner[k, i + 1], inner[k + 1, i + 1], inner[k + 1, i]);
                    // Snow lies along its back.
                    if (i < 2 || i >= sides - 2)
                    {
                        V3 Up(int kk, int ii) => outer[kk, ii] + new V3(0, ii == 2 || ii == sides - 2 ? 0.01f : 0.13f, 0);
                        World.Quad(Mat.Snow, Kind.Soft, Up(k, i), Up(k + 1, i), Up(k + 1, i + 1), Up(k, i + 1));
                    }
                }
                World.Quad(Mat.Gold, Kind.Solid, outer[0, i], outer[0, i + 1], inner[0, i + 1], inner[0, i]);
                Bulb(outer[0, i] + new V3(0, 0, -0.1f), Lights[i % 4], 0.11f);
            }
            for (int i = 0; i < 6; i++)
                AddLoot((i % 2 == 0 ? -1 : 1) * (0.8f - i * 0.1f), 0.4f, -4.6f + i * 0.8f, Tier.Cornucopia);
            // Spilling out of the mouth, and chests all around.
            for (int i = 0; i < 8; i++)
                AddLoot(-3.5f + i, 0.4f, -7.2f - (i % 3) * 1.1f, Tier.Cornucopia);
            for (int i = 0; i < 6; i++)
            {
                V3 p = Builder.Round(new V3(0, 0, 0), 9.8f, 0.15f, i, 6);
                bool eastOrWest = Math.Abs(p.X) > Math.Abs(p.Z);
                int facing = eastOrWest ? (p.X > 0 ? 0 : 1) : p.Z > 0 ? 3 : 2;
                V3 ahead = eastOrWest ? new V3(p.X > 0 ? 0.95f : -0.95f, 0.35f, 0) : new V3(0, 0.35f, p.Z > 0 ? 0.95f : -0.95f);
                Chests.Add(new ChestSpot { At = p, Facing = facing, Out = p + ahead, Centre = true });
                // The players' games draw it; here is what makes it solid.
                World.Box(Mat.Barrier, Kind.Solid, p + new V3(0, 0.4375f, 0), 0.875f, 0.875f, 0.875f);
            }
            // Four crates as the only cover.
            for (int i = 0; i < 4; i++)
            {
                V3 p = Builder.Round(new V3(0, 0, 0), 7f, 0, i * 2 + 1, 8);
                Snowy(Mat.Planks, new V3(p.X, 0.85f, p.Z), 1.5f, 1.4f, 1.5f, 45 + i * 20, 0, 0.12f);
            }
        }

        private void StartRing()
        {
            for (int i = 0; i < Pedestals; i++)
            {
                V3 p = Builder.Round(new V3(0, 0, 0), PedestalRing, 0, i, Pedestals);
                p.Y = Height(p.X, p.Z);
                World.Prism(Mat.Stone, Kind.Solid, new V3(p.X, p.Y - 0.5f, p.Z), 1.5f, 1.25f, PedestalTop + 0.4f, 12);
                World.Prism(Mat.Gold, Kind.Solid, new V3(p.X, p.Y + PedestalTop - 0.1f, p.Z), 1.1f, 1.1f, 0.1f, 12);
                var top = new V3(p.X, p.Y + PedestalTop, p.Z);
                Starts.Add(top);
                Cages.Cage(top);
            }
        }

        // ------------------------------------------------------------------ landmarks

        private void AddLoot(float x, float y, float z, Tier tier) => Loot.Add(new LootSpot { At = new V3(x, y, z), Tier = tier });

        /// <summary>A present with one drop on its lid.</summary>
        private void Chest(V3 at, float yaw)
        {
            Gift(at, 1.15f, 0.72f, 0.8f, yaw, false);
            AddLoot(at.X, at.Y + 0.95f, at.Z, Tier.Chest);
        }

        /// <summary>One storey with a door in the front (+z), windows on the sides and a gabled roof.</summary>
        private void House(float x, float z, float yaw, float w, float d, Mat walls, bool roof = true)
        {
            var f = new Frame(On(x, z), yaw);
            const float h = 3.2f, t = 0.3f;
            void Wall(float cx, float cy, float cz, float sx, float sy, float sz) => World.Box(walls, Kind.Solid, f.At(cx, cy, cz), sx, sy, sz, yaw);
            World.Box(Mat.Planks, Kind.Solid, f.At(0, -0.45f, 0), w, 1.1f, d, yaw);
            float side = (w - 2.2f) / 2;
            Wall(-(w - side) / 2, h / 2, d / 2 - t / 2, side, h, t);
            Wall((w - side) / 2, h / 2, d / 2 - t / 2, side, h, t);
            Wall(0, h - 0.25f, d / 2 - t / 2, 2.2f, 0.5f, t);
            Wall(0, h / 2, -d / 2 + t / 2, w, h, t);
            foreach (int s in new[] { -1, 1 })
            {
                float wx = s * (w / 2 - t / 2), seg = (d - 1.6f) / 2;
                Wall(wx, h / 2, (d - seg) / 2, t, h, seg);
                Wall(wx, h / 2, -(d - seg) / 2, t, h, seg);
                Wall(wx, 0.55f, 0, t, 1.1f, 1.6f);
                Wall(wx, h - 0.35f, 0, t, 0.7f, 1.6f);
            }
            if (roof)
            {
                float half = w / 2 + 0.5f, rise = half * 0.7f, deep = d / 2 + 0.5f;
                V3 l0 = f.At(-half, h - 0.1f, deep), l1 = f.At(-half, h - 0.1f, -deep);
                V3 r0 = f.At(half, h - 0.1f, deep), r1 = f.At(half, h - 0.1f, -deep);
                V3 p0 = f.At(0, h + rise, deep), p1 = f.At(0, h + rise, -deep);
                TwoSided(Mat.Roof, l0, p0, p1, l1);
                TwoSided(Mat.Roof, p0, r0, r1, p1);
                foreach (float gz in new[] { d / 2, -d / 2 })
                {
                    V3 a = f.At(-w / 2, h - 0.1f, gz), b = f.At(w / 2, h - 0.1f, gz), c = f.At(0, h + rise * 0.93f, gz);
                    World.Tri(walls, Kind.Solid, a, b, c, 0, 0, w, 0, w / 2, rise);
                    World.Tri(walls, Kind.Solid, b, a, c, 0, 0, w, 0, w / 2, rise);
                }
            }
            if (roof)
                HouseSnow(f, w, d, h, yaw);
            // The floor is 0.1 m above the ground around it.
            Chest(f.At(w / 2 - 1.2f, 0.1f, -d / 2 + 1.1f), yaw);
        }

        /// <summary>Snow on the roof, icicles and lights along its edges, a chimney, a wreath over the door and a small tree inside.</summary>
        private void HouseSnow(Frame f, float w, float d, float h, float yaw)
        {
            float half = w / 2 + 0.5f, rise = half * 0.7f, deep = d / 2 + 0.5f;
            int salt = (int)(f.Origin.X * 3 + f.Origin.Z * 5) & 63;
            foreach (int s in new[] { -1, 1 })
            {
                // A thick slab on each side, a little over the edges and rounded towards them.
                V3 P(float along, float up, float z) => f.At(s * half * (1 - along), h - 0.1f + (rise + 0.1f) * along + up, z);
                float[] shares = { -0.03f, 0.03f, 0.35f, 0.7f, 1f }, thick = { 0.02f, 0.2f, 0.26f, 0.24f, 0.3f };
                for (int i = 0; i + 1 < shares.Length; i++)
                {
                    V3 a = P(shares[i], thick[i], deep + 0.06f), b = P(shares[i + 1], thick[i + 1], deep + 0.06f), c = P(shares[i + 1], thick[i + 1], -deep - 0.06f), e = P(shares[i], thick[i], -deep - 0.06f);
                    if (s < 0) World.Quad(Mat.Snow, Kind.Soft, a, b, c, e); else World.Quad(Mat.Snow, Kind.Soft, b, a, e, c);
                    // Its thickness, seen from the front and the back.
                    V3 a0 = P(shares[i], -0.03f, deep + 0.06f), b0 = P(shares[i + 1], -0.03f, deep + 0.06f), c0 = P(shares[i + 1], -0.03f, -deep - 0.06f), e0 = P(shares[i], -0.03f, -deep - 0.06f);
                    if (s < 0) { World.Quad(Mat.Snow, Kind.Soft, a0, b0, b, a); World.Quad(Mat.Snow, Kind.Soft, c0, e0, e, c); }
                    else { World.Quad(Mat.Snow, Kind.Soft, b0, a0, a, b); World.Quad(Mat.Snow, Kind.Soft, e0, c0, c, e); }
                }
                Icicles(P(0, 0, deep - 0.1f), P(0, 0, -deep + 0.1f), salt + s);
                Garland(f.At(s * (half + 0.04f), h - 0.12f, deep), f.At(s * (half + 0.04f), h - 0.12f, -deep), 0.12f, 0.4f, 0.075f);
                // Up along the gable over the door.
                Garland(f.At(s * half, h - 0.05f, deep + 0.1f), f.At(0, h + rise - 0.02f, deep + 0.1f), 0, 0.4f, 0.075f, s + 1);
            }
            Snowy(Mat.Bricks, f.At(w * 0.24f, h + rise * 0.75f, -d * 0.2f), 0.8f, 1.9f, 0.8f, yaw, 0, 0.2f);
            Wreath(f.At(0, h + 0.55f, d / 2 + 0.1f), yaw, 0.42f);
            World.Box(Mat.GlowWarm, Kind.Soft, f.At(1.4f, 2.2f, d / 2 + 0.16f), 0.2f, 0.3f, 0.2f, yaw);
            World.Box(Mat.Wire, Kind.Soft, f.At(1.4f, 2.39f, d / 2 + 0.14f), 0.28f, 0.07f, 0.28f, yaw);
            Decorated(f.At(-w / 2 + 1.05f, 0.1f, -d / 2 + 1.05f), 2f, 0.6f, 0.35f, 4, Kind.Soft, 8, 0.035f, 0.2f, 4);
        }

        private void TwoSided(Mat m, V3 a, V3 b, V3 c, V3 d)
        {
            World.Quad(m, Kind.Solid, a, b, c, d);
            World.Quad(m, Kind.Solid, a, d, c, b);
        }

        private void Village()
        {
            House(58, 12, 180, 7, 6, Mat.Planks);
            House(71, 16, 200, 8, 7, Mat.Bricks);
            House(84, 6, 270, 7, 6, Mat.Planks);
            House(76, -12, 340, 8, 6, Mat.Bricks);
            House(60, -11, 0, 6.5f, 6, Mat.Planks);
        }

        private void Ruin()
        {
            V3 c = On(-70, 0);
            // A square tower with a ramp around it up to the top.
            const float half = 4.5f, top = 7.5f;
            World.Box(Mat.Bricks, Kind.Solid, c + new V3(0, top / 2 - 0.5f, 0), half * 2, top + 1, half * 2);
            float run = half * 2, rise = top / 3f;
            for (int i = 0; i < 3; i++)
            {
                var f = new Frame(c, i * 90);
                float lift = i * rise;
                float len = (float)Math.Sqrt(run * run + rise * rise), pitch = (float)(Math.Atan2(rise, run) * 180 / Math.PI);
                World.Box(Mat.Stone, Kind.Solid, f.At(-half - 0.9f, lift + rise / 2 - 0.12f, 0), 1.8f, 0.3f, len, i * 90, pitch);
                World.Box(Mat.Stone, Kind.Solid, f.At(-half - 0.9f, lift + rise - 0.12f, half + 0.9f), 1.8f, 0.3f, 1.8f, i * 90);
            }
            // From the last landing onto the roof.
            World.Box(Mat.Stone, Kind.Solid, c + new V3(3.4f, top - 0.12f, -half - 0.9f), 2.2f, 0.3f, 1.8f);
            for (int i = 0; i < 4; i++)
            {
                var f = new Frame(c, i * 90);
                // Battlements; the gap at the end of the ramp stays open.
                for (int k = -1; k <= 1; k++)
                    if (!(i == 3 && k == -1))
                        Snowy(Mat.Bricks, f.At(-half + 0.2f, top + 0.5f, k * 3f), 0.4f, 1.0f, 1.6f, i * 90);
            }
            Cap(c + new V3(0, top / 2, 0), half * 2 - 0.1f, top, half * 2 - 0.1f, 0, 0, 0.05f);
            Chest(c + new V3(1.8f, top, -1.8f), 0);
            Chest(c + new V3(-1.5f, top, 1.5f), 90);
            // Broken curtain walls and pillars.
            for (int i = 0; i < 9; i++)
            {
                if (i % 9 == 2)
                    continue; // the gate, facing the middle
                V3 p = Builder.Round(c, 14, 0, i, 9);
                float h = 1.6f + Hash(i, 5) * 3f;
                Snowy(Mat.Bricks, new V3(p.X, c.Y + h / 2 - 0.4f, p.Z), 6f, h + 0.8f, 0.8f, i * 40, 0, 0.28f);
            }
            Chest(On(-79, -6), 30);
        }

        private void Camp()
        {
            V3 c = On(0, 76);
            for (int i = 0; i < 5; i++)
            {
                if (i == 2)
                    continue; // towards the path from the middle
                V3 p = Builder.Round(c, 8, 0, i, 5);
                var f = new Frame(p, i * 72 + 180);
                TwoSided(Mat.Cloth, f.At(-1.7f, 0, 2), f.At(0, 2.5f, 2), f.At(0, 2.5f, -2), f.At(-1.7f, 0, -2));
                TwoSided(Mat.Cloth, f.At(0, 2.5f, 2), f.At(1.7f, 0, 2), f.At(1.7f, 0, -2), f.At(0, 2.5f, -2));
                foreach (int s in new[] { -1, 1 })
                {
                    // Snow on both sides of the tent, thicker at the ridge.
                    V3 a = f.At(s * 1.25f, 0.75f, 2.05f), b = f.At(0, 2.72f, 2.05f), e = f.At(0, 2.72f, -2.05f), g = f.At(s * 1.25f, 0.75f, -2.05f);
                    if (s < 0) World.Quad(Mat.Snow, Kind.Soft, a, b, e, g); else World.Quad(Mat.Snow, Kind.Soft, b, a, g, e);
                    foreach (int end in new[] { -1, 1 })
                        World.Quad(Mat.Snow, Kind.Soft, f.At(s * 1.25f, 0.66f, end * 2.05f), f.At(0, 2.5f, end * 2.05f), f.At(0, 2.72f, end * 2.05f), f.At(s * 1.25f, 0.75f, end * 2.05f));
                    foreach (int end in new[] { -1, 1 })
                        World.Quad(Mat.Snow, Kind.Soft, f.At(0, 2.5f, end * 2.05f), f.At(s * 1.25f, 0.66f, end * 2.05f), f.At(s * 1.25f, 0.75f, end * 2.05f), f.At(0, 2.72f, end * 2.05f));
                }
                AddLoot(p.X, p.Y + 0.3f, p.Z, Tier.Chest);
            }
            for (int i = 0; i < 4; i++)
                World.Box(Mat.Log, Kind.Solid, c + new V3(0, 0.18f, 0), 0.35f, 0.35f, 1.8f, i * 45);
            // The fire still burns.
            for (int i = 0; i < 7; i++)
                Spike(i % 3 == 0 ? Mat.GlowGold : Mat.GlowWarm, Builder.Round(c, i == 0 ? 0 : 0.28f, 0.25f, i, 6), 0.2f, 0.55f + 0.5f * Hash(i, 71), 5);
            Snowy(Mat.Log, c + new V3(3, 0.3f, 0), 0.6f, 0.6f, 2.6f, 10, 0, 0.1f);
            Snowy(Mat.Log, c + new V3(-3, 0.3f, 0.4f), 0.6f, 0.6f, 2.6f, -15, 0, 0.1f);
        }

        private void Farm()
        {
            House(62, -64, 315, 9, 7, Mat.Log);
            for (int row = 0; row < 7; row++)
            {
                float z = -47 - row * 1.8f;
                Snowy(Mat.Dirt, On(49, z, 0.02f), 13, 0.3f, 0.9f, 0, 0, 0.07f);
                for (int i = 0; i < 12; i++)
                    
                {
                    World.Box(Mat.Crop, Kind.Soft, On(43.2f + i * 1.05f, z, 0.5f), 0.4f, 0.7f, 0.4f, i * 31 + row * 17);
                    Cap(On(43.2f + i * 1.05f, z, 0.5f), 0.4f, 0.7f, 0.4f, i * 31 + row * 17, 0, 0.12f);
                }
            }
            float[][] bales = { new[] { 64f, -48f, 0f }, new[] { 66f, -48.3f, 0f }, new[] { 65f, -48.1f, 1.3f }, new[] { 59f, -45f, 0f }, new[] { 46f, -64f, 0f } };
            foreach (float[] b in bales)
                Snowy(Mat.Hay, On(b[0], b[1], 0.65f + b[2]), 1.9f, 1.3f, 1.4f, b[0] * 7, 0, b[2] > 0 ? 0.2f : 0.1f);
            Chest(On(44, -67), 40);
        }

        private void StoneCircle()
        {
            V3 c = On(52, 56);
            for (int i = 0; i < 8; i++)
            {
                V3 p = Builder.Round(c, 7.5f, 0, i, 8);
                Snowy(Mat.Stone, new V3(p.X, p.Y + 1.9f, p.Z), 1.5f, 4.6f, 1.0f, i * 45);
                if (i % 2 == 0)
                {
                    V3 q = Builder.Round(c, 6.95f, 0, i * 2 + 1, 16);
                    Snowy(Mat.Stone, new V3(q.X, q.Y + 4.6f, q.Z), 7.2f, 0.8f, 1.2f, i * 45 + 22.5f, 0, 0.3f);
                }
            }
            World.Prism(Mat.Bricks, Kind.Solid, c - new V3(0, 0.3f, 0), 2.6f, 2.4f, 0.7f, 8);
            Chest(c + new V3(0, 0.4f, 0), 20);
        }

        private void Lookout()
        {
            // A wooden platform on stilts with a long ramp from the middle's side.
            V3 c = On(-54, 54);
            const float h = 5f;
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    World.Box(Mat.Log, Kind.Solid, c + new V3(x * 2.8f, h / 2 + 1.0f, z * 2.8f), 0.45f, h + 3f, 0.45f);
            World.Box(Mat.Planks, Kind.Solid, c + new V3(0, h, 0), 6.4f, 0.3f, 6.4f);
            Snowy(Mat.Roof, c + new V3(0, h + 2.7f, 0), 7.2f, 0.25f, 7.2f, 0, 0, 0.35f);
            for (int i = 0; i < 4; i++)
            {
                var e = new Frame(c + new V3(0, h + 2.55f, 0), i * 90);
                Garland(e.At(-3.65f, 0, 3.65f), e.At(3.65f, 0, 3.65f), 0.3f, 0.45f, 0.09f, i);
                Icicles(e.At(-3.5f, 0.03f, 3.55f), e.At(3.5f, 0.03f, 3.55f), 80 + i);
            }
            var f = new Frame(c, 0);
            foreach (int s in new[] { -1, 1 })
                World.Box(Mat.Planks, Kind.Solid, f.At(s * 3.1f, h + 0.6f, 0), 0.15f, 0.9f, 6.2f);
            World.Box(Mat.Planks, Kind.Solid, f.At(0, h + 0.6f, 3.1f), 6.2f, 0.9f, 0.15f);
            const float run = 10f;
            float rise = h + 0.1f, pitch = (float)(Math.Atan2(rise, run) * 180 / Math.PI);
            World.Box(Mat.Planks, Kind.Solid, f.At(0, rise / 2 - 0.08f, -3.1f - run / 2), 2.2f, 0.25f, (float)Math.Sqrt(run * run + rise * rise) + 0.3f, 0, pitch);
            Chest(c + new V3(1.6f, h + 0.15f, 1.9f), 0);
            Chest(c + new V3(0, 0, 0.5f), 90);
        }

        private void Rocks()
        {
            V3 c = On(-54, -56);
            for (int i = 0; i < 14; i++)
            {
                float a = Hash(i, 1) * 6.283f, r = 3.5f + Hash(i, 2) * 8;
                float s = 1.6f + Hash(i, 3) * 2.6f;
                float x = c.X + (float)Math.Sin(a) * r, z = c.Z + (float)Math.Cos(a) * r;
                Snowy(Mat.Stone, On(x, z, s * 0.3f), s, s, s * 1.2f, Hash(i, 4) * 90, Hash(i, 6) * 30 - 15, 0.22f);
            }
            Chest(c, 15);
        }

        private void Lake()
        {
            _taken.Add(new float[] { -6, -72, 21 });
            // Frozen: players walk on it.
            World.Prism(Mat.Ice, Kind.Solid, new V3(-6, LakeY - 0.6f, -72), 20, 20, 0.6f, 48, false);
            for (int i = 0; i < 48; i++)
            {
                V3 c = new V3(-6, LakeY, -72), a = Builder.Round(c, 20, 0, i, 48), b = Builder.Round(c, 20, 0, i + 1, 48), up = new V3(0, 1, 0);
                World.Smooth(Mat.Ice, Kind.Solid, c, a, b, up, up, up);
            }
            // A jetty into the lake, with a chest at its end.
            World.Box(Mat.Planks, Kind.Solid, new V3(3, LakeY + 0.35f, -70), 13, 0.2f, 2f, 8);
            for (int i = 0; i < 4; i++)
                World.Box(Mat.Log, Kind.Solid, new V3(-2 + i * 3.4f, LakeY - 0.3f, -70.9f - i * 0.5f), 0.3f, 1.6f, 0.3f);
            Chest(new V3(-2.2f, LakeY + 0.45f, -69.3f), 98);
            House(18, -62, 220, 6, 5.5f, Mat.Planks);
        }

        private void Border()
        {
            const int n = 60;
            for (int i = 0; i < n; i++)
            {
                V3 p = Builder.Round(new V3(0, 0, 0), Radius + 1.5f, 0, i, n);
                float yaw = i * 360f / n, h = 6.5f + (i % 2) * 1.2f;
                var wall = new V3(p.X, Height(p.X, p.Z) + h / 2 - 1.5f, p.Z);
                Snowy(Mat.Bricks, wall, 12.2f, h + 3, 1.6f, yaw, 0, 0.4f);
                var f = new Frame(wall + new V3(0, h / 2 + 1.35f, 0), yaw + 180);
                Garland(f.At(-6, 0, 0.92f), f.At(6, 0, 0.92f), 0.8f, 1.1f, 0.15f, i);
            }
            // Invisible: nobody climbs or jumps out.
            World.Tube(Mat.Barrier, Kind.Solid, new V3(0, -10, 0), Radius - 0.2f, 90, 60);
        }

        // ------------------------------------------------------------------ nature

        private bool Free(float x, float z, float r)
        {
            foreach (float[] t in _taken)
                if (Dist(x, z, t[0], t[1]) < t[2] + r)
                    return false;
            return !OnPath(x, z, 2.8f + r * 0.5f);
        }

        private void Forest()
        {
            // The first tries fill the dark forest in the north, then the rest of the island.
            int trees = 0;
            for (int i = 0; i < 2400 && trees < 210; i++)
            {
                float a = _rng.Range(0, 6.2832f), r = (float)Math.Sqrt(_rng.Value) * (Radius - 7);
                float x = (float)Math.Sin(a) * r, z = (float)Math.Cos(a) * r;
                bool dense = z > 34;
                if (!Free(x, z, dense ? 2.4f : 3.6f) || !dense && _rng.Value > 0.35f)
                    continue;
                _taken.Add(new[] { x, z, dense ? 2.4f : 3.6f });
                Tree(x, z, dense);
                trees++;
            }
            for (int i = 0, rocks = 0; i < 600 && rocks < 26; i++)
            {
                float x = _rng.Range(-100, 100), z = _rng.Range(-100, 100), s = _rng.Range(1f, 2.4f);
                if (x * x + z * z > 101 * 101 || !Free(x, z, s))
                    continue;
                _taken.Add(new[] { x, z, s });
                Snowy(Mat.Stone, On(x, z, s * 0.2f), s * 1.3f, s, s, _rng.Range(0, 90), _rng.Range(-12, 12), 0.2f);
                rocks++;
            }
            for (int i = 0, bushes = 0; i < 900 && bushes < 90; i++)
            {
                float x = _rng.Range(-100, 100), z = _rng.Range(-100, 100), s = _rng.Range(0.7f, 1.3f);
                if (x * x + z * z > 101 * 101 || !Free(x, z, 0.8f))
                    continue;
                Fir(On(x, z, -0.1f), s * 1.5f, s * 0.75f, 0.05f, 3, 8, _rng.Range(0, 6));
                bushes++;
            }
            for (int i = 0, spots = 0; i < 1500 && spots < 34; i++)
            {
                float a = _rng.Range(0, 6.2832f), r = _rng.Range(46, 103);
                float x = (float)Math.Sin(a) * r, z = (float)Math.Cos(a) * r;
                if (!Free(x, z, 0.7f))
                    continue;
                _taken.Add(new[] { x, z, 7f });
                V3 p = On(x, z, 0.3f);
                AddLoot(p.X, p.Y, p.Z, Tier.Ground);
                spots++;
            }
        }

        private void Tree(float x, float z, bool pine)
        {
            float yaw = _rng.Range(0, 90), h = pine ? _rng.Range(6f, 9.5f) : _rng.Range(4.2f, 5.6f);
            V3 at = On(x, z);
            if (!pine && Hash((int)(x * 10), (int)(z * 10)) < 0.4f)
            {
                Bare(at, h, yaw);
                return;
            }
            h += 1.5f;
            World.Box(Mat.Log, Kind.Solid, at + new V3(0, h / 2 - 1f, 0), 0.6f, h, 0.6f, yaw);
            Fir(at, h, 1.5f + h * 0.13f, 1.5f, 5, 12, yaw);
        }
    }
}
