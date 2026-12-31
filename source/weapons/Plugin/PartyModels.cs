using System;

namespace HungerGames.Weapons
{
    /// <summary>The things of version 1.8.</summary>
    public static partial class Models
    {
        /// <summary>A lumpy potato that is glowing at one end, with a burning fuse and a face that has had enough.</summary>
        public static Shape HotPotato()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, -0.004f, -0.088f), At(0, -0.002f, -0.080f), At(0, 0, -0.060f), At(0, 0.004f, -0.025f), At(0, 0.002f, 0.015f), At(0, -0.003f, 0.050f), At(0, -0.004f, 0.074f), At(0, -0.004f, 0.082f) },
                new[] { 0.006f, 0.026f, 0.047f, 0.060f, 0.057f, 0.050f, 0.030f, 0.008f }, 1f, Paint.PaleWood, 16);
            // Sprouts and dents.
            foreach (P3 p in new[] { At(0.044f, 0.032f, -0.040f), At(-0.050f, 0.026f, 0.020f), At(0.030f, -0.046f, 0.012f), At(-0.036f, -0.036f, -0.040f), At(0.010f, 0.057f, -0.050f) })
                Ball(s, p, 0.009f, Paint.Leather, 0.7f, 5, 8);
            // The face is on both sides, so that it is always seen.
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -0.018f, 0.026f })
                {
                    Ball(s, At(x * 0.053f, 0.016f, z), 0.013f, Paint.White, 1f, 6, 10);
                    Ball(s, At(x * 0.063f, 0.013f, z), 0.006f, Paint.Black, 1f, 5, 8);
                }
                s.Tube(At(x * 0.063f, 0.036f, -0.032f), At(x * 0.066f, 0.024f, -0.004f), 0.004f, 0.004f, Paint.Black, 5);
                s.Tube(At(x * 0.062f, 0.036f, 0.040f), At(x * 0.066f, 0.024f, 0.012f), 0.004f, 0.004f, Paint.Black, 5);
                s.Bend(new[] { At(x * 0.056f, -0.026f, -0.014f), At(x * 0.059f, -0.018f, 0.004f), At(x * 0.055f, -0.026f, 0.022f) }, 0.004f, 0.004f, Paint.Blood, Paint.Blood, 5);
            }
            s.Bend(new[] { At(0, 0.054f, 0f), At(0, 0.080f, 0.006f), At(0, 0.094f, 0.022f), At(0, 0.100f, 0.040f) }, 0.006f, 0.005f, Paint.White, Paint.Grey, 6);
            Ball(s, At(0, 0.102f, 0.045f), 0.012f, Paint.Orange, 1f, 6, 8);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                s.Tube(At(0, 0.102f, 0.045f), At(i % 2 == 0 ? 0.014f : -0.014f, 0.102f + 0.028f * (float)Math.Sin(a), 0.045f + 0.028f * (float)Math.Cos(a)), 0.006f, 0.0005f, Paint.Honey, 5);
            }
            return s;
        }

        /// <summary>A round flask, half pink and half turquoise, with a question mark on it.</summary>
        public static Shape Potion()
        {
            var s = new Shape();
            P3 c = At(0, -0.02f, 0);
            s.Lathe(c, Up, Paint.Turquoise, 20, -0.062f, 0f, -0.062f, 0.034f, -0.048f, 0.054f, -0.026f, 0.067f, 0.000f, 0.071f);
            s.Lathe(c, Up, Paint.Magenta, 20, 0.000f, 0.071f, 0.026f, 0.066f, 0.048f, 0.050f, 0.060f, 0.032f, 0.066f, 0.022f);
            s.Lathe(c, Up, Paint.Cyan, 16, 0.066f, 0.022f, 0.105f, 0.020f, 0.107f, 0.027f, 0.117f, 0.027f, 0.119f, 0.020f);
            s.Lathe(c, Up, Paint.Wood, 12, 0.117f, 0.018f, 0.142f, 0.021f, 0.145f, 0.018f, 0.145f, 0f);
            foreach (P3 p in new[] { At(0.040f, 0.030f, 0.036f), At(-0.044f, 0.020f, 0.036f), At(0.030f, -0.052f, 0.048f), At(0.020f, 0.028f, -0.052f), At(-0.044f, -0.046f, -0.036f) })
                Ball(s, p, 0.008f, Paint.White, 1f, 5, 8);
            foreach (float x in new[] { -1f, 1f })
            {
                // Round the belly it would sink in, so the mark stands a little off it.
                s.Bend(new[] { At(x * 0.071f, 0.006f, -0.022f * x), At(x * 0.071f, 0.022f, -0.014f * x), At(x * 0.071f, 0.026f, 0.002f), At(x * 0.071f, 0.018f, 0.016f * x), At(x * 0.075f, 0.002f, 0.014f * x), At(x * 0.076f, -0.010f, 0.002f), At(x * 0.075f, -0.026f, 0.001f) },
                    0.0065f, 0.0065f, Paint.White, Paint.White, 6);
                Ball(s, At(x * 0.071f, -0.045f, 0f), 0.008f, Paint.White, 1f, 6, 8);
            }
            return s;
        }

        /// <summary>A fat red pepper with a green cap.</summary>
        public static Shape Chili()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, 0.020f, -0.082f), At(0, 0.018f, -0.074f), At(0, 0.012f, -0.050f), At(0, 0.000f, -0.012f), At(0, -0.006f, 0.030f), At(0, 0.000f, 0.070f), At(0, 0.018f, 0.102f), At(0, 0.044f, 0.122f) },
                new[] { 0.008f, 0.026f, 0.036f, 0.036f, 0.030f, 0.021f, 0.011f, 0.002f }, 1f, Paint.Red, 14);
            // A glint along the back.
            s.Bend(new[] { At(0.020f, 0.036f, -0.048f), At(0.021f, 0.026f, -0.012f), At(0.018f, 0.016f, 0.024f) }, 0.004f, 0.003f, Paint.Pink, Paint.Pink, 5);
            s.Lathe(At(0, 0.020f, -0.082f), At(0, 0.12f, -1f).Unit, Paint.Green, 12, -0.018f, 0.032f, -0.010f, 0.032f, 0.004f, 0.018f, 0.010f, 0.010f, 0.010f, 0f);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                P3 d = At((float)Math.Cos(a), (float)Math.Sin(a), 0);
                s.Tube(At(0, 0.018f, -0.070f) + d * 0.026f, At(0, 0.012f, -0.044f) + d * 0.038f, 0.008f, 0.001f, Paint.Green, 5);
            }
            s.Bend(new[] { At(0, 0.020f, -0.086f), At(0, 0.030f, -0.108f), At(0, 0.050f, -0.122f) }, 0.008f, 0.006f, Paint.Green, Paint.Olive, 7);
            return s;
        }

        /// <summary>An upside-down box with a strip of tape, a slit to look through and two holes for the hands. The middle is at the origin, 0.28 high.</summary>
        public static Shape PaperBox()
        {
            var s = new Shape();
            const float w = 0.10f, h = 0.14f;
            s.Box(-w, -h, -w, w, h, w, Paint.PaleWood);
            // Edges and the seam, darker.
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    s.Box(x * w - 0.002f, -h, z * w - 0.002f, x * w + 0.002f, h + 0.001f, z * w + 0.002f, Paint.Wood);
            s.Box(-0.018f, h, -w - 0.001f, 0.018f, h + 0.002f, w + 0.001f, Paint.Honey);
            foreach (float z in new[] { -1f, 1f })
                s.Box(-0.018f, h - 0.055f, Math.Min(z * w, z * (w + 0.002f)), 0.018f, h + 0.002f, Math.Max(z * w, z * (w + 0.002f)), Paint.Honey);
            // Looking out, and two eyes in the dark.
            s.Box(-0.058f, 0.044f, w, 0.058f, 0.068f, w + 0.0015f, Paint.Black);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.020f, 0.056f, w + 0.0015f), 0.0085f, Paint.White, 1f, 5, 8);
                Ball(s, At(x * 0.020f, 0.056f, w + 0.0085f), 0.004f, Paint.Black, 1f, 4, 6);
                float a = x * w, b = x * (w + 0.0015f);
                s.Box(Math.Min(a, b), 0.030f, -0.026f, Math.Max(a, b), 0.048f, 0.026f, Paint.DarkWood);
            }
            // "This side up", and it is wrong.
            foreach (float x in new[] { -0.040f, 0.040f })
            {
                s.Box(x - 0.005f, -0.060f, w, x + 0.005f, -0.030f, w + 0.0015f, Paint.Blood);
                for (int i = 0; i < 4; i++)
                    s.Box(x - 0.004f * (i + 1) + 0.002f, -0.086f + i * 0.0065f, w, x + 0.004f * (i + 1) - 0.002f, -0.0795f + i * 0.0065f, w + 0.0015f, Paint.Blood);
            }
            return s;
        }
    }
}
