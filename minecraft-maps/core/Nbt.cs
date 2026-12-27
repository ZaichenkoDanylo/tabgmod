using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Minecraft's own data format. Compounds become dictionaries, lists become lists.</summary>
    public sealed class Nbt
    {
        // Large parts that a map doesn't need.
        private static readonly HashSet<string> Unneeded = new HashSet<string>
        {
            "Entities", "entities", "Heightmaps", "Lights", "BlockLight", "SkyLight", "structures", "Structures", "Biomes", "biomes",
            "PostProcessing", "block_ticks", "fluid_ticks", "TileTicks", "ToBeTicked", "LiquidsToBeTicked", "LiquidTicks", "CarvingMasks",
        };

        private const int Deepest = 64;
        private readonly byte[] _data;
        private int _at;

        private Nbt(byte[] data) => _data = data;

        public static Dictionary<string, object> Read(byte[] data)
        {
            var reader = new Nbt(data);
            if (data.Length == 0 || reader.Byte() != 10)
                throw new InvalidDataException("Not NBT.");
            reader.Text();
            return (Dictionary<string, object>)reader.Value(10, true, 0);
        }

        private void Need(long count)
        {
            if (count < 0 || _at + count > _data.Length)
                throw new InvalidDataException("NBT is cut short.");
        }

        private byte Byte()
        {
            Need(1);
            return _data[_at++];
        }

        private long Number(int bytes)
        {
            Need(bytes);
            long v = (sbyte)_data[_at++];
            for (int i = 1; i < bytes; i++)
                v = v << 8 | _data[_at++];
            return v;
        }

        private string Text()
        {
            int length = (int)Number(2) & 0xffff;
            Need(length);
            string s = Encoding.UTF8.GetString(_data, _at, length);
            _at += length;
            return s;
        }

        private object Value(int type, bool keep, int depth)
        {
            if (depth > Deepest)
                throw new InvalidDataException("NBT is nested too deeply.");
            switch (type)
            {
                case 1: return Number(1);
                case 2: return Number(2);
                case 3: return Number(4);
                case 4: return Number(8);
                case 5: return (double)BitConverter.ToSingle(BitConverter.GetBytes((int)Number(4)), 0);
                case 6: return BitConverter.Int64BitsToDouble(Number(8));
                case 7:
                    {
                        long n = Number(4);
                        Need(n);
                        byte[] bytes = null;
                        if (keep)
                        {
                            bytes = new byte[n];
                            Buffer.BlockCopy(_data, _at, bytes, 0, (int)n);
                        }
                        _at += (int)n;
                        return bytes;
                    }
                case 8: return Text();
                case 9:
                    {
                        int kind = Byte();
                        long n = Number(4);
                        if (n > 0 && kind == 0)
                            throw new InvalidDataException("Bad NBT list.");
                        Need(n > 0 ? n : 0);
                        var list = keep ? new List<object>() : null;
                        for (long i = 0; i < n; i++)
                        {
                            object v = Value(kind, keep, depth + 1);
                            list?.Add(v);
                        }
                        return list;
                    }
                case 10:
                    {
                        var map = keep ? new Dictionary<string, object>() : null;
                        for (int kind = Byte(); kind != 0; kind = Byte())
                        {
                            string name = Text();
                            bool wanted = keep && !Unneeded.Contains(name);
                            object v = Value(kind, wanted, depth + 1);
                            if (wanted)
                                map[name] = v;
                        }
                        return map;
                    }
                case 11:
                case 12:
                    {
                        int size = type == 11 ? 4 : 8;
                        long n = Number(4);
                        Need(n * size);
                        if (!keep)
                        {
                            _at += (int)n * size;
                            return null;
                        }
                        var longs = new long[n];
                        for (long i = 0; i < n; i++)
                            longs[i] = Number(size);
                        return longs;
                    }
                default: throw new InvalidDataException("Unknown NBT type " + type + ".");
            }
        }
    }

    internal static class NbtExtensions
    {
        public static Dictionary<string, object> Map(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) ? v as Dictionary<string, object> : null;
        public static List<object> List(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) ? v as List<object> : null;
        public static byte[] Bytes(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) ? v as byte[] : null;
        public static long[] Longs(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) ? v as long[] : null;
        public static string Text(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) ? v as string : null;
        public static long? Whole(this Dictionary<string, object> map, string name) =>
            map != null && map.TryGetValue(name, out object v) && v is long n ? n : (long?)null;
    }
}
