using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace HungerGames
{
    /// <summary>What a map from Minecraft shows on one side of a block: names of textures, not pictures.</summary>
    public struct BlockTexture
    {
        /// <summary>"name|older name|..."; the first one that the pack has is used. "chest:front" and so on are cut out of the chest's texture.</summary>
        public string Name;
        /// <summary>Drawn over it, and then only this part gets the colour; or empty.</summary>
        public string Over;
        public byte R, G, B;
        /// <summary>1 or 2: the colour comes from the pack's own colours for grass or leaves, if it has any.</summary>
        public byte Colours;
        public byte Flags;

        public bool Holes => (Flags & 1) != 0;
        /// <summary>Quarter turns to the left.</summary>
        public int Turns => Flags >> 1 & 3;
        /// <summary>Holes are filled with a dark colour: leaves.</summary>
        public bool Filled => (Flags & 8) != 0;
        /// <summary>Moves the texture up, in 1/16 m: a chest that stands on a slab.</summary>
        public int Up => Flags >> 4;
        public bool Exists => !string.IsNullOrEmpty(Name);
    }

    /// <summary>RGBA, the lowest row first.</summary>
    public sealed class Picture
    {
        public int Width, Height;
        public byte[] Pixels;
    }

    /// <summary>
    /// A Minecraft resource pack: a .zip that players can put next to the plugins. Reads what it needs by itself,
    /// so that it doesn't depend on libraries that the game may come without.
    /// </summary>
    public sealed class TexturePack : IDisposable
    {
        public const string FolderName = "HungerGames.Textures";
        /// <summary>The pack that comes with the mod; any other in the folder goes first.</summary>
        public const string OwnPack = "PixelPerfection.zip";

        /// <summary>The player's setting for no pack at all.</summary>
        public const string NoPack = "none";

        private const string Textures = "assets/minecraft/textures/";
        // A picture has at most this many pixels to a side; more would only fill up the graphics card.
        private const int MostPixels = 256;

        private struct Entry { public long At; public int Packed, Size, Method; }

        private readonly Stream _file;
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private readonly Picture[] _colours = new Picture[3];

        public string Name { get; }

        /// <summary>The player's own pack, or else the one of the mod; null if there is none.</summary>
        /// <param name="wanted">A file name, or empty for any.</param>
        public static TexturePack Find(string folder, string wanted, Action<string> warn)
        {
            if (!Directory.Exists(folder) || string.Equals((wanted ?? "").Trim(), NoPack, StringComparison.OrdinalIgnoreCase))
                return null;
            var files = new List<string>();
            foreach (string file in Directory.GetFiles(folder))
                if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                    files.Add(file);
            wanted = (wanted ?? "").Trim();
            bool Is(string file, string name) => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileNameWithoutExtension(file), name, StringComparison.OrdinalIgnoreCase);
            int Order(string file) => wanted.Length > 0 && Is(file, wanted) ? 0 : Is(file, OwnPack) ? 2 : 1;
            files.Sort((a, b) => Order(a) != Order(b) ? Order(a).CompareTo(Order(b)) : string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
            if (wanted.Length > 0 && !files.Exists(f => Is(f, wanted)))
                warn("There is no texture pack called " + wanted + ".");
            foreach (string file in files)
                try
                {
                    var pack = new TexturePack(file);
                    if (pack.Has("stone"))
                        return pack;
                    pack.Dispose();
                    warn(Path.GetFileName(file) + " is not a texture pack for Minecraft: Java Edition.");
                }
                catch (Exception e)
                {
                    warn("The texture pack " + Path.GetFileName(file) + " can't be read: " + e.Message);
                }
            return null;
        }

        public TexturePack(string path)
        {
            Name = Path.GetFileName(path);
            _file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                ReadDirectory();
            }
            catch
            {
                _file.Dispose();
                throw;
            }
        }

        public void Dispose() => _file.Dispose();

        private bool Has(string block) => _entries.ContainsKey("block/" + block + ".png") || _entries.ContainsKey("blocks/" + block + ".png");

        /// <summary>
        /// Front, side, top and inside of a chest in one picture: lower left, lower right, upper left, upper right.
        /// Without a pack, or if the pack has no chest, it is drawn.
        /// </summary>
        public static Picture ChestSheet(TexturePack pack)
        {
            var parts = new Picture[4];
            // A pack only has the outside.
            string[] names = { "front", "side", "top", null };
            for (int i = 0; i < 4; i++)
                parts[i] = (i == 3 ? null : pack?.Get(new BlockTexture { Name = "chest:" + names[i], R = 255, G = 255, B = 255 })) ?? DrawnChest(i);
            int s = parts[0].Width;
            var sheet = new Picture { Width = s * 2, Height = s * 2, Pixels = new byte[s * s * 16] };
            for (int i = 0; i < 4; i++)
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        int to = ((i / 2 * s + y) * s * 2 + i % 2 * s + x) * 4, px = x * 16 / s, py = y * 16 / s;
                        Array.Copy(parts[i].Pixels, At(parts[i], x, y, s), sheet.Pixels, to, 4);
                        // The lock, half on the lid and half below it.
                        if (i == 0 && px >= 6 && px <= 9 && py >= 6 && py <= 11)
                        {
                            byte grey = (byte)(px == 6 || px == 9 || py == 6 || py == 11 ? 45 : 190);
                            sheet.Pixels[to] = sheet.Pixels[to + 1] = sheet.Pixels[to + 2] = grey;
                        }
                    }
            return sheet;
        }

        private static Picture DrawnChest(int part)
        {
            var p = new Picture { Width = 16, Height = 16, Pixels = new byte[16 * 16 * 4] };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    bool edge = x <= 1 || x >= 14 || part >= 2 && (y <= 1 || y >= 14) || part < 2 && (y == 0 || y == 9 || y == 13);
                    int shade = part == 3 ? 30 : edge ? 45 : (x + y * 3) % 5 == 0 ? 88 : 100, i = (y * 16 + x) * 4;
                    p.Pixels[i] = (byte)(162 * shade / 100); p.Pixels[i + 1] = (byte)(114 * shade / 100); p.Pixels[i + 2] = (byte)(38 * shade / 100); p.Pixels[i + 3] = 255;
                }
            return p;
        }

        /// <summary>Null if the pack has nothing under these names; then the mod draws a texture itself.</summary>
        public Picture Get(BlockTexture t)
        {
            if (!t.Exists)
                return null;
            Picture p = t.Name.StartsWith("chest:") ? Chest(t.Name.Substring(6)) : Block(t.Name);
            if (p == null)
                return null;
            byte r = t.R, g = t.G, b = t.B;
            Colour(t.Colours, ref r, ref g, ref b);
            Picture over = string.IsNullOrEmpty(t.Over) ? null : Block(t.Over);
            bool coloured = r != 255 || g != 255 || b != 255;
            if (over != null)
            {
                Paint(over, r, g, b);
                p = Lay(p, over);
            }
            // The side of a grass block has its green painted on already if there is nothing to lay over it. The water of older packs is blue.
            else if (coloured && string.IsNullOrEmpty(t.Over) && !(t.Name.StartsWith("water") && Saturated(p)))
                Paint(p, r, g, b);
            if (t.Filled)
                Fill(p);
            for (int i = 0; i < t.Turns; i++)
                p = Turn(p);
            return t.Up == 0 ? p : Lift(p, t.Up);
        }

        private Picture Block(string names)
        {
            foreach (string name in names.Split('|'))
            {
                Picture p = Load("block/" + name + ".png") ?? Load("blocks/" + name + ".png");
                if (p == null)
                    continue;
                // The frames of a moving texture stand one under another; pictures here begin with the lowest row.
                if (p.Height > p.Width)
                    p = Cut(p, 0, p.Height - p.Width, p.Width, p.Width);
                while (p.Width > MostPixels)
                    p = Half(p);
                return p;
            }
            return null;
        }

        private Picture Load(string name)
        {
            if (!_entries.TryGetValue(name, out Entry entry))
                return null;
            try
            {
                return Png.Read(Unpack(entry));
            }
            catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException || e is IndexOutOfRangeException || e is ArgumentException || e is IOException)
            {
                return null;
            }
        }

        // ------------------------------------------------------------------ pictures

        private void Colour(int kind, ref byte r, ref byte g, ref byte b)
        {
            if (kind != 1 && kind != 2)
                return;
            Picture map = _colours[kind] ?? (_colours[kind] = Load(kind == 1 ? "colormap/grass.png" : "colormap/foliage.png") ?? new Picture());
            if (map.Pixels == null)
                return;
            // Plains, as Minecraft works it out: temperature 0.8, humidity 0.4.
            int x = 50 * map.Width / 256, y = map.Height - 1 - 173 * map.Height / 256, i = (y * map.Width + x) * 4;
            if (map.Pixels[i + 3] == 0)
                return;
            r = map.Pixels[i]; g = map.Pixels[i + 1]; b = map.Pixels[i + 2];
        }

        private static void Paint(Picture p, byte r, byte g, byte b)
        {
            for (int i = 0; i < p.Pixels.Length; i += 4)
            {
                p.Pixels[i] = (byte)(p.Pixels[i] * r / 255);
                p.Pixels[i + 1] = (byte)(p.Pixels[i + 1] * g / 255);
                p.Pixels[i + 2] = (byte)(p.Pixels[i + 2] * b / 255);
            }
        }

        private static bool Saturated(Picture p)
        {
            long r = 0, b = 0;
            for (int i = 0; i < p.Pixels.Length; i += 4) { r += p.Pixels[i]; b += p.Pixels[i + 2]; }
            return b - r > 30L * (p.Pixels.Length / 4);
        }

        private static Picture Lay(Picture under, Picture over)
        {
            int size = Math.Max(under.Width, over.Width);
            var p = new Picture { Width = size, Height = size, Pixels = new byte[size * size * 4] };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = (y * size + x) * 4, u = At(under, x, y, size), o = At(over, x, y, size), a = over.Pixels[o + 3];
                    for (int k = 0; k < 3; k++)
                        p.Pixels[i + k] = (byte)((over.Pixels[o + k] * a + under.Pixels[u + k] * (255 - a)) / 255);
                    p.Pixels[i + 3] = 255;
                }
            return p;
        }

        private static int At(Picture p, int x, int y, int size) => (y * p.Height / size * p.Width + x * p.Width / size) * 4;

        private static void Fill(Picture p)
        {
            long r = 0, g = 0, b = 0, n = 1;
            for (int i = 0; i < p.Pixels.Length; i += 4)
                if (p.Pixels[i + 3] > 127) { r += p.Pixels[i]; g += p.Pixels[i + 1]; b += p.Pixels[i + 2]; n++; }
            for (int i = 0; i < p.Pixels.Length; i += 4)
            {
                if (p.Pixels[i + 3] <= 127) { p.Pixels[i] = (byte)(r / n * 45 / 100); p.Pixels[i + 1] = (byte)(g / n * 45 / 100); p.Pixels[i + 2] = (byte)(b / n * 45 / 100); }
                p.Pixels[i + 3] = 255;
            }
        }

        private static Picture Turn(Picture p)
        {
            var t = new Picture { Width = p.Height, Height = p.Width, Pixels = new byte[p.Pixels.Length] };
            for (int y = 0; y < p.Height; y++)
                for (int x = 0; x < p.Width; x++)
                    Array.Copy(p.Pixels, (y * p.Width + x) * 4, t.Pixels, (x * t.Width + t.Width - 1 - y) * 4, 4);
            return t;
        }

        private static Picture Lift(Picture p, int sixteenths)
        {
            var t = new Picture { Width = p.Width, Height = p.Height, Pixels = new byte[p.Pixels.Length] };
            int row = p.Width * 4, by = p.Height * sixteenths / 16;
            for (int y = 0; y < p.Height; y++)
                Array.Copy(p.Pixels, y * row, t.Pixels, (y + by) % p.Height * row, row);
            return t;
        }

        private static Picture Cut(Picture p, int x, int y, int width, int height)
        {
            var t = new Picture { Width = width, Height = height, Pixels = new byte[width * height * 4] };
            for (int i = 0; i < height; i++)
                Array.Copy(p.Pixels, ((y + i) * p.Width + x) * 4, t.Pixels, i * width * 4, width * 4);
            return t;
        }

        private static Picture Half(Picture p)
        {
            var t = new Picture { Width = p.Width / 2, Height = p.Height / 2, Pixels = new byte[p.Width / 2 * (p.Height / 2) * 4] };
            for (int y = 0; y < t.Height; y++)
                for (int x = 0; x < t.Width; x++)
                    for (int k = 0; k < 4; k++)
                    {
                        int i = (y * 2 * p.Width + x * 2) * 4 + k, down = p.Width * 4;
                        t.Pixels[(y * t.Width + x) * 4 + k] = (byte)((p.Pixels[i] + p.Pixels[i + 4] + p.Pixels[i + down] + p.Pixels[i + down + 4]) / 4);
                    }
            return t;
        }

        /// <summary>
        /// A chest is unfolded on a picture of its own, 64 x 64. The chest on the map is 14/16 m wide and high and stands
        /// in the middle of its block, so its sides go into the middle of a block's texture.
        /// </summary>
        private Picture Chest(string side)
        {
            Picture sheet = Load("entity/chest/normal.png");
            if (sheet == null || sheet.Width < 64 || sheet.Height != sheet.Width)
                return null;
            int s = sheet.Width / 64;
            var p = new Picture { Width = 16 * s, Height = 16 * s, Pixels = new byte[16 * s * 16 * s * 4] };
            // Since 1.15 the sheet is upside down, and the front is the last part of each row instead of the second.
            // Packs of that kind have the halves of double chests in files of their own.
            bool newer = _entries.ContainsKey("entity/chest/normal_left.png");
            void Copy(int fromX, int fromTop, int width, int height, int toX, int toY, bool turned)
            {
                for (int y = 0; y < height * s; y++)
                    for (int x = 0; x < width * s; x++)
                    {
                        int fromRow = turned ? fromTop * s + y : fromTop * s + height * s - 1 - y;
                        int from = ((sheet.Height - 1 - fromRow) * sheet.Width + fromX * s + (turned ? width * s - 1 - x : x)) * 4;
                        Array.Copy(sheet.Pixels, from, p.Pixels, ((toY * s + y) * p.Width + toX * s + x) * 4, 4);
                    }
            }
            if (side == "top" || side == "bottom")
                Copy(side == "top" == newer ? 28 : 14, side == "top" ? 0 : 19, 14, 14, 1, 1, false);
            else
            {
                int x = side != "front" ? 0 : newer ? 42 : 14;
                Copy(x, 33, 14, 10, 1, 0, newer);
                // The lid overlaps the lower part by one pixel.
                Copy(x, 14, 14, 5, 1, 9, newer);
            }
            // The sides may lie a little beside their place; what is around them is seldom seen.
            for (int i = 0; i < p.Pixels.Length; i += 4)
                if (p.Pixels[i + 3] == 0)
                    p.Pixels[i] = p.Pixels[i + 1] = p.Pixels[i + 2] = 30;
            for (int i = 3; i < p.Pixels.Length; i += 4)
                p.Pixels[i] = 255;
            return p;
        }

        // ------------------------------------------------------------------ the zip file

        private void ReadDirectory()
        {
            // The end record is in the last 64 KB.
            int tail = (int)Math.Min(_file.Length, 65557);
            _file.Position = _file.Length - tail;
            byte[] end = Bytes(tail);
            int at = tail - 22;
            while (at >= 0 && BitConverter.ToUInt32(end, at) != 0x06054b50)
                at--;
            if (at < 0)
                throw new InvalidDataException("not a zip file");
            int size = BitConverter.ToInt32(end, at + 12);
            uint start = BitConverter.ToUInt32(end, at + 16);
            if (size < 0 || start > _file.Length || size > _file.Length)
                throw new InvalidDataException("the zip file is of a kind that isn't supported");
            _file.Position = start;
            byte[] list = Bytes(size);
            for (int i = 0; i + 46 <= size && BitConverter.ToUInt32(list, i) == 0x02014b50;)
            {
                int name = BitConverter.ToUInt16(list, i + 28), extra = BitConverter.ToUInt16(list, i + 30), comment = BitConverter.ToUInt16(list, i + 32);
                string path = System.Text.Encoding.UTF8.GetString(list, i + 46, name).Replace('\\', '/');
                // Some packs are zipped together with the folder they are in.
                int root = path.IndexOf(Textures, StringComparison.OrdinalIgnoreCase);
                if (root == 0 || root > 0 && path[root - 1] == '/' && path.IndexOf('/') == root - 1)
                {
                    string key = path.Substring(root + Textures.Length);
                    if (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !_entries.ContainsKey(key))
                        _entries[key] = new Entry { Method = BitConverter.ToUInt16(list, i + 10), Packed = BitConverter.ToInt32(list, i + 20), Size = BitConverter.ToInt32(list, i + 24), At = BitConverter.ToUInt32(list, i + 42) };
                }
                i += 46 + name + extra + comment;
            }
        }

        private byte[] Unpack(Entry e)
        {
            if (e.Size < 0 || e.Size > 1 << 26 || e.Packed < 0 || e.Packed > _file.Length)
                throw new InvalidDataException("too big");
            _file.Position = e.At;
            byte[] head = Bytes(30);
            if (BitConverter.ToUInt32(head, 0) != 0x04034b50)
                throw new InvalidDataException("damaged");
            _file.Position += BitConverter.ToUInt16(head, 26) + BitConverter.ToUInt16(head, 28);
            byte[] packed = Bytes(e.Packed);
            if (e.Method == 0)
                return packed;
            if (e.Method != 8)
                throw new InvalidDataException("unknown packing");
            using (var stream = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
                return Png.Fill(stream, e.Size);
        }

        private byte[] Bytes(int count) => Png.Fill(_file, count);
    }

    /// <summary>Reads any kind of PNG picture.</summary>
    internal static class Png
    {
        internal static byte[] Fill(Stream stream, int count)
        {
            var bytes = new byte[count];
            for (int got = 0; got < count;)
            {
                int n = stream.Read(bytes, got, count - got);
                if (n <= 0)
                    throw new EndOfStreamException("cut short");
                got += n;
            }
            return bytes;
        }

        internal static Picture Read(byte[] file)
        {
            if (file.Length < 33 || file[0] != 0x89 || file[1] != 'P' || file[2] != 'N' || file[3] != 'G')
                throw new InvalidDataException("not a PNG");
            int width = 0, height = 0, depth = 0, kind = 0;
            bool woven = false;
            byte[] palette = null, clear = null;
            var data = new MemoryStream();
            for (int i = 8; i + 12 <= file.Length;)
            {
                int length = Int(file, i);
                string type = System.Text.Encoding.ASCII.GetString(file, i + 4, 4);
                if (length < 0 || length > file.Length - i - 12)
                    throw new InvalidDataException("damaged");
                i += 8;
                if (type == "IHDR") { width = Int(file, i); height = Int(file, i + 4); depth = file[i + 8]; kind = file[i + 9]; woven = file[i + 12] != 0; }
                else if (type == "PLTE") { palette = new byte[length]; Array.Copy(file, i, palette, 0, length); }
                else if (type == "tRNS") { clear = new byte[length]; Array.Copy(file, i, clear, 0, length); }
                else if (type == "IDAT") data.Write(file, i, length);
                else if (type == "IEND") break;
                i += length + 4;
            }
            if (width <= 0 || height <= 0 || width > 8192 || height > 65536 || (long)width * height > 1 << 24)
                throw new InvalidDataException("strange size");
            int samples = kind == 0 || kind == 3 ? 1 : kind == 2 ? 3 : kind == 4 ? 2 : kind == 6 ? 4 : throw new InvalidDataException("unknown colours");
            var p = new Picture { Width = width, Height = height, Pixels = new byte[width * height * 4] };
            // Two bytes of zlib come before the packed data.
            data.Position = 2;
            using (var raw = new DeflateStream(data, CompressionMode.Decompress))
                if (!woven)
                    Pass(raw, p, 0, 0, 1, 1, depth, kind, samples, palette, clear);
                else
                    foreach (int[] w in new[] { new[] { 0, 0, 8, 8 }, new[] { 4, 0, 8, 8 }, new[] { 0, 4, 4, 8 }, new[] { 2, 0, 4, 4 }, new[] { 0, 2, 2, 4 }, new[] { 1, 0, 2, 2 }, new[] { 0, 1, 1, 2 } })
                        Pass(raw, p, w[0], w[1], w[2], w[3], depth, kind, samples, palette, clear);
            return p;
        }

        private static void Pass(Stream raw, Picture p, int x0, int y0, int stepX, int stepY, int depth, int kind, int samples, byte[] palette, byte[] clear)
        {
            int columns = (p.Width - x0 + stepX - 1) / stepX, rows = (p.Height - y0 + stepY - 1) / stepY;
            if (columns <= 0 || rows <= 0)
                return;
            int bytes = (columns * samples * depth + 7) / 8, back = Math.Max(1, samples * depth / 8);
            byte[] above = new byte[bytes];
            for (int row = 0; row < rows; row++)
            {
                byte[] line = Fill(raw, bytes + 1);
                int filter = line[0];
                Array.Copy(line, 1, line, 0, bytes);
                for (int i = 0; i < bytes; i++)
                {
                    int a = i >= back ? line[i - back] : 0, b = above[i], c = i >= back ? above[i - back] : 0;
                    line[i] += (byte)(filter == 0 ? 0 : filter == 1 ? a : filter == 2 ? b : filter == 3 ? (a + b) / 2 : Paeth(a, b, c));
                }
                above = line;
                int Sample(int n) => depth == 8 ? line[n] : depth == 16 ? line[n * 2] : line[n * depth / 8] >> 8 - depth - n * depth % 8 & (1 << depth) - 1;
                // Older packs mark one colour as see-through.
                int Key(int n) => depth == 16 ? clear[n * 2] : clear[n * 2 + 1];
                for (int column = 0; column < columns; column++)
                {
                    int to = ((p.Height - 1 - (y0 + row * stepY)) * p.Width + x0 + column * stepX) * 4, s = column * samples;
                    int r, g, b, a = 255;
                    if (kind == 3)
                    {
                        int k = Sample(s);
                        r = palette[k * 3]; g = palette[k * 3 + 1]; b = palette[k * 3 + 2];
                        if (clear != null && k < clear.Length)
                            a = clear[k];
                    }
                    else if (samples <= 2)
                    {
                        int v = Sample(s);
                        r = g = b = depth < 8 ? v * 255 / ((1 << depth) - 1) : v;
                        a = samples == 2 ? Sample(s + 1) : clear != null && Key(0) == v ? 0 : 255;
                    }
                    else
                    {
                        r = Sample(s); g = Sample(s + 1); b = Sample(s + 2);
                        a = samples == 4 ? Sample(s + 3) : clear != null && Key(0) == r && Key(1) == g && Key(2) == b ? 0 : 255;
                    }
                    p.Pixels[to] = (byte)r; p.Pixels[to + 1] = (byte)g; p.Pixels[to + 2] = (byte)b; p.Pixels[to + 3] = (byte)a;
                }
            }
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static int Int(byte[] b, int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3];
    }
}
