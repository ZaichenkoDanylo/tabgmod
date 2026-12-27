using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HungerGames.Updater
{
    /// <summary>A settings file that is changed line by line, so that comments and unknown lines stay as they are.</summary>
    public abstract class SettingsFile
    {
        private readonly string _path, _newLine;
        protected readonly List<string> Lines;

        protected SettingsFile(string path)
        {
            _path = path;
            string text = File.Exists(path) ? File.ReadAllText(path) : "";
            _newLine = text.Contains("\r\n") || text.Length == 0 ? "\r\n" : "\n";
            Lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        }

        /// <summary>The place of every line that sets this key; the last one counts, as in the game and in BepInEx.</summary>
        protected abstract List<int> Find(string section, string key);

        public string Get(string section, string key)
        {
            List<int> found = Find(section, key);
            if (found.Count == 0)
                return null;
            string line = Lines[found.Last()];
            return line.Substring(line.IndexOf('=') + 1).Trim();
        }

        /// <summary>False when the file doesn't have this key.</summary>
        public virtual bool Set(string section, string key, string value)
        {
            List<int> found = Find(section, key);
            foreach (int i in found)
                Lines[i] = Lines[i].Substring(0, Lines[i].IndexOf('=') + 1) + Gap + OneLine(value);
            return found.Count > 0;
        }

        protected abstract string Gap { get; }

        protected static string OneLine(string value) => value.Replace("\r", " ").Replace("\n", " ").Trim();

        /// <summary>Keeps the file as it was before in (name).bak.</summary>
        public void Save()
        {
            byte[] data = new UTF8Encoding(false).GetBytes(string.Join(_newLine, Lines));
            if (File.Exists(_path))
                File.Copy(_path, _path + ".bak", true);
            Files.WriteAtomic(_path, data);
        }
    }

    /// <summary>game_settings.txt, the server's own file: Key=value, no sections, comments with //.</summary>
    public sealed class GameSettingsFile : SettingsFile
    {
        public GameSettingsFile(string server) : base(Path.Combine(server, "game_settings.txt")) { }

        protected override string Gap => "";

        // The server takes the text before "=" as it is, so "Key =" doesn't count for it either.
        protected override List<int> Find(string section, string key) =>
            Enumerable.Range(0, Lines.Count).Where(i => Lines[i].StartsWith(key + "=", StringComparison.Ordinal)).ToList();

        public override bool Set(string section, string key, string value)
        {
            if (!base.Set(section, key, value))
            {
                // Before the empty text that stands for the file's last line end.
                int end = Lines.Count > 0 && Lines[Lines.Count - 1].Length == 0 ? Lines.Count - 1 : Lines.Count;
                Lines.Insert(end, key + "=" + OneLine(value));
            }
            return true;
        }
    }

    /// <summary>A file of the mod's arena, weapons, tablet or race part, which BepInEx writes: [Section], Key = value, comments with #.</summary>
    public sealed class ModConfigFile : SettingsFile
    {
        public const string Arena = "hungergames.server.cfg", Weapons = "hungergames.weapons.cfg", Tablet = "hungergames.tablet.cfg", Race = "hungergames.race.cfg", Vehicles = "hungergames.vehicles.cfg";

        public ModConfigFile(string server, string name = Arena) : base(PathIn(server, name)) { }

        public static string PathIn(string server, string name = Arena) => Path.Combine(server, "BepInEx", "config", name);

        protected override string Gap => " ";

        protected override List<int> Find(string section, string key)
        {
            var found = new List<int>();
            string current = "";
            for (int i = 0; i < Lines.Count; i++)
            {
                string line = Lines[i].Trim();
                if (line.StartsWith("#"))
                    continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                    current = line.Substring(1, line.Length - 2);
                else if (current == section && line.Contains("=") && line.Substring(0, line.IndexOf('=')).Trim() == key)
                    found.Add(i);
            }
            return found;
        }

        /// <summary>Settings of earlier versions that the installed one doesn't read, so they only confuse. The key after each shows that it is replaced.</summary>
        private static readonly string[][] Leftovers =
        {
            new[] { "General", "Map", "Maps", "Map" },
            new[] { "Loot", "CentreItems", "Loot", "CentreRefillSeconds" },
        };

        public bool RemoveLeftovers()
        {
            bool any = false;
            foreach (string[] left in Leftovers)
                any |= Find(left[2], left[3]).Count > 0 && Remove(left[0], left[1]);
            return any;
        }

        private bool Remove(string section, string key)
        {
            List<int> old = Find(section, key);
            if (old.Count == 0)
                return false;
            foreach (int i in Enumerable.Reverse(old))
            {
                int first = i;
                while (first > 0 && Lines[first - 1].TrimStart().StartsWith("#"))
                    first--;
                int count = i - first + 1;
                if (i + 1 < Lines.Count && Lines[i + 1].Trim().Length == 0)
                    count++;
                Lines.RemoveRange(first, count);
            }
            return true;
        }
    }

    public static class ServerMaps
    {
        public const string Island = "Island", Original = "TABG";

        /// <summary>Every map file on the server the mod's own island and, for a mod with a mode for it, the game's own map.</summary>
        public static List<string> In(string server)
        {
            string folder = Path.Combine(server, "BepInEx", "plugins", "HungerGames.Maps");
            List<string> maps = Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*.hgmap").Select(Path.GetFileNameWithoutExtension).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList()
                : new List<string>();
            maps.Add(Island);
            if (ServerModes.In(server).Any(m => m.Key == "Standard"))
                maps.Add(Original);
            return maps;
        }

        /// <summary>The map that the running server has made ready, from its log; null when it isn't known yet.</summary>
        public static string Ready(string server)
        {
            string log = Path.Combine(server, "BepInEx", "LogOutput.log");
            try
            {
                if (!File.Exists(log))
                    return null;
                // The server keeps the file open for writing.
                using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    MatchCollection found = Regex.Matches(reader.ReadToEnd(), "Hunger Games Server\\] (?:(?:Map|Mode \\S+, map) (.+?) is ready|Mode \\S+ on the game's own map)");
                    if (found.Count == 0)
                        return null;
                    Group map = found[found.Count - 1].Groups[1];
                    return map.Success ? map.Value : Original;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    public static class ServerFiles
    {
        /// <summary>Changes whenever one of the server's settings files does.</summary>
        public static string Stamp(string server)
        {
            string config = Path.Combine(server, "BepInEx", "config");
            IEnumerable<string> files = Directory.Exists(config) ? Directory.GetFiles(config, "hungergames.*") : new string[0];
            return string.Join("|", files.Concat(new[] { Path.Combine(server, "game_settings.txt") }).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => f + File.GetLastWriteTimeUtc(f).Ticks));
        }
    }

    /// <summary>The game modes that the installed mod knows. Its server part writes them to a file when it starts.</summary>
    public static class ServerModes
    {
        /// <summary>Id and name to show, in the mod's order.</summary>
        public static List<KeyValuePair<string, string>> In(string server)
        {
            string path = Path.Combine(server, "BepInEx", "config", "hungergames.modes.txt");
            if (!File.Exists(path))
                return new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("HungerGames", "Голодні ігри") };
            return File.ReadAllLines(path).Select(l => l.Split(new[] { '=' }, 2)).Where(p => p.Length == 2 && p[0].Trim().Length > 0)
                .Select(p => new KeyValuePair<string, string>(p[0].Trim(), p[1].Trim())).ToList();
        }
    }

    /// <summary>TABG only lets listed words into a server's name and description.</summary>
    public static class AllowedWords
    {
        private const string Url = "https://raw.githubusercontent.com/landfallgames/tabg-word-list/master/all_words.txt";

        public static List<string> NotIn(string list, string text)
        {
            var allowed = new HashSet<string>(list.Split('\n').Select(w => w.Trim()), StringComparer.OrdinalIgnoreCase);
            // "/n" is a line break in the description.
            return text.Replace("/n", " ").Split(' ', '.', ',', '!', '?', ':', ';', '-').Where(w => w.Length > 0 && !allowed.Contains(w)).Distinct().ToList();
        }

        /// <summary>Empty when all is well or the list can't be had.</summary>
        public static List<string> Unknown(Downloader downloader, string text)
        {
            try
            {
                byte[] list = downloader.Get(Url);
                return list == null ? new List<string>() : NotIn(Encoding.UTF8.GetString(list), text);
            }
            catch (UserException)
            {
                return new List<string>();
            }
        }
    }
}
