using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace HungerGames.Updater
{
    /// <summary>
    /// The separate copy of the game that mods go into. The open-source program TABG-Server-Installer
    /// makes and starts it; this class only downloads that program and runs it.
    /// </summary>
    public class ModdedCopy
    {
        private const string ToolUrl = "https://github.com/jonassneu/TABG-Server-Installer/releases/download/v6.2.1/tabg-6.2.1-windows-x86_64.exe";
        private const string ToolSha256 = "1458db176f901729d52df7655f69d7c955cf50d1e204ce5db185ee01463104b0";
        /// <summary>A share code with no mods in it: "just make the copy".</summary>
        private const string EmptyCode = "TABG1-e30";

        private readonly Downloader _downloader;
        private readonly string _toolPath;

        public ModdedCopy(Downloader downloader, string toolsFolder, string folder)
        {
            _downloader = downloader;
            _toolPath = Path.Combine(toolsFolder, "tabg-6.2.1.exe");
            Folder = folder;
        }

        public string Folder { get; }

        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "tabg", "client");

        public bool Exists =>
            File.Exists(Path.Combine(Folder, "TotallyAccurateBattlegrounds.exe"))
            && File.Exists(Path.Combine(Folder, "BepInEx", "core", "BepInEx.Preloader.dll"));

        /// <summary>Make the copy, or bring it up to date with the game in Steam.</summary>
        public virtual void Make(string game, Action<string> log)
        {
            if (Directory.Exists(Folder))
                DropOutdated(new DirectoryInfo(game), Folder);
            GetTool(log);
            log("Готую окрему копію гри. Якщо Steam на іншому диску, це може тривати кілька хвилин.");
            RunTool("join " + EmptyCode, log);
            if (!Exists)
                throw new UserException("Копія гри не створилася. Подробиці в журналі нижче.");
        }

        public void Launch(Action<string> log)
        {
            GetTool(log);
            RunTool("launch", log);
        }

        private void GetTool(Action<string> log)
        {
            if (Files.IsSame(_toolPath, ToolSha256))
                return;
            log("Завантажую TABG-Server-Installer 6.2.1");
            byte[] data = _downloader.Get(ToolUrl);
            if (data == null || Files.Sha256(data) != ToolSha256)
                throw new UserException("TABG-Server-Installer завантажився пошкодженим або його більше немає на GitHub.");
            Files.WriteAtomic(_toolPath, data);
        }

        /// <summary>
        /// The tool keeps a copied file whose size hasn't changed, even if its content has. After a game
        /// update that would leave old files, so remove those: the tool then copies them again.
        /// </summary>
        public static void DropOutdated(DirectoryInfo source, string copy)
        {
            foreach (FileInfo file in source.GetFiles())
            {
                var mine = new FileInfo(Path.Combine(copy, file.Name));
                if (mine.Exists && mine.Length == file.Length && mine.LastWriteTimeUtc != file.LastWriteTimeUtc
                    && !Mine(file.Name))
                {
                    mine.IsReadOnly = false;
                    mine.Delete();
                }
            }
            foreach (DirectoryInfo folder in source.GetDirectories())
                if (folder.Name != "BepInEx" && folder.Name != "EasyAntiCheat" && Directory.Exists(Path.Combine(copy, folder.Name)))
                    DropOutdated(folder, Path.Combine(copy, folder.Name));
        }

        /// <summary>Files that the copy has of its own, not from the game.</summary>
        private static bool Mine(string name) =>
            name == "winhttp.dll" || name == "doorstop_config.ini" || name == ".doorstop_version" || name == "steam_appid.txt";

        private void RunTool(string arguments, Action<string> log)
        {
            var start = new ProcessStartInfo(_toolPath, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(_toolPath),
            };
            using (var process = new Process { StartInfo = start })
            {
                string last = null;
                DataReceivedEventHandler line = (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(e.Data))
                        return;
                    last = e.Data;
                    log("  " + e.Data);
                };
                process.OutputDataReceived += line;
                process.ErrorDataReceived += line;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                // Only the tool itself: the game it starts inherits the pipes, so waiting for their end would wait for the game.
                if (!process.WaitForExit(30 * 60 * 1000))
                {
                    process.Kill();
                    throw new UserException("TABG-Server-Installer працює надто довго, я його зупинив.");
                }
                System.Threading.Thread.Sleep(300);
                if (process.ExitCode != 0)
                    throw new UserException("TABG-Server-Installer повідомив про помилку: " + last);
            }
        }
    }
}
