using System;

namespace HungerGames.Weapons
{
    /// <summary>The weapons of version 1.7.</summary>
    public static partial class Models
    {
        /// <summary>A white shell around a dark core, with three claws that hold the shot.</summary>
        public static Shape DoorGun()
        {
            var s = new Shape { Muzzle = At(0, 0.08f, 0.40f) };
            Grip(s, Paint.Black, Paint.DarkIron, 0.020f);
            P3 c = At(0, 0.08f, 0);
            s.Lathe(c, Ahead, Paint.White, 22, -0.26f, 0f, -0.255f, 0.030f, -0.22f, 0.058f, -0.15f, 0.078f, -0.05f, 0.084f, 0.05f, 0.078f, 0.12f, 0.062f, 0.12f, 0.040f);
            s.Lathe(c, Ahead, Paint.Black, 18, -0.170f, 0.070f, -0.168f, 0.077f, -0.158f, 0.080f, -0.155f, 0.074f);
            s.Lathe(c, Ahead, Paint.DarkIron, 16, 0.10f, 0.042f, 0.21f, 0.036f, 0.22f, 0.044f, 0.25f, 0.044f, 0.26f, 0.032f, 0.26f, 0.020f, 0.20f, 0f);
            // Its two colours, one on each side of the core.
            s.Lathe(c, Ahead, Paint.Blue, 16, 0.135f, 0.041f, 0.137f, 0.046f, 0.155f, 0.045f, 0.157f, 0.039f);
            s.Lathe(c, Ahead, Paint.Orange, 16, 0.175f, 0.038f, 0.177f, 0.043f, 0.195f, 0.042f, 0.197f, 0.037f);
            foreach (float x in new[] { -1f, 1f })
                s.Lathe(At(x * 0.079f, 0.085f, -0.03f), Right * x, x > 0 ? Paint.Blue : Paint.Orange, 14, -0.010f, 0.024f, 0.004f, 0.022f, 0.006f, 0f);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI / 2 + i * Math.PI * 2 / 3;
                P3 d = At((float)Math.Cos(a), (float)Math.Sin(a), 0);
                s.Bend(new[] { c + d * 0.040f + Ahead * 0.22f, c + d * 0.088f + Ahead * 0.25f, c + d * 0.096f + Ahead * 0.31f, c + d * 0.074f + Ahead * 0.37f, c + d * 0.034f + Ahead * 0.40f },
                    0.013f, 0.006f, Paint.Black, Paint.White);
                Ball(s, c + d * 0.096f + Ahead * 0.31f, 0.016f, Paint.DarkIron, 1f, 6, 10);
            }
            s.Lathe(c, Ahead, Paint.Cyan, 10, 0.20f, 0.008f, 0.33f, 0.005f, 0.35f, 0f);
            return s;
        }

        /// <summary>A drop of light that becomes a door.</summary>
        public static Shape DoorSpark()
        {
            Shape s = Ball(new Shape(), At(0, 0, 0), 0.055f, Paint.White, 1f, 8, 12);
            s.Ring(At(0, 0, 0), 0.080f, 0.010f, Paint.Blue, false, 1f, 16);
            s.Ring(At(0, 0, 0), 0.080f, 0.010f, Paint.Orange, true, 1f, 16);
            return s;
        }

        /// <summary>An upright oval frame; z points out of the wall.</summary>
        public static Shape DoorFrame(Paint paint)
        {
            var s = new Shape();
            const int parts = 36;
            for (int i = 0; i < parts; i++)
            {
                P3 a = Oval(i, parts), b = Oval(i + 1, parts);
                s.Tube(a, b, 0.060f, 0.060f, paint, 6);
                s.Tube(a * 0.93f, b * 0.93f, 0.030f, 0.030f, Paint.White, 5);
                // A little flame outwards here and there.
                if (i % 3 == 0)
                    s.Tube(a, a * 1.12f + At(0, 0, 0.02f), 0.045f, 0.001f, paint, 5);
            }
            return s;
        }

