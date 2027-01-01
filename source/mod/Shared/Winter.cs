using System;

namespace HungerGames
{
    /// <summary>Winter on the island: snow on everything, firs, lights and the rest of what New Year needs.</summary>
    public sealed partial class Arena
    {
        private static readonly Mat[] Lights = { Mat.GlowRed, Mat.GlowGold, Mat.GlowGreen, Mat.GlowBlue };
        private int _gifts;

        // ------------------------------------------------------------------ snow

        /// <summary>The ground's own direction, so that the snow looks soft and not cut from triangles.</summary>
        private V3 GroundNormal(float x, float z)
        {
            const float e = 0.6f;
            return new V3(Height(x - e, z) - Height(x + e, z), 2 * e, Height(x, z - e) - Height(x, z + e)).Normalized;
        }

        /// <summary>Snow lying on top of a box of this size. It is only to look at: feet sink into it.</summary>
        private void Cap(V3 centre, float w, float h, float d, float yaw = 0, float pitch = 0, float thick = 0.16f)
        {
            var f = new Frame(centre, yaw, pitch);
            float y = h / 2, over = 0.05f, inset = Math.Min(thick * 0.8f, Math.Min(w, d) * 0.3f);
            V3[] Ring(float x, float up, float z) => new[] { f.At(-x, up, -z), f.At(-x, up, z), f.At(x, up, z), f.At(x, up, -z) };
            V3[] low = Ring(w / 2 + over, y - 0.06f, d / 2 + over), mid = Ring(w / 2 + over, y + thick * 0.5f, d / 2 + over), top = Ring(w / 2 - inset, y + thick, d / 2 - inset);
            for (int i = 0; i < 4; i++)
            {
                int k = (i + 1) % 4;
                World.Quad(Mat.Snow, Kind.Soft, low[k], low[i], mid[i], mid[k]);
                World.Quad(Mat.Snow, Kind.Soft, mid[k], mid[i], top[i], top[k]);
            }
            World.Quad(Mat.Snow, Kind.Soft, top[0], top[1], top[2], top[3]);
        }

        /// <summary>A solid box with snow on it.</summary>
        private void Snowy(Mat mat, V3 centre, float w, float h, float d, float yaw = 0, float pitch = 0, float thick = 0.16f)
        {
            World.Box(mat, Kind.Solid, centre, w, h, d, yaw, pitch);
            Cap(centre, w, h, d, yaw, pitch, thick);
        }

        /// <summary>A low heap of snow to walk over.</summary>
        private void Drift(float x, float z, float r, float high)
        {
            const int rings = 4, sides = 14;
            float Up(float px, float pz)
            {
                float t = Math.Min(1, Dist(px, pz, x, z) / r);
                return Height(px, pz) + high * (1 - Smooth(t)) - 0.06f * t;
            }
            V3 At(int k, int i)
            {
                V3 p = Builder.Round(new V3(x, 0, z), r * k / rings, 0, i % sides, sides);
                p.Y = Up(p.X, p.Z);
                return p;
            }
            V3 N(V3 p) => new V3(Up(p.X - 0.3f, p.Z) - Up(p.X + 0.3f, p.Z), 0.6f, Up(p.X, p.Z - 0.3f) - Up(p.X, p.Z + 0.3f)).Normalized;
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < sides; i++)
                {
                    V3 a = At(k, i), b = At(k + 1, i), c = At(k + 1, i + 1), d = At(k, i + 1);
                    World.Smooth(Mat.Snow, Kind.Ground, a, b, c, N(a), N(b), N(c));
                    if (k > 0)
                        World.Smooth(Mat.Snow, Kind.Ground, a, c, d, N(a), N(c), N(d));
                }
        }

        private void Drifts()
        {
            var rng = new Rng(_seed ^ 0x51f15e);
            for (int i = 0, made = 0; i < 1500 && made < 70; i++)
            {
                float x = rng.Range(-100, 100), z = rng.Range(-100, 100), r = rng.Range(1.8f, 3.6f);
                if (x * x + z * z > 100 * 100 || !Free(x, z, r) || OnPath(x, z, 2 + r))
                    continue;
                bool loot = false;
                foreach (LootSpot l in Loot)
                    loot |= Dist(x, z, l.At.X, l.At.Z) < r + 0.6f;
                if (loot)
                    continue;
                _taken.Add(new[] { x, z, r * 0.8f });
                Drift(x, z, r, r * rng.Range(0.12f, 0.2f));
                made++;
            }
        }

