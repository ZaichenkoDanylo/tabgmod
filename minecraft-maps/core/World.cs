using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>16 x 16 x 16 blocks; x runs fastest, then z, then y, as in Minecraft's files.</summary>
    public struct Section
    {
        public int Y;
        public ushort[] Blocks;
    }

    /// <summary>A Minecraft: Java Edition world of any version, read chunk by chunk.</summary>
    public sealed class World : IDisposable
    {
        private const int Sector = 4096;
        private readonly FileSet _files;
        private readonly string _root;
        private readonly Dictionary<(int, int), byte[]> _regions = new Dictionary<(int, int), byte[]>();
        private readonly Dictionary<(int, int), string> _names = new Dictionary<(int, int), string>();
        private readonly string _regionFolder;

        public string Name { get; }
        /// <summary>Where new players appear, if the world says so.</summary>
        public (int X, int Y, int Z)? Spawn { get; }
        public Palette Palette { get; } = new Palette();
        public int BadChunks;

        /// <summary>The worlds in these files, the largest first.</summary>
        public static List<string> Find(FileSet files)
        {
            var sizes = new Dictionary<string, long>();
            foreach (string name in files.Names)
            {
                Match m = Regex.Match(name, @"^(.*?)region/r\.-?\d+\.-?\d+\.mc[ar]$");
                if (!m.Success)
                    continue;
                sizes.TryGetValue(m.Groups[1].Value, out long size);
                sizes[m.Groups[1].Value] = size + files.Size(name);
            }
            bool Other(string root) => Regex.IsMatch(root, @"(^|/)(DIM-?\d+|the_nether|the_end)/$");
            List<string> roots = sizes.Keys.OrderBy(Other).ThenByDescending(r => sizes[r]).ThenBy(r => r, StringComparer.Ordinal).ToList();
            if (roots.Count > 0)
                return roots;
            if (files.Names.Any(n => n.EndsWith("levelname.txt", StringComparison.Ordinal) || Regex.IsMatch(n, @"(^|/)db/CURRENT$")))
                throw new UserException("Це карта для Minecraft: Bedrock Edition. Програма читає лише карти Java Edition.");
            if (files.Names.Any(n => Regex.IsMatch(n, @"\.(zip|rar|7z)$", RegexOptions.IgnoreCase)))
                throw new UserException("Усередині архіву є ще один архів. Розпакуй його і перетягни сюди внутрішній.");
            throw new UserException("Тут немає світу Minecraft: не бачу папки region із файлами .mca.");
        }

        /// <param name="path">What the player opened; its name says more than what is inside, as a rule.</param>
        public World(FileSet files, string root, string path)
        {
            _files = files;
            _root = root;
            foreach (string name in files.Names.OrderBy(n => n, StringComparer.Ordinal))
            {
                Match m = Regex.Match(name, @"^(.*?)region/r\.(-?\d{1,7})\.(-?\d{1,7})\.mc([ar])$");
                // A world changed to the newer files can still hold the old ones: .mca comes first.
                if (m.Success && m.Groups[1].Value == root && files.Size(name) > Sector)
                {
                    var key = (int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
                    if (!_names.ContainsKey(key))
                        _names[key] = name;
                }
            }
            _regionFolder = root + "region/";
            string inner = root.TrimEnd('/').Split('/').Last();
            for (string at = root; ; at = at.TrimEnd('/').Contains("/") ? at.TrimEnd('/').Substring(0, at.TrimEnd('/').LastIndexOf('/') + 1) : "")
            {
                if (files.Names.Contains(at + "level.dat"))
                {
                    try
                    {
                        Dictionary<string, object> data = Nbt.Read(Unzip(files.Read(at + "level.dat"), 0)).Map("Data");
                        if (data?.Whole("SpawnX") is long x && data.Whole("SpawnZ") is long z)
                            Spawn = ((int)x, (int)(data.Whole("SpawnY") ?? 64), (int)z);
                        else if (data.Map("spawn").Longs("pos") is long[] pos && pos.Length == 3)
                            Spawn = ((int)pos[0], (int)pos[1], (int)pos[2]);
                        inner = Regex.Replace(data.Text("LevelName") ?? inner, "[§&][0-9a-fk-orA-FK-OR]|\\p{C}", "").Trim();
                    }
                    catch (Exception e) when (e is InvalidDataException || e is IOException)
                    {
                        // Only the name and the spawn point come from it.
                    }
                    break;
                }
                if (at.Length == 0)
                    break;
            }
            Name = new[] { Pretty(path), inner, "Minecraft" }.First(n => n.Length > 0 && !Regex.IsMatch(n, @"^(new )?(world|map|download|level|region|save|minecraft map)[ \d()]*$", RegexOptions.IgnoreCase));
        }

        /// <summary>"sg4-revamped_v1.2.zip" is Sg4 Revamped V1.2.</summary>
        private static string Pretty(string path)
        {
            string name = Path.GetFileName(path.TrimEnd('/', '\\'));
            if (File.Exists(path))
                name = Regex.IsMatch(name, @"\.(mca|mcr|dat)$", RegexOptions.IgnoreCase) ? "" : Regex.Replace(name, @"(\.tar)?\.\w{1,4}$", "");
            return Regex.Replace(Regex.Replace(name, @"[-_+\s]+", " ").Trim(), @"\b[a-z]", m => m.Value.ToUpperInvariant());
        }

        public void Dispose() => _files.Dispose();

        /// <summary>The region files (512 x 512 blocks) that the world has.</summary>
        public ICollection<(int X, int Z)> Regions => _names.Keys;

        /// <param name="kind">1 gzip, 2 zlib, 3 none; 0: find out.</param>
        private static byte[] Unzip(byte[] data, int kind, int at = 0, int length = -1)
        {
            if (length < 0)
                length = data.Length - at;
            if (kind == 0)
                kind = length > 2 && data[at] == 0x1f && data[at + 1] == 0x8b ? 1 : 3;
            var from = new MemoryStream(data, at, length);
            var to = new MemoryStream();
            if (kind == 1)
                using (var gzip = new GZipStream(from, CompressionMode.Decompress))
                    gzip.CopyTo(to);
            else if (kind == 2)
            {
                from.Position = 2;
                using (var deflate = new DeflateStream(from, CompressionMode.Decompress))
                    deflate.CopyTo(to);
            }
            else if (kind == 3)
                from.CopyTo(to);
            else
                throw new InvalidDataException("Unknown compression " + kind + ".");
            return to.ToArray();
        }

        private byte[] Region((int X, int Z) at)
        {
            if (!_regions.TryGetValue(at, out byte[] data))
                _regions[at] = data = _names.TryGetValue(at, out string name) ? _files.Read(name) : null;
            return data;
        }

        /// <summary>Lets go of region files that aren't needed for the area.</summary>
        public void Forget() => _regions.Clear();

        /// <summary>Calls back, from several threads at once, with every chunk between these chunk coordinates (the last ones excluded).</summary>
        public void Read(int x0, int x1, int z0, int z1, Action<int, int, List<Section>> chunk)
        {
            var found = new List<(int X, int Z, byte[] Region, int At, string External)>();
            foreach ((int rx, int rz) in _names.Keys.OrderBy(k => k.Item1).ThenBy(k => k.Item2))
            {
                if (rx * 32 >= x1 || rx * 32 + 32 <= x0 || rz * 32 >= z1 || rz * 32 + 32 <= z0)
                    continue;
                byte[] region = Region((rx, rz));
                for (int i = 0; i < 1024 && i * 4 + 4 <= region.Length; i++)
                {
                    int x = rx * 32 + i % 32, z = rz * 32 + i / 32;
                    int at = (region[i * 4] << 16 | region[i * 4 + 1] << 8 | region[i * 4 + 2]) * Sector;
                    if (at <= 0 || at + 5 > region.Length || x < x0 || x >= x1 || z < z0 || z >= z1)
                        continue;
                    found.Add((x, z, region, at, _regionFolder + "c." + x + "." + z + ".mcc"));
                }
            }
            var gate = new object();
            Parallel.ForEach(found, c =>
            {
                try
                {
                    int length = c.Region[c.At] << 24 | c.Region[c.At + 1] << 16 | c.Region[c.At + 2] << 8 | c.Region[c.At + 3], kind = c.Region[c.At + 4];
                    byte[] raw;
                    if ((kind & 128) != 0)
                    {
                        lock (gate)
                            raw = _files.Read(c.External);
                        raw = Unzip(raw, kind & 127);
                    }
                    else
                    {
                        if (length < 2 || c.At + 4 + (long)length > c.Region.Length)
                            throw new InvalidDataException("The chunk is cut short.");
                        raw = Unzip(c.Region, kind, c.At + 5, length - 1);
                    }
                    List<Section> sections = Sections(Nbt.Read(raw));
                    if (sections.Count > 0)
                        chunk(c.X, c.Z, sections);
                }
                catch (Exception e) when (e is InvalidDataException || e is IOException || e is KeyNotFoundException || e is ArgumentException || e is IndexOutOfRangeException)
                {
                    System.Threading.Interlocked.Increment(ref BadChunks);
                }
            });
        }

        private List<Section> Sections(Dictionary<string, object> chunk)
        {
            chunk = chunk.Map("Level") ?? chunk;
            var result = new List<Section>();
            if (chunk.Bytes("Blocks") is byte[] old && old.Length >= 32768)
            {
                // Before Minecraft 1.2: one piece, 128 high, y runs fastest, then z, then x.
                byte[] data = chunk.Bytes("Data");
                for (int s = 0; s < 8; s++)
                {
                    var blocks = new ushort[4096];
                    bool any = false;
                    for (int i = 0; i < 4096; i++)
                    {
                        int from = (i & 15) << 11 | (i >> 4 & 15) << 7 | s << 4 | i >> 8;
                        blocks[i] = Palette.Old(old[from], Half(data, from));
                        any |= old[from] != 0;
                    }
                    if (any)
                        result.Add(new Section { Y = s, Blocks = blocks });
                }
                return result;
            }
            foreach (object o in chunk.List("sections") ?? chunk.List("Sections") ?? new List<object>())
            {
                if (!(o is Dictionary<string, object> s) || !(s.Whole("Y") is long y) || y < -128 || y > 127)
                    continue;
                ushort[] blocks = null;
                if (s.Bytes("Blocks") is byte[] ids && ids.Length == 4096)
                {
                    byte[] data = s.Bytes("Data"), add = s.Bytes("Add");
                    blocks = new ushort[4096];
                    for (int i = 0; i < 4096; i++)
                        blocks[i] = Palette.Old(ids[i] | Half(add, i) << 8, Half(data, i));
                }
                else
                {
                    Dictionary<string, object> states = s.Map("block_states");
                    List<object> palette = states.List("palette") ?? s.List("Palette");
                    if (palette != null && palette.Count > 0)
                        blocks = Unpack(palette, states.Longs("data") ?? s.Longs("BlockStates"));
                }
                if (blocks != null && Array.Exists(blocks, b => b != 0))
                    result.Add(new Section { Y = (int)y, Blocks = blocks });
            }
            return result;
        }

        private static int Half(byte[] halves, int i) => halves == null || i >> 1 >= halves.Length ? 0 : (i & 1) == 0 ? halves[i >> 1] & 15 : halves[i >> 1] >> 4;

        private ushort[] Unpack(List<object> states, long[] data)
        {
            ushort[] palette = states.Select(o => Palette.New((Dictionary<string, object>)o)).ToArray();
            var blocks = new ushort[4096];
            if (data == null || data.Length == 0)
            {
                for (int i = 0; i < 4096; i++)
                    blocks[i] = palette[0];
                return blocks;
            }
            int bits = 4;
            while (1 << bits < palette.Length)
                bits++;
            ulong mask = (1UL << bits) - 1;
            int each = 64 / bits;
            // Since 1.16 no value is split between two numbers, so such data is a little longer.
            bool whole = data.Length != (4096 * bits + 63) / 64 || 64 % bits == 0;
            for (int i = 0; i < 4096; i++)
            {
                ulong v;
                if (whole)
                    v = (ulong)data[i / each] >> i % each * bits;
                else
                {
                    int bit = i * bits, at = bit >> 6, shift = bit & 63;
                    v = (ulong)data[at] >> shift;
                    if (shift + bits > 64)
                        v |= (ulong)data[at + 1] << 64 - shift;
                }
                int n = (int)(v & mask);
                blocks[i] = n < palette.Length ? palette[n] : (ushort)0;
            }
            return blocks;
        }
    }

    /// <summary>Gives every kind of block a number. 0 is air.</summary>
    public sealed class Palette
    {
        private readonly ConcurrentDictionary<string, ushort> _numbers = new ConcurrentDictionary<string, ushort>();
        private readonly List<string> _keys = new List<string> { "air" };
        private readonly int[] _old = new int[1 << 16];

        public Palette()
        {
            _numbers["air"] = 0;
            for (int i = 1; i < _old.Length; i++)
                _old[i] = -1;
        }

        public ushort Number(string key)
        {
            if (_numbers.TryGetValue(key, out ushort n))
                return n;
            lock (_keys)
            {
                if (_numbers.TryGetValue(key, out n))
                    return n;
                if (_keys.Count > 60000)
                    return 0;
                n = (ushort)_keys.Count;
                _keys.Add(key);
                _numbers[key] = n;
                return n;
            }
        }

        /// <summary>A block of Minecraft 1.12 or older: "#id:data".</summary>
        public ushort Old(int id, int data)
        {
            if (id == 0)
                return 0;
            int code = id << 4 | data;
            if (_old[code] < 0)
                _old[code] = Number("#" + id + ":" + data);
            return (ushort)_old[code];
        }

        /// <summary>A block of Minecraft 1.13 or newer: "name[property=value,...]".</summary>
        public ushort New(Dictionary<string, object> state)
        {
            string name = state.Text("Name") ?? "air";
            if (name.StartsWith("minecraft:", StringComparison.Ordinal))
                name = name.Substring(10);
            if (name == "air" || name == "cave_air" || name == "void_air")
                return 0;
            Dictionary<string, object> properties = state.Map("Properties");
            if (properties != null)
                name += "[" + string.Join(",", properties.Where(p => p.Value is string).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value)) + "]";
            return Number(name);
        }

        public List<string> Keys
        {
            get
            {
                lock (_keys)
                    return new List<string>(_keys);
            }
        }
    }
}
