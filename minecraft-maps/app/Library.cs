using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>Where finished maps go: into the modded game, into the server, and into a folder to give to friends from.</summary>
    internal sealed class Library
    {
        private const string Extension = ".hgmap";
        // The mod's own; a player's map must not take their place, or it would no longer be the same as everyone's.
        private static readonly string[] Taken = { "SurvivalGames4", "CatchingFire", "Libertas", "WinterWonderland", "EauDeSource", "Island" };

        private readonly Settings _settings = Settings.Load(Settings.DefaultFolder);
        private readonly Steam _steam = Steam.Installed();

        /// <summary>What to give to friends.</summary>
        public string Shared { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Карти TABG");

        /// <summary>The map folders of the modded copy and of the server, whichever this computer has.</summary>
        public List<(string Name, string Folder)> Targets()
        {
            string client = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "tabg", "client");
            string server = _settings.ServerFolder != null && Steam.IsServer(_settings.ServerFolder) ? _settings.ServerFolder : _steam.Server;
            var targets = new List<(string, string)>();
            if (File.Exists(Path.Combine(client, "BepInEx", "plugins", "HungerGames.Client.dll")))
                targets.Add(("гра", Path.Combine(client, "BepInEx", "plugins", "HungerGames.Maps")));
            if (server != null && File.Exists(Path.Combine(server, "BepInEx", "plugins", "HungerGames.Server.dll")))
                targets.Add(("сервер", Path.Combine(server, "BepInEx", "plugins", "HungerGames.Maps")));
            return targets;
        }

        /// <summary>A name for the file that no map of the mod has.</summary>
        public static string FreeId(string id) => Taken.Contains(id, StringComparer.OrdinalIgnoreCase) ? id + "-2" : id;

        /// <returns>The names of the places that have the map now.</returns>
        public List<string> Install(string id, byte[] map)
        {
            var done = new List<string>();
            foreach ((string name, string folder) in Targets())
            {
                try
                {
                    Files.WriteAtomic(Path.Combine(folder, id + Extension), map);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    throw new UserException("Не вдалося записати карту (" + name + "). Закрий гру, зупини сервер і спробуй ще раз. " + e.Message, e);
                }
                done.Add(name);
            }
            return done;
        }

        public string Share(string id, byte[] map)
        {
            string path = Path.Combine(Shared, id + Extension);
            Files.WriteAtomic(path, map);
            return path;
        }

        public static bool IsMap(string path) => string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase);

        /// <summary>A finished map, from a friend for example.</summary>
        public static (string Id, string Title, byte[] Map) Open(string path)
        {
            // Downloading the same file twice makes "Map (1).hgmap", but its name must be the same for everyone.
            string id = System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(path), @"\s*\(\d+\)$", "");
            if (id.Length == 0 || id.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_' && c != ' ') || Taken.Contains(id, StringComparer.OrdinalIgnoreCase))
                throw new UserException("Файл карти має неправильну назву: " + Path.GetFileName(path));
            byte[] map = File.ReadAllBytes(path);
            try
            {
                using (var r = new BinaryReader(new DeflateStream(new MemoryStream(map), CompressionMode.Decompress), Encoding.UTF8))
                {
                    byte[] head = r.ReadBytes(4);
                    if (head.Length < 4 || head[0] != 'H' || head[1] != 'G' || head[2] != 'M' || head[3] < '2' || head[3] > '9')
                        throw new InvalidDataException();
                    if (head[3] > '2')
                        r.ReadBytes(2);
                    return (id, r.ReadString(), map);
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException)
            {
                throw new UserException("Це не карта для мода, або файл пошкоджений.", e);
            }
        }
    }
}
