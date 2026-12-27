using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace HungerGames.Updater
{
    public sealed class Status
    {
        public Package Package;
        /// <summary>The mod is in the game's copy already, maybe in an older version.</summary>
        public bool Installed;
        public bool UpToDate;
        public bool NewUpdater;
        /// <summary>Set when a newer version than the published one was put there by hand, to try it.</summary>
        public string NewerByHand;
    }

    /// <summary>All the work, without the window.</summary>
    public sealed class Installer
    {
        private const string BepInExUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.3/BepInEx_win_x64_5.4.23.3.zip";
        private const string BepInExSha256 = "41a089e5b1b1f0713b331346baf6677b1184c69eabebf51101097954e854c749";

        private readonly Settings _settings;
        private readonly Steam _steam;
        private readonly Downloader _downloader;
        private readonly ModdedCopy _copy;
        private readonly Version _version;

        public Installer(Settings settings, Steam steam, Downloader downloader, ModdedCopy copy, Version version)
        {
            _settings = settings;
            _steam = steam;
            _downloader = downloader;
            _copy = copy;
            _version = version;
        }

        public Action<string> Log = _ => { };
        /// <summary>Downloaded and total bytes.</summary>
        public Action<long, long> Progress = (a, b) => { };

        public bool CanPlay => _copy.Exists && File.Exists(Path.Combine(_copy.Folder, Plugin("Client")));

        private static string Plugin(string side) => Path.Combine("BepInEx", "plugins", "HungerGames." + side + ".dll");

        /// <summary>1.0.0 and 1.0.0.0 are the same version, though not to .NET.</summary>
        private static Version Three(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        private Target Client => new Target(_copy.Folder, "TotallyAccurateBattlegrounds", "Закрий гру і спробуй ще раз.");
        private Target Server => new Target(_settings.ServerFolder, "TABG", "Зупини сервер і спробуй ще раз.");
        private bool Host => _settings.Host == true;

        /// <summary>The copy has to be made again after Steam updates the game.</summary>
        private bool CopyIsOld => !_copy.Exists || (_steam.Game != null && _steam.GameBuild != _settings.GameBuild);

        public Status Check()
        {
            byte[] json = _downloader.Get(_settings.BaseUrl + "manifest.json");
            if (json == null)
                throw new UserException("Оновлень на GitHub ще немає.");
            Package package = Manifest.Parse(json);
            // Reject bad paths now, before anything is installed.
            foreach (PackageFile file in package.client.Concat(package.server))
                Files.Inside(_copy.Folder, file.path);
            string newer = null;
            foreach (string dll in new[] { Path.Combine(_copy.Folder, Plugin("Client")), Host && _settings.ServerFolder != null ? Path.Combine(_settings.ServerFolder, Plugin("Server")) : null })
                if (dll != null && File.Exists(dll) && Version.TryParse(FileVersionInfo.GetVersionInfo(dll).FileVersion, out Version there)
                    && Version.TryParse(package.version, out Version published) && Three(there) > Three(published))
                    newer = Three(there).ToString();
            return new Status
            {
                Package = package,
                Installed = CanPlay,
                NewerByHand = newer,
                UpToDate = !CopyIsOld && Client.UpToDate(package.client)
                    && (!Host || (HostReady() && Server.UpToDate(package.server))),
                NewUpdater = package.updater != null && Version.TryParse(package.updater.version, out Version updater) && Three(updater) > Three(_version),
            };
        }

        public void Update(Package package)
        {
            if (Host)
                CheckServerFolder();
            if (CopyIsOld)
            {
                string game = _steam.Game ?? throw new UserException(
                    "Не знайшов TABG у Steam. Встанови гру в Steam, один раз запусти її і спробуй ще раз.");
                string build = _steam.GameBuild;
                _copy.Make(game, Log);
                _settings.GameBuild = build;
                _settings.Save();
            }

            long total = Client.Changed(package.client).Concat(Host ? Server.Changed(package.server) : new List<PackageFile>())
                .GroupBy(f => f.sha256).Sum(same => same.First().size);
            long done = 0;
            var fetched = new Dictionary<string, byte[]>();
            byte[] Download(PackageFile file)
            {
                // A map is the same file for the game and for the server.
                if (!fetched.TryGetValue(file.sha256, out byte[] data))
                {
                    data = Blob(file.sha256, n => Progress(done += n, total));
                    fetched[file.sha256] = data;
                }
                return data;
            }

            Log("Мод у копії гри, версія " + package.version);
            Client.Update(package.version, package.client, Download, Log);
            if (Host)
            {
                Log("Мод на сервері, версія " + package.version);
                InstallBepInEx();
                Server.Update(package.version, package.server, Download, Log);
                WarnAboutAntiCheat();
            }
            Log("Готово.");
        }

        /// <summary>One file of the package, checked.</summary>
        private byte[] Blob(string sha256, Action<long> received = null)
        {
            if (sha256 == null || sha256.Length != 64 || !sha256.All(Uri.IsHexDigit))
                throw new UserException("Опис оновлення пошкоджений. Спробуй за кілька хвилин.");
            byte[] data = _downloader.Get(_settings.BaseUrl + "files/" + sha256, received);
            if (data == null || Files.Sha256(data) != sha256)
                throw new UserException("Файл оновлення пошкоджений або ще не доїхав до GitHub. Спробуй за кілька хвилин.");
            return data;
        }

        public byte[] NewUpdater(Package package) => Blob(package.updater.sha256);

        /// <summary>
        /// The program of this name, brought up to date first. Without the manifest, when GitHub can't be reached, it is
        /// the one that is here already.
        /// </summary>
        public string Tool(string name, Package package)
        {
            string path = Path.Combine(_settings.Folder, "tools", name);
            ToolFile tool = package?.tools?.FirstOrDefault(t => t.name == name);
            if (tool == null)
                return File.Exists(path) ? path : throw new UserException("Не вдалося завантажити " + name + ". Натисни «Перевірити оновлення» і спробуй ще раз.");
            if (Files.IsSame(path, tool.sha256))
                return path;
            Log("Завантажую " + name);
            long done = 0;
            byte[] data = Blob(tool.sha256, n => Progress(done += n, tool.size));
            try
            {
                Files.WriteAtomic(path, data);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new UserException("Не вдалося оновити " + name + ". Якщо він відкритий, закрий його і спробуй ще раз.", e);
            }
            return path;
        }

        private bool HostReady() =>
            _settings.ServerFolder != null && Steam.IsServer(_settings.ServerFolder)
            && File.Exists(Path.Combine(_settings.ServerFolder, "BepInEx", "core", "BepInEx.Preloader.dll"))
            && File.Exists(Path.Combine(_settings.ServerFolder, "winhttp.dll"));

        private void CheckServerFolder()
        {
            if (_settings.ServerFolder == null || !Steam.IsServer(_settings.ServerFolder))
                throw new UserException("Вкажи папку сервера TABG: у ній лежить TABG.exe і папка TABG_Data.");
        }

        private void InstallBepInEx()
        {
            if (HostReady())
                return;
            Log("Встановлюю BepInEx 5.4.23.3 на сервер");
            byte[] zip = _downloader.Get(BepInExUrl);
            if (zip == null || Files.Sha256(zip) != BepInExSha256)
                throw new UserException("BepInEx завантажився пошкодженим або його більше немає на GitHub.");
            using (var archive = new ZipArchive(new MemoryStream(zip)))
                foreach (ZipArchiveEntry entry in archive.Entries.Where(e => !e.FullName.EndsWith("/")))
                    using (Stream stream = entry.Open())
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        Files.WriteAtomic(Path.Combine(_settings.ServerFolder, Path.Combine(entry.FullName.Split('/'))), memory.ToArray());
                    }
        }

        private void WarnAboutAntiCheat()
        {
            string path = Path.Combine(_settings.ServerFolder, "game_settings.txt");
            bool off = File.Exists(path) && File.ReadAllLines(path).Any(l =>
                l.Replace(" ", "").Equals("AntiCheat=false", StringComparison.OrdinalIgnoreCase));
            if (!off)
                Log("Увага: постав AntiCheat=false у game_settings.txt сервера, інакше гравці з модом не зайдуть.");
        }
    }
}
