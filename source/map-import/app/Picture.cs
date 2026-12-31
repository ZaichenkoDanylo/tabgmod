using System;
using System.IO;

namespace HungerGames.MapImport
{
    /// <summary>
    /// A texture made smaller and packed the way graphics cards read it (DXT1, or DXT5 with holes), with all its
    /// smaller copies. Whole numbers only, so that every player's computer makes the same bytes.
    /// </summary>
    public sealed class Picture
    {
        public string File;
        public bool Holes;
        public int Width, Height;
        public byte[] Data;

        public static Picture Of(string file, bool holes, int most)
        {
            int width = 0, height = 0, fromWidth = 0, fromHeight = 0, wider = 1, taller = 1;
            long[] sum = null;
            Png.Rows(file, (w, h) =>
            {
                fromWidth = w; fromHeight = h;
                wider = Math.Max(1, (3 + w) / w); taller = Math.Max(1, (3 + h) / h);
                width = Side(w, most); height = Side(h, most);
                sum = new long[width * height * 5];
            }, (y, row) =>
            {
                // Pictures of fewer than 4 pixels a side, mostly plain colours, are stretched.
                for (int line = y * taller; line < (y + 1) * taller; line++)
                    for (int x = 0; x < fromWidth * wider; x++)
                    {
                        int to = ((int)((long)line * height / (fromHeight * taller)) * width + (int)((long)x * width / (fromWidth * wider))) * 5, i = x / wider * 4;
                        // Clear pixels have no colour worth mixing in. Without holes the fourth channel is something else.
                        int weight = holes ? row[i + 3] + 1 : 1;
                        sum[to] += row[i] * weight; sum[to + 1] += row[i + 1] * weight; sum[to + 2] += row[i + 2] * weight;
                        sum[to + 3] += weight; sum[to + 4]++;
                    }
            });
            var pixels = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                long weight = sum[i * 5 + 3], count = sum[i * 5 + 4];
                for (int c = 0; c < 3; c++)
                    pixels[i * 4 + c] = (byte)((sum[i * 5 + c] + weight / 2) / weight);
                pixels[i * 4 + 3] = holes ? (byte)((weight - count + count / 2) / count) : (byte)255;
            }
            var data = new MemoryStream();
            int wide = width, tall = height;
            while (true)
            {
                Pack(pixels, wide, tall, holes, data);
                if (wide == 1 && tall == 1)
                    break;
                pixels = Half(pixels, ref wide, ref tall);
            }
            return new Picture { File = file, Holes = holes, Width = width, Height = height, Data = data.ToArray() };
        }

        /// <summary>The largest power of two that is no more than either, but at least 4.</summary>
        private static int Side(int from, int most)
        {
            // A graphics card takes no packed texture smaller than one block of 4 x 4.
            int side = 4;
            while (side * 2 <= Math.Min(from, most))
                side *= 2;
            return side;
        }

        private static byte[] Half(byte[] from, ref int width, ref int height)
        {
            int w = Math.Max(1, width / 2), h = Math.Max(1, height / 2), across = width > 1 ? 4 : 0, down = height > 1 ? width * 4 : 0;
            var to = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        int i = (y * (height > 1 ? 2 : 1) * width + x * (width > 1 ? 2 : 1)) * 4 + c;
                        to[(y * w + x) * 4 + c] = (byte)((from[i] + from[i + across] + from[i + down] + from[i + across + down] + 2) / 4);
                    }
            width = w; height = h;
            return to;
        }

        private static void Pack(byte[] pixels, int width, int height, bool holes, Stream to)
        {
            var block = new byte[64];
            for (int y = 0; y < height; y += 4)
                for (int x = 0; x < width; x += 4)
                {
                    for (int i = 0; i < 16; i++)
                        Buffer.BlockCopy(pixels, (Math.Min(height - 1, y + i / 4) * width + Math.Min(width - 1, x + i % 4)) * 4, block, i * 4, 4);
                    if (holes)
                        PackOpacity(block, to);
                    PackColour(block, to);
                }
        }

        private static void PackOpacity(byte[] block, Stream to)
        {
            int high = 0, low = 255;
            for (int i = 3; i < 64; i += 4)
            {
                high = Math.Max(high, block[i]); low = Math.Min(low, block[i]);
            }
            ulong bits = 0;
            for (int i = 0; i < 16 && high > low; i++)
            {
                // Sevenths from the high end: 0 is code 0, 7 is code 1, those between are 2 to 7.
                int seventh = ((high - block[i * 4 + 3]) * 14 + high - low) / (2 * (high - low));
                bits |= (ulong)(seventh == 0 ? 0 : seventh == 7 ? 1 : seventh + 1) << (3 * i);
            }
            to.WriteByte((byte)high); to.WriteByte((byte)low);
            for (int i = 0; i < 6; i++)
                to.WriteByte((byte)(bits >> (8 * i)));
        }

        private static void PackColour(byte[] block, Stream to)
        {
            // The ends of the line lie at the two pixels furthest apart along the channel that varies most.
            int most = 0, spread = -1;
            for (int c = 0; c < 3; c++)
            {
                int high = 0, low = 255;
                for (int i = c; i < 64; i += 4)
                {
                    high = Math.Max(high, block[i]); low = Math.Min(low, block[i]);
                }
                if (high - low > spread)
                {
                    spread = high - low; most = c;
                }
            }
            int first = 0, last = 0;
            for (int i = 0; i < 16; i++)
            {
                if (Order(block, i, most) > Order(block, first, most)) first = i;
                if (Order(block, i, most) < Order(block, last, most)) last = i;
            }
            int a = Short(block, first * 4), b = Short(block, last * 4);
            if (a < b)
            {
                int swap = a; a = b; b = swap;
            }
            uint bits = 0;
            if (a != b)
            {
                int[] one = Long(a), two = Long(b);
                for (int i = 0; i < 16; i++)
                {
                    int best = 0, nearest = int.MaxValue;
                    for (int k = 0; k < 4; k++)
                    {
                        // Codes 0 and 1 are the ends, 2 and 3 a third and two thirds of the way.
                        int part = k == 0 ? 0 : k == 1 ? 3 : k - 1, distance = 0;
                        for (int c = 0; c < 3; c++)
                        {
                            int d = (one[c] * (3 - part) + two[c] * part) / 3 - block[i * 4 + c];
                            distance += d * d;
                        }
                        if (distance < nearest)
                        {
                            nearest = distance; best = k;
                        }
                    }
                    bits |= (uint)best << (2 * i);
                }
            }
            foreach (int end in new[] { a, b })
            {
                to.WriteByte((byte)end); to.WriteByte((byte)(end >> 8));
            }
            for (int i = 0; i < 4; i++)
                to.WriteByte((byte)(bits >> (8 * i)));
        }

        private static int Order(byte[] block, int i, int channel) =>
            block[i * 4 + channel] * 1024 + block[i * 4] + block[i * 4 + 1] + block[i * 4 + 2];

        private static int Short(byte[] p, int i) => (p[i] * 31 + 127) / 255 << 11 | (p[i + 1] * 63 + 127) / 255 << 5 | (p[i + 2] * 31 + 127) / 255;

        private static int[] Long(int s) => new[] { (s >> 11) * 255 / 31, (s >> 5 & 63) * 255 / 63, (s & 31) * 255 / 31 };
    }
}
