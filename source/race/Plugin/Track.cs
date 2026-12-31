using System;
using System.Collections.Generic;

namespace HungerGames.Race
{
    /// <summary>
    /// The track: a closed line with a road around it. The server and every player make the same one. Metres from the
    /// track's centre, +z is north. All of it lies within 128 m of the centre, east-west and north-south. With the centre on
    /// a corner of the game's 128 m grid, everyone is always near enough to everyone else for the game to keep showing them.
    /// </summary>
    public sealed class Track
    {
        public const float Half = 7.5f;
        /// <summary>How far a place may be from the road and still belong to it.</summary>
        public const float Reach = 10.5f, ReachUp = 7f, ReachDown = 3f;
        public const int Grid = 16;

        /// <summary>One cut through the road, every <see cref="Spacing"/> metres.</summary>
        public struct Slice { public V3 At, Along, Right; }

        /// <summary>A place on the road: metres from the start line, and metres to the right of the middle.</summary>
        public struct Spot { public float Along, Aside; public Spot(float along, float aside) { Along = along; Aside = aside; } }

        // x, height, z. The line goes smoothly through all of them, in this order.
        private static readonly float[,] Points =
        {
            { -108, 0, -40 }, { -108, 0, 10 }, { -107, 0, 62 }, { -92, 0, 96 }, { -60, 0, 107 }, { -34, 0, 90 }, { -30, 0, 60 },
            { -42, 0, 30 }, { -60, 1, 4 }, { -62, 3, -26 }, { -42, 6.5f, -50 }, { -10, 9, -54 }, { 14, 9.5f, -34 }, { 20, 9.5f, 0 },
            { 20, 9.5f, 40 }, { 28, 8.5f, 78 }, { 52, 6, 102 }, { 84, 3, 100 }, { 105, 1, 76 }, { 106, 0, 42 }, { 88, 0, 20 },
            { 56, 0, 14 }, { 24, 0, 14 }, { -5, 0, 14 }, { -19, 0, 8 }, { -25, 0, -5 }, { -19, 0, -18 }, { -5, 0, -24 }, { 24, 0, -25 },
            { 60, 0, -26 }, { 92, 0, -34 }, { 106, 0, -62 }, { 92, 0, -94 }, { 58, 0, -106 }, { 0, 0, -104 }, { -56, 0, -106 }, { -94, 0, -92 }
        };
        /// <summary>The start line, in metres after the first point: far enough for the cars to stand on a straight.</summary>
        private const float StartAfter = 62f;

        public readonly Slice[] Slices;
        public readonly float Length, Spacing;
        /// <summary>Boxes with items in them, in rows across the road.</summary>
        public readonly List<Spot> Boxes = new List<Spot>();
        /// <summary>Stretches of road that push a car forward; the middle of each.</summary>
        public readonly List<Spot> Pads = new List<Spot>();
        public const float PadLong = 8f, PadWide = 4.5f;
        /// <summary>Wedges to jump from, over the whole road; where each begins.</summary>
        public readonly List<float> Ramps = new List<float>();
        public const float RampLong = 13f, RampHigh = 1.7f;

        public Track()
        {
            List<V3> line = Smooth();
            var reached = new float[line.Count + 1];
            for (int i = 0; i < line.Count; i++)
                reached[i + 1] = reached[i] + (line[(i + 1) % line.Count] - line[i]).Length;
            float around = reached[line.Count];
            int count = (int)Math.Round(around / 2f);
            var at = new V3[count];
            for (int i = 0, k = 0; i < count; i++)
            {
                // From the first point on; turned so that the start line comes first further down.
                float along = around * i / count;
                while (reached[k + 1] < along)
                    k++;
                V3 a = line[k], b = line[(k + 1) % line.Count];
                at[i] = a + (b - a) * ((along - reached[k]) / Math.Max(1e-5f, reached[k + 1] - reached[k]));
            }
            for (int round = 0; round < 6; round++)
            {
                var next = new V3[count];
                for (int i = 0; i < count; i++)
                    next[i] = (at[(i + count - 1) % count] + at[i] * 2f + at[(i + 1) % count]) * 0.25f;
                at = next;
            }
            int first = (int)(StartAfter / 2f);
            Slices = new Slice[count];
            for (int i = 0; i < count; i++)
            {
                V3 along = (at[(i + first + 1) % count] - at[(i + first + count - 1) % count]).Normalized;
                Slices[i] = new Slice { At = at[(i + first) % count], Along = along, Right = V3.Cross(new V3(0, 1, 0), along).Normalized };
                Length += (at[(i + 1) % count] - at[i]).Length;
            }
            Spacing = Length / count;

            foreach (float row in new[] { 95f, 330f, 560f, 745f, 960f, 1125f })
                foreach (float aside in new[] { -4.8f, -1.6f, 1.6f, 4.8f })
                    Boxes.Add(new Spot(row, aside));
            foreach (Spot pad in new[] { new Spot(150f, 3.6f), new Spot(400f, -3.4f), new Spot(520f, 0f), new Spot(690f, -3.6f), new Spot(850f, 3.4f), new Spot(1005f, 0f) })
                Pads.Add(pad);
            Ramps.Add(1032f);
        }

