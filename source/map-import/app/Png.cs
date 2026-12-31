using System;
using System.IO;
using System.IO.Compression;

namespace HungerGames.MapImport
{
    /// <summary>Reads PNG pictures with 8 bits to a channel, row by row: the game has some of 4096 x 4096.</summary>
    public static class Png
    {
        /// <summary>Red, green, blue (weighted by opacity) and opacity, each 0 to 255; null for other kinds of PNG.</summary>
        public static double[] Average(string path)
        {
            double r = 0, g = 0, b = 0, opacity = 0, pixels = 0;
            bool read = Rows(path, (w, h) => pixels = (double)w * h, (y, row) =>
            {
                long sr = 0, sg = 0, sb = 0, sa = 0;
                for (int i = 0; i < row.Length; i += 4)
                {
                    int a = row[i + 3];
                    sr += row[i] * a; sg += row[i + 1] * a; sb += row[i + 2] * a; sa += a;
                }
                r += sr; g += sg; b += sb; opacity += sa;
            });
            return !read ? null : opacity == 0 ? new double[4] : new[] { r / opacity, g / opacity, b / opacity, opacity / pixels };
        }

        /// <summary>Gives every row as red, green, blue and opacity; false for a kind of PNG that isn't read here.</summary>
        public static bool Rows(string path, Action<int, int> size, Action<int, byte[]> take)
        {
            byte[] file = File.ReadAllBytes(path);
            int width = 0, height = 0, channels = 0;
            byte[] palette = null;
            var packed = new MemoryStream();
            for (int at = 8; at + 12 <= file.Length;)
            {
                int length = file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3], body = at + 8;
                string kind = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
                if (kind == "IHDR")
                {
                    width = file[body] << 24 | file[body + 1] << 16 | file[body + 2] << 8 | file[body + 3];
                    height = file[body + 4] << 24 | file[body + 5] << 16 | file[body + 6] << 8 | file[body + 7];
                    int type = file[body + 9];
                    channels = type == 0 || type == 3 ? 1 : type == 2 ? 3 : type == 4 ? 2 : 4;
                    if (file[body + 8] != 8 || file[body + 12] != 0)
                        return false;
                }
                else if (kind == "PLTE")
                {
                    palette = new byte[length];
                    Buffer.BlockCopy(file, body, palette, 0, length);
                }
                else if (kind == "IDAT")
                    packed.Write(file, body, length);
                at = body + length + 4;
            }
            packed.Position = 2; // Past zlib's header.
            int bytes = width * channels;
            byte[] row = new byte[bytes], before = new byte[bytes];
            var colours = new byte[width * 4];
            size(width, height);
            using (var plain = new BufferedStream(new DeflateStream(packed, CompressionMode.Decompress), 1 << 16))
                for (int y = 0; y < height; y++)
                {
                    int filter = plain.ReadByte();
                    for (int n = 0; n < bytes;)
                    {
                        int got = plain.Read(row, n, bytes - n);
                        if (got <= 0)
                            throw new InvalidDataException(path + " is cut short");
                        n += got;
                    }
                    Unfilter(filter, row, before, channels);
                    for (int i = 0, o = 0; i < bytes; i += channels, o += 4)
                    {
                        int p = palette != null ? row[i] * 3 : 0;
                        colours[o] = palette != null ? palette[p] : row[i];
                        colours[o + 1] = palette != null ? palette[p + 1] : row[channels > 2 ? i + 1 : i];
                        colours[o + 2] = palette != null ? palette[p + 2] : row[channels > 2 ? i + 2 : i];
                        colours[o + 3] = channels == 4 ? row[i + 3] : channels == 2 ? row[i + 1] : (byte)255;
                    }
                    take(y, colours);
                    byte[] swap = before; before = row; row = swap;
                }
            return true;
        }

        private static void Unfilter(int filter, byte[] row, byte[] up, int step)
        {
            for (int i = 0; filter != 0 && i < row.Length; i++)
            {
                int a = i >= step ? row[i - step] : 0, b = up[i], c = i >= step ? up[i - step] : 0;
                int add = a;
                if (filter == 2)
                    add = b;
                else if (filter == 3)
                    add = (a + b) / 2;
                else if (filter == 4)
                {
                    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                    add = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                }
                row[i] = (byte)(row[i] + add);
            }
        }
    }
}
