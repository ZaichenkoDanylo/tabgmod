using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HungerGames.Updater;

namespace HungerGames.MapImport
{
    /// <summary>
    /// Runs Source 2 Viewer (https://s2v.app, MIT licence), which reads the maps of the CS2 installed on this
    /// computer. Nothing of the game is downloaded or sent anywhere.
    /// </summary>
    public sealed class Exporter
    {
        private const string ToolUrl = "https://github.com/ValveResourceFormat/ValveResourceFormat/releases/download/21.2/cli-windows-x64.zip";
        private const string ToolSha256 = "baf2c34a5d6a7b8424a9f67444823871bdf585f3a3be8d1bd1c2e92974da41ba";
        private const string ToolName = "Source2Viewer-CLI.exe";

        private readonly string _folder;
        private readonly Action<string> _log;
        /// <summary>Tests put the Linux build here.</summary>
        public string Tool;

        public Exporter(string folder, Action<string> log)
        {
            _folder = folder;
            _log = log;
        }

        /// <summary>The maps in the game, by name: every package in game/csgo/maps that isn't only a menu scene.</summary>
        public static Dictionary<string, string> Maps(string game)
        {
            string folder = Path.Combine(game, "game", "csgo", "maps");
            if (!Directory.Exists(folder))
                return new Dictionary<string, string>();
            return Directory.GetFiles(folder, "*.vpk").Where(f => !f.EndsWith("_vanity.vpk", StringComparison.OrdinalIgnoreCase))
                .Where(f => { string n = Path.GetFileName(f); return n.StartsWith("de_") || n.StartsWith("cs_") || n.StartsWith("ar_"); })
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToDictionary(f => Path.GetFileNameWithoutExtension(f));
        }

        public void GetTool(Downloader downloader)
        {
            if (Tool != null)
                return;
            string folder = Path.Combine(_folder, "source2viewer-21.2"), path = Path.Combine(folder, ToolName);
            if (!File.Exists(path))
            {
                _log("Завантажую Source 2 Viewer (68 МБ, лише першого разу).");
                byte[] zip = downloader.Get(ToolUrl);
                if (zip == null || Files.Sha256(zip) != ToolSha256)
                    throw new UserException("Source 2 Viewer завантажився пошкодженим або його більше немає на GitHub.");
                string half = folder + ".part";
                if (Directory.Exists(half))
                    Directory.Delete(half, true);
                using (var archive = new ZipArchive(new MemoryStream(zip)))
                    archive.ExtractToDirectory(half);
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
                Directory.Move(half, folder);
            }
            Tool = path;
        }

        /// <summary>One map, exported and turned into the mod's format.</summary>
        public byte[] Convert(string package, string title)
        {
            string id = Path.GetFileNameWithoutExtension(package), work = Path.Combine(_folder, "work-" + id);
            if (Directory.Exists(work))
                Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            try
            {
                string map = "maps/" + id;
                _log("Читаю " + id + " із CS2. Це може тривати кілька хвилин.");
                Run("-i", package, "-o", Path.Combine(work, "map"), "--vpk_filepath", map + ".vmap_c," + map + "/world_physics",
                    "--gltf_export_format", "glb", "--gltf_export_materials", "--gltf_export_extras", "--quiet");
                Run("-i", package, "-o", Path.Combine(work, "entities"), "-d", "--vpk_filepath", map + "/entities/", "--vpk_extensions", "vents_c", "--quiet");
                string[] glbs = Directory.GetFiles(Path.Combine(work, "map"), "*.glb", SearchOption.AllDirectories);
                string world = glbs.FirstOrDefault(f => Path.GetFileName(f) == id + ".glb");
                string[] physics = glbs.Where(f => Path.GetFileName(f).StartsWith("world_physics")).OrderBy(f => f, StringComparer.Ordinal).ToArray();
                if (world == null || physics.Length == 0)
                    throw new UserException("Source 2 Viewer не віддав усіх частин карти. Знайдено: " + string.Join(", ", glbs.Select(Path.GetFileName)));
                // A model's drawing and collision come as two files; only the collision is wanted here.
                if (physics.Any(f => f.EndsWith("_physics_physics.glb")))
                    physics = physics.Where(f => f.EndsWith("_physics_physics.glb")).ToArray();
                string[] entities = Directory.GetFiles(Path.Combine(work, "entities"), "*.vents", SearchOption.AllDirectories);
                return Converter.Convert(title, world, physics, entities.OrderBy(f => f, StringComparer.Ordinal), _log);
            }
            finally
            {
                Directory.Delete(work, true);
            }
        }

        private void Run(params string[] arguments)
        {
            var start = new ProcessStartInfo(Tool, string.Join(" ", arguments.Select(a => a.Contains(" ") ? "\"" + a + "\"" : a)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var process = new Process { StartInfo = start })
            {
                var last = new Queue<string>();
                DataReceivedEventHandler line = (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(e.Data))
                        return;
                    lock (last)
                    {
                        last.Enqueue(e.Data);
                        if (last.Count > 8)
                            last.Dequeue();
                    }
                };
                process.OutputDataReceived += line;
                process.ErrorDataReceived += line;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(30 * 60 * 1000))
                {
                    process.Kill();
                    throw new UserException("Source 2 Viewer працює надто довго, я його зупинив.");
                }
                process.WaitForExit();
                if (process.ExitCode != 0)
                    throw new UserException("Source 2 Viewer повідомив про помилку:\n" + string.Join("\n", last));
            }
        }
    }
}
