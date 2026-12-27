using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace HungerGames.Updater
{
    /// <summary>A problem to show to the player as it is.</summary>
    public class UserException : Exception
    {
        public UserException(string message, Exception inner = null) : base(message, inner) { }
    }

    public static class Files
    {
        public static string Sha256(byte[] data)
        {
            using (var sha = SHA256.Create())
                return Hex(sha.ComputeHash(data));
        }

        public static string Sha256OfFile(string path)
        {
            using (var sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return Hex(sha.ComputeHash(stream));
        }

        private static string Hex(byte[] hash) => string.Concat(hash.Select(b => b.ToString("x2")));

        public static bool IsSame(string path, string sha256) =>
            File.Exists(path) && string.Equals(Sha256OfFile(path), sha256, StringComparison.OrdinalIgnoreCase);

        /// <summary>Write beside the target first, so that a crash can't leave half a file.</summary>
        public static void WriteAtomic(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".new";
            File.WriteAllBytes(temporary, data);
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
            File.Move(temporary, path);
        }

        /// <summary>
        /// The full path of a file named in the manifest. Only names inside BepInEx are allowed, so a
        /// bad manifest can't write anywhere else.
        /// </summary>
        public static string Inside(string root, string relative)
        {
            string[] parts = (relative ?? "").Split('/');
            bool ok = parts.Length >= 2 && parts[0] == "BepInEx" && parts.All(p =>
                p.Length > 0 && p.Trim(' ', '.') == p && p.IndexOfAny(new[] { '\\', ':', '*', '?', '"', '<', '>', '|' }) < 0 && !p.Any(char.IsControl));
            if (!ok)
                throw new UserException("В оновленні є файл із недозволеним шляхом: " + relative);
            return Path.Combine(root, Path.Combine(parts));
        }
    }
}