        /// <summary>A centripetal Catmull-Rom curve through the points.</summary>
        private static List<V3> Smooth()
        {
            int n = Points.GetLength(0);
            var line = new List<V3>();
            for (int i = 0; i < n; i++)
            {
                V3 a = Point(i + n - 1), b = Point(i), c = Point(i + 1), d = Point(i + 2);
                float t1 = (float)Math.Sqrt((b - a).Length), t2 = t1 + (float)Math.Sqrt((c - b).Length), t3 = t2 + (float)Math.Sqrt((d - c).Length);
                for (int k = 0; k < 40; k++)
                {
                    float t = t1 + (t2 - t1) * k / 40f;
                    V3 ab = Between(a, b, 0, t1, t), bc = Between(b, c, t1, t2, t), cd = Between(c, d, t2, t3, t);
                    line.Add(Between(Between(ab, bc, 0, t2, t), Between(bc, cd, t1, t3, t), t1, t2, t));
                }
            }
            return line;
        }

        private static V3 Point(int i)
        {
            i %= Points.GetLength(0);
            return new V3(Points[i, 0], Points[i, 1], Points[i, 2]);
        }

        private static V3 Between(V3 a, V3 b, float ta, float tb, float t) => a * ((tb - t) / (tb - ta)) + b * ((t - ta) / (tb - ta));

        /// <summary>The same place counted within one lap.</summary>
        public float Wrap(float along) => (along %= Length) < 0 ? along + Length : along;

        public Slice Around(float along)
        {
            float f = Wrap(along) / Spacing;
            int i = (int)f % Slices.Length;
            f -= (int)f;
            Slice a = Slices[i], b = Slices[(i + 1) % Slices.Length];
            return new Slice { At = a.At + (b.At - a.At) * f, Along = (a.Along + (b.Along - a.Along) * f).Normalized, Right = (a.Right + (b.Right - a.Right) * f).Normalized };
        }

        public V3 At(Spot spot, float up = 0f) => At(spot.Along, spot.Aside, up);

        public V3 At(float along, float aside, float up = 0f)
        {
            Slice s = Around(along);
            return s.At + s.Right * aside + new V3(0, up, 0);
        }

        /// <summary>Where the cars wait for the start: in pairs, the first ones nearest to the line.</summary>
        public static Spot Start(int place) => new Spot(-6f - place / 2 * 6.5f - place % 2 * 2f, place % 2 == 0 ? -3.4f : 3.4f);

        /// <summary>
        /// Finds a place on the road near where it was before, so that a bridge isn't mistaken for the road below it.
        /// </summary>
        /// <param name="total">Metres driven since the start line, all laps together; brought up to date.</param>
        /// <returns>False if the place isn't on that part of the road; then nothing changes.</returns>
        public bool Follow(V3 at, ref float total, out float aside, float window = 40f)
        {
            aside = 0f;
            int middle = (int)Math.Round(Wrap(total) / Spacing), steps = (int)(window / Spacing), best = 0;
            float nearest = float.MaxValue;
            for (int k = -steps; k <= steps; k++)
            {
                V3 to = at - Slices[((middle + k) % Slices.Length + Slices.Length) % Slices.Length].At;
                float distance = to.X * to.X + to.Z * to.Z + to.Y * to.Y * 4f;
                if (distance < nearest)
                {
                    nearest = distance;
                    best = k;
                }
            }
            Slice s = Slices[((middle + best) % Slices.Length + Slices.Length) % Slices.Length];
            V3 off = at - s.At;
            float side = V3.Dot(off, s.Right), up = off.Y;
            if (Math.Abs(side) > Reach || up > ReachUp || up < -ReachDown || best == steps || best == -steps)
                return false;
            aside = side;
            float ahead = Wrap((middle + best) * Spacing + Math.Max(-Spacing, Math.Min(Spacing, V3.Dot(off, s.Along)))) - Wrap(total);
            if (ahead > Length / 2f)
                ahead -= Length;
            else if (ahead < -Length / 2f)
                ahead += Length;
            total += ahead;
            return true;
        }
    }
}
