using System;

namespace HungerGames.Client
{
    /// <summary>
    /// The island's textures, painted in code, so the mod ships no pictures from any game. Pure, so that they can be looked
    /// at without the game. Every one repeats without a seam.
    /// </summary>
    public static class Paint
    {
        public const int Size = 128;

        /// <summary>How many metres one picture covers.</summary>
        public static float Metres(Mat mat)
        {
            switch (mat)
            {
                case Mat.Snow: case Mat.SnowPath: return 7f;
                case Mat.Ice: return 9f;
                case Mat.Red: case Mat.Green: case Mat.Blue: case Mat.White: case Mat.Coal: case Mat.Carrot: case Mat.Wire: case Mat.Deer: return 1f;
                default: return 2f;
            }
        }

        /// <summary>How much it shines, 0 to 1.</summary>
        public static float Gloss(Mat mat)
        {
            switch (mat)
            {
                case Mat.Ice: return 0.82f;
                case Mat.Gold: return 0.6f;
                case Mat.Red: case Mat.Green: case Mat.Blue: return 0.5f;
                case Mat.White: return 0.3f;
                case Mat.Snow: return 0.12f;
                default: return 0f;
            }
        }

        public static bool Glows(Mat mat) => mat >= Mat.GlowRed && mat <= Mat.GlowWarm;

        public static byte[] Base(Mat mat)
        {
            switch (mat)
            {
                case Mat.Grass: return new byte[] { 104, 160, 62 };
                case Mat.DarkGrass: return new byte[] { 74, 130, 54 };
                case Mat.Dirt: return new byte[] { 104, 82, 66 };
                case Mat.Sand: return new byte[] { 219, 207, 160 };
                case Mat.Stone: return new byte[] { 124, 128, 136 };
                case Mat.Bricks: return new byte[] { 126, 122, 122 };
                case Mat.Log: return new byte[] { 92, 68, 46 };
                case Mat.Planks: return new byte[] { 156, 114, 72 };
                case Mat.Leaves: return new byte[] { 62, 132, 40 };
                case Mat.Pine: return new byte[] { 34, 82, 56 };
                case Mat.Gold: return new byte[] { 246, 196, 62 };
                case Mat.Hay: return new byte[] { 200, 164, 70 };
                case Mat.Cloth: return new byte[] { 180, 58, 50 };
                case Mat.Water: return new byte[] { 41, 102, 200 };
                case Mat.Roof: return new byte[] { 134, 56, 46 };
                case Mat.Crop: return new byte[] { 178, 150, 84 };
                case Mat.Snow: return new byte[] { 230, 237, 247 };
                case Mat.SnowPath: return new byte[] { 196, 205, 220 };
                case Mat.SnowBrick: return new byte[] { 216, 228, 243 };
                case Mat.Ice: return new byte[] { 142, 192, 224 };
                case Mat.Red: return new byte[] { 200, 28, 36 };
                case Mat.Green: return new byte[] { 24, 122, 62 };
                case Mat.Blue: return new byte[] { 40, 92, 190 };
                case Mat.White: return new byte[] { 240, 240, 240 };
                case Mat.Coal: return new byte[] { 34, 34, 40 };
                case Mat.Carrot: return new byte[] { 238, 122, 32 };
                case Mat.Deer: return new byte[] { 134, 92, 58 };
                case Mat.Wire: return new byte[] { 32, 44, 38 };
                case Mat.GlowRed: return new byte[] { 255, 58, 48 };
                case Mat.GlowGold: return new byte[] { 255, 206, 70 };
                case Mat.GlowGreen: return new byte[] { 74, 240, 110 };
                case Mat.GlowBlue: return new byte[] { 80, 160, 255 };
                case Mat.GlowWarm: return new byte[] { 255, 176, 84 };
                default: return new byte[] { 255, 255, 255 };
            }
        }

        public static Picture Of(Mat mat)
        {
            byte[] c = Base(mat);
            var p = new Picture { Width = Size, Height = Size, Pixels = new byte[Size * Size * 4] };
            var random = new Random((int)mat * 7919 + 17);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float blue = 0f, light = Light(mat, x, y, ref blue) * (1f + ((float)random.NextDouble() - 0.5f) * Grain(mat));
                    // Here and there a flake catches the light.
                    if (mat == Mat.Snow && random.Next(260) == 0)
                        light *= 1.035f;
                    int i = (y * Size + x) * 4;
                    p.Pixels[i] = Byte(c[0] * light * (1f - blue)); p.Pixels[i + 1] = Byte(c[1] * light * (1f - blue * 0.45f)); p.Pixels[i + 2] = Byte(c[2] * light); p.Pixels[i + 3] = 255;
                }
            return p;
        }

        private static byte Byte(float v) => (byte)Math.Max(0f, Math.Min(255f, v));

