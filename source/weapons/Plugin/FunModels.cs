using System;

namespace HungerGames.Weapons
{
    /// <summary>The things of version 1.10. Pictures for the inventory are drawn from the side, from +x.</summary>
    public static partial class Models
    {
        /// <summary>The face that fills the screen. It looks along +x.</summary>
        public static Shape CatFace()
        {
            var s = new Shape();
            Ball(s, At(-0.03f, 0f, 0f), 0.100f, Paint.Orange, 0.86f, 18, 40);
            foreach (float z in new[] { -1f, 1f })
            {
                // Ears.
                s.Sweep(new[] { At(-0.01f, 0.045f, z * 0.058f), At(-0.01f, 0.095f, z * 0.074f), At(-0.01f, 0.128f, z * 0.082f) }, new[] { 0.036f, 0.019f, 0.001f }, 1f, Paint.Orange, 18);
                s.Sweep(new[] { At(0.020f, 0.058f, z * 0.061f), At(0.016f, 0.090f, z * 0.073f), At(0.012f, 0.112f, z * 0.079f) }, new[] { 0.021f, 0.011f, 0.001f }, 1f, Paint.Pink, 14);
                // Eyes far too big, with a light in them.
                Ball(s, At(0.048f, 0.014f, z * 0.040f), 0.0285f, Paint.White, 1.05f, 14, 28);
                Ball(s, At(0.057f, 0.013f, z * 0.038f), 0.0245f, Paint.Lime, 1.08f, 14, 28);
                Ball(s, At(0.067f, 0.013f, z * 0.036f), 0.0175f, Paint.Black, 1.15f, 14, 24);
                Ball(s, At(0.083f, 0.021f, z * 0.036f - 0.006f), 0.0058f, Paint.White, 1f, 8, 14);
                Ball(s, At(0.083f, 0.006f, z * 0.036f + 0.005f), 0.0030f, Paint.White, 1f, 6, 10);
                // Cheeks and whiskers.
                Ball(s, At(0.060f, -0.036f, z * 0.017f), 0.0225f, Paint.White, 0.82f, 12, 22);
                for (int i = 0; i < 3; i++)
                    s.Bend(new[] { At(0.078f, -0.032f - i * 0.006f, z * 0.026f), At(0.082f, -0.026f - i * 0.011f, z * 0.070f), At(0.074f, -0.024f - i * 0.017f, z * 0.125f) }, 0.0014f, 0.0005f, Paint.White, Paint.White, 5);
                for (int i = 0; i < 2; i++)
                    s.Bend(new[] { At(0.050f, -0.010f - i * 0.018f, z * 0.082f), At(0.046f, -0.013f - i * 0.016f, z * 0.094f), At(0.010f, -0.014f - i * 0.014f, z * 0.101f) }, 0.0028f, 0.0045f, Paint.Wood, Paint.Wood, 6);
                s.Bend(new[] { At(0.0845f, -0.036f, 0f), At(0.0835f, -0.046f, z * 0.008f), At(0.0800f, -0.047f, z * 0.017f), At(0.0760f, -0.041f, z * 0.025f) }, 0.0018f, 0.0012f, Paint.Black, Paint.Black, 6);
            }
            // Three stripes over the brow.
            for (int i = -1; i <= 1; i++)
                s.Bend(new[] { At(0.058f, 0.044f - Math.Abs(i) * 0.002f, i * 0.015f), At(0.042f, 0.062f, i * 0.018f), At(0.012f, 0.080f, i * 0.022f) }, 0.0030f, 0.0050f, Paint.Wood, Paint.Wood, 8);
            Ball(s, At(0.083f, -0.026f, 0f), 0.0085f, Paint.Pink, 0.72f, 8, 14);
            // The tongue is out.
            Ball(s, At(0.070f, -0.053f, 0f), 0.0105f, Paint.Pink, 1.35f, 8, 14);
            s.Tube(At(0.0805f, -0.044f, 0f), At(0.0800f, -0.061f, 0f), 0.0009f, 0.0006f, Paint.Blood, 5);
            return s;
        }