        /// <summary>What is seen in the frame.</summary>
        public static Shape DoorInside(Paint paint)
        {
            var s = new Shape();
            const int parts = 36;
            for (int i = 0; i < parts; i++)
                for (int k = 0; k < 4; k++)
                {
                    // A whirl of darker and lighter rings.
                    float r0 = 0.94f * k / 4, r1 = 0.94f * (k + 1) / 4, z = 0.012f - k * 0.002f;
                    P3 a = Oval(i, parts), b = Oval(i + 1, parts);
                    s.Panel(a * r0 + Ahead * z, b * r0 + Ahead * z, b * r1 + Ahead * z, a * r1 + Ahead * z, Ahead * -1f, (i / 3 + k) % 4 == 0 ? paint : k % 2 == 0 ? Paint.Navy : Paint.Black);
                }
            return s;
        }

        private static P3 Oval(int i, int parts)
        {
            double a = Math.PI * 2 * i / parts;
            return At(0.72f * (float)Math.Cos(a), 1.15f * (float)Math.Sin(a), 0);
        }

        /// <summary>A violet shell like a beetle's, with pink crystals standing on its back.</summary>
        public static Shape NeedleGun()
        {
            var s = new Shape { Muzzle = At(0, 0.06f, 0.42f) };
            Grip(s, Paint.Navy, Paint.DarkIron, 0.020f);
            // The back shell reaches over the hand; the front one bends down before the muzzle.
            s.Plate(0, 0.044f, 0.016f, Paint.Purple, -0.17f, 0.010f, -0.12f, 0.030f, 0.06f, 0.024f, 0.18f, 0.034f, 0.20f, 0.075f, 0.12f, 0.108f, 0.00f, 0.120f, -0.12f, 0.108f, -0.20f, 0.070f, -0.215f, 0.030f);
            s.Plate(0, 0.036f, 0.013f, Paint.Purple, 0.16f, 0.078f, 0.17f, 0.030f, 0.25f, -0.008f, 0.33f, -0.022f, 0.40f, 0.010f, 0.42f, 0.042f, 0.34f, 0.036f, 0.27f, 0.052f, 0.24f, 0.078f);
            s.Plate(0, 0.022f, 0.008f, Paint.Navy, 0.17f, 0.095f, 0.23f, 0.070f, 0.34f, 0.050f, 0.42f, 0.054f, 0.42f, 0.072f, 0.33f, 0.092f, 0.22f, 0.112f);
            s.Plate(0, 0.047f, 0.004f, Paint.Lilac, -0.15f, 0.062f, 0.05f, 0.050f, 0.17f, 0.056f, 0.05f, 0.064f, -0.15f, 0.078f);
            // Crystals in two rows, the front ones shorter.
            for (int i = 0; i < 7; i++)
                foreach (float x in new[] { -1f, 1f })
                {
                    P3 at = At(x * 0.018f, 0.104f - Math.Abs(i - 2) * 0.002f, -0.125f + i * 0.042f);
                    P3 way = At(x * 0.28f, 1f, 0.32f).Unit;
                    float tall = 0.095f - i * 0.007f;
                    s.Lathe(at, way, Paint.Magenta, 5, 0f, 0.008f, tall * 0.6f, 0.011f, tall, 0.0005f);
                }
            s.Lathe(At(0, 0.06f, 0), Ahead, Paint.Magenta, 6, 0.36f, 0.010f, 0.40f, 0.012f, 0.43f, 0.0005f);
            return s;
        }

        /// <summary>One crystal in flight.</summary>
        public static Shape Needle() => new Shape()
            .Lathe(At(0, 0, 0), Ahead, Paint.Magenta, 6, -0.13f, 0.001f, -0.02f, 0.016f, 0.13f, 0.0005f)
            .Lathe(At(0, 0, 0), Ahead, Paint.White, 6, -0.16f, 0f, -0.11f, 0.007f, -0.05f, 0.012f);

        /// <summary>A sheep with a burning fuse for a tail. It is held under its belly.</summary>
        public static Shape SheepHeld()
        {
            var s = new Shape { Muzzle = At(0, 0.10f, 0.30f) };
            return s.Add(Sheep(), At(0, 0.13f, 0.08f));
        }