        /// <summary>Snow that many feet have pressed down: along the paths and around the ring of pedestals. Only to look at.</summary>
        private void Paths()
        {
            // Points across, from edge to edge, and how high each lies over the ground.
            float[] across = { -1f, -0.55f, 0f, 0.55f, 1f }, up = { -0.05f, 0.05f, 0.06f, 0.05f, -0.05f };
            void Strip(int n, Func<int, int, V3> flat)
            {
                V3 At(int i, int k) { V3 p = flat(i, k); return new V3(p.X, Height(p.X, p.Z) + up[k], p.Z); }
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < 4; k++)
                    {
                        V3 a = At(i, k), b = At(i + 1, k), c = At(i + 1, k + 1), d = At(i, k + 1);
                        if (V3.Cross(b - a, c - a).Y < 0)
                        {
                            V3 swap = b; b = d; d = swap;
                        }
                        V3 na = GroundNormal(a.X, a.Z), nb = GroundNormal(b.X, b.Z), nc = GroundNormal(c.X, c.Z), nd = GroundNormal(d.X, d.Z);
                        World.Smooth(Mat.SnowPath, Kind.Soft, a, b, c, na, nb, nc);
                        World.Smooth(Mat.SnowPath, Kind.Soft, a, c, d, na, nc, nd);
                    }
            }
            float Wide(int i, int salt) => 1.75f + 0.55f * (Hash(i, salt) - 0.5f);
            for (int side = 0; side < 4; side++)
            {
                int s = side;
                float end = s == 2 ? 50 : 98;
                Strip((int)(end - 12), (i, k) =>
                {
                    float r = 12 + i, wave = (float)Math.Sin(r / 9) * 1.5f, sign = s < 2 ? 1 : -1;
                    // It narrows to nothing where it ends.
                    float off = -wave + across[k] * Wide(i, 60 + s + (k < 2 ? 0 : 4)) * Math.Min(1, (end - r) / 6);
                    return s % 2 == 0 ? new V3(off, 0, sign * r) : new V3(sign * r, 0, off);
                });
            }
            const int round = 160;
            Strip(round, (i, k) => Builder.Round(new V3(0, 0, 0), PedestalRing + across[k] * Wide(i % round, k < 2 ? 70 : 71) * 1.05f, 0, i % round, round));
        }

        /// <summary>Icicles of different length under an edge.</summary>
        private void Icicles(V3 a, V3 b, int salt)
        {
            int n = (int)((b - a).Length / 0.42f);
            for (int i = 0; i < n; i++)
            {
                float long_ = 0.12f + 0.5f * Hash(i * 7 + salt, 11) * Hash(i, salt + 3);
                Spike(Mat.Ice, a + (b - a) * ((i + 0.2f + 0.6f * Hash(i, salt)) / n), 0.05f, -long_, 4);
            }
        }

        private void Spike(Mat mat, V3 at, float r, float up, int sides)
        {
            var tip = new V3(at.X, at.Y + up, at.Z);
            for (int i = 0; i < sides; i++)
            {
                V3 a = Builder.Round(at, r, 0, i, sides), b = Builder.Round(at, r, 0, i + 1, sides);
                if (up > 0)
                    World.Tri(mat, Kind.Soft, a, b, tip, 0, 0, r, 0, 0, 1);
                else
                    World.Tri(mat, Kind.Soft, b, a, tip, 0, 0, r, 0, 0, 1);
            }
        }

        // ------------------------------------------------------------------ trees

        /// <summary>A fir: skirts of branches with snow on them.</summary>
        /// <param name="low">Where the lowest branches begin, over the ground.</param>
        private void Fir(V3 at, float height, float radius, float low, int tiers, int sides, float turn, Kind kind = Kind.Soft, float snow = 0.62f)
        {
            float deep = (height - low) / tiers * 1.75f;
            for (int t = 0; t < tiers; t++)
            {
                float part = t / (float)tiers, r = radius * (1 - part * 0.86f), y = low + (height - low) * part;
                float top = Math.Min(height, y + deep), inner = r * 0.1f;
                V3 Edge(int i, float share, float lift)
                {
                    // Every other branch reaches further and hangs lower.
                    bool tip = i % 2 == 0;
                    float rr = r * (tip ? 1f : 0.8f) * (0.93f + 0.14f * Hash(i % sides + t * 31, (int)(turn * 7)));
                    double a = (i % sides) * Math.PI * 2 / sides + turn + t * 0.7;
                    float reach = inner + (rr - inner) * share, drop = (tip ? 0f : 0.09f * r) + lift;
                    return new V3(at.X + (float)Math.Sin(a) * reach, at.Y + top + (y - top) * share + drop * share + (1 - share) * lift, at.Z + (float)Math.Cos(a) * reach);
                }
                var under = new V3(at.X, at.Y + y + (top - y) * 0.3f, at.Z);
                Kind k = t < 2 ? kind : Kind.Soft;
                for (int i = 0; i < sides; i++)
                {
                    World.Quad(Mat.Pine, k, Edge(i, 1, 0), Edge(i + 1, 1, 0), Edge(i + 1, 0, 0), Edge(i, 0, 0));
                    World.Tri(Mat.Pine, k, under, Edge(i + 1, 1, 0), Edge(i, 1, 0), 0, 0, 1, 0, 0, 1);
                    float s0 = snow + 0.3f * Hash(i % sides, t + 5), s1 = snow + 0.3f * Hash((i + 1) % sides, t + 5);
                    World.Quad(Mat.Snow, Kind.Soft, Edge(i, s0, 0.035f), Edge(i + 1, s1, 0.035f), Edge(i + 1, 0, 0.06f), Edge(i, 0, 0.06f));
                }
            }
            Spike(Mat.Snow, at + new V3(0, height - 0.12f, 0), radius * 0.07f + 0.03f, 0.35f, 6);
        }

        /// <summary>A tree without leaves, with snow along its branches.</summary>
        private void Bare(V3 at, float h, float yaw)
        {
            World.Box(Mat.Log, Kind.Solid, at + new V3(0, h / 2 - 0.5f, 0), 0.5f, h + 1, 0.5f, yaw);
            for (int i = 0; i < 7; i++)
            {
                float turn = yaw + i * 137.5f, up = 28 + 26 * Hash(i, (int)yaw), len = 1.3f + 1.1f * Hash(i + 9, (int)yaw) - i * 0.1f;
                var from = at + new V3(0, h * (0.52f + 0.075f * i), 0);
                var f = new Frame(from, turn, up);
                World.Box(Mat.Log, Kind.Soft, f.At(0, 0, len / 2), 0.17f, 0.17f, len, turn, up);
                Cap(f.At(0, 0, len / 2), 0.17f, 0.17f, len, turn, up, 0.09f);
                var g = new Frame(f.At(0, 0, len * 0.6f), turn + (i % 2 == 0 ? 42 : -42), up + 12);
                World.Box(Mat.Log, Kind.Soft, g.At(0, 0, 0.45f), 0.1f, 0.1f, 0.9f, g.Yaw, up + 12);
                Cap(g.At(0, 0, 0.45f), 0.1f, 0.1f, 0.9f, g.Yaw, up + 12, 0.07f);
            }
            Cap(at + new V3(0, h / 2 - 0.5f, 0), 0.5f, h + 1, 0.5f, yaw, 0, 0.2f);
        }

        // ------------------------------------------------------------------ lights

        private void Bulb(V3 at, Mat mat, float r = 0.085f)
        {
            V3 up = at + new V3(0, r * 1.3f, 0), down = at - new V3(0, r * 1.3f, 0);
            for (int i = 0; i < 4; i++)
            {
                V3 a = Builder.Round(at, r, 0, i, 4), b = Builder.Round(at, r, 0, i + 1, 4);
                World.Tri(mat, Kind.Soft, a, b, up, 0, 0, 1, 0, 0, 1);
                World.Tri(mat, Kind.Soft, b, a, down, 0, 0, 1, 0, 0, 1);
            }
        }

        private void Beam(Mat mat, Kind kind, V3 a, V3 b, float thick)
        {
            V3 d = b - a;
            float flat = (float)Math.Sqrt(d.X * d.X + d.Z * d.Z);
            World.Box(mat, kind, (a + b) * 0.5f, thick, thick, d.Length, (float)(Math.Atan2(d.X, d.Z) * 180 / Math.PI), (float)(Math.Atan2(d.Y, flat) * 180 / Math.PI));
        }

        /// <summary>A string of lights that hangs between two points.</summary>
        private void Garland(V3 a, V3 b, float sag, float every = 0.55f, float size = 0.085f, int first = 0)
        {
            int n = Math.Max(2, (int)((b - a).Length / every));
            V3 At(float t) => a + (b - a) * t - new V3(0, sag * 4 * t * (1 - t), 0);
            const int pieces = 6;
            for (int i = 0; i < pieces; i++)
                Beam(Mat.Wire, Kind.Soft, At(i / (float)pieces), At((i + 1) / (float)pieces), 0.03f);
            for (int i = 0; i < n; i++)
                Bulb(At((i + 0.5f) / n) - new V3(0, size * 1.2f, 0), Lights[(i + first) % 4], size);
        }

        /// <summary>A candy cane as tall as a lamp post. Returns where a garland hangs from.</summary>
        private V3 Cane(float x, float z, float yaw)
        {
            V3 at = On(x, z);
            _taken.Add(new[] { x, z, 0.6f });
            const float h = 3.3f, r = 0.12f;
            for (int i = 0; i < 11; i++)
                World.Prism(i % 2 == 0 ? Mat.White : Mat.Red, Kind.Solid, at + new V3(0, i * 0.3f - (i == 0 ? 0.3f : 0f), 0), r, r, i == 0 ? 0.6f : 0.3f, 8, false);
            var f = new Frame(at + new V3(0, h, 0), yaw);
            for (int i = 0; i < 7; i++)
            {
                double a0 = i * Math.PI / 6, a1 = (i + 1) * Math.PI / 6;
                V3 On2(double a) => f.At(0, (float)Math.Sin(a) * 0.45f, 0.45f - (float)Math.Cos(a) * 0.45f);
                Beam(i % 2 == 0 ? Mat.Red : Mat.White, Kind.Soft, On2(a0), On2(a1), 0.21f);
            }
            Drift(x, z, 0.8f, 0.18f);
            // A lantern on the hook.
            V3 l = f.At(0, -0.5f, 0.9f);
            World.Box(Mat.GlowWarm, Kind.Soft, l, 0.2f, 0.28f, 0.2f, yaw);
            World.Box(Mat.Wire, Kind.Soft, l + new V3(0, 0.17f, 0), 0.28f, 0.06f, 0.28f, yaw);
            World.Box(Mat.Wire, Kind.Soft, l - new V3(0, 0.17f, 0), 0.26f, 0.06f, 0.26f, yaw);
            return at + new V3(0, h + 0.2f, 0);
        }

        /// <summary>Gates of candy canes with lights over the paths.</summary>
        private void Gates()
        {
            foreach (float r in new[] { 24f, 44f, 56f })
                for (int side = 0; side < 4; side++)
                {
                    // 0 north, 1 east, 2 south, 3 west. In the village and by the lake there are other things.
                    if (r > 50 && (side == 1 || side == 2))
                        continue;
                    float wave = (float)Math.Sin(r / 9) * 1.5f, sign = side == 0 || side == 1 ? 1 : -1;
                    V3 Post(float off) => side % 2 == 0 ? new V3(-wave + off, 0, sign * r) : new V3(sign * r, 0, -wave + off);
                    V3 p = Post(-3.1f), q = Post(3.1f);
                    float yaw = side % 2 == 0 ? 90 : 0;
                    Garland(Cane(p.X, p.Z, yaw), Cane(q.X, q.Z, yaw + 180), 0.55f, 0.45f, 0.1f, side);
                }
        }

        // ------------------------------------------------------------------ things

        private void Ball(Mat mat, Kind kind, V3 at, float r, int sides = 10, int rows = 6)
        {
            V3 At(int row, int i)
            {
                double up = Math.PI * row / rows - Math.PI / 2, a = (i % sides) * Math.PI * 2 / sides;
                return new V3((float)(Math.Cos(up) * Math.Sin(a)), (float)Math.Sin(up), (float)(Math.Cos(up) * Math.Cos(a)));
            }
            for (int k = 0; k < rows; k++)
                for (int i = 0; i < sides; i++)
                {
                    V3 a = At(k, i), b = At(k, i + 1), c = At(k + 1, i + 1), d = At(k + 1, i);
                    if (k > 0)
                        World.Smooth(mat, kind, at + a * r, at + b * r, at + c * r, a, b, c);
                    if (k < rows - 1)
                        World.Smooth(mat, kind, at + a * r, at + c * r, at + d * r, a, c, d);
                }
        }

        private static readonly Mat[] Wraps = { Mat.Red, Mat.Green, Mat.Blue, Mat.White }, Ribbons = { Mat.White, Mat.Gold, Mat.White, Mat.Red };

        /// <summary>A wrapped present, standing on a point.</summary>
        private void Gift(V3 at, float w, float h, float d, float yaw, bool bow = true, Kind kind = Kind.Solid)
        {
            int c = _gifts++ % 4;
            var f = new Frame(at, yaw);
            World.Box(Wraps[c], kind, f.At(0, h / 2, 0), w, h, d, yaw);
            World.Box(Wraps[c], Kind.Soft, f.At(0, h - h * 0.09f, 0), w + 0.06f, h * 0.18f, d + 0.06f, yaw);
            float ribbon = Math.Min(w, d) * 0.18f;
            World.Box(Ribbons[c], Kind.Soft, f.At(0, h / 2 + 0.005f, 0), ribbon, h + 0.03f, d + 0.09f, yaw);
            World.Box(Ribbons[c], Kind.Soft, f.At(0, h / 2 + 0.005f, 0), w + 0.09f, h + 0.03f, ribbon, yaw);
            if (bow)
                foreach (int s in new[] { -1, 1 })
                {
                    World.Box(Ribbons[c], Kind.Soft, f.At(s * ribbon * 0.9f, h + ribbon * 0.55f, 0), ribbon * 1.5f, ribbon * 0.35f, ribbon * 1.1f, yaw + 90 + 90 * s, 0);
                    World.Box(Ribbons[c], Kind.Soft, f.At(0, h + ribbon * 0.45f, s * ribbon * 0.9f), ribbon * 1.1f, ribbon * 0.35f, ribbon * 1.5f, yaw, s * 25);
                }
        }

        private void Snowman(float x, float z, float yaw, int kind)
        {
            V3 at = On(x, z);
            _taken.Add(new[] { x, z, 1.4f });
            var f = new Frame(at, yaw);
            Ball(Mat.Snow, Kind.Solid, f.At(0, 0.6f, 0), 0.8f, 12, 7);
            Ball(Mat.Snow, Kind.Solid, f.At(0, 1.6f, 0), 0.56f, 12, 7);
            Ball(Mat.Snow, Kind.Solid, f.At(0, 2.35f, 0), 0.4f, 12, 7);
            foreach (int s in new[] { -1, 1 })
            {
                Ball(Mat.Coal, Kind.Soft, f.At(s * 0.14f, 2.45f, 0.36f), 0.05f, 6, 4);
                Beam(Mat.Log, Kind.Soft, f.At(s * 0.45f, 1.7f, 0), f.At(s * 1.15f, 2.1f, 0.15f), 0.06f);
                Beam(Mat.Log, Kind.Soft, f.At(s * 0.95f, 1.99f, 0.1f), f.At(s * 1.05f, 2.25f, 0.2f), 0.04f);
            }
            for (int i = 0; i < 3; i++)
                Ball(Mat.Coal, Kind.Soft, f.At(0, 1.35f + i * 0.24f, i == 1 ? 0.56f : 0.52f), 0.05f, 6, 4);
            for (int i = 0; i < 4; i++)
                World.Box(Mat.Carrot, Kind.Soft, f.At(0, 2.33f, 0.42f + i * 0.09f), 0.1f - i * 0.022f, 0.1f - i * 0.022f, 0.1f, yaw);
            // The scarf, with one end hanging down.
            Mat scarf = kind % 2 == 0 ? Mat.Red : Mat.Green;
            World.Prism(scarf, Kind.Soft, f.At(0, 1.95f, 0), 0.42f, 0.4f, 0.16f, 12);
            World.Box(scarf, Kind.Soft, f.At(0.2f, 1.75f, 0.47f), 0.17f, 0.5f, 0.07f, yaw, 0);
            if (kind % 2 == 0)
            {
                World.Prism(Mat.Coal, Kind.Soft, f.At(0, 2.64f, 0), 0.46f, 0.46f, 0.05f, 14);
                World.Prism(Mat.Coal, Kind.Soft, f.At(0, 2.69f, 0), 0.29f, 0.31f, 0.42f, 14);
                World.Prism(Mat.Red, Kind.Soft, f.At(0, 2.7f, 0), 0.305f, 0.31f, 0.1f, 14, false);
            }
            else
            {
                World.Prism(Mat.White, Kind.Soft, f.At(0, 2.58f, 0), 0.37f, 0.37f, 0.14f, 14);
                World.Prism(Mat.Red, Kind.Soft, f.At(0, 2.7f, 0), 0.32f, 0.08f, 0.5f, 14);
                Ball(Mat.White, Kind.Soft, f.At(0, 3.25f, 0), 0.12f, 8, 5);
            }
        }

        /// <summary>A star that is seen from both sides, facing where yaw says.</summary>
        private void Star(Mat mat, V3 at, float r, float yaw)
        {
            var f = new Frame(at, yaw);
            V3 P(int i)
            {
                double a = i * Math.PI / 5;
                float rr = i % 2 == 0 ? r : r * 0.45f;
                return f.At((float)Math.Sin(a) * rr, (float)Math.Cos(a) * rr, 0);
            }
            V3 front = f.At(0, 0, r * 0.28f), back = f.At(0, 0, -r * 0.28f);
            for (int i = 0; i < 10; i++)
            {
                World.Tri(mat, Kind.Soft, front, P(i + 1), P(i), 0, 0, 1, 0, 0, 1);
                World.Tri(mat, Kind.Soft, back, P(i), P(i + 1), 0, 0, 1, 0, 0, 1);
            }
        }

        /// <summary>A fir with lights, balls and a star.</summary>
        private void Decorated(V3 at, float height, float radius, float low, int tiers, Kind kind, int balls, float bulb, float every, int turns)
        {
            World.Prism(Mat.Log, kind == Kind.Solid ? Kind.Solid : Kind.Soft, at - new V3(0, 0.3f, 0), radius * 0.13f + 0.06f, radius * 0.1f + 0.04f, height * 0.85f, 8);
            Fir(at, height, radius, low, tiers, height > 10 ? 22 : 12, 0.4f, kind, 0.4f);
            // How far the branches reach at a height; the balls hang from their ends.
            float Reach(float t) => radius * (1 - t * 0.88f);
            float length = 0;
            for (float t = 0.03f; t < 0.93f; )
            {
                float r = Reach(t) * 0.97f, a = t * turns * 6.2832f;
                Bulb(at + new V3((float)Math.Sin(a) * r, low + (height - low) * t + 0.12f * radius, (float)Math.Cos(a) * r), Lights[(int)(length++) % 4], bulb);
                t += every / (r * turns * 6.2832f + (height - low));
            }
            for (int i = 0; i < balls; i++)
            {
                float t = 0.02f + 0.86f * (i + 0.5f) / balls;
                t = 1 - (float)Math.Sqrt(1 - t * 0.98f);
                float r = Reach(t) * 0.99f, a = i * 2.39996f, size = bulb * (1.7f + Hash(i, 3));
                Ball(i % 3 == 0 ? Mat.Red : i % 3 == 1 ? Mat.Gold : Mat.Blue, Kind.Soft, at + new V3((float)Math.Sin(a) * r, low + (height - low) * t - size * 0.4f, (float)Math.Cos(a) * r), size, 8, 6);
            }
            Star(Mat.GlowGold, at + new V3(0, height + radius * 0.13f, 0), radius * 0.2f, 90);
            Star(Mat.GlowGold, at + new V3(0, height + radius * 0.13f, 0), radius * 0.2f, 0);
        }

        /// <summary>The big tree in the village square, with presents under it and lights around it.</summary>
        private void VillageTree()
        {
            V3 c = On(69, 2);
            Decorated(c, 17, 4.6f, 1.1f, 9, Kind.Solid, 90, 0.13f, 0.62f, 9);
            for (int i = 0; i < 13; i++)
            {
                float s = 0.55f + 0.6f * Hash(i, 21);
                V3 p = Builder.Round(c, 4.9f + 0.9f * Hash(i, 22), 0, i, 13);
                Gift(On(p.X, p.Z, -0.03f), s, s * (0.6f + 0.6f * Hash(i, 23)), s * (0.8f + 0.4f * Hash(i, 24)), 360 * Hash(i, 25));
            }
            var tops = new V3[6];
            for (int i = 0; i < 6; i++)
            {
                V3 p = Builder.Round(c, 8.3f, 0, i * 2 + 1, 12);
                tops[i] = Cane(p.X, p.Z, i * 60 + 210);
            }
            for (int i = 0; i < 6; i++)
            {
                Garland(tops[i], tops[(i + 1) % 6], 0.7f, 0.5f, 0.1f, i);
                Garland(tops[i], c + new V3((tops[i].X - c.X) * 0.13f, 12, (tops[i].Z - c.Z) * 0.13f), 0.9f, 0.7f, 0.1f, i + 2);
            }
        }

        private void Wreath(V3 at, float yaw, float r)
        {
            var f = new Frame(at, yaw);
            for (int i = 0; i < 12; i++)
            {
                double a = i * Math.PI / 6;
                V3 p = f.At((float)Math.Sin(a) * r, (float)Math.Cos(a) * r, 0);
                World.Box(Mat.Pine, Kind.Soft, p, r * 0.5f, r * 0.5f, 0.14f, yaw + 12 * (i % 3 - 1), 45 * (i % 2));
                if (i % 2 == 0)
                    Bulb(f.At((float)Math.Sin(a) * r, (float)Math.Cos(a) * r, 0.12f), Lights[i / 2 % 4], 0.05f);
            }
            foreach (int s in new[] { -1, 1 })
                World.Box(Mat.Red, Kind.Soft, f.At(s * 0.12f, -r, 0.1f), 0.2f, 0.14f, 0.08f, yaw);
        }

        /// <summary>Santa's sleigh with two reindeer, resting beside the farm.</summary>
        private void Sleigh(float x, float z, float yaw)
        {
            _taken.Add(new[] { x, z, 5.5f });
            var f = new Frame(On(x, z, 0.05f), yaw);
            void Part(Mat m, Kind k, float px, float py, float pz, float w, float h, float d, float pitch = 0) => World.Box(m, k, f.At(px, py, pz), w, h, d, yaw, pitch);
            foreach (int s in new[] { -1, 1 })
            {
                Part(Mat.Gold, Kind.Solid, s * 0.65f, 0.08f, 0, 0.12f, 0.1f, 3.4f);
                Part(Mat.Gold, Kind.Soft, s * 0.65f, 0.3f, 1.95f, 0.12f, 0.1f, 0.75f, 45);
                Part(Mat.Gold, Kind.Soft, s * 0.65f, 0.25f, 0.8f, 0.1f, 0.35f, 0.1f);
                Part(Mat.Gold, Kind.Soft, s * 0.65f, 0.25f, -0.9f, 0.1f, 0.35f, 0.1f);
                Part(Mat.Red, Kind.Solid, s * 0.78f, 0.85f, -0.2f, 0.12f, 0.8f, 2.7f);
                Part(Mat.Gold, Kind.Soft, s * 0.78f, 1.28f, -0.2f, 0.18f, 0.09f, 2.75f);
                Garland(f.At(s * 0.88f, 1.2f, -1.5f), f.At(s * 0.88f, 1.2f, 1.1f), 0.25f, 0.32f, 0.05f);
            }
            Part(Mat.Red, Kind.Solid, 0, 0.5f, -0.2f, 1.6f, 0.14f, 2.8f);
            Part(Mat.Red, Kind.Solid, 0, 1.1f, -1.55f, 1.68f, 1.3f, 0.14f);
            Part(Mat.Red, Kind.Solid, 0, 0.8f, 1.15f, 1.68f, 0.7f, 0.14f);
            Part(Mat.Log, Kind.Solid, 0, 0.8f, 0.35f, 1.4f, 0.12f, 0.6f);
            Gift(f.At(-0.35f, 0.57f, -1.05f), 0.75f, 0.7f, 0.7f, yaw + 8);
            Gift(f.At(0.38f, 0.57f, -1.0f), 0.6f, 0.95f, 0.6f, yaw - 12);
            Gift(f.At(0, 0.57f, -0.3f), 0.8f, 0.45f, 0.5f, yaw + 4);
            Gift(f.At(-0.3f, 1.27f, -1.05f), 0.5f, 0.4f, 0.5f, yaw + 30);
            foreach (int s in new[] { -1, 1 })
            {
                var d = new Frame(On(f.At(s * 0.6f, 0, 4.1f).X, f.At(s * 0.6f, 0, 4.1f).Z), yaw);
                void Deer(Mat m, Kind k, float px, float py, float pz, float w, float h, float l, float pitch = 0) => World.Box(m, k, d.At(px, py, pz), w, h, l, yaw, pitch);
                Deer(Mat.Deer, Kind.Solid, 0, 1.0f, 0, 0.48f, 0.52f, 1.3f);
                foreach (int a in new[] { -1, 1 })
                    foreach (int b in new[] { -1, 1 })
                        Deer(Mat.Deer, Kind.Soft, a * 0.16f, 0.4f, b * 0.52f, 0.12f, 0.9f, 0.12f);
                Deer(Mat.Deer, Kind.Soft, 0, 1.45f, 0.72f, 0.24f, 0.75f, 0.26f, -20);
                Deer(Mat.Deer, Kind.Soft, 0, 1.82f, 0.98f, 0.26f, 0.28f, 0.55f, -8);
                Deer(Mat.White, Kind.Soft, 0, 1.18f, -0.7f, 0.18f, 0.2f, 0.12f);
                Deer(Mat.Red, Kind.Soft, 0, 1.2f, 0.45f, 0.52f, 0.56f, 0.12f);
                if (s > 0)
                    Bulb(d.At(0, 1.8f, 1.3f), Mat.GlowRed, 0.08f);
                else
                    Ball(Mat.Coal, Kind.Soft, d.At(0, 1.8f, 1.27f), 0.06f, 6, 4);
                foreach (int a in new[] { -1, 1 })
                {
                    Ball(Mat.Coal, Kind.Soft, d.At(a * 0.135f, 1.88f, 1.05f), 0.035f, 6, 4);
                    Beam(Mat.Log, Kind.Soft, d.At(a * 0.08f, 1.93f, 0.85f), d.At(a * 0.38f, 2.4f, 0.7f), 0.055f);
                    Beam(Mat.Log, Kind.Soft, d.At(a * 0.38f, 2.4f, 0.7f), d.At(a * 0.3f, 2.72f, 0.85f), 0.045f);
                    Beam(Mat.Log, Kind.Soft, d.At(a * 0.25f, 2.2f, 0.77f), d.At(a * 0.28f, 2.45f, 1.02f), 0.045f);
                }
                Beam(Mat.Wire, Kind.Soft, f.At(s * 0.6f, 0.9f, 1.2f), d.At(s * 0.25f, 1.15f, 0.4f), 0.035f);
            }
        }

        /// <summary>On the ice, with a present inside. The door looks to the middle of the lake.</summary>
        private void Igloo(float x, float z, float yaw)
        {
            const int sides = 16, rows = 6;
            var c = new V3(x, _bare ? 0 : LakeY, z);
            V3 At(float r, int row, int i)
            {
                double up = row * Math.PI / 2 / rows, a = (i % sides) * Math.PI * 2 / sides + yaw * Math.PI / 180;
                return c + new V3((float)(Math.Cos(up) * Math.Sin(a)) * r, (float)Math.Sin(up) * r, (float)(Math.Cos(up) * Math.Cos(a)) * r);
            }
            const float o = 3.3f, n = 2.95f;
            bool Door(int row, int i) => row < 3 && (i == sides - 1 || i == 0);
            for (int k = 0; k < rows; k++)
                for (int i = 0; i < sides; i++)
                {
                    if (Door(k, i))
                        continue;
                    World.Quad(Mat.SnowBrick, Kind.Solid, At(o, k, i), At(o, k, i + 1), At(o, k + 1, i + 1), At(o, k + 1, i));
                    World.Quad(Mat.SnowBrick, Kind.Solid, At(n, k, i + 1), At(n, k, i), At(n, k + 1, i), At(n, k + 1, i + 1));
                }
            // The edges of the door.
            for (int k = 0; k < 3; k++)
            {
                World.Quad(Mat.SnowBrick, Kind.Solid, At(o, k, 1), At(o, k + 1, 1), At(n, k + 1, 1), At(n, k, 1));
                World.Quad(Mat.SnowBrick, Kind.Solid, At(o, k, sides - 1), At(n, k, sides - 1), At(n, k + 1, sides - 1), At(o, k + 1, sides - 1));
            }
            for (int i = sides - 1; i <= sides; i++)
                World.Quad(Mat.SnowBrick, Kind.Solid, At(o, 3, i), At(o, 3, i + 1), At(n, 3, i + 1), At(n, 3, i));
            var f = new Frame(c, yaw);
            if (!_bare)
                Chest(f.At(0, 0, -1.7f), yaw);
            World.Box(Mat.GlowWarm, Kind.Soft, f.At(0, 2.55f, -0.4f), 0.22f, 0.3f, 0.22f, yaw);
            Garland(At(o + 0.08f, 3, sides - 1), At(o + 0.08f, 3, 1), -0.25f, 0.3f, 0.07f);
        }

        private static readonly string[] Digits =
        {
            "01110100011001110101110011000101110", "00100011000010000100001000010001110", "01110100010000100010001000100011111", "11111000100010000010000011000101110", "00010001100101010010111110001000010",
            "11111100001111000001000011000101110", "00110010001000011110100011000101110", "11111000010001000100010000100001000", "01110100011000101110100011000101110", "01110100011000101111000010001001100",
        };

        /// <summary>The new year in lights over the castle, for everyone in the middle to see.</summary>
        private void Year(string year, V3 at, float yaw)
        {
            const float step = 0.42f;
            float wide = (year.Length * 6 - 1) * step;
            // From the front, right is to the left of the way it faces.
            var f = new Frame(at, yaw);
            for (int n = 0; n < year.Length; n++)
                for (int k = 0; k < 35; k++)
                    if (Digits[year[n] - '0'][k] == '1')
                        Bulb(f.At(wide / 2 - (n * 6 + k % 5) * step - step / 2, (6 - k / 5) * step + 0.4f, 0.12f), n % 2 == 0 ? Mat.GlowGold : Mat.GlowRed, 0.19f);
            foreach (int s in new[] { -1, 1 })
                World.Box(Mat.Log, Kind.Solid, f.At(s * (wide / 2 - 1f), -0.9f, -0.16f), 0.22f, 8.4f, 0.22f, yaw);
            World.Box(Mat.Coal, Kind.Soft, f.At(0, 1.68f, 0), wide + 0.5f, 3.3f, 0.08f, yaw);
            foreach (float y in new[] { 0f, 3.35f })
            {
                World.Box(Mat.Log, Kind.Soft, f.At(0, y, 0), wide + 0.8f, 0.2f, 0.2f, yaw);
                Cap(f.At(0, y, 0), wide + 0.8f, 0.2f, 0.2f, yaw, 0, 0.12f);
            }
        }

        private void Decorate()
        {
            VillageTree();
            Gates();
            for (int i = 0; i < 4; i++)
            {
                V3 p = Builder.Round(new V3(0, 0, 0), 22, 0, i * 2 + 1, 8);
                p = On(p.X, p.Z);
                Decorated(p, 5.4f, 1.9f, 0.75f, 5, Kind.Solid, 22, 0.075f, 0.36f, 6);
                for (int k = 0; k < 3; k++)
                {
                    V3 g = Builder.Round(p, 2.1f, 0, k + i, 3);
                    float s = 0.5f + 0.3f * Hash(k, i + 40);
                    Gift(On(g.X, g.Z, -0.03f), s, s * 0.8f, s, 90 * Hash(k, i + 41));
                }
            }
            Snowman(56, 2.6f, 270, 0);
            Snowman(79, -3, 300, 1);
            Snowman(6.5f, 69, 200, 0);
            Snowman(58, -39, 330, 1);
            Snowman(45.5f, 47, 225, 1);
            Snowman(-54, 10, 90, 0);
            Snowman(-46, 47, 140, 1);
            Snowman(-44, -47, 45, 0);
            Snowman(12, -52, 0, 1);
            Sleigh(51, -41, 270);
            Igloo(-11.5f, -78, 42);
            Year("2027", On(-70, 0) + new V3(4.6f, 10.6f, 0), 90);
        }
    }
}
