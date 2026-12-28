using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HungerGames.Updater
{
    /// <summary>
    /// Unity's own log of the game, Player.log. Errors inside the game's code are only there, not in BepInEx's log.
    /// It also tells who is playing, so that is taken out.
    /// </summary>
    public static class GameLog
    {
        private const string DataFolder = "TotallyAccurateBattlegrounds_Data";
        private const int Head = 1024 * 1024, Tail = 4 * 1024 * 1024;

        /// <summary>Where Windows keeps the logs of Unity games.</summary>
        public static string LocalLow =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow");

        /// <returns>The folder with Player.log, or null.</returns>
        public static string Find(string localLow, string game)
        {
            // Unity names the folder after the two lines of this file: the company and the game.
            string info = Path.Combine(game, DataFolder, "app.info");
            if (File.Exists(info))
            {
                string[] names = File.ReadAllLines(info).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
                if (names.Length == 2 && names.All(n => n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && n.Trim('.').Length > 0))
                {
                    string folder = Path.Combine(localLow, names[0], names[1]);
                    if (File.Exists(Path.Combine(folder, "Player.log")))
                        return folder;
                }
            }
            if (!Directory.Exists(localLow))
                return null;
            // Landfall has other games too, whose logs are nobody's business here.
            return Directory.GetDirectories(localLow, "Landfall*").SelectMany(Directory.GetDirectories)
                .Where(d => Regex.IsMatch(Path.GetFileName(d), "battle ?grounds|^tabg$", RegexOptions.IgnoreCase) && File.Exists(Path.Combine(d, "Player.log")))
                .OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, "Player.log"))).FirstOrDefault();
        }

        /// <summary>All of it, or the beginning and the end if an error has filled it.</summary>
        public static string Read(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = stream.Length;
                if (length <= Head + Tail)
                    return Part(stream, (int)length);
                string head = Part(stream, Head);
                stream.Position = length - Tail;
                string tail = Part(stream, Tail);
                // Whole lines only: half of a secret isn't recognised as one.
                return head.Substring(0, head.LastIndexOf('\n') + 1) + "\n(" + (length - Head - Tail) + " bytes left out)\n" + tail.Substring(tail.IndexOf('\n') + 1);
            }
        }

        private static string Part(Stream stream, int length)
        {
            var data = new byte[length];
            int got = 0, n;
            while (got < length && (n = stream.Read(data, got, length - got)) > 0)
                got += n;
            return Encoding.UTF8.GetString(data, 0, got);
        }

        public static string WithoutPerson(string text, string user)
        {
            text = Report.WithoutSecrets(text);
            text = Regex.Replace(text, @"(?i)([\\/]+(?:Users|home)[\\/]+)[^\\/\r\n""]+", "$1(user)");
            if (!string.IsNullOrEmpty(user) && user.Length > 2)
                text = Regex.Replace(text, @"(?i)(?<!\w)" + Regex.Escape(user) + @"(?!\w)", "(user)");
            // Named values, such as "SessionTicket":"..." or Authorization: Bearer ...
            text = Regex.Replace(text, @"(?i)(\w*(?:token|ticket|secret|authorization|credential|api_?key)\w*""?[ \t]*[=:][ \t]*)[^\r\n]+", "$1(hidden)");
            text = Regex.Replace(text, @"(?i)(\w*(?:steam|playfab|player|account|user|entity|epic|device|session)[ _]?(?:id|name)\w*""?[ \t]*[=:][ \t]*""?)[^\s"",;}]{5,}", "$1(hidden)");
            text = Regex.Replace(text, @"\beyJ[\w\-]+(?:\.[\w\-]+)*", "(hidden)");
            text = Regex.Replace(text, @"[\w.+\-]+@[\w\-]+(?:\.[\w\-]+)+", "(mail)");
            text = Regex.Replace(text, @"(?<!\d)7656119\d{10}(?!\d)", "(steam id)");
            text = Regex.Replace(text, @"(?i)\b[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\b", "(id)");
            text = Regex.Replace(text, @"\b(?=[0-9A-Fa-f]*\d)[0-9A-Fa-f]{14,}\b", "(id)");
            text = Regex.Replace(text, @"(?<![\w+/=\-])(?=(?:[A-Za-z+/=_\-]*\d){4})[\w+/=\-]{40,}", "(hidden)");
            return Regex.Replace(text, @"(?<![\d.])(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?![\d.])", "(address)");
        }
    }
}
