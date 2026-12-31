using System;

namespace HungerGames
{
    /// <summary>
    /// The map seen from straight above, for the M key. Painted from the same quads that the map is built of, so it needs
    /// no camera and can be tested without the game. The first row is the south edge, as textures count.
    /// </summary>
    public sealed class Overview
    {
        public const int Size = 1024;
        /// <summary>Metres from the centre to each edge of the picture.</summary>
        public readonly float Half;
        /// <summary>Red, green, blue, opacity.</summary>
        public readonly byte[] Pixels = new byte[Size * Size * 4];
        private readonly float[] _height = new float[Size * Size];
        private readonly float _radius;

        public Overview(float radius)
        {
            _radius = radius;
            Half = radius + 2f;
            for (int i = 0; i < _height.Length; i++)
                _height[i] = float.MinValue;
        }

        /// <param name="blocks">For each look its picture from the player's texture pack, or null.</param>
        public static Overview Of(MapMesh map, Picture[] blocks)
        {
            var o = new Overview(map.Spots.Radius);
            var colours = new byte[map.Looks.Length][];
            for (int i = 0; i < colours.Length; i++)
                colours[i] = Colour(map, map.Looks[i], blocks?[i]);
            foreach (QuadGroup g in map.Seen)
            {
                // The border is of glass, and so are roofs that one should see through.
                if (g.Far || map.Looks[g.Key].Pattern == Pattern.Glass)
                    continue;
                byte[] c = colours[g.Key];
                for (int q = 0; q < g.Count; q++)
                {
                    V3 a = g.Corner(q * 4), b = g.Corner(q * 4 + 2);
                    o.Triangle(a, g.Corner(q * 4 + 1), b, c[0], c[1], c[2]);
                    o.Triangle(a, b, g.Corner(q * 4 + 3), c[0], c[1], c[2]);
                }
            }
            o.Finish();
            return o;
        }

        /// <param name="colour">Red, green and blue of each material.</param>
        public static Overview Of(Arena arena, Func<Mat, byte[]> colour)
        {
            var o = new Overview(Arena.Radius);
            foreach (Part p in arena.World.Parts)
            {
                if (p.Mat == Mat.Barrier || p.Mat == Mat.Glass)
                    continue;
                byte[] c = colour(p.Mat);
                for (int i = 0; i + 2 < p.Triangles.Count; i += 3)
                    o.Triangle(p.Vertices[p.Triangles[i]], p.Vertices[p.Triangles[i + 1]], p.Vertices[p.Triangles[i + 2]], c[0], c[1], c[2]);
            }
            o.Finish();
            return o;
        }

        private static byte[] Colour(MapMesh map, Look look, Picture block)
        {
            if (block != null)
            {
                long r = 0, g = 0, b = 0, n = 0;
                for (int i = 0; i + 3 < block.Pixels.Length; i += 4)
                {
                    int a = block.Pixels[i + 3];
                    r += block.Pixels[i] * a; g += block.Pixels[i + 1] * a; b += block.Pixels[i + 2] * a; n += a;
                }
                if (n > 0)
                    return new[] { (byte)(r / n), (byte)(g / n), (byte)(b / n) };
            }
            if (look.Picture == 0)
                return new[] { look.R, look.G, look.B };
            // The smallest copy of a packed texture is one block, whose two colours are near its average.
            byte[] data = map.Pictures[look.Picture - 1].Data;
            if (data.Length < 8)
                return new[] { look.R, look.G, look.B };
            int first = data[data.Length - 8] | data[data.Length - 7] << 8, second = data[data.Length - 6] | data[data.Length - 5] << 8;
            int Part(int shift, int most) => ((first >> shift & most) + (second >> shift & most)) * 255 / (2 * most);
            return new[] { (byte)(Part(11, 31) * look.R / 255), (byte)(Part(5, 63) * look.G / 255), (byte)(Part(0, 31) * look.B / 255) };
        }

        /// <summary>Only what faces up is seen, and of that the highest.</summary>
        public void Triangle(V3 a, V3 b, V3 c, byte red, byte green, byte blue)
        {
            // Twice the area on the ground; negative when it faces up.
            float d = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
            if (d > -1e-6f)
                return;
            float scale = Size / (2f * Half);
            int x0 = Pixel(Math.Min(a.X, Math.Min(b.X, c.X)), scale), x1 = Pixel(Math.Max(a.X, Math.Max(b.X, c.X)), scale);
            int z0 = Pixel(Math.Min(a.Z, Math.Min(b.Z, c.Z)), scale), z1 = Pixel(Math.Max(a.Z, Math.Max(b.Z, c.Z)), scale);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = (x + 0.5f) / scale - Half, pz = (z + 0.5f) / scale - Half;
                    float v = ((px - a.X) * (c.Z - a.Z) - (c.X - a.X) * (pz - a.Z)) / d;
                    float w = ((b.X - a.X) * (pz - a.Z) - (px - a.X) * (b.Z - a.Z)) / d;
                    if (v < -1e-4f || w < -1e-4f || v + w > 1.0001f || px * px + pz * pz > _radius * _radius)
                        continue;
                    float y = a.Y + v * (b.Y - a.Y) + w * (c.Y - a.Y);
                    int i = z * Size + x;
                    if (y <= _height[i])
                        continue;
                    _height[i] = y;
                    Pixels[i * 4] = red; Pixels[i * 4 + 1] = green; Pixels[i * 4 + 2] = blue; Pixels[i * 4 + 3] = 255;
                }
        }

        private int Pixel(float metres, float scale) => Math.Max(0, Math.Min(Size - 1, (int)((metres + Half) * scale)));

        /// <summary>Slopes and walls get light from the north-west, or the picture would be flat.</summary>
        public void Finish()
        {
            for (int z = 0; z < Size; z++)
                for (int x = 0; x < Size; x++)
                {
                    int i = z * Size + x, from = (z + 1) * Size + x - 1;
                    if (Pixels[i * 4 + 3] == 0 || x == 0 || z == Size - 1 || Pixels[from * 4 + 3] == 0)
                        continue;
                    float light = 1f + Math.Max(-0.35f, Math.Min(0.25f, (_height[i] - _height[from]) * 0.14f));
                    for (int k = i * 4; k < i * 4 + 3; k++)
                        Pixels[k] = (byte)Math.Min(255f, Pixels[k] * light);
                }
        }
    }
}
