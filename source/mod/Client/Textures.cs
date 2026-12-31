using System;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>16 x 16 pixel textures drawn in code, so the mod ships no pictures from any game.</summary>
    internal static class Textures
    {
        private const int Size = 16;

        internal static Texture2D Make(Mat mat)
        {
            var random = new System.Random((int)mat * 7919 + 17);
            Color32 c = Base(mat);
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float shade = 1f + ((float)random.NextDouble() - 0.5f) * Grain(mat);
                    shade *= Shade(mat, x, y);
                    pixels[y * Size + x] = new Color32(Scale(c.r, shade), Scale(c.g, shade), Scale(c.b, shade), 255);
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Arena " + mat };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>A texture that the map file brings.</summary>
        internal static Texture2D Make(MapPicture picture)
        {
            TextureFormat format = picture.Holes ? TextureFormat.DXT5 : TextureFormat.DXT1;
            if (picture.Width < 4 || picture.Height < 4)
            {
                // Packed textures come in blocks of 4 x 4, so there can be none smaller. Its first level fills whole blocks already.
                int width = Math.Max(4, picture.Width), height = Math.Max(4, picture.Height);
                var data = new byte[width / 4 * (height / 4) * (picture.Holes ? 16 : 8)];
                Buffer.BlockCopy(picture.Data, 0, data, 0, data.Length);
                var small = new Texture2D(width, height, format, false) { wrapMode = TextureWrapMode.Repeat, name = "Map" };
                small.LoadRawTextureData(data);
                small.Apply(false, true);
                return small;
            }
            var texture = new Texture2D(picture.Width, picture.Height, format, true)
                { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat, name = "Map" };
            texture.LoadRawTextureData(picture.Data);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>A texture from the player's resource pack.</summary>
        internal static Texture2D Make(Picture picture)
        {
            var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Block" };
            texture.LoadRawTextureData(WithSmaller(picture));
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Grass, flowers and vines for players without a pack: a few blades in the plant's colour.</summary>
        internal static Picture Plant(Look look)
        {
            var random = new System.Random(look.R * 65536 + look.G * 256 + look.B);
            var p = new Picture { Width = Size, Height = Size, Pixels = new byte[Size * Size * 4] };
            for (int x = 1; x < Size - 1; x += 2)
            {
                int height = random.Next(6, 15), lean = random.Next(-1, 2);
                float shade = 0.75f + 0.35f * (float)random.NextDouble();
                for (int y = 0; y < height; y++)
                {
                    int i = (y * Size + Mathf.Clamp(x + (y > height / 2 ? lean : 0), 0, Size - 1)) * 4;
                    p.Pixels[i] = Scale(look.R, shade); p.Pixels[i + 1] = Scale(look.G, shade); p.Pixels[i + 2] = Scale(look.B, shade); p.Pixels[i + 3] = 255;
                }
            }
            return p;
        }

        /// <summary>
        /// The picture and its smaller copies. Made here, because holes must not grow in the distance: grass would vanish.
        /// </summary>
        private static byte[] WithSmaller(Picture p)
        {
            var all = new System.IO.MemoryStream();
            byte[] from = p.Pixels;
            int w = p.Width, h = p.Height;
            all.Write(from, 0, from.Length);
            while (w > 1 || h > 1)
            {
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2), dx = w > 1 ? 1 : 0, dy = h > 1 ? 1 : 0;
                var to = new byte[nw * nh * 4];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int r = 0, g = 0, b = 0, a = 0, most = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            int i = (Math.Min(h - 1, y * 2 + (k >> 1) * dy) * w + Math.Min(w - 1, x * 2 + (k & 1) * dx)) * 4, v = from[i + 3];
                            r += from[i] * v; g += from[i + 1] * v; b += from[i + 2] * v; a += v; most = Math.Max(most, v);
                        }
                        int o = (y * nw + x) * 4;
                        if (a > 0) { to[o] = (byte)(r / a); to[o + 1] = (byte)(g / a); to[o + 2] = (byte)(b / a); }
                        to[o + 3] = (byte)((a / 4 + most) / 2);
                    }
                all.Write(to, 0, to.Length);
                from = to; w = nw; h = nh;
            }
            return all.ToArray();
        }

        /// <summary>The same for a block of the map from Minecraft: its average colour with a drawn pattern.</summary>
        internal static Texture2D Make(Look look)
        {
            var random = new System.Random(look.R * 65536 + look.G * 256 + look.B + (int)look.Pattern * 7919);
            float grain = look.Pattern == Pattern.Leaf ? 0.5f : look.Pattern == Pattern.Plain || look.Pattern == Pattern.Cobble ? 0.24f
                : look.Pattern == Pattern.Smooth || look.Pattern == Pattern.Metal ? 0.06f : 0.12f;
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float shade = (1f + ((float)random.NextDouble() - 0.5f) * grain) * Shade(look.Pattern, x, y);
                    pixels[y * Size + x] = new Color32(Scale(look.R, shade), Scale(look.G, shade), Scale(look.B, shade), 255);
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Block" };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static float Shade(Pattern pattern, int x, int y)
        {
            switch (pattern)
            {
                case Pattern.Planks: return y % 4 == 0 || (x + y / 4 * 5) % 16 == 0 ? 0.76f : 1.03f;
                case Pattern.Bricks: return y % 8 == 0 || (x + y / 8 * 4) % 8 == 0 ? 0.76f : 1.03f;
                case Pattern.Log: return x % 4 == 0 ? 0.8f : 1.03f;
                case Pattern.Cobble: return (x + y / 5 * 3) % 6 == 0 || y % 5 == 0 ? 0.8f : 1.04f;
                case Pattern.Hay: return x % 3 == 0 ? 0.82f : 1.04f;
                case Pattern.Shelf: return y % 8 < 1 ? 1.1f : x % 3 == 0 ? 0.55f : 0.9f;
                case Pattern.Metal: return x == 0 || y == 0 ? 0.88f : 1f;
                default: return 1f;
            }
        }

        private static byte Scale(byte v, float f) => (byte)Mathf.Clamp(v * f, 0f, 255f);

        private static float Grain(Mat mat)
        {
            switch (mat)
            {
                case Mat.Planks: case Mat.Roof: case Mat.Gold: case Mat.Cloth: return 0.12f;
                case Mat.Leaves: case Mat.Pine: return 0.5f;
                default: return 0.28f;
            }
        }

        private static float Shade(Mat mat, int x, int y)
        {
            switch (mat)
            {
                case Mat.Planks: return y % 4 == 0 || (x + y / 4 * 5) % 16 == 0 ? 0.72f : 1f;
                case Mat.Log: return x % 4 == 0 ? 0.75f : 1f;
                case Mat.Bricks: return y % 8 == 0 || (x + (y / 8) * 4) % 8 == 0 ? 0.68f : 1f;
                case Mat.Roof: return y % 4 == 0 || (x + (y / 4 % 2) * 4) % 8 == 0 ? 0.75f : 1f;
                case Mat.Hay: case Mat.Crop: return x % 3 == 0 ? 0.8f : 1f;
                case Mat.Gold: return x == 0 || y == 0 ? 0.8f : x == 15 || y == 15 ? 1.15f : 1f;
                default: return 1f;
            }
        }

        /// <summary>For the map on the M key.</summary>
        internal static byte[] Colour(Mat mat)
        {
            Color32 c = mat == Mat.Water ? new Color32(41, 102, 200, 255) : Base(mat);
            return new[] { c.r, c.g, c.b };
        }

        private static Color32 Base(Mat mat)
        {
            switch (mat)
            {
                case Mat.Grass: return new Color32(104, 160, 62, 255);
                case Mat.DarkGrass: return new Color32(74, 130, 54, 255);
                case Mat.Dirt: return new Color32(134, 96, 67, 255);
                case Mat.Sand: return new Color32(219, 207, 160, 255);
                case Mat.Stone: return new Color32(130, 130, 130, 255);
                case Mat.Bricks: return new Color32(125, 122, 118, 255);
                case Mat.Log: return new Color32(98, 74, 44, 255);
                case Mat.Planks: return new Color32(170, 134, 82, 255);
                case Mat.Leaves: return new Color32(62, 132, 40, 255);
                case Mat.Pine: return new Color32(42, 88, 50, 255);
                case Mat.Gold: return new Color32(246, 200, 56, 255);
                case Mat.Hay: return new Color32(206, 170, 42, 255);
                case Mat.Cloth: return new Color32(196, 84, 60, 255);
                case Mat.Roof: return new Color32(142, 62, 46, 255);
                case Mat.Crop: return new Color32(200, 176, 62, 255);
                default: return new Color32(255, 255, 255, 255);
            }
        }
    }
}
