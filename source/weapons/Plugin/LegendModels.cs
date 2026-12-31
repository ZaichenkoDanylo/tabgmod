using System;

namespace HungerGames.Weapons
{
    /// <summary>The weapons of version 1.9.</summary>
    public static partial class Models
    {
        /// <summary>A long white rifle, cut open so that the prism and the light in it are seen.</summary>
        public static Shape PrismRifle()
        {
            var s = new Shape { Muzzle = At(0, 0.085f, 0.62f) };
            Grip(s, Paint.Navy, Paint.DarkIron);
            // Stock and body in one sweep, with an opening behind the grip.
            s.Plate(0, 0.026f, 0.008f, Paint.White, -0.40f, -0.030f, -0.36f, -0.040f, -0.20f, 0.036f, -0.08f, 0.040f, -0.08f, 0.066f, -0.24f, 0.066f, -0.34f, 0.014f, -0.355f, 0.090f, -0.10f, 0.100f, -0.08f, 0.128f, -0.36f, 0.122f, -0.40f, 0.108f);
            s.Plate(0, 0.032f, 0.010f, Paint.White, -0.10f, 0.044f, 0.10f, 0.030f, 0.20f, 0.040f, 0.20f, 0.066f, 0.02f, 0.066f, 0.02f, 0.112f, 0.20f, 0.112f, 0.18f, 0.134f, -0.10f, 0.130f);
            s.Plate(0, 0.028f, 0.006f, Paint.Navy, 0.00f, 0.060f, 0.21f, 0.060f, 0.21f, 0.118f, 0.00f, 0.118f);
            // Three prisms in the window.
            for (int i = 0; i < 3; i++)
            {
                Paint paint = i == 0 ? Paint.Cyan : i == 1 ? Paint.Magenta : Paint.Gold;
                float z = 0.035f + i * 0.055f;
                s.Plate(0, 0.036f, 0.004f, paint, z, 0.070f, z + 0.044f, 0.070f, z + 0.022f, 0.108f);
            }
            // The upper and lower jaw with the beam between them.
            s.Plate(0, 0.020f, 0.006f, Paint.White, 0.18f, 0.104f, 0.52f, 0.100f, 0.60f, 0.112f, 0.56f, 0.124f, 0.18f, 0.134f);
            s.Plate(0, 0.020f, 0.006f, Paint.White, 0.18f, 0.034f, 0.46f, 0.046f, 0.58f, 0.058f, 0.52f, 0.068f, 0.18f, 0.066f);
            s.Lathe(At(0, 0.085f, 0), Ahead, Paint.Cyan, 6, 0.19f, 0.013f, 0.58f, 0.009f, 0.62f, 0.001f);
            for (int i = 0; i < 4; i++)
                s.Lathe(At(0, 0.085f, 0.25f + i * 0.075f), Ahead, Paint.Navy, 6, 0f, 0.012f, 0.003f, 0.024f, 0.013f, 0.024f, 0.016f, 0.012f);
            s.Plate(0, 0.016f, 0.005f, Paint.Navy, 0.085f, 0.034f, 0.145f, 0.032f, 0.165f, -0.085f, 0.115f, -0.090f);
            s.Plate(0, 0.018f, 0.003f, Paint.Cyan, 0.117f, -0.020f, 0.144f, -0.022f, 0.149f, -0.052f, 0.121f, -0.050f);
            foreach (float x in new[] { -1f, 1f })
                s.Box(x * 0.027f - 0.001f, 0.104f, -0.33f, x * 0.027f + 0.001f, 0.112f, -0.12f, Paint.Cyan);
            return s;
        }

        public static Shape PrismBolt() => new Shape()
            .Lathe(At(0, 0, 0), Ahead, Paint.Cyan, 3, -0.16f, 0.001f, 0.02f, 0.022f, 0.16f, 0.0005f)
            .Lathe(At(0, 0, 0), Ahead, Paint.White, 3, -0.10f, 0.001f, 0.06f, 0.026f, 0.10f, 0.001f);

