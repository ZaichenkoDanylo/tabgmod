using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HungerGames.Updater
{
    /// <summary>One zip with what is needed to find out why something doesn't work. The server's password stays out.</summary>
    public static class Report
    {
        public static void Write(string zip, string server, string client, string about, string localLow)
        {
            using (var file = new FileStream(zip, FileMode.Create))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Add(archive, "about.txt", about);
                if (server != null)
                {
                    Copy(archive, server, "server/", "BepInEx/LogOutput.log");
                    CopySettings(archive, server, "server/");
                    Copy(archive, server, "server/", "game_settings.txt");
                    Add(archive, "server/files.txt", List(server));
                }
                Copy(archive, client, "client/", "BepInEx/LogOutput.log");
                CopySettings(archive, client, "client/");
                Add(archive, "client/files.txt", List(client));
                CopyGameLog(archive, client, localLow);
            }
        }

        /// <summary>Every running TABG server, whichever folder it is from.</summary>
        public static string Servers()
        {
            var text = new StringBuilder();
            foreach (Process process in Process.GetProcessesByName(GameServer.ProcessName))
                using (process)
                {
                    string path;
                    try
                    {
                        path = process.MainModule.FileName + ", started " + process.StartTime;
                    }
                    catch (Exception e)
                    {
                        path = e.Message;
                    }
                    text.AppendLine(process.Id + ": " + path);
                }
            return text.Length == 0 ? "none" : text.ToString();
        }

        public static string WithoutSecrets(string text) =>
            Regex.Replace(text, @"(?im)(password[ \t]*[=:][ \t]*)[^\r\n]+", "$1(hidden)");

        /// <summary>Accounts that the admin panel has banned: in its list, "account, tab, name", and in the server's log.</summary>
        private static string WithoutAccounts(string file, string text) =>
            file == "hungergames.banned.txt"
                ? Regex.Replace(text, @"(?m)^[^\t\r\n]+", "(id)")
                : Regex.Replace(text, @"(Admin panel: )\S+( may come back)", "$1(id)$2");

        /// <summary>What the parts of the mod keep in BepInEx's config folder.</summary>
        private static void CopySettings(ZipArchive archive, string folder, string prefix)
        {
            string config = Path.Combine(folder, "BepInEx", "config");
            if (Directory.Exists(config))
                foreach (string path in Directory.GetFiles(config, "hungergames.*"))
                    Copy(archive, folder, prefix, "BepInEx/config/" + Path.GetFileName(path));
        }

        private static void Copy(ZipArchive archive, string folder, string prefix, string name)
        {
            string path = Path.Combine(folder, Path.Combine(name.Split('/')));
            if (!File.Exists(path))
                return;
            try
            {
                // The game and the server keep their logs open for writing.
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    Add(archive, prefix + Path.GetFileName(path), WithoutAccounts(Path.GetFileName(path).ToLowerInvariant(), WithoutSecrets(reader.ReadToEnd())));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Add(archive, prefix + Path.GetFileName(path), "can't be read: " + e.Message);
            }
        }

        private static void CopyGameLog(ZipArchive archive, string client, string localLow)
        {
            const string name = "client/Player.log";
            try
            {
                string folder = GameLog.Find(localLow, client);
                Add(archive, name, folder == null ? "not found" : GameLog.WithoutPerson(GameLog.Read(Path.Combine(folder, "Player.log")), Environment.UserName));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Add(archive, name, "can't be read: " + e.GetType().Name);
            }
        }

        private static string List(string folder)
        {
            string plugins = Path.Combine(folder, "BepInEx", "plugins");
            if (!Directory.Exists(plugins))
                return "no plugins folder";
            return string.Join("\r\n", Directory.GetFiles(plugins, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f => f.Substring(plugins.Length + 1) + "  " + new FileInfo(f).Length + "  " + Files.Sha256OfFile(f).Substring(0, 16)));
        }

        private static void Add(ZipArchive archive, string name, string text)
        {
            using (var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false)))
                writer.Write(text);
        }
    }
}
