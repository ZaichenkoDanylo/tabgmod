using System;
using System.Collections.Generic;

namespace HungerGames.Weapons
{
    /// <summary>Reads an animated GIF, which the engine itself can't.</summary>
    public sealed class Gif
    {
        // Enough for any funny picture, and little enough for the memory.
        private const int MostPixels = 1200 * 1200, MostFrames = 400;
        private const long MostBytes = 160L * 1024 * 1024;

        public int Width, Height;
        /// <summary>RGBA, bottom row first, as Unity wants it.</summary>
        public readonly List<byte[]> Frames = new List<byte[]>();
        /// <summary>When each frame ends, in seconds from the beginning.</summary>
        public readonly List<float> Ends = new List<float>();
        public float Seconds => Ends.Count == 0 ? 0f : Ends[Ends.Count - 1];

        public int FrameAt(float time)
        {
            for (int i = 0; i < Ends.Count; i++)
                if (time < Ends[i])
                    return i;
            return Ends.Count - 1;
        }

        /// <returns>Null if it isn't a GIF. A file that breaks off gives the frames before that.</returns>
        public static Gif Read(byte[] data)
        {
            if (data == null || data.Length < 14 || data[0] != 'G' || data[1] != 'I' || data[2] != 'F')
                return null;
            var gif = new Gif { Width = data[6] | data[7] << 8, Height = data[8] | data[9] << 8 };
            if (gif.Width == 0 || gif.Height == 0 || (long)gif.Width * gif.Height > MostPixels)
                return null;
            try
            {
                gif.ReadBlocks(data);
            }
            catch (IndexOutOfRangeException) { }
            catch (ArgumentException) { }
            return gif.Frames.Count > 0 ? gif : null;
        }

        private void ReadBlocks(byte[] d)
        {
            int at = 13, common = -1, commonSize = 0;
            if ((d[10] & 0x80) != 0)
            {
                common = at;
                commonSize = 2 << (d[10] & 7);
                at += commonSize * 3;
            }
            var canvas = new byte[Width * Height * 4];
            int clear = -1, disposal = 0, pause = 10;
            while (Frames.Count < MostFrames && (Frames.Count + 1L) * canvas.Length <= MostBytes)
            {
                byte block = d[at++];
                if (block == 0x21)
                {
                    if (d[at++] == 0xF9)
                    {
                        disposal = d[at + 1] >> 2 & 7;
                        pause = d[at + 2] | d[at + 3] << 8;
                        clear = (d[at + 1] & 1) != 0 ? d[at + 4] : -1;
                    }
                    while (d[at] != 0)
                        at += d[at] + 1;
                    at++;
                    continue;
                }
                if (block != 0x2C)
                    return;
                int left = d[at] | d[at + 1] << 8, top = d[at + 2] | d[at + 3] << 8, w = d[at + 4] | d[at + 5] << 8, h = d[at + 6] | d[at + 7] << 8;
                byte flags = d[at + 8];
                at += 9;
                int colours = common, count = commonSize;
                if ((flags & 0x80) != 0)
                {
                    colours = at;
                    count = 2 << (flags & 7);
                    at += count * 3;
                }
                if ((long)w * h > MostPixels || colours < 0)
                    return;
                byte[] pixels = Unpack(d, ref at, w * h);
                byte[] before = disposal == 3 ? (byte[])canvas.Clone() : null;
                for (int row = 0; row < h; row++)
                {
                    int y = top + ((flags & 0x40) != 0 ? Woven(row, h) : row);
                    if (y >= Height)
                        continue;
                    for (int x = 0; x < w && left + x < Width; x++)
                    {
                        int colour = pixels[row * w + x];
                        if (colour == clear || colour >= count)
                            continue;
                        int to = ((Height - 1 - y) * Width + left + x) * 4, from = colours + colour * 3;
                        canvas[to] = d[from];
                        canvas[to + 1] = d[from + 1];
                        canvas[to + 2] = d[from + 2];
                        canvas[to + 3] = 255;
                    }
                }
                Frames.Add((byte[])canvas.Clone());
                // Browsers show very short pauses as a tenth of a second too.
                Ends.Add(Seconds + (pause < 2 ? 10 : pause) / 100f);
                if (disposal == 2)
                    for (int y = top; y < top + h && y < Height; y++)
                        Array.Clear(canvas, ((Height - 1 - y) * Width + Math.Min(left, Width)) * 4, Math.Max(0, Math.Min(w, Width - left)) * 4);
                else if (before != null)
                    canvas = before;
                clear = -1;
                disposal = 0;
                pause = 10;
            }
        }

        /// <summary>Interlaced: every eighth row first, and so on.</summary>
        private static int Woven(int row, int h)
        {
            int[] starts = { 0, 4, 2, 1 }, steps = { 8, 8, 4, 2 };
            for (int pass = 0; pass < 4; pass++)
            {
                int rows = (h - starts[pass] + steps[pass] - 1) / steps[pass];
                if (row < rows)
                    return starts[pass] + row * steps[pass];
                row -= rows;
            }
            return h;
        }

        private static byte[] Unpack(byte[] d, ref int at, int length)
        {
            var pixels = new byte[length];
            int least = d[at++];
            if (least < 2 || least > 8)
                throw new ArgumentException("code size");
            int reset = 1 << least, end = reset + 1, next = end + 1, size = least + 1, last = -1, done = 0, bits = 0, held = 0, left = 0;
            var before = new int[4096];
            var tail = new byte[4096];
            var stack = new byte[4097];
            for (int i = 0; i < reset; i++)
                tail[i] = (byte)i;
            byte first = 0;
            bool over = false;
            while (true)
            {
                if (left == 0)
                {
                    left = d[at++];
                    if (left == 0)
                        break;
                }
                held |= d[at++] << bits;
                bits += 8;
                left--;
                while (bits >= size && !over)
                {
                    int code = held & (1 << size) - 1;
                    held >>= size;
                    bits -= size;
                    if (code == reset)
                    {
                        size = least + 1;
                        next = end + 1;
                        last = -1;
                        continue;
                    }
                    if (code == end || code > next || last < 0 && code >= reset)
                    {
                        over = true;
                        break;
                    }
                    int depth = 0, one = code;
                    if (code == next)
                    {
                        stack[depth++] = first;
                        one = last;
                    }
                    while (one >= reset)
                    {
                        stack[depth++] = tail[one];
                        one = before[one];
                    }
                    first = tail[one];
                    stack[depth++] = first;
                    while (depth > 0 && done < length)
                        pixels[done++] = stack[--depth];
                    if (last >= 0 && next < 4096)
                    {
                        before[next] = last;
                        tail[next++] = first;
                        if (next == 1 << size && size < 12)
                            size++;
                    }
                    last = code;
                }
                if (over)
                {
                    bits = held = 0;
                }
            }
            return pixels;
        }
    }
}
