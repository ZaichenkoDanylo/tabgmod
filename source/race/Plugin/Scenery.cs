using System;
using System.Collections.Generic;

namespace HungerGames.Race
{
    /// <summary>Everything one sees and touches at the track: a grassy island in the sky with the road on it.</summary>
    public static class Scenery
    {
        private const float Edge = 125f, GrassAt = -0.3f, Thick = 1f, WallHigh = 1.1f, WallThick = 0.5f, UnseenHigh = 2.8f;

        public static Builder Build(Track track)
        {
            var b = new Builder();
            Island(b);
            Road(b, track);
            foreach (Track.Spot pad in track.Pads)
                Pad(b, track, pad);
            foreach (float ramp in track.Ramps)
                Ramp(b, track, ramp);
            StartLine(b, track);
            Pillars(b, track);
            Trees(b, track);
            return b;
        }

        private static void Island(Builder b)
        {
            const float cut = 26f, deep = 14f;
            float[,] corners = { { -Edge, Edge - cut }, { -Edge + cut, Edge }, { Edge - cut, Edge }, { Edge, Edge - cut }, { Edge, -Edge + cut }, { Edge - cut, -Edge }, { -Edge + cut, -Edge }, { -Edge, -Edge + cut } };
            var middle = new V3(0, GrassAt, 0);
            for (int i = 0; i < 8; i++)
            {
                int k = (i + 1) % 8;
                V3 p = new V3(corners[i, 0], GrassAt, corners[i, 1]), q = new V3(corners[k, 0], GrassAt, corners[k, 1]);
                b.Tri(Mat.Grass, Kind.Ground, middle, p, q, 0, 0, p.X, p.Z, q.X, q.Z);
                V3 pd = new V3(p.X * 0.8f, -deep, p.Z * 0.8f), qd = new V3(q.X * 0.8f, -deep, q.Z * 0.8f);
                b.Quad(Mat.Rock, Kind.Soft, p, pd, qd, q);
                b.Tri(Mat.Rock, Kind.Soft, new V3(0, -deep * 3f, 0), qd, pd, 0, 0, 60, 0, 60, 60);
            }
        }

        /// <summary>A strip of the road between two slices, from one side to another; the front is up.</summary>
        private static void Strip(Builder b, Mat mat, Kind kind, Track.Slice s, Track.Slice t, float left, float right, float up)
        {
            var h = new V3(0, up, 0);
            b.Quad(mat, kind, s.At + s.Right * left + h, t.At + t.Right * left + h, t.At + t.Right * right + h, s.At + s.Right * right + h);
        }

        private static void Road(Builder b, Track track)
        {
            int n = track.Slices.Length;
            for (int i = 0; i < n; i++)
            {
                Track.Slice s = track.Slices[i], t = track.Slices[(i + 1) % n];
                Strip(b, Mat.Asphalt, Kind.Ground, s, t, -Track.Half, Track.Half, 0f);
                if (i % 6 < 3)
                    Strip(b, Mat.Line, Kind.Soft, s, t, -0.15f, 0.15f, 0.03f);
                Mat kerb = i % 4 < 2 ? Mat.KerbRed : Mat.KerbWhite;
                Strip(b, kerb, Kind.Soft, s, t, -Track.Half, -Track.Half + 0.8f, 0.03f);
                Strip(b, kerb, Kind.Soft, s, t, Track.Half - 0.8f, Track.Half, 0.03f);

                // Sharp bends have striped walls.
                float bend = (track.Slices[(i + 5) % n].Along - track.Slices[(i + n - 5) % n].Along).Length;
                Mat wall = bend > 0.55f && i % 4 < 2 ? Mat.WallStripe : Mat.Wall;
                bool high = s.At.Y > 3f;
                float down = high ? Thick : s.At.Y - GrassAt + 0.2f, downThen = t.At.Y > 3f ? Thick : t.At.Y - GrassAt + 0.2f;
                foreach (float side in new[] { -1f, 1f })
                {
                    V3 a = s.At + s.Right * (Track.Half * side), c = t.At + t.Right * (Track.Half * side);
                    V3 a2 = s.At + s.Right * ((Track.Half + WallThick) * side), c2 = t.At + t.Right * ((Track.Half + WallThick) * side);
                    V3 up = new V3(0, WallHigh, 0), more = new V3(0, UnseenHigh, 0);
                    TwoWays(b, wall, Kind.Soft, a, c, c + up, a + up, side > 0);
                    TwoWays(b, wall, Kind.Soft, a + up, c + up, c2 + up, a2 + up, side > 0);
                    TwoWays(b, high ? Mat.Concrete : Mat.Rock, Kind.Soft, a2 + up, c2 + up, c2 - new V3(0, downThen, 0), a2 - new V3(0, down, 0), side > 0);
                    // What cars bump into is one smooth face, higher than what is seen.
                    TwoWays(b, Mat.Unseen, Kind.Solid, a - new V3(0, 0.5f, 0), c - new V3(0, 0.5f, 0), c + more, a + more, side > 0);
                }
                if (high)
                {
                    float w = Track.Half + WallThick;
                    var under = new V3(0, -Thick, 0);
                    b.Quad(Mat.Concrete, Kind.Solid, s.At + s.Right * w + under, t.At + t.Right * w + under, t.At - t.Right * w + under, s.At - s.Right * w + under);
                }
            }
        }

