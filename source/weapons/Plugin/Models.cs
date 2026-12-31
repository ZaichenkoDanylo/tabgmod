using System;

namespace HungerGames.Weapons
{
    /// <summary>Our own low-poly models, all of our own design.</summary>
    public static partial class Models
    {
        private static P3 At(float x, float y, float z) => new P3(x, y, z);
        private static readonly P3 Ahead = new P3(0, 0, 1), Up = new P3(0, 1, 0), Right = new P3(1, 0, 0);

        /// <summary>A pistol grip shaped for the fingers, with a trigger and its guard.</summary>
        private static Shape Grip(Shape s, Paint paint, Paint metal, float half = 0.018f)
        {
            s.Plate(0, half, 0.006f, paint, -0.050f, 0.045f, 0.012f, 0.045f, 0.008f, 0.005f, -0.004f, -0.018f, 0.000f, -0.038f, -0.012f, -0.056f,
                -0.008f, -0.076f, -0.020f, -0.108f, -0.026f, -0.118f, -0.072f, -0.110f, -0.066f, -0.070f, -0.052f, -0.020f);
            for (int i = 0; i < 4; i++)
                s.Plate(0, half + 0.0015f, 0.001f, metal, -0.056f - i * 0.003f, -0.030f - i * 0.018f, -0.018f - i * 0.004f, -0.036f - i * 0.018f,
                    -0.019f - i * 0.004f, -0.041f - i * 0.018f, -0.057f - i * 0.003f, -0.035f - i * 0.018f);
            s.Sweep(new[] { At(0, 0.012f, 0.004f), At(0, -0.012f, 0.012f), At(0, -0.026f, 0.030f), At(0, -0.028f, 0.056f), At(0, -0.014f, 0.074f), At(0, 0.035f, 0.080f) },
                new[] { 0.0035f }, 1.8f, metal, 6);
            s.Sweep(new[] { At(0, 0.035f, 0.040f), At(0, 0.012f, 0.044f), At(0, -0.010f, 0.036f) }, new[] { 0.005f, 0.003f }, 1f, metal, 6);
            return s;
        }

        private static Shape Screws(Shape s, float half, float size, Paint paint, params float[] places)
        {
            for (int i = 0; i + 1 < places.Length; i += 2)
                foreach (float x in new[] { -1f, 1f })
                    s.Lathe(At(x * half, places[i + 1], places[i]), Right * x, paint, 8, 0f, size, 0.002f, size, 0.0035f, size * 0.6f, 0.0035f, 0f);
            return s;
        }

        /// <summary>What stays in the hands: a butcher's handle, wrapped in leather, with an iron socket.</summary>
        public static Shape HookHandle()
        {
            var s = new Shape { Muzzle = At(0, 0.05f, 0.42f) };
            P3 c = At(0, 0.05f, 0);
            s.Lathe(c, Ahead, Paint.DarkWood, 10, -0.17f, 0f, -0.17f, 0.026f, -0.10f, 0.034f, 0.0f, 0.029f, 0.06f, 0.027f, 0.12f, 0.032f, 0.30f, 0.028f, 0.30f, 0f);
            s.Lathe(c, Ahead, Paint.Iron, 10, -0.215f, 0f, -0.215f, 0.028f, -0.200f, 0.040f, -0.165f, 0.038f, -0.155f, 0.030f, -0.155f, 0f);
            for (int i = 0; i < 6; i++)
                s.Lathe(At(0, 0.05f, 0.105f + i * 0.026f), Ahead, i == 2 || i == 3 ? Paint.Blood : Paint.Leather, 10, 0f, 0.029f, 0.004f, 0.038f, 0.020f, 0.036f, 0.025f, 0.029f);
            s.Lathe(c, Ahead, Paint.Iron, 8, 0.27f, 0f, 0.27f, 0.038f, 0.28f, 0.046f, 0.32f, 0.044f, 0.34f, 0.034f, 0.365f, 0.030f, 0.365f, 0.020f, 0.34f, 0.018f, 0.34f, 0f);
            s.Plate(0, 0.017f, 0.005f, Paint.DarkWood, -0.062f, 0.045f, 0.005f, 0.045f, 0.000f, -0.010f, -0.022f, -0.100f, -0.030f, -0.115f, -0.070f, -0.110f, -0.074f, -0.095f, -0.060f, -0.010f);
            Screws(s, 0.017f, 0.007f, Paint.Iron, -0.035f, 0.015f, -0.050f, -0.085f);
            s.Ring(At(0, 0.05f, 0.385f), 0.026f, 0.009f, Paint.DarkIron, false, 1f, 12);
            return s;
        }

        /// <summary>The flying part, a heavy meat hook; its origin is the ring that the chain holds, and it points along z.</summary>
        public static Shape HookHead()
        {
            var s = new Shape();
            s.Ring(At(0, 0, 0.03f), 0.030f, 0.010f, Paint.DarkIron, true, 1f, 12);
            s.Lathe(At(0, 0, 0.05f), Ahead, Paint.DarkIron, 8, 0f, 0f, 0f, 0.024f, 0.008f, 0.034f, 0.036f, 0.034f, 0.048f, 0.024f, 0.048f, 0f);
            // Along the shank, then forward, down and back, to a tip that points up at the shank.
            const int n = 25;
            var path = new P3[n];
            var thick = new float[n];
            path[0] = At(0, 0, 0.085f);
            for (int i = 0; i < n; i++)
            {
                double angle = Math.PI * (0.5 - 1.40 * (i - 1) / (n - 2));
                if (i > 0)
                    path[i] = At(0, -0.11f + 0.11f * (float)Math.Sin(angle), 0.21f + 0.11f * (float)Math.Cos(angle));
                float t = i / (n - 1f);
                thick[i] = t < 0.78f ? 0.018f + 0.017f * (float)Math.Sin(Math.PI * t / 0.9f) : 0.0245f * (1f - t) / 0.22f + 0.0005f;
            }
            s.Sweep(path, thick, 0.6f, Paint.Iron, 8);
            // The edge is bright from use, and the point has seen some work.
            const int from = 16;
            var tip = new P3[n - from];
            var red = new float[n - from];
            for (int i = from; i < n; i++)
            {
                tip[i - from] = path[i];
                red[i - from] = thick[i] + 0.0015f;
            }
            s.Sweep(tip, red, 0.62f, Paint.Blood, 8);
            for (int i = 0; i < 3; i++)
                s.Tube(At(-0.026f, path[7 + i * 3].Y, path[7 + i * 3].Z), At(0.026f, path[7 + i * 3].Y, path[7 + i * 3].Z), 0.008f, 0.008f, Paint.DarkIron, 6);
            return s;
        }