        /// <summary>A little figure of sackcloth with buttons for eyes, a stitched mouth and three pins.</summary>
        public static Shape Doll()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, -0.056f, 0), At(0, -0.044f, 0), At(0, -0.012f, 0), At(0, 0.016f, 0), At(0, 0.026f, 0) }, new[] { 0.020f, 0.034f, 0.034f, 0.022f, 0.014f }, 1f, Paint.PaleWood, 14);
            Ball(s, At(0, 0.058f, 0), 0.041f, Paint.PaleWood, 0.95f, 10, 16);
            foreach (float z in new[] { -1f, 1f })
            {
                s.Sweep(new[] { At(0, 0.010f, z * 0.020f), At(0, 0.002f, z * 0.052f), At(0, 0.012f, z * 0.078f) }, new[] { 0.012f, 0.014f, 0.012f }, 1f, Paint.PaleWood, 10);
                s.Sweep(new[] { At(0, -0.045f, z * 0.016f), At(0, -0.080f, z * 0.022f), At(0, -0.098f, z * 0.024f) }, new[] { 0.015f, 0.015f, 0.012f }, 1f, Paint.PaleWood, 10);
                foreach (float x in new[] { -1f, 1f })
                {
                    s.Lathe(At(x * 0.036f, 0.066f, z * 0.016f), At(x, 0.1f, z * 0.35f).Unit, z * x > 0 ? Paint.Black : Paint.Blood, 14, 0f, 0.0105f, 0.0045f, 0.0105f, 0.0055f, 0.008f, 0.0045f, 0f);
                    s.Box(Math.Min(x * 0.041f, x * 0.043f), 0.0655f, z * 0.016f - 0.004f, Math.Max(x * 0.041f, x * 0.043f), 0.0675f, z * 0.016f + 0.004f, Paint.White);
                }
            }
            foreach (float x in new[] { -1f, 1f })
            {
                s.Tube(At(x * 0.037f, 0.040f, -0.016f), At(x * 0.037f, 0.040f, 0.016f), 0.0018f, 0.0018f, Paint.Black, 5);
                for (int i = -1; i <= 1; i++)
                    s.Tube(At(x * 0.0375f, 0.034f, i * 0.010f), At(x * 0.0375f, 0.046f, i * 0.010f), 0.0015f, 0.0015f, Paint.Black, 5);
                // A patch with a heart it doesn't have any more.
                s.Box(Math.Min(x * 0.030f, x * 0.036f), -0.026f, -0.012f, Math.Max(x * 0.030f, x * 0.036f), -0.004f, 0.012f, Paint.Purple);
            }
            foreach (var pin in new[] { (At(0.022f, -0.015f, 0.008f), At(0.075f, 0.020f, 0.040f), Paint.Red), (At(0.010f, 0.080f, -0.015f), At(0.035f, 0.125f, -0.048f), Paint.Cyan), (At(-0.020f, -0.030f, -0.010f), At(-0.070f, -0.010f, -0.050f), Paint.Gold) })
            {
                s.Tube(pin.Item1, pin.Item2, 0.0015f, 0.0015f, Paint.Steel, 5);
                Ball(s, pin.Item2, 0.0085f, pin.Item3, 1f, 7, 10);
            }
            for (int i = -2; i <= 2; i++)
                s.Tube(At(0, 0.092f, i * 0.006f), At(0, 0.122f - Math.Abs(i) * 0.004f, i * 0.013f), 0.003f, 0.001f, Paint.Black, 5);
            return s;
        }

        /// <summary>Looks along +z, stands on the origin, about 0.8 m high.</summary>
        public static Shape Goose()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, 0.40f, -0.36f), At(0, 0.36f, -0.28f), At(0, 0.32f, -0.16f), At(0, 0.31f, 0.02f), At(0, 0.35f, 0.16f), At(0, 0.42f, 0.22f) }, new[] { 0.012f, 0.070f, 0.135f, 0.150f, 0.105f, 0.050f }, 1f, Paint.White, 16);
            s.Sweep(new[] { At(0, 0.38f, 0.16f), At(0, 0.48f, 0.22f), At(0, 0.62f, 0.22f), At(0, 0.73f, 0.23f) }, new[] { 0.062f, 0.046f, 0.040f, 0.046f }, 1f, Paint.White, 12);
            Ball(s, At(0, 0.765f, 0.255f), 0.062f, Paint.White, 0.92f, 9, 14);
            s.Sweep(new[] { At(0, 0.760f, 0.300f), At(0, 0.752f, 0.350f), At(0, 0.745f, 0.392f) }, new[] { 0.034f, 0.024f, 0.012f }, 1f, Paint.Orange, 10);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.052f, 0.782f, 0.278f), 0.012f, Paint.Black, 1f, 6, 9);
                // An angry brow.
                s.Tube(At(x * 0.060f, 0.808f, 0.252f), At(x * 0.040f, 0.794f, 0.306f), 0.006f, 0.005f, Paint.DarkIron, 5);
                s.Sweep(new[] { At(x * 0.120f, 0.40f, 0.10f), At(x * 0.158f, 0.36f, -0.04f), At(x * 0.140f, 0.35f, -0.20f), At(x * 0.090f, 0.38f, -0.33f) }, new[] { 0.030f, 0.062f, 0.050f, 0.008f }, 0.45f, Paint.Grey, 10);
                s.Tube(At(x * 0.065f, 0.20f, 0f), At(x * 0.065f, 0.02f, 0.01f), 0.014f, 0.011f, Paint.Orange, 7);
                for (int i = -1; i <= 1; i++)
                    s.Tube(At(x * 0.065f, 0.015f, 0f), At(x * 0.065f + i * 0.035f, 0.010f, 0.085f), 0.012f, 0.006f, Paint.Orange, 5);
            }
            return s;
        }

        /// <summary>Long, red, with a yellow toe. The foot is at the origin, the toe towards +z.</summary>
        public static Shape ClownShoe()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, 0.02f, -0.075f), At(0, 0.025f, -0.05f), At(0, 0.028f, 0.02f), At(0, 0.026f, 0.10f) }, new[] { 0.022f, 0.040f, 0.043f, 0.046f }, 1f, Paint.Red, 14);
            Ball(s, At(0, 0.032f, 0.145f), 0.064f, Paint.Gold, 0.8f, 10, 16);
            s.Lathe(At(0, 0.03f, -0.03f), Up, Paint.White, 14, 0.02f, 0.030f, 0.055f, 0.034f, 0.062f, 0.030f, 0.055f, 0.022f);
            for (int i = 0; i < 3; i++)
                s.Tube(At(-0.022f, 0.070f - i * 0.002f, 0.02f + i * 0.028f), At(0.022f, 0.070f - i * 0.002f, 0.02f + i * 0.028f), 0.005f, 0.005f, Paint.White, 6);
            foreach (float x in new[] { -1f, 1f })
                s.Bend(new[] { At(0, 0.076f, 0.02f), At(x * 0.026f, 0.094f, 0.024f), At(x * 0.040f, 0.074f, 0.030f) }, 0.005f, 0.004f, Paint.White, Paint.White, 6);
            s.Box(-0.036f, -0.018f, -0.085f, 0.036f, -0.006f, 0.185f, Paint.DarkWood);
            return s;
        }

        /// <summary>A present, and the ears of whoever brings it.</summary>
        public static Shape Gift()
        {
            var s = new Shape();
            s.Box(-0.060f, -0.080f, -0.075f, 0.060f, 0.022f, 0.075f, Paint.Magenta);
            s.Box(-0.066f, 0.010f, -0.081f, 0.066f, 0.034f, 0.081f, Paint.Purple);
            s.Box(-0.0675f, -0.081f, -0.013f, 0.0675f, 0.036f, 0.013f, Paint.Gold);
            s.Box(-0.013f, -0.081f, -0.0825f, 0.013f, 0.036f, 0.0825f, Paint.Gold);
            foreach (float z in new[] { -1f, 1f })
            {
                s.Bend(new[] { At(0, 0.036f, 0), At(0.004f, 0.070f, z * 0.026f), At(0.006f, 0.078f, z * 0.052f), At(0.004f, 0.056f, z * 0.056f), At(0, 0.038f, 0) }, 0.008f, 0.008f, Paint.Gold, Paint.Gold, 8);
                // A cat's face on the side.
                foreach (float x in new[] { -1f, 1f })
                {
                    s.Tube(At(x * 0.060f, -0.022f, 0.044f + z * 0.013f), At(x * 0.063f, -0.004f, 0.044f + z * 0.018f), 0.008f, 0.001f, Paint.Orange, 6);
                    Ball(s, At(x * 0.066f, -0.034f, 0.044f + z * 0.007f), 0.0032f, Paint.Black, 1f, 5, 8);
                }
            }
            foreach (float x in new[] { -1f, 1f })
                Ball(s, At(x * 0.052f, -0.036f, 0.044f), 0.018f, Paint.Orange, 0.9f, 8, 14);
            s.Bend(new[] { At(0, 0.040f, 0), At(0, 0.080f, 0.004f), At(0, 0.100f, 0.016f) }, 0.004f, 0.003f, Paint.White, Paint.Grey, 6);
            Ball(s, At(0, 0.106f, 0.020f), 0.010f, Paint.Orange, 1f, 6, 8);
            return s;
        }

        /// <summary>Flies along +z.</summary>
        public static Shape Pigeon()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, 0.004f, -0.080f), At(0, 0.000f, -0.045f), At(0, -0.006f, 0.000f), At(0, 0.004f, 0.045f), At(0, 0.026f, 0.066f) }, new[] { 0.012f, 0.030f, 0.041f, 0.034f, 0.021f }, 1f, Paint.Grey, 14);
            s.Sweep(new[] { At(0, 0.014f, 0.058f), At(0, 0.034f, 0.070f) }, new[] { 0.027f, 0.022f }, 1f, Paint.Teal, 12);
            Ball(s, At(0, 0.050f, 0.078f), 0.024f, Paint.Iron, 0.95f, 8, 12);
            s.Tube(At(0, 0.048f, 0.098f), At(0, 0.043f, 0.122f), 0.007f, 0.001f, Paint.Orange, 6);
            s.Plate(0, 0.026f, 0.002f, Paint.Iron, -0.070f, 0.000f, -0.070f, 0.012f, -0.128f, 0.020f, -0.128f, 0.012f);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.021f, 0.055f, 0.086f), 0.0055f, Paint.Honey, 1f, 6, 8);
                Ball(s, At(x * 0.025f, 0.055f, 0.087f), 0.003f, Paint.Black, 1f, 5, 6);
                s.Sweep(new[] { At(x * 0.026f, 0.016f, 0.012f), At(x * 0.070f, 0.056f, -0.004f), At(x * 0.128f, 0.078f, -0.034f) }, new[] { 0.032f, 0.036f, 0.006f }, 0.3f, Paint.Steel, 8);
            }
            // The letter.
            s.Box(-0.005f, -0.074f, 0.018f, 0.005f, -0.046f, 0.062f, Paint.White);
            s.Box(-0.006f, -0.062f, 0.036f, 0.006f, -0.054f, 0.044f, Paint.Red);
            s.Tube(At(0, -0.046f, 0.040f), At(0, -0.030f, 0.030f), 0.002f, 0.002f, Paint.Wood, 5);
            return s;
        }

        /// <summary>A whole turtle for the picture.</summary>
        public static Shape Turtle()
        {
            Shape s = Shell();
            Ball(s, At(0, -0.012f, 0.112f), 0.030f, Paint.Lime, 0.9f, 9, 14);
            foreach (float x in new[] { -1f, 1f })
            {
                Ball(s, At(x * 0.024f, 0.000f, 0.124f), 0.0075f, Paint.White, 1f, 6, 9);
                Ball(s, At(x * 0.030f, 0.000f, 0.126f), 0.004f, Paint.Black, 1f, 5, 7);
                foreach (float z in new[] { -0.055f, 0.055f })
                    s.Sweep(new[] { At(x * 0.050f, -0.030f, z), At(x * 0.066f, -0.052f, z * 1.15f), At(x * 0.068f, -0.064f, z * 1.2f) }, new[] { 0.022f, 0.019f, 0.017f }, 1f, Paint.Lime, 10);
            }
            s.Tube(At(0, -0.030f, -0.090f), At(0, -0.036f, -0.122f), 0.010f, 0.001f, Paint.Lime, 6);
            return s;
        }

        /// <summary>Only the shell: a dome of 0.1 m with its rim at -0.03.</summary>
        public static Shape Shell()
        {
            var s = new Shape();
            P3 c = At(0, -0.030f, 0);
            s.Lathe(c, Up, Paint.Olive, 24, 0.000f, 0.098f, 0.022f, 0.096f, 0.050f, 0.082f, 0.074f, 0.055f, 0.086f, 0.026f, 0.089f, 0f);
            s.Lathe(c, Up, Paint.PaleWood, 24, -0.008f, 0f, -0.008f, 0.092f, -0.002f, 0.106f, 0.008f, 0.106f, 0.012f, 0.098f);
            // Plates: one on top, six around it.
            s.Lathe(At(0, 0.054f, 0), Up, Paint.Green, 6, 0f, 0.030f, 0.007f, 0.025f, 0.008f, 0f);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * (i + 0.5) / 3;
                P3 d = At((float)Math.Sin(a), 0, (float)Math.Cos(a));
                s.Lathe(c + d * 0.076f + Up * 0.048f, (d * 0.8f + Up * 0.75f).Unit, Paint.Green, 6, -0.004f, 0.027f, 0.006f, 0.022f, 0.007f, 0f);
            }
            return s;
        }

        public static Shape Star()
        {
            var s = new Shape();
            var outline = new float[20];
            for (int i = 0; i < 10; i++)
            {
                double a = Math.PI * i / 5;
                float r = i % 2 == 0 ? 0.105f : 0.050f;
                outline[i * 2] = r * (float)Math.Sin(a);
                outline[i * 2 + 1] = r * (float)Math.Cos(a);
            }
            s.Plate(0, 0.020f, 0.010f, Paint.Gold, outline);
            foreach (float x in new[] { -1f, 1f })
            {
                // Sunglasses, of course.
                foreach (float z in new[] { -1f, 1f })
                    s.Lathe(At(x * 0.019f, 0.012f, z * 0.020f), At(x, 0, 0), Paint.Black, 14, 0f, 0.0165f, 0.006f, 0.0165f, 0.007f, 0f);
                s.Tube(At(x * 0.023f, 0.017f, -0.040f), At(x * 0.023f, 0.017f, 0.040f), 0.003f, 0.003f, Paint.Black, 6);
                s.Bend(new[] { At(x * 0.021f, -0.018f, -0.018f), At(x * 0.021f, -0.028f, 0f), At(x * 0.021f, -0.018f, 0.018f) }, 0.003f, 0.003f, Paint.Blood, Paint.Blood, 6);
            }
            return s;
        }

        public static Shape Magnet()
        {
            var s = new Shape();
            var arch = new P3[13];
            for (int i = 0; i < arch.Length; i++)
            {
                double a = Math.PI * i / 12;
                arch[i] = At(0, -0.020f + (float)-Math.Sin(a) * 0.052f, (float)Math.Cos(a) * 0.052f);
            }
            s.Sweep(arch, new[] { 0.022f, 0.022f }, 1f, Paint.Red, 12);
            foreach (float z in new[] { -1f, 1f })
            {
                s.Tube(At(0, -0.020f, z * 0.052f), At(0, 0.030f, z * 0.052f), 0.022f, 0.022f, Paint.Red, 12);
                s.Tube(At(0, 0.030f, z * 0.052f), At(0, 0.062f, z * 0.052f), 0.0225f, 0.0225f, Paint.Steel, 12);
                // What it pulls.
                s.Lathe(At(0, 0.088f, z * 0.030f), At(0, 1f, z * 0.25f).Unit, Paint.Brass, 10, -0.012f, 0f, -0.012f, 0.0075f, 0.006f, 0.0075f, 0.018f, 0.001f);
            }
            s.Lathe(At(0, 0.108f, 0f), Up, Paint.Brass, 10, -0.012f, 0f, -0.012f, 0.0075f, 0.006f, 0.0075f, 0.018f, 0.001f);
            return s;
        }

        /// <summary>Two notes that share a beam, and one of them grins.</summary>
        public static Shape Note()
        {
            var s = new Shape();
            foreach (float z in new[] { -1f, 1f })
            {
                Ball(s, At(0, -0.058f + z * 0.008f, z * 0.052f - 0.014f), 0.032f, z > 0 ? Paint.Magenta : Paint.Turquoise, 0.82f, 10, 18);
                s.Tube(At(0, -0.052f + z * 0.008f, z * 0.052f + 0.014f), At(0, 0.078f + z * 0.010f, z * 0.052f + 0.014f), 0.005f, 0.005f, Paint.Navy, 8);
                foreach (float x in new[] { -1f, 1f })
                {
                    foreach (float e in new[] { -0.010f, 0.010f })
                        Ball(s, At(x * 0.029f, -0.050f + z * 0.008f, z * 0.052f - 0.014f + e), 0.0045f, Paint.White, 1f, 6, 8);
                    s.Bend(new[] { At(x * 0.029f, -0.064f + z * 0.008f, z * 0.052f - 0.024f), At(x * 0.031f, -0.072f + z * 0.008f, z * 0.052f - 0.014f), At(x * 0.029f, -0.064f + z * 0.008f, z * 0.052f - 0.004f) }, 0.0025f, 0.0025f, Paint.White, Paint.White, 5);
                }
            }
            s.Plate(0, 0.006f, 0.001f, Paint.Navy, -0.043f, 0.046f, 0.071f, 0.066f, 0.071f, 0.090f, -0.043f, 0.070f);
            return s;
        }

        /// <summary>A slim can with a lightning on both sides.</summary>
        public static Shape EnergyCan()
        {
            var s = new Shape();
            P3 c = At(0, -0.010f, 0);
            s.Lathe(c, Up, Paint.Steel, 24, -0.092f, 0f, -0.092f, 0.026f, -0.082f, 0.036f);
            s.Lathe(c, Up, Paint.Navy, 24, -0.082f, 0.036f, 0.070f, 0.036f);
            s.Lathe(c, Up, Paint.Steel, 24, 0.070f, 0.036f, 0.084f, 0.029f, 0.088f, 0.031f, 0.091f, 0.029f, 0.087f, 0.026f, 0.087f, 0f);
            s.Lathe(c, Up, Paint.Lime, 24, -0.070f, 0.0360f, -0.070f, 0.0368f, -0.060f, 0.0368f, -0.060f, 0.0360f);
            s.Lathe(c, Up, Paint.Lime, 24, 0.052f, 0.0360f, 0.052f, 0.0368f, 0.060f, 0.0368f, 0.060f, 0.0360f);
            s.Tube(At(0, 0.079f, 0.004f), At(0, 0.080f, -0.016f), 0.006f, 0.005f, Paint.Grey, 8);
            foreach (float x in new[] { -1f, 1f })
                s.Plate(x * 0.034f, 0.0055f, 0.001f, Paint.Lime, 0.012f, 0.034f, -0.018f, -0.014f, -0.003f, -0.014f, -0.012f, -0.056f, 0.019f, -0.002f, 0.004f, -0.002f);
            return s;
        }

        /// <summary>On a string; the hand is at the lower end of it.</summary>
        public static Shape Balloon()
        {
            var s = new Shape();
            s.Lathe(At(0, 0.045f, 0), Up, Paint.Red, 24, -0.072f, 0.006f, -0.066f, 0.014f, -0.045f, 0.036f, -0.018f, 0.055f, 0.010f, 0.062f, 0.036f, 0.056f, 0.056f, 0.036f, 0.066f, 0.014f, 0.068f, 0f);
            s.Lathe(At(0, -0.027f, 0), Up, Paint.Blood, 10, -0.010f, 0.010f, 0.002f, 0.004f, 0.003f, 0f);
            foreach (float x in new[] { -1f, 1f })
                s.Bend(new[] { At(x * 0.040f, 0.088f, 0.022f), At(x * 0.046f, 0.076f, 0.034f), At(x * 0.046f, 0.060f, 0.040f) }, 0.004f, 0.003f, Paint.White, Paint.White, 6);
            s.Bend(new[] { At(0, -0.036f, 0), At(0, -0.062f, 0.012f), At(0, -0.088f, -0.008f), At(0, -0.114f, 0.006f), At(0, -0.136f, 0) }, 0.002f, 0.002f, Paint.White, Paint.White, 5);
            return s;
        }

        /// <summary>A cupcake with a halo.</summary>
        public static Shape Cupcake()
        {
            var s = new Shape();
            s.Lathe(At(0, -0.07f, 0), Up, Paint.Blue, 16, 0f, 0f, 0f, 0.038f, 0.056f, 0.054f, 0.056f, 0f);
            for (int i = 0; i < 16; i++)
            {
                double a = Math.PI * i / 8;
                P3 d = At((float)Math.Sin(a), 0, (float)Math.Cos(a));
                s.Tube(At(0, -0.069f, 0) + d * 0.038f, At(0, -0.015f, 0) + d * 0.0535f, 0.0045f, 0.0055f, i % 2 == 0 ? Paint.White : Paint.Cyan, 5);
            }
            s.Lathe(At(0, -0.02f, 0), Up, Paint.Pink, 20, 0f, 0.050f, 0.008f, 0.061f, 0.022f, 0.059f, 0.030f, 0.046f, 0.036f, 0.047f, 0.048f, 0.044f, 0.055f, 0.031f, 0.060f, 0.031f, 0.072f, 0.026f, 0.088f, 0.006f, 0.091f, 0f);
            var paints = new[] { Paint.Lime, Paint.Cyan, Paint.Gold, Paint.White, Paint.Magenta };
            for (int i = 0; i < 15; i++)
            {
                double a = i * 2.4;
                float t = i / 15f, r = 0.060f - 0.030f * t;
                P3 p = At((float)Math.Sin(a) * r, -0.006f + 0.056f * t, (float)Math.Cos(a) * r);
                s.Tube(p, p + At(0.004f * (float)Math.Cos(a), 0.007f, -0.006f * (float)Math.Sin(a)), 0.0028f, 0.0028f, paints[i % 5], 5);
            }
            Ball(s, At(0, 0.076f, 0), 0.013f, Paint.Red, 1f, 8, 12);
            s.Ring(At(0, 0.108f, 0), 0.032f, 0.0048f, Paint.Gold, false, 1f, 24);
            return s;
        }

        /// <summary>A trainer with a wing and a star. The toe is towards +z.</summary>
        public static Shape SuperShoe()
        {
            var s = new Shape();
            s.Sweep(new[] { At(0, 0.004f, -0.080f), At(0, 0.006f, -0.055f), At(0, 0.002f, 0.000f), At(0, -0.008f, 0.050f), At(0, -0.012f, 0.084f), At(0, -0.014f, 0.098f) }, new[] { 0.024f, 0.037f, 0.036f, 0.031f, 0.023f, 0.010f }, 1f, Paint.Gold, 16);
            s.Sweep(new[] { At(0, 0.018f, -0.044f), At(0, 0.052f, -0.050f), At(0, 0.068f, -0.052f) }, new[] { 0.034f, 0.033f, 0.036f }, 0.85f, Paint.Red, 14);
            s.Box(-0.031f, -0.046f, -0.098f, 0.031f, -0.028f, 0.104f, Paint.White, 0.004f);
            s.Box(-0.0315f, -0.040f, -0.0985f, 0.0315f, -0.034f, 0.1045f, Paint.Cyan, 0.004f);
            for (int i = 0; i < 3; i++)
                s.Tube(At(-0.018f, 0.033f - i * 0.006f, 0.000f + i * 0.020f), At(0.018f, 0.033f - i * 0.006f, 0.000f + i * 0.020f), 0.004f, 0.004f, Paint.White, 6);
            foreach (float x in new[] { -1f, 1f })
            {
                for (int i = 0; i < 3; i++)
                    s.Sweep(new[] { At(x * 0.034f, 0.010f + i * 0.012f, -0.030f), At(x * 0.044f, 0.024f + i * 0.020f, -0.075f), At(x * 0.048f, 0.040f + i * 0.030f, -0.118f + i * 0.012f) }, new[] { 0.008f, 0.012f, 0.002f }, 0.5f, Paint.White, 8);
                var star = new float[20];
                for (int i = 0; i < 10; i++)
                {
                    double a = Math.PI * i / 5;
                    float r = i % 2 == 0 ? 0.018f : 0.008f;
                    star[i * 2] = 0.022f + r * (float)Math.Sin(a);
                    star[i * 2 + 1] = -0.002f + r * (float)Math.Cos(a);
                }
                s.Plate(x * 0.033f, 0.004f, 0.001f, Paint.Magenta, star);
            }
            return s;
        }
    }
}
