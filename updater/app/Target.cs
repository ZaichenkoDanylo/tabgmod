using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HungerGames.Updater
{
    /// <summary>A folder that the mod is installed in: the modded copy of the game, or the server.</summary>
    public sealed class Target
    {
        private sealed class Installed
        {
            public string version { get; set; }
            public List<string> files { get; set; } = new List<string>();
        }

        private readonly string _folder, _process, _busy;

        public Target(string folder, string process, string busy)
        {
            _folder = folder;
            _process = process;
            _busy = busy;
        }

        private string StatePath => Path.Combine(_folder, "BepInEx", "hungergames-installed.json");

        private Installed Load()
        {
            try
            {
                Installed state = new JavaScriptSerializer().Deserialize<Installed>(File.ReadAllText(StatePath));
                if (state?.files != null)
                    return state;
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException)
            {
            }
            return new Installed();
        }

        private void Save(string version, IEnumerable<string> files)
        {
            var state = new Installed { version = version, files = files.Distinct().ToList() };
            Files.WriteAtomic(StatePath, Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(state)));
        }

        /// <summary>The files that are missing here or differ from the package.</summary>
        public List<PackageFile> Changed(List<PackageFile> wanted) =>
            wanted.Where(f => !Files.IsSame(Files.Inside(_folder, f.path), f.sha256)).ToList();

        /// <summary>What an earlier version installed and the package no longer has.</summary>
        private List<string> Obsolete(List<PackageFile> wanted) =>
            Load().files.Except(wanted.Select(f => f.path), StringComparer.OrdinalIgnoreCase)
                .Where(p => File.Exists(Files.Inside(_folder, p))).ToList();

        public bool UpToDate(List<PackageFile> wanted) => Changed(wanted).Count == 0 && Obsolete(wanted).Count == 0;

        /// <summary>Everything is downloaded and checked before the first file here changes.</summary>
        public void Update(string version, List<PackageFile> wanted, Func<PackageFile, byte[]> download, Action<string> log)
        {
            List<PackageFile> changed = Changed(wanted);
            List<string> obsolete = Obsolete(wanted);
            if (changed.Count + obsolete.Count > 0)
                CheckNotRunning();
            var data = changed.ToDictionary(f => f, download);
            if (changed.Count + obsolete.Count > 0)
                CheckNotRunning();
            try
            {
                // Remember old and new files first: if this stops halfway, the next run still knows what is ours.
                Save("", Load().files.Concat(wanted.Select(f => f.path)));
                foreach (PackageFile file in changed)
                {
                    Files.WriteAtomic(Files.Inside(_folder, file.path), data[file]);
                    log("  + " + file.path);
                }
                foreach (string path in obsolete)
                {
                    File.Delete(Files.Inside(_folder, path));
                    log("  - " + path);
                }
                Save(version, wanted.Select(f => f.path));
            }
            catch (UnauthorizedAccessException e)
            {
                throw new UserException("Windows не дає змінити файли в папці " + _folder + ". " + _busy, e);
            }
            catch (IOException e)
            {
                throw new UserException("Не вдалося записати файли в папку " + _folder + ". " + _busy + "\n" + e.Message, e);
            }
        }

        private void CheckNotRunning()
        {
            string root = Path.GetFullPath(_folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            foreach (Process process in Process.GetProcessesByName(_process))
                using (process)
                {
                    bool here = true;
                    try
                    {
                        here = process.MainModule.FileName.StartsWith(root, StringComparison.OrdinalIgnoreCase);
                    }
                    catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException || e is NullReferenceException)
                    {
                        // Can't see where it runs from, so take it for ours.
                    }
                    if (here)
                        throw new UserException(_busy);
                }
        }
    }
}
