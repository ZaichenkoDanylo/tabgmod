using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HungerGames.Updater
{
    /// <summary>Finds TABG and its dedicated server in Steam's libraries.</summary>
    public sealed class Steam
    {
        private const string GameId = "823130";
        private readonly List<string> _libraries = new List<string>();

        public Steam(params string[] roots)
        {
            foreach (string root in roots)
            {
                Add(root);
                string list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (File.Exists(list))
                    foreach (Match match in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\""))
                        Add(match.Groups[1].Value.Replace("\\\\", "\\"));
            }
        }

        public static Steam Installed()
        {
            var roots = new List<string>();
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string path)
                roots.Add(path.Replace('/', '\\'));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            return new Steam(roots.ToArray());
        }

        private void Add(string library)
        {
            if (Directory.Exists(Path.Combine(library, "steamapps")) && !_libraries.Contains(library, StringComparer.OrdinalIgnoreCase))
                _libraries.Add(library);
        }

        public string Game => Find("TotallyAccurateBattlegrounds", IsGame);
        public string Server => Find("TotallyAccurateBattlegroundsDedicatedServer", IsServer);

        public string CounterStrike => Find("Counter-Strike Global Offensive", f => Directory.Exists(Path.Combine(f, "game", "csgo", "maps")));

        public static bool IsGame(string folder) => Directory.Exists(Path.Combine(folder, "TotallyAccurateBattlegrounds_Data"));
        public static bool IsServer(string folder) => Directory.Exists(Path.Combine(folder, "TABG_Data"));

        private string Find(string name, Func<string, bool> isIt) =>
            _libraries.Select(l => Path.Combine(l, "steamapps", "common", name)).FirstOrDefault(isIt);

        /// <summary>Changes whenever Steam updates TABG; null when unknown.</summary>
        public string GameBuild
        {
            get
            {
                string app = _libraries.Select(l => Path.Combine(l, "steamapps", "appmanifest_" + GameId + ".acf")).FirstOrDefault(File.Exists);
                if (app == null)
                    return null;
                Match match = Regex.Match(File.ReadAllText(app), "\"buildid\"\\s+\"(\\d+)\"");
                return match.Success ? match.Groups[1].Value : null;
            }
        }
    }
}
