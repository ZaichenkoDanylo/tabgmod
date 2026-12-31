using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace HungerGames
{
    /// <summary>What a map was made for.</summary>
    public enum MapStyle : byte
    {
        /// <summary>Pedestals around a middle with the best loot, and chests.</summary>
        HungerGames,
        /// <summary>Many places to begin at, and weapons all over the map.</summary>
        Scattered,
        /// <summary>The game's own map. No file has this.</summary>
        Original,
    }

    /// <summary>What the server has to know about a map. Metres from its centre; +z is north.</summary>
    public interface ILayout
    {
        List<V3> Starts { get; }
        List<LootSpot> Loot { get; }
        List<ChestSpot> Chests { get; }
        MapStyle Style { get; }
    }

    /// <summary>The first part of a map file (source/converter makes them): all that the server needs.</summary>
    public sealed class MapSpots : ILayout
    {
        public MapStyle Style { get; private set; }
        /// <summary>The map's meshes count in this many steps to a metre.</summary>
        internal float Steps { get; private set; }
        /// <summary>The file brings textures.</summary>
        internal bool Textured { get; private set; }
        /// <summary>The file names textures of a Minecraft resource pack.</summary>
        internal bool Named { get; private set; }
        public string Title { get; private set; }
        public string By { get; private set; }
        public float Radius { get; private set; }
        /// <summary>The lowest and the highest thing inside the border.</summary>
        public float Low { get; private set; }
        public float High { get; private set; }
        public List<V3> Starts { get; } = new List<V3>();
        public List<LootSpot> Loot { get; } = new List<LootSpot>();
        public List<ChestSpot> Chests { get; } = new List<ChestSpot>();

        public static MapSpots Load(string id)
        {
            using (BinaryReader r = MapFile.Open(id))
                return Read(r);
        }

        internal static MapSpots Read(BinaryReader r)
        {
            foreach (char c in "HGM")
                if (r.ReadByte() != c)
                    throw new InvalidDataException("This is not a map for this version of the mod.");
            byte version = r.ReadByte();
            if (version < '2' || version > '6')
                throw new InvalidDataException("This map is for another version of the mod.");
            var m = new MapSpots { Textured = version == '4', Named = version >= '5', Style = version == '2' ? MapStyle.HungerGames : (MapStyle)r.ReadByte(), Steps = version == '2' ? 16 : r.ReadByte(), Title = r.ReadString(), By = r.ReadString(), Radius = r.ReadSingle(), Low = r.ReadSingle(), High = r.ReadSingle() };
            if (m.Style >= MapStyle.Original)
                throw new InvalidDataException("This map is for another version of the mod.");
            for (int n = r.ReadUInt16(); n > 0; n--)
                m.Starts.Add(new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            for (int n = r.ReadUInt16(); n > 0; n--)
                m.Loot.Add(new LootSpot { At = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Tier = (Tier)r.ReadByte() });
            if (version >= '6')
                for (int n = r.ReadUInt16(); n > 0; n--)
                {
                    var chest = new ChestSpot { At = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                    byte facing = r.ReadByte();
                    chest.Facing = facing & 3;
                    chest.Centre = (facing & 4) != 0;
                    chest.Out = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    m.Chests.Add(chest);
                }
            return m;
        }
    }

    /// <summary>The map files, one to a map: HungerGames.Maps/(id).hgmap next to the plugins.</summary>
    public static class MapFile
    {
        public const string FolderName = "HungerGames.Maps", Extension = ".hgmap";
        /// <summary>The round island that the mod builds itself; it needs no file.</summary>
        public const string Island = "Island";
        /// <summary>The game's own map, untouched.</summary>
        public const string Original = "TABG";

        /// <summary>Set by the plugin when it starts.</summary>
        public static string Folder = FolderName;

        public static List<string> Ids()
        {
            var ids = new List<string>();
            if (Directory.Exists(Folder))
                foreach (string file in Directory.GetFiles(Folder, "*" + Extension))
                    ids.Add(Path.GetFileNameWithoutExtension(file));
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        // Maps that came from a server and lie elsewhere, by id.
        private static readonly Dictionary<string, string> Fetched = new Dictionary<string, string>();

        /// <summary>
        /// Finds exactly this map, in the folder or among those that servers sent earlier, and uses that file for the id
        /// from now on. False if it isn't there.
        /// </summary>
        public static bool Use(string id, ulong hash, string fetchedFolder)
        {
            lock (Fetched)
                Fetched.Remove(id);
            if (Exists(id) && Hash(id) == hash)
                return true;
            string path = FetchedPath(id, hash, fetchedFolder);
            if (!File.Exists(path) || Hash(File.ReadAllBytes(path)) != hash)
                return false;
            lock (Fetched)
                Fetched[id] = path;
            return true;
        }

        /// <summary>Keeps a map that a server sent, apart from the player's own files.</summary>
        public static void Keep(string id, ulong hash, string fetchedFolder, byte[] file)
        {
            string path = FetchedPath(id, hash, fetchedFolder);
            Directory.CreateDirectory(fetchedFolder);
            File.WriteAllBytes(path, file);
        }

        private static string FetchedPath(string id, ulong hash, string folder) =>
            Path.Combine(folder, Path.GetFileNameWithoutExtension(PathOf(id)) + "-" + hash.ToString("x16") + Extension);

        // The id can come from a server, so it must not lead out of the folder.
        private static string PathOf(string id)
        {
            lock (Fetched)
                if (Fetched.TryGetValue(id, out string fetched))
                    return fetched;
            foreach (char c in id)
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_' && c != ' ')
                    throw new InvalidDataException("Bad map name");
            return Path.Combine(Folder, id + Extension);
        }

        public static bool Exists(string id) => File.Exists(PathOf(id));

        /// <summary>Tells whether two players have the same file.</summary>
        public static ulong Hash(string id) => Hash(Bytes(id));

        public static ulong Hash(byte[] file)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToUInt64(sha.ComputeHash(file), 0);
        }

        public static byte[] Bytes(string id) => File.ReadAllBytes(PathOf(id));

        internal static BinaryReader Open(string id) =>
            new BinaryReader(new BufferedStream(new DeflateStream(File.OpenRead(PathOf(id)), CompressionMode.Decompress), 1 << 16));
    }
}