        /// <summary>One link of the chain, 14 cm long.</summary>
        public static Shape Link() => new Shape().Ring(At(0, 0, 0), 0.034f, 0.011f, Paint.Iron, false, 2f, 12);

        /// <summary>A heavy dark rifle: a glowing rod in coils under a long top rail.</summary>
        public static Shape Railgun()
        {
            var s = new Shape { Muzzle = At(0, 0.09f, 0.86f) };
            Grip(s, Paint.Rubber, Paint.DarkIron);
            s.Plate(0, 0.040f, 0.012f, Paint.Olive, -0.20f, 0.045f, -0.06f, 0.022f, 0.12f, 0.022f, 0.16f, 0.000f, 0.27f, 0.000f, 0.31f, 0.040f, 0.31f, 0.135f, 0.27f, 0.160f, -0.12f, 0.160f, -0.20f, 0.125f);
            s.Plate(0, 0.030f, 0.008f, Paint.DarkIron, -0.19f, 0.125f, -0.19f, 0.045f, -0.26f, 0.010f, -0.36f, -0.050f, -0.40f, -0.050f, -0.40f, 0.105f, -0.36f, 0.125f);
            // A window on what glows inside.
            s.Plate(0, 0.043f, 0.004f, Paint.DarkIron, -0.09f, 0.062f, 0.20f, 0.050f, 0.24f, 0.080f, 0.20f, 0.122f, -0.09f, 0.122f, -0.13f, 0.092f);
            for (int i = 0; i < 5; i++)
                s.Plate(0, 0.046f, 0.003f, Paint.Lime, -0.075f + i * 0.055f, 0.074f, -0.045f + i * 0.055f, 0.074f, -0.045f + i * 0.055f, 0.110f, -0.075f + i * 0.055f, 0.110f);
            P3 c = At(0, 0.09f, 0);
            s.Lathe(c, Ahead, Paint.Lime, 10, 0.28f, 0.015f, 0.80f, 0.015f, 0.84f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float z = 0.33f + i * 0.082f, r = 0.056f - i * 0.003f;
                s.Lathe(At(0, 0.09f, z), Ahead, i == 5 ? Paint.Olive : Paint.DarkIron, 14, 0f, 0.017f, 0f, r - 0.006f, 0.006f, r, 0.026f, r, 0.032f, r - 0.006f, 0.032f, 0.017f);
            }
            s.Plate(0, 0.012f, 0.004f, Paint.DarkIron, 0.20f, 0.135f, 0.80f, 0.128f, 0.84f, 0.136f, 0.80f, 0.152f, 0.20f, 0.162f);
            s.Plate(0, 0.012f, 0.004f, Paint.Iron, 0.28f, 0.032f, 0.72f, 0.046f, 0.72f, 0.056f, 0.28f, 0.056f);
            // The cable that feeds the coils.
            s.Sweep(new[] { At(0.034f, 0.020f, 0.20f), At(0.034f, -0.030f, 0.26f), At(0.034f, -0.022f, 0.36f), At(0.034f, 0.045f, 0.42f) }, new[] { 0.008f }, 1f, Paint.Black, 8);
            Screws(s, 0.040f, 0.008f, Paint.Steel, 0.27f, 0.030f, -0.17f, 0.080f);
            return s;
        }

        /// <summary>A ray pistol from an old comic: a red bulb of a body, cooling rings and something green inside.</summary>
        public static Shape Blaster()
        {
            var s = new Shape { Muzzle = At(0, 0.075f, 0.30f) };
            Grip(s, Paint.Black, Paint.Steel, 0.017f);
            P3 c = At(0, 0.075f, 0);
            s.Lathe(c, Ahead, Paint.Red, 18, -0.125f, 0f, -0.120f, 0.012f, -0.095f, 0.032f, -0.045f, 0.044f, 0.020f, 0.046f, 0.080f, 0.038f, 0.125f, 0.024f, 0.125f, 0f);
            s.Plate(0, 0.005f, 0.002f, Paint.Red, -0.110f, 0.095f, -0.020f, 0.115f, 0.055f, 0.112f, -0.015f, 0.138f, -0.105f, 0.142f);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Lathe(At(x * 0.040f, 0.075f, -0.010f), Right * x, Paint.Steel, 16, 0f, 0.027f, 0.007f, 0.027f, 0.010f, 0.020f, 0.006f, 0.018f, 0.006f, 0f);
                s.Lathe(At(x * 0.043f, 0.075f, -0.010f), Right * x, Paint.Green, 12, 0f, 0.014f, 0.007f, 0.010f, 0.008f, 0f);
            }
            s.Lathe(c, Ahead, Paint.Steel, 14, 0.12f, 0.016f, 0.262f, 0.011f, 0.262f, 0f);
            for (int i = 0; i < 4; i++)
                s.Lathe(At(0, 0.075f, 0.128f + i * 0.026f), Ahead, i % 2 == 0 ? Paint.Red : Paint.Steel, 18, 0f, 0.014f, 0.002f, 0.043f - i * 0.006f, 0.009f, 0.043f - i * 0.006f, 0.011f, 0.014f);
            Ball(s, At(0, 0.075f, 0.276f), 0.021f, Paint.Green, 1f, 9, 14);
            s.Lathe(c, Ahead, Paint.Steel, 14, 0.247f, 0.011f, 0.250f, 0.019f, 0.258f, 0.022f, 0.262f, 0.016f);
            // The battery with the green stuff, out of the line of sight.
            s.Lathe(At(0, 0.040f, 0.105f), Up * -1f, Paint.Steel, 14, -0.010f, 0.018f, 0.010f, 0.018f, 0.010f, 0f);
            s.Lathe(At(0, 0.030f, 0.105f), Up * -1f, Paint.Green, 12, 0f, 0.013f, 0.034f, 0.013f, 0.034f, 0f);
            s.Lathe(At(0, -0.002f, 0.105f), Up * -1f, Paint.Steel, 14, 0f, 0f, 0f, 0.018f, 0.010f, 0.018f, 0.014f, 0.010f, 0.014f, 0f);
            return s;
        }