        /// <summary>A stubby black gun with copper coils and two horns that the sparks jump between.</summary>
        public static Shape ArcWeaver()
        {
            var s = new Shape { Muzzle = At(0, 0.08f, 0.40f) };
            Grip(s, Paint.Rubber, Paint.DarkIron, 0.020f);
            s.Plate(0, 0.032f, 0.010f, Paint.DarkIron, -0.14f, 0.040f, 0.12f, 0.026f, 0.17f, 0.050f, 0.17f, 0.112f, 0.12f, 0.130f, -0.12f, 0.130f, -0.16f, 0.105f);
            s.Plate(0, 0.036f, 0.004f, Paint.Navy, -0.11f, 0.062f, 0.04f, 0.054f, 0.07f, 0.080f, 0.03f, 0.112f, -0.11f, 0.112f);
            // A stock of bent pipe.
            foreach (float x in new[] { -1f, 1f })
                s.Bend(new[] { At(x * 0.022f, 0.105f, -0.13f), At(x * 0.022f, 0.100f, -0.28f), At(x * 0.022f, 0.070f, -0.315f), At(x * 0.022f, -0.030f, -0.325f) }, 0.007f, 0.007f, Paint.Steel, Paint.Steel, 7);
            s.Box(-0.028f, -0.045f, -0.338f, 0.028f, 0.075f, -0.318f, Paint.Rubber);
            // The coils around the barrel.
            s.Lathe(At(0, 0.08f, 0), Ahead, Paint.Black, 14, 0.16f, 0.026f, 0.36f, 0.022f, 0.36f, 0f);
            for (int i = 0; i < 9; i++)
                s.Lathe(At(0, 0.08f, 0.175f + i * 0.018f), Ahead, i % 3 == 2 ? Paint.Cyan : Paint.Brass, 16, 0f, 0.024f, 0.003f, 0.037f, 0.010f, 0.037f, 0.013f, 0.024f);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Bend(new[] { At(x * 0.030f, 0.080f, 0.33f), At(x * 0.062f, 0.088f, 0.36f), At(x * 0.066f, 0.092f, 0.41f), At(x * 0.030f, 0.088f, 0.455f) }, 0.010f, 0.004f, Paint.Steel, Paint.Steel, 7);
                Ball(s, At(x * 0.028f, 0.088f, 0.458f), 0.010f, Paint.Cyan, 1f, 6, 9);
            }
            // The spark between them.
            s.Bend(new[] { At(-0.026f, 0.088f, 0.458f), At(-0.012f, 0.102f, 0.452f), At(-0.002f, 0.078f, 0.462f), At(0.012f, 0.098f, 0.456f), At(0.026f, 0.088f, 0.458f) }, 0.004f, 0.004f, Paint.White, Paint.White, 5);
            // A jar with lightning instead of a magazine.
            s.Lathe(At(0, 0.028f, 0.085f), Up * -1f, Paint.Steel, 12, 0f, 0.022f, 0.016f, 0.024f, 0.018f, 0.020f);
            s.Lathe(At(0, 0.028f, 0.085f), Up * -1f, Paint.Cyan, 12, 0.018f, 0.020f, 0.095f, 0.020f);
            s.Lathe(At(0, 0.028f, 0.085f), Up * -1f, Paint.Steel, 12, 0.095f, 0.020f, 0.096f, 0.025f, 0.112f, 0.022f, 0.114f, 0f);
            foreach (float x in new[] { -1f, 1f })
                s.Bend(new[] { At(x * 0.021f, 0.004f, 0.086f), At(x * 0.021f, -0.018f, 0.078f), At(x * 0.021f, -0.026f, 0.093f), At(x * 0.021f, -0.058f, 0.082f) }, 0.003f, 0.003f, Paint.White, Paint.White, 4);
            s.Box(-0.006f, 0.128f, -0.06f, 0.006f, 0.142f, -0.035f, Paint.Steel);
            return s;
        }

        public static Shape ArcBolt() => new Shape()
            .Bend(new[] { At(0, 0, -0.15f), At(0.020f, 0.014f, -0.08f), At(-0.018f, -0.010f, -0.02f), At(0.016f, -0.014f, 0.05f), At(0, 0, 0.13f) }, 0.007f, 0.004f, Paint.Cyan, Paint.White, 5);