        private static float Grain(Mat mat)
        {
            switch (mat)
            {
                case Mat.Snow: return 0.02f;
                case Mat.SnowPath: return 0.07f;
                case Mat.Pine: case Mat.Hay: case Mat.Crop: return 0.22f;
                case Mat.Dirt: case Mat.Stone: case Mat.Bricks: return 0.09f;
                case Mat.Red: case Mat.Green: case Mat.Blue: case Mat.White: case Mat.Gold: case Mat.Ice: return 0.015f;
                default: return 0.06f;
            }
        }

        /// <summary>Smooth noise from 0 to 1 with so many cells to a side.</summary>
        private static float Noise(int x, int y, int across, int down, int salt)
        {
            float u = x * across / (float)Size, v = y * down / (float)Size;
            int i = (int)u, k = (int)v;
            float fu = u - i, fv = v - k;
            fu = fu * fu * (3 - 2 * fu); fv = fv * fv * (3 - 2 * fv);
            float a = Hash(i, k, salt), b = Hash((i + 1) % across, k, salt), c = Hash(i, (k + 1) % down, salt), d = Hash((i + 1) % across, (k + 1) % down, salt);
            return a + (b - a) * fu + (c - a) * fv + (a - b - c + d) * fu * fv;
        }

        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)salt * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Boards or stones: darker joints, each with its own shade and a light upper edge.</summary>
        private static float Courses(int x, int y, int wide, int high, float joint, float differ, int salt)
        {
            int row = y / high, shift = row % 2 * wide / 2, xx = (x + shift) % Size, column = xx / wide, inX = xx % wide, inY = y % high;
            float shade = 1f + (Hash(column, row, salt) - 0.5f) * differ;
            if (inY == 0 || inX == 0)
                return joint * shade;
            if (inY == high - 1 || inX == wide - 1)
                return shade * 1.1f;
            return inY == 1 || inX == 1 ? shade * 0.9f : shade;
        }

        private static float Light(Mat mat, int x, int y, ref float blue)
        {
            switch (mat)
            {
                case Mat.Snow:
                {
                    float soft = Noise(x, y, 4, 4, 1) * 0.55f + Noise(x, y, 9, 9, 2) * 0.3f + Noise(x, y, 24, 24, 3) * 0.15f;
                    blue = (1f - soft) * 0.055f;
                    return 0.95f + soft * 0.09f;
                }
                case Mat.SnowPath:
                {
                    float soft = Noise(x, y, 6, 6, 4) * 0.5f + Noise(x, y, 20, 20, 5) * 0.5f;
                    return 0.86f + soft * 0.24f;
                }
                case Mat.SnowBrick:
                {
                    float light = Courses(x, y, 64, 32, 0.8f, 0.07f, 6);
                    blue = light < 0.85f ? 0.12f : 0f;
                    return light * (0.97f + 0.06f * Noise(x, y, 12, 12, 7));
                }
                case Mat.Ice:
                {
                    float soft = Noise(x, y, 3, 3, 8) * 0.6f + Noise(x, y, 10, 10, 9) * 0.4f;
                    // Cracks run where a wavy field crosses its middle.
                    float a = Math.Abs(Noise(x, y, 4, 4, 10) + 0.25f * Noise(x, y, 14, 14, 11) - 0.62f), b = Math.Abs(Noise(x, y, 5, 5, 12) + 0.25f * Noise(x, y, 16, 16, 13) - 0.6f);
                    float crack = Math.Max(0f, 1f - Math.Min(a, b) / 0.014f);
                    return 0.86f + soft * 0.26f + crack * 0.24f;
                }
                case Mat.Planks: return Courses(x, y, 128, 16, 0.55f, 0.24f, 14) * (0.9f + 0.2f * Noise(x, y, 6, 64, 15));
                case Mat.Roof: return Courses(x, y, 16, 16, 0.6f, 0.26f, 16);
                case Mat.Bricks: return Courses(x, y, 32, 16, 0.62f, 0.28f, 17) * (0.92f + 0.16f * Noise(x, y, 16, 16, 18));
                case Mat.Log: return 0.72f + 0.5f * Noise(x, y, 32, 4, 19);
                case Mat.Deer: return 0.9f + 0.2f * Noise(x, y, 16, 8, 20);
                case Mat.Stone: return 0.8f + 0.25f * Noise(x, y, 5, 5, 21) + 0.15f * Noise(x, y, 18, 18, 22);
                case Mat.Dirt: return 0.8f + 0.4f * Noise(x, y, 14, 14, 23);
                case Mat.Pine: return 0.68f + 0.4f * Noise(x, y, 28, 7, 24) + 0.24f * Noise(x, y, 6, 6, 25);
                case Mat.Hay: case Mat.Crop: return 0.74f + 0.5f * Noise(x, y, 42, 5, 26);
                case Mat.Cloth: return x / 16 % 2 == 0 ? 1.06f : 0.86f;
                case Mat.Gold: return 0.94f + 0.12f * Noise(x, y, 6, 6, 27);
                default: return 1f;
            }
        }
    }
}