        /// <summary>Two short barrels side by side, taped together, with a cut-off wooden grip.</summary>
        public static Shape Kickback()
        {
            var s = new Shape { Muzzle = At(0, 0.07f, 0.46f) };
            s.Plate(0, 0.021f, 0.008f, Paint.PaleWood, -0.080f, 0.088f, 0.00f, 0.045f, 0.00f, 0.015f, -0.045f, -0.005f, -0.080f, -0.050f, -0.098f, -0.105f, -0.150f, -0.095f, -0.148f, -0.040f, -0.120f, 0.035f);
            s.Plate(0, 0.023f, 0.003f, Paint.White, -0.094f, -0.058f, -0.102f, -0.084f, -0.153f, -0.074f, -0.150f, -0.048f);
            s.Plate(0, 0.042f, 0.010f, Paint.Steel, -0.088f, 0.092f, -0.075f, 0.035f, -0.030f, 0.018f, 0.12f, 0.022f, 0.12f, 0.098f, -0.055f, 0.104f);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Lathe(At(x * 0.023f, 0.07f, 0), Ahead, Paint.DarkIron, 16, 0.11f, 0.026f, 0.43f, 0.0235f, 0.432f, 0.027f, 0.46f, 0.027f, 0.46f, 0.018f, 0.38f, 0.018f, 0.38f, 0f);
                // Hammers, and shells at hand on the side.
                s.Plate(x * 0.020f, 0.006f, 0.002f, Paint.Steel, -0.060f, 0.098f, -0.045f, 0.098f, -0.070f, 0.128f, -0.090f, 0.126f);
                for (int i = 0; i < 3; i++)
                {
                    s.Tube(At(x * 0.050f, 0.036f, -0.010f + i * 0.036f), At(x * 0.050f, 0.076f, -0.010f + i * 0.036f), 0.0125f, 0.0125f, Paint.Red, 10);
                    s.Tube(At(x * 0.050f, 0.026f, -0.010f + i * 0.036f), At(x * 0.050f, 0.037f, -0.010f + i * 0.036f), 0.0140f, 0.0140f, Paint.Brass, 10);
                }
            }
            s.Plate(0, 0.053f, 0.004f, Paint.Leather, -0.028f, 0.050f, 0.080f, 0.050f, 0.080f, 0.060f, -0.028f, 0.060f);
            s.Plate(0, 0.036f, 0.010f, Paint.PaleWood, 0.17f, 0.018f, 0.33f, 0.022f, 0.350f, 0.038f, 0.34f, 0.060f, 0.16f, 0.060f, 0.15f, 0.030f);
            foreach (float z in new[] { 0.205f, 0.365f })
                s.Plate(0, 0.053f, 0.008f, Paint.White, z, 0.040f, z + 0.030f, 0.041f, z + 0.028f, 0.099f, z - 0.002f, 0.100f);
            s.Sweep(new[] { At(0, 0.020f, -0.035f), At(0, -0.020f, -0.028f), At(0, -0.030f, 0.000f), At(0, -0.024f, 0.030f), At(0, 0.022f, 0.040f) }, new[] { 0.0035f }, 1.8f, Paint.Steel, 6);
            s.Sweep(new[] { At(0, 0.020f, 0.004f), At(0, -0.004f, 0.006f), At(0, -0.016f, -0.002f) }, new[] { 0.004f, 0.003f }, 1f, Paint.Brass, 6);
            return s;
        }

        /// <summary>A ball of a few rings; squash is its height against its width.</summary>
        private static Shape Ball(Shape s, P3 centre, float radius, Paint paint, float squash = 1f, int rings = 6, int sides = 10)
        {
            for (int i = 0; i < rings; i++)
            {
                double a = Math.PI * i / rings, b = Math.PI * (i + 1) / rings;
                s.Tube(centre + At(0, -radius * squash * (float)Math.Cos(a), 0), centre + At(0, -radius * squash * (float)Math.Cos(b), 0),
                    radius * (float)Math.Sin(a), radius * (float)Math.Sin(b), paint, sides);
            }
            return s;
        }

        /// <summary>A white and golden shoulder launcher that ends in a wolf's open jaws.</summary>
        public static Shape HornetNest()
        {
            var s = new Shape { Muzzle = At(0, 0.13f, 0.62f) };
            Grip(s, Paint.Leather, Paint.Gold, 0.020f);
            P3 c = At(0, 0.13f, 0);
            s.Lathe(c, Ahead, Paint.White, 18, -0.44f, 0f, -0.44f, 0.050f, -0.38f, 0.060f, 0.30f, 0.060f, 0.42f, 0.068f, 0.58f, 0.066f, 0.58f, 0.054f, 0.48f, 0.054f);
            s.Lathe(c, Ahead, Paint.Black, 18, 0.48f, 0.054f, 0.48f, 0f);
            foreach (float z in new[] { -0.30f, -0.14f, 0.14f })
                s.Lathe(At(0, 0.13f, z), Ahead, Paint.Gold, 18, 0f, 0.060f, 0.006f, 0.067f, 0.034f, 0.067f, 0.040f, 0.060f);
            s.Lathe(c, Ahead, Paint.Gold, 18, -0.56f, 0.066f, -0.57f, 0.080f, -0.55f, 0.084f, -0.44f, 0.056f, -0.42f, 0.060f);
            s.Lathe(c, Ahead, Paint.Black, 18, -0.46f, 0f, -0.56f, 0.066f);
            s.Plate(0, 0.030f, 0.007f, Paint.DarkIron, -0.10f, 0.035f, 0.10f, 0.035f, 0.14f, 0.050f, 0.14f, 0.085f, -0.13f, 0.085f);
            s.Plate(0, 0.020f, 0.006f, Paint.Leather, 0.18f, 0.085f, 0.19f, -0.010f, 0.205f, -0.030f, 0.240f, -0.030f, 0.245f, -0.010f, 0.235f, 0.085f);
            foreach (float x in new[] { -1f, 1f })
            {
                // The head: ears back, a long nose over the muzzle, the jaw below, and teeth between them.
                s.Plate(x * 0.066f, 0.014f, 0.006f, Paint.Gold, 0.24f, 0.115f, 0.20f, 0.165f, 0.27f, 0.170f, 0.25f, 0.195f, 0.33f, 0.195f, 0.45f, 0.200f, 0.53f, 0.180f, 0.66f, 0.172f, 0.695f, 0.152f, 0.68f, 0.132f, 0.58f, 0.136f, 0.48f, 0.120f, 0.36f, 0.105f);
                s.Plate(x * 0.060f, 0.012f, 0.005f, Paint.Gold, 0.30f, 0.100f, 0.44f, 0.092f, 0.60f, 0.086f, 0.645f, 0.076f, 0.62f, 0.054f, 0.44f, 0.050f, 0.32f, 0.066f);
                s.Plate(x * 0.050f, 0.008f, 0.003f, Paint.White, 0.33f, 0.190f, 0.42f, 0.196f, 0.36f, 0.225f, 0.24f, 0.250f);
                s.Plate(x * 0.081f, 0.003f, 0.001f, Paint.Cyan, 0.455f, 0.166f, 0.505f, 0.158f, 0.490f, 0.174f);
                for (int i = 0; i < 4; i++)
                {
                    s.Tube(At(x * 0.064f, 0.136f, 0.655f - i * 0.036f), At(x * 0.064f, i == 0 ? 0.100f : 0.118f, 0.655f - i * 0.036f), 0.008f, 0.0005f, Paint.White, 5);
                    s.Tube(At(x * 0.060f, 0.082f, 0.615f - i * 0.036f), At(x * 0.060f, i == 0 ? 0.112f : 0.098f, 0.615f - i * 0.036f), 0.007f, 0.0005f, Paint.White, 5);
                }
                // The mane.
                for (int i = 0; i < 3; i++)
                    s.Plate(x * 0.066f, 0.005f, 0.002f, i == 1 ? Paint.Gold : Paint.White, 0.24f - i * 0.05f, 0.170f - i * 0.028f, 0.02f - i * 0.06f, 0.205f - i * 0.036f, 0.20f - i * 0.05f, 0.140f - i * 0.028f);
            }
            s.Plate(0, 0.060f, 0.0025f, Paint.Gold, 0.45f, 0.186f, 0.45f, 0.202f, 0.53f, 0.184f, 0.66f, 0.175f, 0.69f, 0.158f, 0.66f, 0.162f);
            return s;
        }

        public static Shape Rocket()
        {
            var s = new Shape();
            P3 c = At(0, 0, 0);
            s.Lathe(c, Ahead, Paint.Gold, 12, -0.17f, 0f, -0.17f, 0.020f, -0.13f, 0.034f, 0.08f, 0.036f, 0.08f, 0f);
            foreach (float z in new[] { -0.10f, -0.03f, 0.04f })
                s.Lathe(At(0, 0, z), Ahead, Paint.White, 12, 0f, 0.034f, 0.003f, 0.038f, 0.027f, 0.038f, 0.030f, 0.034f);
            s.Lathe(c, Ahead, Paint.Gold, 12, 0.08f, 0.036f, 0.12f, 0.033f, 0.16f, 0.020f, 0.21f, 0f);
            foreach (float x in new[] { -1f, 1f })
                s.Plate(x * 0.040f, 0.004f, 0.001f, Paint.White, 0.03f, 0.010f, -0.10f, 0.075f, -0.16f, 0.070f, -0.12f, 0.010f);
            return s;
        }

        /// <summary>A slim throwing knife with a ring at its end.</summary>
        public static Shape Knife()
        {
            var s = new Shape { Muzzle = At(0, 0.03f, 0.24f) };
            s.Plate(0, 0.0060f, 0.0045f, Paint.Steel, 0.045f, 0.030f, 0.075f, 0.007f, 0.110f, 0.010f, 0.250f, 0.030f, 0.110f, 0.050f, 0.075f, 0.053f);
            s.Plate(0, 0.0075f, 0.002f, Paint.Cyan, 0.060f, 0.030f, 0.090f, 0.021f, 0.205f, 0.030f, 0.090f, 0.039f);
            s.Lathe(At(0, 0.03f, 0), Ahead, Paint.Navy, 8, -0.060f, 0f, -0.060f, 0.007f, 0.048f, 0.007f, 0.055f, 0f);
            for (int i = 0; i < 6; i++)
                s.Lathe(At(0, 0.03f, -0.052f + i * 0.015f), Ahead, Paint.White, 8, 0f, 0.007f, 0.002f, 0.010f, 0.008f, 0.010f, 0.010f, 0.007f);
            s.Ring(At(0, 0.03f, -0.078f), 0.017f, 0.0045f, Paint.Steel, false, 1f, 14);
            return s;
        }

        /// <summary>One in the hand and four that hang in the air around it like a fan.</summary>
        public static Shape Knives()
        {
            Shape one = Knife();
            var s = new Shape { Muzzle = one.Muzzle }.Add(one, At(0, 0, 0));
            for (int i = 0; i < 4; i++)
            {
                float side = i < 2 ? -1f : 1f, far = i % 2 + 1;
                s.Add(one, At(side * 0.060f * far, -0.020f * far, -0.020f * far), 0.16 * far);
            }
            return s;
        }

        /// <summary>The handle in the hand, the head where the ball is hit.</summary>
        public static Shape GolfClub()
        {
            var s = new Shape { Muzzle = At(0, 0, 0.86f) };
            P3 c = At(0, 0, 0);
            s.Lathe(c, Ahead, Paint.Rubber, 14, -0.17f, 0f, -0.17f, 0.014f, -0.165f, 0.019f, -0.155f, 0.018f, 0.14f, 0.013f, 0.145f, 0f);
            for (int i = 0; i < 9; i++)
                s.Lathe(At(0, 0, -0.140f + i * 0.030f), Ahead, Paint.Blue, 14, 0f, 0.0165f - i * 0.0005f, 0.001f, 0.0188f - i * 0.0005f, 0.007f, 0.0188f - i * 0.0005f, 0.008f, 0.0165f - i * 0.0005f);
            s.Lathe(c, Ahead, Paint.Steel, 12, 0.14f, 0.0085f, 0.30f, 0.0085f, 0.30f, 0.0078f, 0.45f, 0.0078f, 0.45f, 0.0071f, 0.60f, 0.0071f, 0.60f, 0.0064f, 0.80f, 0.0064f);
            s.Lathe(c, Ahead, Paint.Blue, 12, 0.755f, 0.0064f, 0.760f, 0.011f, 0.800f, 0.012f, 0.805f, 0.0064f);
            // An iron: a neck that turns down into a blade with grooves on its face.
            s.Sweep(new[] { At(0, 0, 0.795f), At(0, -0.001f, 0.825f), At(0, -0.012f, 0.845f), At(0, -0.030f, 0.852f) }, new[] { 0.010f, 0.012f }, 1f, Paint.Steel, 12);
            s.Plate(0, 0.012f, 0.005f, Paint.Steel, 0.838f, -0.020f, 0.866f, -0.020f, 0.884f, -0.060f, 0.905f, -0.118f, 0.900f, -0.142f, 0.880f, -0.152f, 0.836f, -0.150f, 0.826f, -0.138f, 0.832f, -0.070f);
            s.Plate(0, 0.0135f, 0.001f, Paint.Navy, 0.842f, -0.066f, 0.874f, -0.066f, 0.893f, -0.118f, 0.888f, -0.136f, 0.842f, -0.136f);
            for (int i = 0; i < 5; i++)
                s.Plate(0, 0.0145f, 0.0005f, Paint.White, 0.846f, -0.078f - i * 0.012f, 0.873f + i * 0.004f, -0.078f - i * 0.012f, 0.874f + i * 0.004f, -0.082f - i * 0.012f, 0.846f, -0.082f - i * 0.012f);
            return s;
        }

        public static Shape GolfBall()
        {
            Shape s = Ball(new Shape(), At(0, 0, 0), 0.075f, Paint.White, 1f, 12, 20);
            // Dimples, spread evenly by the golden angle.
            for (int i = 0; i < 60; i++)
            {
                double y = 1 - (i + 0.5) / 30, r = Math.Sqrt(1 - y * y), a = i * 2.39996;
                P3 d = At((float)(r * Math.Cos(a)), (float)y, (float)(r * Math.Sin(a)));
                s.Lathe(d * 0.0738f, d, Paint.Steel, 8, 0f, 0.0065f, 0.0012f, 0.0060f, 0.0012f, 0f);
            }
            return s;
        }

        /// <summary>A short wide pipe over a fat drum of bombs.</summary>
        public static Shape StickyLauncher()
        {
            var s = new Shape { Muzzle = At(0, 0.08f, 0.52f) };
            Grip(s, Paint.PaleWood, Paint.DarkIron);
            s.Plate(0, 0.031f, 0.009f, Paint.Iron, -0.15f, 0.060f, -0.10f, 0.030f, 0.10f, 0.026f, 0.13f, 0.045f, 0.13f, 0.120f, 0.10f, 0.132f, -0.11f, 0.132f, -0.15f, 0.110f);
            s.Plate(0, 0.024f, 0.008f, Paint.PaleWood, -0.14f, 0.118f, -0.14f, 0.052f, -0.20f, 0.030f, -0.27f, -0.010f, -0.30f, 0.000f, -0.30f, 0.098f, -0.27f, 0.116f);
            s.Lathe(At(0, 0.08f, 0), Ahead, Paint.DarkIron, 18, 0.12f, 0.046f, 0.45f, 0.044f, 0.455f, 0.054f, 0.51f, 0.058f, 0.52f, 0.054f, 0.52f, 0.040f, 0.40f, 0.036f, 0.40f, 0f);
            s.Lathe(At(0, 0.08f, 0), Ahead, Paint.Red, 18, 0.385f, 0.044f, 0.388f, 0.050f, 0.425f, 0.050f, 0.428f, 0.044f);
            // The drum.
            P3 d = At(0, 0.000f, 0.13f);
            s.Lathe(d, Ahead, Paint.Iron, 20, 0f, 0f, 0f, 0.066f, 0.008f, 0.076f, 0.112f, 0.076f, 0.120f, 0.066f, 0.120f, 0f);
            s.Lathe(d, Ahead, Paint.Red, 20, 0.045f, 0.075f, 0.047f, 0.079f, 0.073f, 0.079f, 0.075f, 0.075f);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                Ball(s, d + At(0.044f * (float)Math.Sin(a), 0.044f * (float)Math.Cos(a), 0.118f), 0.017f, Paint.DarkIron, 1f, 6, 10);
            }
            s.Lathe(d, Ahead, Paint.Steel, 10, 0.118f, 0.014f, 0.130f, 0.012f, 0.130f, 0f);
            s.Lathe(At(0, 0.08f, 0.285f), Ahead, Paint.PaleWood, 14, 0f, 0.044f, 0.006f, 0.054f, 0.080f, 0.054f, 0.086f, 0.044f);
            s.Plate(0, 0.006f, 0.002f, Paint.Steel, 0.02f, 0.130f, 0.09f, 0.130f, 0.09f, 0.140f, 0.06f, 0.156f, 0.02f, 0.140f);
            Screws(s, 0.031f, 0.008f, Paint.Steel, -0.08f, 0.105f, 0.08f, 0.105f, -0.08f, 0.060f);
            return s;
        }

        /// <summary>An iron ball with a red belt and blunt studs that take hold.</summary>
        public static Shape StickyBomb()
        {
            Shape s = Ball(new Shape(), At(0, 0, 0), 0.092f, Paint.DarkIron, 1f, 12, 18);
            s.Lathe(At(0, 0, 0), Up, Paint.Red, 18, -0.017f, 0.088f, -0.015f, 0.096f, 0.015f, 0.096f, 0.017f, 0.088f);
            var studs = new System.Collections.Generic.List<P3> { Up, Up * -1f };
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                studs.Add(At((float)Math.Sin(a), 0, (float)Math.Cos(a)));
                a += Math.PI / 6;
                studs.Add(At((float)Math.Sin(a), i % 2 == 0 ? 1f : -1f, (float)Math.Cos(a)).Unit);
            }
            foreach (P3 d in studs)
            {
                s.Lathe(d * 0.086f, d, Paint.Iron, 8, 0f, 0.022f, 0.012f, 0.020f, 0.014f, 0.012f);
                s.Lathe(d * 0.098f, d, Paint.Steel, 8, 0f, 0.012f, 0.022f, 0.005f, 0.024f, 0f);
            }
            return s;
        }

        /// <summary>A launcher that is itself a cat: ears, eyes, whiskers, paws and a tail.</summary>
        public static Shape CatGun()
        {
            var s = new Shape { Muzzle = At(0, 0.10f, 0.50f) };
            Grip(s, Paint.Wood, Paint.DarkIron, 0.020f);
            P3 c = At(0, 0.10f, 0);
            s.Lathe(c, Ahead, Paint.Orange, 18, -0.29f, 0f, -0.285f, 0.030f, -0.265f, 0.052f, -0.23f, 0.064f, 0.10f, 0.062f, 0.28f, 0.058f, 0.32f, 0.070f, 0.37f, 0.090f, 0.44f, 0.094f, 0.485f, 0.080f, 0.50f, 0.066f);
            s.Lathe(c, Ahead, Paint.Pink, 18, 0.50f, 0.066f, 0.503f, 0.056f, 0.46f, 0.050f);
            s.Lathe(c, Ahead, Paint.Blood, 18, 0.46f, 0.050f, 0.38f, 0.044f, 0.38f, 0f);
            for (int i = 0; i < 5; i++)
                s.Lathe(At(0, 0.10f, -0.215f + i * 0.095f), Ahead, Paint.Wood, 18, 0f, 0.0615f, 0.004f, 0.0665f, 0.026f - i * 0.002f, 0.0665f, 0.030f - i * 0.002f, 0.0605f);
            s.Lathe(c, Ahead, Paint.Blue, 18, 0.285f, 0.056f, 0.288f, 0.068f, 0.306f, 0.071f, 0.310f, 0.062f);
            Ball(s, At(0, 0.030f, 0.300f), 0.014f, Paint.Gold, 1f, 7, 10);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Lathe(At(x * 0.052f, 0.168f, 0.40f), At(x * 0.25f, 1f, 0f), Paint.Orange, 4, 0f, 0.036f, 0.075f, 0.001f);
                s.Lathe(At(x * 0.055f, 0.170f, 0.413f), At(x * 0.25f, 1f, -0.12f), Paint.Pink, 4, 0f, 0.024f, 0.052f, 0.001f);
                // Eyes on the sides of the muzzle, looking ahead.
                Ball(s, At(x * 0.074f, 0.140f, 0.440f), 0.021f, Paint.White, 1.1f, 7, 12);
                Ball(s, At(x * 0.081f, 0.142f, 0.449f), 0.0145f, Paint.Black, 1.3f, 7, 10);
                for (int i = 0; i < 3; i++)
                    s.Tube(At(x * 0.078f, 0.090f - i * 0.012f, 0.465f), At(x * 0.150f, 0.105f - i * 0.026f, 0.420f), 0.0025f, 0.0008f, Paint.White, 5);
                // Paws under the body, one of them for the left hand.
                s.Sweep(new[] { At(x * 0.030f, 0.055f, 0.16f), At(x * 0.032f, 0.020f, 0.18f), At(x * 0.032f, 0.008f, 0.215f), At(x * 0.032f, 0.008f, 0.245f) }, new[] { 0.024f, 0.019f }, 1f, Paint.Orange, 12);
                Ball(s, At(x * 0.032f, 0.010f, 0.255f), 0.023f, Paint.White, 0.85f, 7, 12);
            }
            var tail = new P3[15];
            for (int i = 0; i < tail.Length; i++)
            {
                float t = i / 14f;
                tail[i] = At(0, 0.105f + 0.19f * t * t, -0.27f - 0.115f * (float)Math.Sin(t * Math.PI * 0.8));
            }
            s.Sweep(tail, new[] { 0.021f, 0.013f }, 1f, Paint.Orange, 12);
            Ball(s, tail[14], 0.018f, Paint.White, 1.4f, 7, 12);
            return s;
        }

        public static Shape Cat()
        {
            var s = new Shape();
            s.Tube(At(0, 0, -0.17f), At(0, 0.01f, 0.13f), 0.075f, 0.070f, Paint.Orange, 10);
            for (int i = 0; i < 3; i++)
                s.Tube(At(0, 0.003f, -0.12f + i * 0.09f), At(0, 0.003f, -0.09f + i * 0.09f), 0.0765f, 0.0765f, Paint.Wood, 10);
            Ball(s, At(0, 0.06f, 0.19f), 0.082f, Paint.Orange, 0.9f);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Tube(At(x * 0.045f, 0.115f, 0.18f), At(x * 0.058f, 0.180f, 0.18f), 0.028f, 0.001f, Paint.Orange, 4);
                Ball(s, At(x * 0.034f, 0.080f, 0.262f), 0.015f, Paint.Black, 1.2f, 4, 6);
                s.Tube(At(x * 0.045f, -0.03f, 0.10f), At(x * 0.050f, -0.09f, 0.22f), 0.022f, 0.018f, Paint.White, 6);
                s.Tube(At(x * 0.045f, -0.03f, -0.13f), At(x * 0.050f, -0.09f, -0.24f), 0.024f, 0.018f, Paint.White, 6);
                s.Tube(At(x * 0.02f, 0.045f, 0.268f), At(x * 0.13f, 0.055f, 0.25f), 0.003f, 0.001f, Paint.White, 4);
            }
            Ball(s, At(0, 0.050f, 0.272f), 0.012f, Paint.Pink, 1f, 4, 6);
            s.Bend(new[] { At(0, 0.03f, -0.16f), At(0, 0.08f, -0.24f), At(0, 0.17f, -0.26f), At(0, 0.23f, -0.22f) }, 0.020f, 0.012f, Paint.Orange, Paint.Wood);
            return s;
        }

        private static Shape Moved(Shape s, float up)
        {
            for (int i = 0; i < s.Points.Count; i++)
                s.Points[i] += At(0, up, 0);
            return s;
        }

        /// <summary>Held by its handle.</summary>
        public static Shape ChoirBellHeld() => Moved(ChoirBell(), -0.105f);

        /// <summary>A golden orb with a cross on it, that sings before it goes off.</summary>
        public static Shape ChoirBell()
        {
            var s = new Shape { Muzzle = At(0, 0.03f, 0.10f) };
            P3 c = At(0, 0.010f, 0.02f);
            Ball(s, c, 0.064f, Paint.Gold, 1f, 14, 22);
            s.Lathe(c, Up, Paint.Brass, 22, -0.012f, 0.060f, -0.010f, 0.068f, 0.010f, 0.068f, 0.012f, 0.060f);
            s.Ring(c, 0.063f, 0.0055f, Paint.Brass, false, 1f, 24);
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * (i + 0.5) / 4;
                P3 d = At((float)Math.Sin(a), 0, (float)Math.Cos(a));
                s.Lathe(c + d * 0.066f, d, i % 2 == 0 ? Paint.Red : Paint.Blue, 8, 0f, 0.0075f, 0.004f, 0.005f, 0.005f, 0f);
            }
            s.Lathe(c, Up, Paint.Brass, 12, 0.058f, 0.020f, 0.066f, 0.018f, 0.072f, 0.009f, 0.080f, 0.009f, 0.080f, 0f);
            float y = 0.088f, z = 0.02f;
            s.Plate(0, 0.0065f, 0.002f, Paint.Gold, z - 0.006f, y, z + 0.006f, y, z + 0.007f, y + 0.032f, z + 0.030f, y + 0.029f, z + 0.030f, y + 0.049f, z + 0.007f, y + 0.046f,
                z + 0.010f, y + 0.074f, z - 0.010f, y + 0.074f, z - 0.007f, y + 0.046f, z - 0.030f, y + 0.049f, z - 0.030f, y + 0.029f, z - 0.007f, y + 0.032f);
            return s;
        }

        // ------------------------------------------------------------------ Standard+: grenades

        /// <summary>Half red, half blue, a brass belt between, and two little blades crossed on top.</summary>
        public static Shape DuelGrenade()
        {
            var s = new Shape();
            foreach (float z in new[] { -1f, 1f })
            {
                Paint paint = z < 0 ? Paint.Red : Paint.Blue;
                s.Lathe(At(0, 0, z * 0.008f), Ahead * z, paint, 18, 0f, 0.060f, 0.012f, 0.059f, 0.026f, 0.052f, 0.040f, 0.039f, 0.050f, 0.022f, 0.054f, 0f);
                s.Lathe(At(0, 0, z * 0.055f), Ahead * z, Paint.Brass, 10, 0f, 0.014f, 0.006f, 0.014f, 0.010f, 0.008f, 0.010f, 0f);
                // The blades stand on the belt.
                s.Tube(At(0, 0.052f, -z * 0.022f), At(0, 0.140f, z * 0.050f), 0.0065f, 0.002f, Paint.Steel, 4);
                s.Tube(At(-0.014f, 0.066f, -z * 0.010f), At(0.014f, 0.066f, -z * 0.010f), 0.004f, 0.004f, Paint.Gold, 6);
            }
            s.Lathe(At(0, 0, -0.012f), Ahead, Paint.Brass, 18, 0f, 0.058f, 0f, 0.066f, 0.024f, 0.066f, 0.024f, 0.058f);
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * (i + 0.5) / 4;
                P3 d = At((float)Math.Sin(a), (float)Math.Cos(a), 0);
                s.Lathe(d * 0.065f, d, Paint.DarkIron, 6, 0f, 0.006f, 0.003f, 0.004f, 0.003f, 0f);
            }
            return s;
        }

        /// <summary>A ball of little mirrors.</summary>
        public static Shape DiscoBall()
        {
            var s = new Shape();
            Paint[] mirrors = { Paint.Steel, Paint.White, Paint.Cyan, Paint.Steel, Paint.Lilac, Paint.White, Paint.Grey, Paint.Pink };
            const int rings = 9, sides = 16;
            for (int i = 0; i < rings; i++)
            {
                double a = Math.PI * i / rings, b = Math.PI * (i + 1) / rings;
                for (int k = 0; k < sides; k++)
                {
                    double p = 2 * Math.PI * k / sides, q = 2 * Math.PI * (k + 1) / sides;
                    s.Panel(On(a, p), On(a, q), On(b, q), On(b, p), At(0, 0, 0), mirrors[(i * 5 + k * 3 + i * k) % mirrors.Length]);
                }
            }
            s.Lathe(At(0, 0.058f, 0), Up, Paint.Gold, 12, 0f, 0.018f, 0.012f, 0.018f, 0.018f, 0.010f, 0.018f, 0f);
            s.Ring(At(0, 0.086f, 0), 0.011f, 0.0028f, Paint.Gold, false, 1f, 12);
            return s;
        }

        private static P3 On(double down, double around) => At((float)(Math.Sin(down) * Math.Sin(around)), (float)Math.Cos(down), (float)(Math.Sin(down) * Math.Cos(around))) * 0.062f;

        /// <summary>Five on one stalk.</summary>
        public static Shape Bananas()
        {
            var s = new Shape();
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * 0.021f, bend = 1f - Math.Abs(i - 2) * 0.06f;
                var path = new P3[7];
                for (int k = 0; k < path.Length; k++)
                {
                    double a = -0.35 + 1.9 * k / (path.Length - 1);
                    path[k] = At(side * (0.35f + 0.65f * Math.Min(1f, k / 2f)), 0.055f - 0.085f * bend * (float)Math.Sin(a), -0.075f + 0.085f * k / 3f * bend);
                }
                s.Sweep(path, new[] { 0.007f, 0.015f, 0.019f, 0.020f, 0.018f, 0.013f, 0.006f }, 0.9f, Paint.Gold, 8);
                s.Tube(path[6], path[6] + (path[6] - path[5]).Unit * 0.009f, 0.006f, 0.004f, Paint.DarkWood, 6);
            }
            s.Tube(At(0, 0.080f, -0.075f), At(0, 0.115f, -0.095f), 0.017f, 0.011f, Paint.Olive, 8);
            return s;
        }

        /// <summary>What is left of one, four flaps on the ground.</summary>
        public static Shape Peel()
        {
            var s = new Shape();
            for (int i = 0; i < 4; i++)
            {
                double a = Math.PI / 2 * i + 0.3;
                P3 d = At((float)Math.Sin(a), 0, (float)Math.Cos(a)), w = At(d.Z, 0, -d.X);
                P3 top = At(0, 0.10f, 0), middle = d * 0.09f + At(0, 0.075f, 0), end = d * 0.24f + At(0, 0.012f, 0);
                s.Panel(top + w * 0.012f, top - w * 0.012f, middle - w * 0.038f, middle + w * 0.038f, At(0, -1, 0), Paint.Gold);
                s.Panel(middle + w * 0.038f, middle - w * 0.038f, end - w * 0.010f, end + w * 0.010f, At(0, -1, 0), Paint.Gold);
                s.Panel(top + w * 0.012f, top - w * 0.012f, middle - w * 0.038f, middle + w * 0.038f, At(0, 1, 0), Paint.PaleWood);
                s.Panel(middle + w * 0.038f, middle - w * 0.038f, end - w * 0.010f, end + w * 0.010f, At(0, 1, 0), Paint.PaleWood);
            }
            s.Tube(At(0, 0.095f, 0), At(0.012f, 0.150f, 0), 0.014f, 0.008f, Paint.Olive, 6);
            return s;
        }

        // ------------------------------------------------------------------ Standard+: pictures of the buffs

        /// <summary>It also sits on the head of whoever has the buff.</summary>
        public static Shape Duck()
        {
            var s = new Shape();
            Ball(s, At(0, 0, -0.01f), 0.085f, Paint.Gold, 0.68f, 9, 16);
            s.Tube(At(0, 0.02f, -0.07f), At(0, 0.065f, -0.125f), 0.045f, 0.008f, Paint.Gold, 12);
            Ball(s, At(0, 0.085f, 0.045f), 0.050f, Paint.Gold, 1f, 9, 14);
            s.Tube(At(0, 0.080f, 0.085f), At(0, 0.076f, 0.125f), 0.022f, 0.014f, Paint.Orange, 10);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.040f, 0.100f, 0.072f), 0.011f, Paint.White, 1f, 5, 10);
                Ball(s, At(x * 0.047f, 0.101f, 0.077f), 0.007f, Paint.Black, 1f, 5, 8);
                Ball(s, At(x * 0.070f, 0.010f, -0.025f), 0.036f, Paint.Honey, 0.6f, 6, 10);
            }
            return s;
        }

        // ------------------------------------------------------------------ Standard+: the duel's arena, in metres

        private const float Edge = 17f;

        /// <summary>A round floor of stone in the sky, half red and half blue.</summary>
        public static Shape ArenaFloor()
        {
            var s = new Shape();
            s.Lathe(At(0, -1.5f, 0), Up, Paint.DarkIron, 40, -5f, 0f, -4f, 5f, -1f, 14f, 0f, Edge + 1f, 1.5f, Edge + 1f);
            // The top in flat rings, each a colour, so that there is no step to stumble over.
            float[] rings = { 0f, 1.6f, 2.0f, 8.6f, 9.0f, 15.6f, 16.2f, Edge + 1f };
            const int sides = 40;
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    double a = 2 * Math.PI * i / sides, b = 2 * Math.PI * (i + 1) / sides;
                    P3 d = At((float)Math.Cos(a), 0, (float)Math.Sin(a)), e = At((float)Math.Cos(b), 0, (float)Math.Sin(b));
                    bool blue = d.Z + e.Z > 0;
                    Paint paint = k == 0 ? Paint.Gold : k % 2 == 1 ? Paint.Brass : (k == 4) ? (blue ? Paint.Blue : Paint.Red) : (i + k) % 2 == 0 ? Paint.Grey : Paint.Iron;
                    if (k == 2 && i % 5 == 0)
                        paint = blue ? Paint.Navy : Paint.Blood;
                    s.Panel(d * rings[k], e * rings[k], e * rings[k + 1], d * rings[k + 1], At(0, -1, 0), paint);
                }
            return s;
        }

        /// <summary>Things to hide behind, the same for both sides, and a low wall around.</summary>
        public static Shape ArenaCover()
        {
            var s = new Shape();
            const int posts = 16;
            for (int i = 0; i < posts; i++)
            {
                double a = 2 * Math.PI * (i + 0.5) / posts, b = 2 * Math.PI * (i + 1.5) / posts;
                P3 p = At((float)Math.Cos(a), 0, (float)Math.Sin(a)) * Edge, q = At((float)Math.Cos(b), 0, (float)Math.Sin(b)) * Edge;
                Paint side = p.Z > 0 ? Paint.Blue : Paint.Red;
                s.Lathe(p, Up, Paint.Steel, 8, 0f, 0.55f, 0.3f, 0.55f, 0.4f, 0.42f, 2.6f, 0.36f, 2.7f, 0.5f, 3.0f, 0.5f, 3.0f, 0f);
                s.Lathe(p + At(0, 3.0f, 0), Up, side, 8, 0f, 0.28f, 0.35f, 0.34f, 0.7f, 0f);
                s.Tube(p + At(0, 0.45f, 0), q + At(0, 0.45f, 0), 0.32f, 0.32f, Paint.Iron, 6);
                s.Tube(p + At(0, 1.15f, 0), q + At(0, 1.15f, 0), 0.10f, 0.10f, Paint.Brass, 6);
            }
            foreach (float k in new[] { -1f, 1f })
            {
                Paint side = k > 0 ? Paint.Blue : Paint.Red, dark = k > 0 ? Paint.Navy : Paint.Blood;
                // A wall before each corner, a crate and a pillar to the sides.
                Block(s, 0, 6.2f * k, 2.0f, 0.45f, 1.5f, Paint.Iron, side);
                Block(s, 7.2f * k, 4.6f * k, 0.9f, 0.9f, 1.9f, Paint.Wood, dark);
                Block(s, 8.9f * k, 5.6f * k, 0.7f, 0.7f, 1.1f, Paint.PaleWood, dark);
                s.Lathe(At(-6.4f * k, 0, 3.0f * k), Up, Paint.Steel, 12, 0f, 1.1f, 0.4f, 1.1f, 0.5f, 0.85f, 3.4f, 0.75f, 3.5f, 1.0f, 3.9f, 1.0f, 3.9f, 0f);
                Block(s, -11.2f * k, 6.6f * k, 1.7f, 0.45f, 1.3f, Paint.Iron, side);
            }
            Block(s, 0, 0, 0.8f, 0.8f, 1.0f, Paint.Brass, Paint.Gold);
            return s;
        }

        private static void Block(Shape s, float x, float z, float halfX, float halfZ, float high, Paint paint, Paint cap)
        {
            s.Box(x - halfX, 0, z - halfZ, x + halfX, high - 0.18f, z + halfZ, paint);
            s.Box(x - halfX - 0.08f, high - 0.18f, z - halfZ - 0.08f, x + halfX + 0.08f, high, z + halfZ + 0.08f, cap);
        }

        /// <summary>Never seen: thick walls and a lid.</summary>
        public static Shape ArenaBorder()
        {
            var s = new Shape();
            const int sides = 24;
            for (int i = 0; i < sides; i++)
            {
                double a = 2 * Math.PI * i / sides, b = 2 * Math.PI * (i + 1) / sides;
                P3 d = At((float)Math.Cos(a), 0, (float)Math.Sin(a)), e = At((float)Math.Cos(b), 0, (float)Math.Sin(b));
                foreach (float r in new[] { Edge + 0.2f, Edge + 0.9f })
                    foreach (float side in new[] { -1f, 1f })
                        s.Panel(d * r, e * r, e * r + At(0, 16f, 0), d * r + At(0, 16f, 0), (d + e) * (r * 0.5f - side) + At(0, 8f, 0), Paint.Black);
                foreach (float side in new[] { -1f, 1f })
                    s.Panel(At(0, 16f, 0), At(0, 16f, 0), e * (Edge + 1f) + At(0, 16f, 0), d * (Edge + 1f) + At(0, 16f, 0), At(0, 16f - side, 0), Paint.Black);
            }
            return s;
        }
    }
}