        /// <summary>A face that looks to the left if it stands on the right side of the road, and the other way round.</summary>
        private static void TwoWays(Builder b, Mat mat, Kind kind, V3 p, V3 q, V3 r, V3 s, bool right)
        {
            if (right)
                b.Quad(mat, kind, p, q, r, s);
            else
                b.Quad(mat, kind, q, p, s, r);
        }

        private static void Pad(Builder b, Track track, Track.Spot pad)
        {
            const int parts = 4;
            for (int i = 0; i < parts; i++)
            {
                Track.Slice s = track.Around(pad.Along + Track.PadLong * ((float)i / parts - 0.5f)), t = track.Around(pad.Along + Track.PadLong * ((i + 1f) / parts - 0.5f));
                Strip(b, Mat.Boost, Kind.Soft, s, t, pad.Aside - Track.PadWide / 2, pad.Aside + Track.PadWide / 2, 0.05f);
            }
        }

        private static void Ramp(Builder b, Track track, float from)
        {
            Track.Slice s = track.Around(from), t = track.Around(from + Track.RampLong);
            var up = new V3(0, Track.RampHigh, 0);
            float w = Track.Half;
            V3 a = s.At - s.Right * w + new V3(0, 0.02f, 0), c = s.At + s.Right * w + new V3(0, 0.02f, 0), d = t.At + t.Right * w, e = t.At - t.Right * w;
            b.Quad(Mat.Checker, Kind.Ground, a, e + up, d + up, c);
            b.Quad(Mat.Steel, Kind.Solid, d, d + up, e + up, e);
        }

        private static void StartLine(Builder b, Track track)
        {
            Strip(b, Mat.Checker, Kind.Soft, track.Around(-1f), track.Around(1f), -Track.Half + 0.8f, Track.Half - 0.8f, 0.05f);
            Track.Slice s = track.Around(0f);
            float yaw = (float)(Math.Atan2(s.Along.X, s.Along.Z) * 180 / Math.PI);
            foreach (float side in new[] { -1f, 1f })
                b.Box(Mat.Steel, Kind.Soft, s.At + s.Right * (side * (Track.Half + 1f)) + new V3(0, 3.6f, 0), 0.6f, 7.8f, 0.6f, yaw);
            b.Box(Mat.Checker, Kind.Soft, s.At + new V3(0, 6.6f, 0), Track.Half * 2 + 2.6f, 1.6f, 0.5f, yaw);
            b.Box(Mat.Banner, Kind.Soft, s.At + new V3(0, 7.6f, 0), Track.Half * 2 + 3f, 0.4f, 0.7f, yaw);
            // Where the cars wait.
            for (int i = 0; i < Track.Grid; i++)
            {
                Track.Spot spot = Track.Start(i);
                Strip(b, Mat.Line, Kind.Soft, track.Around(spot.Along + 2.8f), track.Around(spot.Along + 3.1f), spot.Aside - 1.6f, spot.Aside + 1.6f, 0.04f);
            }
        }

        private static bool Free(Track track, V3 at, float within, float below = float.MaxValue)
        {
            foreach (Track.Slice s in track.Slices)
            {
                V3 off = s.At - at;
                if (s.At.Y < below && off.X * off.X + off.Z * off.Z < within * within)
                    return false;
            }
            return true;
        }

        private static void Pillars(Builder b, Track track)
        {
            for (int i = 0; i < track.Slices.Length; i += 9)
            {
                Track.Slice s = track.Slices[i];
                if (s.At.Y < 3.2f)
                    continue;
                float yaw = (float)(Math.Atan2(s.Along.X, s.Along.Z) * 180 / Math.PI), top = s.At.Y - Thick, height = top - GrassAt;
                foreach (float side in new[] { -5.5f, 5.5f })
                {
                    V3 foot = s.At + s.Right * side;
                    if (Free(track, foot, Track.Half + 2.2f, s.At.Y - 5f))
                        b.Box(Mat.Concrete, Kind.Solid, new V3(foot.X, GrassAt + height / 2, foot.Z), 1.3f, height, 1.3f, yaw);
                }
            }
        }

        private static void Trees(Builder b, Track track)
        {
            var random = new Rng(7);
            int planted = 0;
            for (int i = 0; i < 900 && planted < 130; i++)
            {
                var at = new V3(random.Range(-Edge + 6, Edge - 6), GrassAt, random.Range(-Edge + 6, Edge - 6));
                float size = random.Range(0.8f, 1.5f);
                if (Math.Abs(at.X) + Math.Abs(at.Z) > Edge * 2 - 34f || !Free(track, at, Track.Half + 3.5f + size * 2f))
                    continue;
                planted++;
                b.Prism(Mat.Trunk, Kind.Soft, at, 0.35f * size, 0.25f * size, 2f * size, 6, false);
                Mat leaves = random.Value < 0.5f ? Mat.Leaves : Mat.DarkGrass;
                for (int k = 0; k < 3; k++)
                    b.Prism(leaves, Kind.Soft, new V3(at.X, at.Y + (1.5f + k * 1.4f) * size, at.Z), (2.1f - k * 0.55f) * size, (0.9f - k * 0.45f) * size, 1.6f * size, 7);
            }
        }
    }
}