        public static Shape Sheep()
        {
            var s = new Shape();
            Ball(s, At(0, 0, -0.02f), 0.090f, Paint.White, 0.95f, 8, 12);
            // Curls all over.
            for (int i = 0; i < 34; i++)
            {
                double y = 1 - (i + 0.5) / 17, r = Math.Sqrt(1 - y * y), a = i * 2.39996;
                Ball(s, At((float)(r * Math.Cos(a)) * 0.076f, (float)y * 0.070f, (float)(r * Math.Sin(a)) * 0.108f - 0.02f), 0.034f, Paint.White, 1f, 5, 7);
            }
            Ball(s, At(0, 0.052f, 0.135f), 0.046f, Paint.Rubber, 1.15f, 8, 12);
            s.Lathe(At(0, 0.040f, 0.150f), Ahead, Paint.Rubber, 10, 0f, 0.038f, 0.030f, 0.032f, 0.044f, 0.020f, 0.044f, 0f);
            Ball(s, At(0, 0.096f, 0.115f), 0.036f, Paint.White, 0.8f, 6, 9);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.030f, 0.072f, 0.166f), 0.017f, Paint.White, 1.2f, 7, 10);
                Ball(s, At(x * 0.033f, 0.072f, 0.179f), 0.0085f, Paint.Black, 1.2f, 6, 8);
                s.Lathe(At(x * 0.036f, 0.070f, 0.125f), At(x, -0.35f, -0.2f), Paint.Rubber, 6, 0f, 0.008f, 0.024f, 0.015f, 0.052f, 0.002f);
                foreach (float z in new[] { 0.065f, -0.090f })
                    s.Tube(At(x * 0.046f, -0.055f, z), At(x * 0.050f, -0.140f, z + 0.012f), 0.015f, 0.013f, Paint.Rubber, 8);
            }
            s.Lathe(At(0, 0.028f, 0.096f), At(0, 0.35f, 1f), Paint.Red, 14, 0f, 0.050f, 0.004f, 0.058f, 0.018f, 0.054f, 0.022f, 0.046f);
            s.Bend(new[] { At(0, 0.030f, -0.12f), At(0, 0.060f, -0.165f), At(0, 0.105f, -0.170f), At(0, 0.135f, -0.195f) }, 0.007f, 0.006f, Paint.PaleWood, Paint.PaleWood, 6);
            for (int i = 0; i < 7; i++)
            {
                double a = Math.PI * 2 * i / 7;
                P3 d = At(0.4f * (float)Math.Sin(i * 2.1), (float)Math.Sin(a), (float)Math.Cos(a)).Unit;
                s.Tube(At(0, 0.140f, -0.200f), At(0, 0.140f, -0.200f) + d * 0.034f, 0.009f, 0.0005f, i % 2 == 0 ? Paint.Honey : Paint.Red, 4);
            }
            return s;
        }

        /// <summary>A shoulder catapult with a fat little bomb on its rail.</summary>
        public static Shape NukeSlinger()
        {
            var s = new Shape { Muzzle = At(0, 0.12f, 0.62f) };
            Grip(s, Paint.Rubber, Paint.DarkIron, 0.020f);
            s.Lathe(At(0, 0.075f, 0), Ahead, Paint.Iron, 16, -0.46f, 0f, -0.46f, 0.044f, -0.44f, 0.050f, -0.16f, 0.050f, -0.14f, 0.040f, 0.16f, 0.036f, 0.16f, 0f);
            s.Lathe(At(0, 0.075f, 0), Ahead, Paint.DarkIron, 16, -0.50f, 0f, -0.48f, 0.030f, -0.46f, 0.055f, -0.43f, 0.055f, -0.425f, 0.050f);
            foreach (float z in new[] { -0.36f, -0.26f })
                s.Lathe(At(0, 0.075f, z), Ahead, Paint.Honey, 16, 0f, 0.050f, 0.002f, 0.053f, 0.026f, 0.053f, 0.028f, 0.050f);
            // Two rails with the sled between them.
            foreach (float x in new[] { -1f, 1f })
            {
                s.Plate(x * 0.040f, 0.008f, 0.003f, Paint.Steel, -0.14f, 0.065f, 0.44f, 0.030f, 0.52f, 0.040f, 0.52f, 0.056f, 0.44f, 0.052f, -0.14f, 0.095f);
                s.Sweep(new[] { At(x * 0.040f, 0.048f, 0.50f), At(x * 0.040f, 0.030f, 0.55f), At(x * 0.040f, 0.050f, 0.585f) }, new[] { 0.009f, 0.006f }, 1f, Paint.DarkIron, 8);
            }
            for (int i = 0; i < 4; i++)
                s.Box(-0.040f, 0.030f - i * 0.002f, 0.10f + i * 0.105f, 0.040f, 0.042f - i * 0.002f, 0.125f + i * 0.105f, Paint.DarkIron);
            s.Plate(0, 0.030f, 0.008f, Paint.DarkIron, 0.12f, 0.060f, 0.19f, 0.050f, 0.19f, 0.150f, 0.16f, 0.165f, 0.12f, 0.110f);
            s.Plate(0, 0.022f, 0.006f, Paint.Rubber, 0.20f, 0.040f, 0.205f, -0.045f, 0.225f, -0.065f, 0.255f, -0.060f, 0.255f, 0.036f);
            s.Lathe(At(0.054f, 0.110f, -0.08f), Right, Paint.Steel, 14, -0.020f, 0.030f, 0.006f, 0.030f, 0.010f, 0.024f, 0.006f, 0.022f, 0.006f, 0f);
            s.Lathe(At(0.054f, 0.110f, -0.08f), Right, Paint.Honey, 10, 0.006f, 0.018f, 0.008f, 0f);
            return s.Add(Nuke(), At(0, 0.130f, 0.40f));
        }

        public static Shape Nuke()
        {
            var s = new Shape();
            P3 c = At(0, 0, 0);
            s.Lathe(c, Ahead, Paint.Olive, 18, -0.13f, 0.024f, -0.09f, 0.046f, -0.03f, 0.074f, 0.04f, 0.082f, 0.10f, 0.074f, 0.15f, 0.050f, 0.175f, 0.022f, 0.180f, 0f);
            s.Lathe(c, Ahead, Paint.Honey, 18, 0.094f, 0.074f, 0.096f, 0.079f, 0.116f, 0.071f, 0.118f, 0.066f);
            s.Lathe(c, Ahead, Paint.Steel, 8, 0.172f, 0.018f, 0.190f, 0.014f, 0.190f, 0f);
            // Four fins in a square frame.
            foreach (float x in new[] { -1f, 1f })
            {
                s.Tube(At(0, 0, -0.09f), At(x * 0.066f, 0.066f, -0.17f), 0.008f, 0.006f, Paint.Olive, 4);
                s.Tube(At(0, 0, -0.09f), At(x * 0.066f, -0.066f, -0.17f), 0.008f, 0.006f, Paint.Olive, 4);
                s.Box(x * 0.070f - 0.004f, -0.074f, -0.215f, x * 0.070f + 0.004f, 0.074f, -0.145f, Paint.Olive);
                s.Box(-0.074f, x * 0.070f - 0.004f, -0.215f, 0.074f, x * 0.070f + 0.004f, -0.145f, Paint.Olive);
                // A smile painted on each side.
                s.Lathe(At(x * 0.073f, 0.022f, 0.030f), At(x, 0.3f, 0), Paint.Black, 8, 0f, 0.008f, 0.004f, 0.006f, 0.004f, 0f);
                s.Lathe(At(x * 0.073f, 0.022f, 0.066f), At(x, 0.3f, 0), Paint.Black, 8, 0f, 0.008f, 0.004f, 0.006f, 0.004f, 0f);
                s.Sweep(new[] { At(x * 0.077f, -0.010f, 0.020f), At(x * 0.075f, -0.026f, 0.034f), At(x * 0.074f, -0.030f, 0.048f), At(x * 0.075f, -0.026f, 0.062f), At(x * 0.075f, -0.010f, 0.076f) }, new[] { 0.004f }, 1f, Paint.Black, 6);
            }
            return s;
        }

        /// <summary>Two wings, a golden joint and a red stone; it stands upright in the hand.</summary>
        public static Shape Boomerang()
        {
            var s = new Shape { Muzzle = At(0, 0.12f, 0.18f) };
            s.Plate(0, 0.011f, 0.007f, Paint.Blue, -0.045f, -0.070f, -0.010f, -0.082f, 0.020f, -0.060f, 0.052f, 0.060f, 0.070f, 0.118f, 0.110f, 0.150f, 0.250f, 0.190f, 0.268f, 0.215f, 0.250f, 0.242f, 0.215f, 0.246f, 0.060f, 0.218f, 0.012f, 0.180f, -0.012f, 0.120f, -0.055f, -0.030f);
            s.Plate(0, 0.0135f, 0.004f, Paint.White, -0.040f, -0.026f, 0.022f, -0.042f, 0.030f, -0.012f, -0.032f, 0.004f);
            s.Plate(0, 0.0135f, 0.004f, Paint.White, 0.178f, 0.172f, 0.208f, 0.180f, 0.192f, 0.240f, 0.162f, 0.234f);
            s.Plate(0, 0.0145f, 0.005f, Paint.Gold, 0.030f, 0.085f, 0.072f, 0.110f, 0.110f, 0.142f, 0.096f, 0.222f, 0.052f, 0.212f, 0.014f, 0.178f, -0.008f, 0.112f);
            foreach (float x in new[] { -1f, 1f })
                s.Lathe(At(x * 0.013f, 0.160f, 0.052f), Right * x, Paint.Red, 8, 0f, 0.022f, 0.006f, 0.016f, 0.009f, 0f);
            return s;
        }

        /// <summary>The same lying flat, its middle where it turns.</summary>
        public static Shape BoomerangFlying()
        {
            Shape s = Boomerang();
            for (int i = 0; i < s.Points.Count; i++)
                s.Points[i] = At(s.Points[i].Y - 0.120f, -s.Points[i].X, s.Points[i].Z - 0.075f);
            return s;
        }

        /// <summary>A flower on a stalk, its face to the enemy.</summary>
        public static Shape FireFlower()
        {
            var s = new Shape { Muzzle = At(0, 0.13f, 0.16f) };
            s.Sweep(new[] { At(0, -0.13f, -0.030f), At(0, -0.04f, -0.004f), At(0, 0.04f, 0.010f), At(0, 0.10f, 0.036f), At(0, 0.13f, 0.080f) }, new[] { 0.013f, 0.011f }, 1f, Paint.Green, 10);
            foreach (float z in new[] { -1f, 1f })
                s.Plate(0, 0.007f, 0.004f, Paint.Green, z * 0.008f, -0.055f, z * 0.050f, -0.040f, z * 0.088f, 0.000f, z * 0.096f, 0.040f, z * 0.050f, 0.026f, z * 0.016f, -0.010f);
            P3 c = At(0, 0.13f, 0.09f);
            // Round petals, then rings of colour towards the eye of the flower.
            for (int i = 0; i < 10; i++)
            {
                double a = Math.PI * 2 * i / 10;
                P3 d = At((float)Math.Sin(a), (float)Math.Cos(a), 0);
                s.Lathe(c + d * 0.040f + Ahead * -0.004f, d + Ahead * 0.22f, i % 2 == 0 ? Paint.Red : Paint.Orange, 8, 0f, 0.012f, 0.022f, 0.023f, 0.040f, 0.021f, 0.054f, 0.008f, 0.056f, 0f);
            }
            s.Lathe(c, Ahead, Paint.Orange, 18, -0.016f, 0f, -0.012f, 0.050f, 0.010f, 0.062f, 0.018f, 0.058f, 0.018f, 0f);
            s.Lathe(c, Ahead, Paint.Honey, 18, 0.012f, 0.046f, 0.024f, 0.044f, 0.026f, 0.038f, 0.026f, 0f);
            s.Lathe(c, Ahead, Paint.White, 16, 0.022f, 0.028f, 0.034f, 0.024f, 0.040f, 0.012f, 0.041f, 0f);
            // A flame always burns in it.
            for (int i = 0; i < 5; i++)
            {
                double a = Math.PI * 2 * i / 5;
                P3 d = At((float)Math.Sin(a), (float)Math.Cos(a), 0);
                s.Lathe(c + d * 0.012f + Ahead * 0.034f, Ahead + d * 0.25f, i % 2 == 0 ? Paint.Red : Paint.Honey, 6, 0f, 0.007f, 0.012f, 0.010f, 0.036f, 0.0005f);
            }
            return s;
        }

        /// <summary>A ball of fire with its tail behind it.</summary>
        public static Shape Fireball()
        {
            Shape s = Ball(new Shape(), At(0, 0, 0), 0.075f, Paint.Orange, 1f, 9, 14);
            Ball(s, At(0, 0, 0.030f), 0.058f, Paint.Honey, 1f, 8, 12);
            for (int i = 0; i < 7; i++)
            {
                double a = Math.PI * 2 * i / 6;
                P3 d = i == 6 ? At(0, 0, 0) : At((float)Math.Sin(a), (float)Math.Cos(a), 0);
                s.Lathe(d * 0.040f + Ahead * -0.030f, Ahead * -1f + d * 0.30f, i % 2 == 0 ? Paint.Red : Paint.Orange, 6, 0f, 0.030f, 0.030f, 0.028f, i == 6 ? 0.170f : 0.110f, 0.0005f);
            }
            return s;
        }

        // ------------------------------------------------------------------ Standard+

        /// <summary>A pocket watch whose hand goes back.</summary>
        public static Shape Rewind()
        {
            var s = new Shape();
            P3 c = At(0, 0, 0);
            s.Lathe(c, Right, Paint.Gold, 24, -0.030f, 0f, -0.030f, 0.060f, -0.018f, 0.076f, 0.018f, 0.076f, 0.030f, 0.060f, 0.030f, 0f);
            foreach (float x in new[] { -1f, 1f })
            {
                s.Lathe(c, Right * x, Paint.White, 24, 0.028f, 0.060f, 0.032f, 0.060f, 0.032f, 0f);
                for (int i = 0; i < 12; i++)
                {
                    double a = Math.PI * i / 6;
                    s.Lathe(At(x * 0.031f, 0.050f * (float)Math.Cos(a), 0.050f * (float)Math.Sin(a)), Right * x, Paint.Black, 6, 0f, i % 3 == 0 ? 0.006f : 0.003f, 0.002f, i % 3 == 0 ? 0.006f : 0.003f, 0.002f, 0f);
                }
                // An arrow against the clock, around the middle.
                var path = new P3[11];
                for (int i = 0; i < path.Length; i++)
                {
                    double a = 0.3 + i * 0.46;
                    path[i] = At(x * 0.034f, 0.031f * (float)Math.Cos(a), 0.031f * (float)Math.Sin(a));
                }
                s.Bend(path, 0.005f, 0.005f, Paint.Cyan, Paint.Cyan, 6);
                s.Tube(path[0], path[0] + (path[0] - path[1]).Unit * 0.022f, 0.012f, 0.0005f, Paint.Cyan, 6);
                s.Tube(At(x * 0.034f, 0, 0), At(x * 0.034f, 0.024f, -0.008f), 0.0035f, 0.002f, Paint.Red, 5);
            }
            s.Lathe(c, Up, Paint.Brass, 12, 0.072f, 0.010f, 0.086f, 0.010f, 0.088f, 0.016f, 0.100f, 0.016f, 0.104f, 0.010f, 0.104f, 0f);
            s.Ring(At(0, 0.118f, 0), 0.018f, 0.004f, Paint.Gold, false, 1f, 14);
            return s;
        }

        /// <summary>A lizard on a twig, half in its own colour.</summary>
        public static Shape Chameleon()
        {
            var s = new Shape();
            s.Tube(At(0, -0.075f, -0.19f), At(0, -0.060f, 0.19f), 0.012f, 0.009f, Paint.Wood, 8);
            s.Sweep(new[] { At(0, -0.005f, -0.105f), At(0, 0.022f, -0.060f), At(0, 0.030f, 0.000f), At(0, 0.024f, 0.055f), At(0, 0.020f, 0.095f) }, new[] { 0.022f, 0.043f, 0.050f, 0.040f, 0.028f }, 0.7f, Paint.Lime, 12);
            for (int i = 0; i < 4; i++)
                s.Lathe(At(0, 0.022f + (i == 1 || i == 2 ? 0.007f : 0.002f), -0.062f + i * 0.036f), Ahead, i % 2 == 0 ? Paint.Turquoise : Paint.Honey, 12, 0f, 0.036f, 0.002f, i == 1 || i == 2 ? 0.0455f : 0.040f, 0.011f, i == 1 || i == 2 ? 0.0455f : 0.040f, 0.013f, 0.036f);
            s.Plate(0, 0.024f, 0.010f, Paint.Lime, 0.075f, 0.000f, 0.120f, -0.012f, 0.172f, 0.004f, 0.180f, 0.018f, 0.150f, 0.040f, 0.095f, 0.090f, 0.070f, 0.060f);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.022f, 0.036f, 0.125f), 0.018f, Paint.Turquoise, 1f, 7, 10);
                s.Lathe(At(x * 0.036f, 0.036f, 0.127f), Right * x, Paint.Black, 8, 0f, 0.007f, 0.005f, 0.005f, 0.005f, 0f);
                foreach (float z in new[] { 0.050f, -0.062f })
                    s.Bend(new[] { At(x * 0.030f, 0.010f, z), At(x * 0.044f, -0.030f, z + 0.020f), At(x * 0.012f, -0.062f, z + 0.006f) }, 0.012f, 0.008f, Paint.Lime, Paint.Lime, 7);
            }
            var tail = new P3[22];
            var thick = new float[22];
            for (int i = 0; i < tail.Length; i++)
            {
                double a = Math.PI / 2 + i * 0.44;
                float r = 0.052f - i * 0.0020f;
                tail[i] = At(0, -0.050f + r * (float)Math.Sin(a), -0.115f + r * (float)Math.Cos(a));
                thick[i] = 0.018f - i * 0.0006f;
            }
            return s.Sweep(tail, thick, 1f, Paint.Lime, 9);
        }

        /// <summary>A boot that comes down with fire around it.</summary>
        public static Shape StompBoot()
        {
            var s = new Shape();
            s.Plate(0, 0.045f, 0.014f, Paint.Red, -0.070f, 0.120f, 0.030f, 0.120f, 0.030f, 0.020f, 0.100f, 0.000f, 0.130f, -0.030f, 0.130f, -0.060f, -0.075f, -0.060f);
            s.Plate(0, 0.052f, 0.006f, Paint.Iron, -0.085f, -0.056f, 0.140f, -0.056f, 0.140f, -0.085f, -0.085f, -0.085f);
            s.Plate(0, 0.050f, 0.008f, Paint.Honey, -0.078f, 0.100f, 0.038f, 0.100f, 0.038f, 0.132f, -0.078f, 0.132f);
            for (int i = 0; i < 8; i++)
            {
                float z = -0.15f + i * 0.052f, side = i < 4 ? -1f : 1f;
                s.Lathe(At(0, -0.085f, z), At(0, 0.6f, side * 0.7f), i % 2 == 0 ? Paint.Orange : Paint.Honey, 6, 0f, 0.022f, 0.050f - Math.Abs(3.5f - i) * 0.004f, 0.016f, 0.115f - Math.Abs(3.5f - i) * 0.010f, 0.0005f);
            }
            for (int i = 0; i < 3; i++)
                s.Box(-0.004f, 0.150f, -0.060f + i * 0.036f, 0.004f, 0.205f - Math.Abs(1 - i) * 0.02f, -0.052f + i * 0.036f, Paint.White);
            return s;
        }

        /// <summary>A folded paper plane.</summary>
        public static Shape PaperPlane()
        {
            var s = new Shape();
            P3 nose = At(0, 0.010f, 0.19f), keel = At(0, -0.060f, -0.13f), low = At(0, 1f, 0), high = At(0, -1f, 0);
            foreach (float x in new[] { -1f, 1f })
            {
                P3 fold = At(x * 0.022f, 0.022f, -0.15f), tip = At(x * 0.150f, 0.060f, -0.17f);
                s.Panel(nose, fold, tip, tip, high, Paint.White).Panel(nose, fold, tip, tip, At(0, 0.3f, 0), Paint.Steel);
                s.Panel(nose, keel, fold, fold, At(x * -1f, 0, 0), x > 0 ? Paint.White : Paint.Steel).Panel(nose, keel, fold, fold, At(x, 0, 0), Paint.Grey);
                P3 a = At(x * 0.060f, 0.036f, -0.095f), b = At(x * 0.085f, 0.043f, -0.115f);
                s.Tube(nose + (tip - nose) * 0.35f, nose + (tip - nose) * 0.98f, 0.004f, 0.004f, Paint.Red, 4);
            }
            return s;
        }

        /// <summary>Two tanks on straps, both burning.</summary>
        public static Shape Jetpack()
        {
            var s = new Shape();
            foreach (float z in new[] { -0.050f, 0.050f })
            {
                s.Lathe(At(0, -0.070f, z), Up, Paint.Orange, 16, 0f, 0f, 0f, 0.030f, 0.012f, 0.042f, 0.130f, 0.042f, 0.155f, 0.030f, 0.170f, 0.010f, 0.170f, 0f);
                s.Lathe(At(0, -0.070f, z), Up, Paint.White, 16, 0.060f, 0.041f, 0.062f, 0.045f, 0.082f, 0.045f, 0.084f, 0.041f);
                s.Lathe(At(0, -0.070f, z), Up * -1f, Paint.Iron, 14, -0.004f, 0.018f, 0.012f, 0.018f, 0.034f, 0.032f, 0.034f, 0.024f, 0.012f, 0f);
                s.Lathe(At(0, -0.098f, z), Up * -1f, Paint.Honey, 8, 0f, 0.022f, 0.030f, 0.024f, 0.100f, 0.0005f);
                s.Lathe(At(0.004f, -0.100f, z), Up * -1f, Paint.Red, 6, 0f, 0.027f, 0.020f, 0.029f, 0.055f, 0.0005f);
            }
            s.Box(-0.018f, -0.045f, -0.020f, 0.030f, 0.070f, 0.020f, Paint.Steel);
            s.Lathe(At(0.030f, 0.030f, 0), Right, Paint.Red, 12, 0f, 0.014f, 0.006f, 0.012f, 0.006f, 0f);
            return s;
        }

        /// <summary>A gecko's hand: five toes with round pads.</summary>
        public static Shape GeckoHand()
        {
            var s = new Shape();
            s.Lathe(At(0, -0.13f, 0), Up, Paint.Turquoise, 14, 0f, 0f, 0f, 0.036f, 0.040f, 0.032f, 0.080f, 0.045f, 0.115f, 0.050f, 0.140f, 0.036f, 0.140f, 0f);
            for (int i = 0; i < 5; i++)
            {
                double a = (i - 2) * 0.60;
                P3 d = At(0, (float)Math.Cos(a), (float)Math.Sin(a)), from = At(0, -0.020f, 0);
                s.Tube(from + d * 0.020f, from + d * 0.115f, 0.019f, 0.013f, Paint.Turquoise, 9);
                foreach (float x in new[] { -1f, 1f })
                    s.Lathe(from + d * 0.122f, Right * x, i % 2 == 0 ? Paint.Lime : Paint.Honey, 14, 0f, 0.030f, 0.010f, 0.030f, 0.016f, 0.020f, 0.017f, 0f);
            }
            return s;
        }
    }
}