        /// <summary>A grey launcher that something has begun to grow over.</summary>
        public static Shape BlightLauncher()
        {
            var s = new Shape { Muzzle = At(0, 0.085f, 0.50f) };
            Grip(s, Paint.Leather, Paint.DarkIron, 0.020f);
            s.Plate(0, 0.036f, 0.010f, Paint.Grey, -0.16f, 0.052f, -0.08f, 0.026f, 0.14f, 0.022f, 0.18f, 0.046f, 0.18f, 0.124f, 0.13f, 0.140f, -0.12f, 0.140f, -0.17f, 0.116f);
            s.Plate(0, 0.024f, 0.008f, Paint.DarkIron, -0.15f, 0.122f, -0.15f, 0.056f, -0.23f, 0.018f, -0.31f, -0.030f, -0.345f, -0.022f, -0.345f, 0.106f, -0.31f, 0.120f);
            P3 c = At(0, 0.085f, 0);
            // A wide barrel that ends like a bell.
            s.Lathe(c, Ahead, Paint.Grey, 20, 0.17f, 0.044f, 0.30f, 0.046f, 0.42f, 0.050f, 0.46f, 0.060f, 0.50f, 0.068f, 0.50f, 0.054f, 0.40f, 0.040f);
            s.Lathe(c, Ahead, Paint.Lime, 16, 0.40f, 0.041f, 0.43f, 0.030f, 0.445f, 0f);
            foreach (float z in new[] { 0.20f, 0.345f })
                s.Lathe(At(0, 0.085f, z), Ahead, Paint.DarkIron, 20, 0f, 0.045f, 0.003f, 0.053f, 0.021f, 0.053f, 0.024f, 0.046f);
            // The jar it draws from.
            P3 jar = At(0, 0.004f, 0.055f);
            s.Lathe(jar, Ahead, Paint.DarkIron, 16, -0.012f, 0f, -0.012f, 0.040f, 0.004f, 0.046f, 0.010f, 0.042f);
            s.Lathe(jar, Ahead, Paint.Turquoise, 16, 0.010f, 0.042f, 0.105f, 0.042f);
            s.Lathe(jar, Ahead, Paint.DarkIron, 16, 0.105f, 0.042f, 0.110f, 0.046f, 0.126f, 0.040f, 0.126f, 0f);
            foreach (P3 p in new[] { At(0.036f, 0.018f, 0.085f), At(-0.038f, 0.012f, 0.120f), At(0.040f, -0.008f, 0.140f), At(-0.030f, -0.020f, 0.080f) })
                Ball(s, p, 0.011f, Paint.Lime, 1f, 5, 8);
            // Shoots that creep along the barrel, with a glowing bud at each end.
            for (int i = 0; i < 6; i++)
            {
                double a = i * 2.2 + 0.4;
                var path = new P3[6];
                for (int k = 0; k < path.Length; k++)
                {
                    double b = a + k * 0.42;
                    float z = 0.10f + i * 0.018f + k * 0.058f, r = 0.050f + 0.004f * (k % 2) + (z > 0.44f ? 0.014f : 0f);
                    path[k] = At(r * (float)Math.Cos(b), 0.085f + r * (float)Math.Sin(b), z);
                }
                s.Bend(path, 0.008f, 0.004f, Paint.Teal, Paint.Turquoise, 6);
                Ball(s, path[5], 0.012f, Paint.Lime, 1f, 5, 8);
            }
            s.Plate(0, 0.006f, 0.002f, Paint.DarkIron, -0.02f, 0.138f, 0.03f, 0.138f, 0.03f, 0.150f, 0.00f, 0.160f, -0.02f, 0.150f);
            return s;
        }

        public static Shape BlightBomb()
        {
            var s = new Shape();
            Ball(s, At(0, 0, 0), 0.062f, Paint.Teal, 1f, 8, 12);
            for (int i = 0; i < 12; i++)
            {
                double y = 1 - (i + 0.5) / 6, r = Math.Sqrt(1 - y * y), a = i * 2.39996;
                Ball(s, At((float)(r * Math.Cos(a)), (float)y, (float)(r * Math.Sin(a))) * 0.056f, 0.020f, i % 3 == 0 ? Paint.Lime : Paint.Turquoise, 1f, 5, 7);
            }
            return s;
        }
    }
}
