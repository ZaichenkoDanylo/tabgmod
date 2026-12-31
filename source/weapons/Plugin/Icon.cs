using System;
using System.Collections.Generic;

namespace HungerGames.Weapons
{
    /// <summary>Draws a model from its side into a picture with a clear background, for the inventory.</summary>
    public static class Icon
    {
        /// <returns>RGBA, bottom row first, as Unity wants it.</returns>
        public static byte[] Draw(IList<Shape> shapes, IList<P3> offsets, int width, int height)
        {
            const int Fine = 3;
            int w = width * Fine, h = height * Fine;
            float z0 = float.MaxValue, z1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int s = 0; s < shapes.Count; s++)
                foreach (P3 raw in shapes[s].Points)
                {
                    P3 p = raw + offsets[s];
                    z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
                }
            float scale = Math.Min(w * 0.92f / (z1 - z0), h * 0.92f / (y1 - y0));
            float left = w * 0.5f - (z0 + z1) * 0.5f * scale, bottom = h * 0.5f - (y0 + y1) * 0.5f * scale;
            var depth = new float[w * h];
            var fine = new byte[w * h * 4];
            for (int i = 0; i < depth.Length; i++)
                depth[i] = float.MinValue;
            P3 light = new P3(0.75f, 0.6f, 0.25f).Unit;
            for (int s = 0; s < shapes.Count; s++)
                for (int t = 0; t < shapes[s].Paints.Count; t++)
                {
                    P3 a = shapes[s].Points[t * 3] + offsets[s], b = shapes[s].Points[t * 3 + 1] + offsets[s], c = shapes[s].Points[t * 3 + 2] + offsets[s];
                    P3 n = P3.Cross(b - a, c - a).Unit;
                    if (n.X <= 0)
                        continue;
                    float shade = 0.5f + 0.62f * Math.Max(0f, P3.Dot(n, light));
                    float ax = a.Z * scale + left, ay = a.Y * scale + bottom, bx = b.Z * scale + left, by = b.Y * scale + bottom, cx = c.Z * scale + left, cy = c.Y * scale + bottom;
                    float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
                    if (Math.Abs(area) < 1e-6f)
                        continue;
                    int fromX = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, cx))), toX = Math.Min(w - 1, (int)Math.Max(ax, Math.Max(bx, cx)) + 1);
                    int fromY = Math.Max(0, (int)Math.Min(ay, Math.Min(by, cy))), toY = Math.Min(h - 1, (int)Math.Max(ay, Math.Max(by, cy)) + 1);
                    for (int y = fromY; y <= toY; y++)
                        for (int x = fromX; x <= toX; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            float v = ((px - ax) * (cy - ay) - (cx - ax) * (py - ay)) / area, u = ((bx - ax) * (py - ay) - (px - ax) * (by - ay)) / area;
                            if (v < 0 || u < 0 || v + u > 1)
                                continue;
                            float near = a.X + (b.X - a.X) * v + (c.X - a.X) * u;
                            int at = y * w + x;
                            if (near <= depth[at])
                                continue;
                            depth[at] = near;
                            for (int k = 0; k < 3; k++)
                                fine[at * 4 + k] = (byte)Math.Min(255f, Shape.Colours[(int)shapes[s].Paints[t], k] * shade);
                            fine[at * 4 + 3] = 255;
                        }
                }
            var picture = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int i = 0; i < Fine * Fine; i++)
                    {
                        int at = ((y * Fine + i / Fine) * w + x * Fine + i % Fine) * 4;
                        if (fine[at + 3] == 0)
                            continue;
                        r += fine[at]; g += fine[at + 1]; b += fine[at + 2]; n++;
                    }
                    if (n == 0)
                        continue;
                    int to = (y * width + x) * 4;
                    picture[to] = (byte)(r / n); picture[to + 1] = (byte)(g / n); picture[to + 2] = (byte)(b / n);
                    picture[to + 3] = (byte)(255 * n / (Fine * Fine));
                }
            return picture;
        }
    }
}
