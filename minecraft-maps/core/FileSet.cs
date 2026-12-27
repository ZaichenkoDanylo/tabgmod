using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HungerGames.Updater;

namespace HungerGames.MinecraftMaps
{
    /// <summary>The files of a world, wherever they lie: in a folder or in an archive. Names use '/'.</summary>
    public abstract class FileSet : IDisposable
    {
        // Real region files are far below this; it only stops archives that unpack to nonsense.
        private const long MostBytes = 1L << 30;

        public abstract IEnumerable<string> Names { get; }
        public abstract long Size(string name);
        protected abstract Stream Open(string name);
        public virtual void Dispose() { }

        public byte[] Read(string name)
        {
            if (Size(name) > MostBytes)
                throw new UserException("Файл у світі завеликий: " + name);
            using (Stream from = Open(name))
            {
                var to = new MemoryStream();
                var buffer = new byte[1 << 16];
                for (int n; (n = from.Read(buffer, 0, buffer.Length)) > 0;)
                {
                    to.Write(buffer, 0, n);
                    if (to.Length > MostBytes)
                        throw new UserException("Файл у світі завеликий: " + name);
                }
                return to.ToArray();
            }
        }

        /// <param name="temporary">An empty place for archives that Windows has to unpack.</param>
        public static FileSet Of(string path, string temporary)
        {
            if (Directory.Exists(path))
                return new Folder(path, null);
            if (!File.Exists(path))
                throw new UserException("Не бачу такого файлу: " + path);
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".dat" || extension == ".mca" || extension == ".mcr")
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(path));
                return new Folder(extension == ".dat" ? folder : Path.GetDirectoryName(folder) ?? folder, null);
            }
            var head = new byte[4];
            using (FileStream file = File.OpenRead(path))
                if (file.Read(head, 0, 4) < 4)
                    throw new UserException("Файл порожній або недозавантажений.");
            if (head[0] == 'P' && head[1] == 'K')
                try
                {
                    return new Zip(path);
                }
                catch (InvalidDataException e)
                {
                    throw new UserException("Архів пошкоджений. Спробуй завантажити його ще раз.", e);
                }
            if (head[0] == '<' || head[0] == '\n' && head[1] == '<')
                throw new UserException("Це не архів, а вебсторінка. Мабуть, замість карти завантажилася сторінка сайту.");
            return Unpack(path, temporary);
        }

        /// <summary>Windows 10 and 11 come with a program that knows .7z, .tar.gz and, in newer versions, .rar.</summary>
        private static FileSet Unpack(string path, string temporary)
        {
            string tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
            string advice = "Не вдалося розпакувати цей архів. Розпакуй його сам (7-Zip або WinRAR) і перетягни сюди папку світу.";
            if (!File.Exists(tar))
                throw new UserException(advice);
            var folder = new DirectoryInfo(Path.Combine(temporary, Guid.NewGuid().ToString("N")));
            folder.Create();
            try
            {
                var start = new ProcessStartInfo(tar, "-xf \"" + Path.GetFullPath(path) + "\" -C \"" + folder.FullName + "\"") { UseShellExecute = false, CreateNoWindow = true };
                using (Process process = Process.Start(start))
                {
                    if (!process.WaitForExit(300000))
                    {
                        process.Kill();
                        throw new UserException(advice);
                    }
                    if (process.ExitCode != 0)
                        throw new UserException(advice);
                }
                return new Folder(folder.FullName, folder);
            }
            catch
            {
                folder.Delete(true);
                throw;
            }
        }

        private sealed class Folder : FileSet
        {
            private readonly Dictionary<string, FileInfo> _files = new Dictionary<string, FileInfo>(StringComparer.Ordinal);
            private readonly DirectoryInfo _temporary;

            public Folder(string path, DirectoryInfo temporary)
            {
                _temporary = temporary;
                var root = new DirectoryInfo(path);
                Add(root, "", 0);
            }

            private void Add(DirectoryInfo folder, string prefix, int depth)
            {
                foreach (FileInfo file in folder.GetFiles())
                    _files[prefix + file.Name] = file;
                if (depth < 8)
                    foreach (DirectoryInfo sub in folder.GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0))
                        Add(sub, prefix + sub.Name + "/", depth + 1);
                if (_files.Count > 100000)
                    throw new UserException("У цій папці забагато файлів. Перетягни папку самого світу, де лежить level.dat.");
            }

            public override IEnumerable<string> Names => _files.Keys;
            public override long Size(string name) => _files[name].Length;
            protected override Stream Open(string name) => new FileStream(_files[name].FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            public override void Dispose()
            {
                try
                {
                    _temporary?.Delete(true);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Only a leftover in the temporary folder.
                }
            }
        }

        private sealed class Zip : FileSet
        {
            private readonly ZipArchive _zip;
            private readonly Dictionary<string, ZipArchiveEntry> _files = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);

            public Zip(string path)
            {
                _zip = ZipFile.OpenRead(path);
                // Some programs write '\'.
                foreach (ZipArchiveEntry entry in _zip.Entries)
                    _files[entry.FullName.Replace('\\', '/')] = entry;
            }

            public override IEnumerable<string> Names => _files.Keys;
            public override long Size(string name) => _files[name].Length;
            protected override Stream Open(string name) => _files[name].Open();
            public override void Dispose() => _zip.Dispose();
        }
    }
}
