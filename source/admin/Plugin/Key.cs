using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace HungerGames.Admin
{
    /// <summary>
    /// How the server knows its owner without a password: it keeps a random key in the Windows user's own folder, and the
    /// game that the same user plays on the same computer reads it there. The key itself is never sent. The server sends
    /// random bytes instead, and only who has the key can answer them.
    /// </summary>
    public static class Key
    {
        public const int Length = 32;
        private static readonly byte[] Purpose = Encoding.ASCII.GetBytes("TABG admin panel 1");

        public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TabgHungerGames", "admin.key");

        public static byte[] Random()
        {
            var bytes = new byte[Length];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            return bytes;
        }

        /// <summary>Null if there is no key here, or it is damaged.</summary>
        public static byte[] Read(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;
                byte[] key = Convert.FromBase64String(File.ReadAllText(path).Trim());
                return key.Length == Length ? key : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                return null;
            }
        }

        /// <summary>On the server: the key, made anew if there is none.</summary>
        public static byte[] ReadOrMake(string path)
        {
            byte[] key = Read(path);
            if (key != null)
                return key;
            key = Random();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Convert.ToBase64String(key));
            return key;
        }

        public static byte[] Answer(byte[] key, byte[] question)
        {
            using (var hmac = new HMACSHA256(key))
                return hmac.ComputeHash(Purpose.Concat(question).ToArray());
        }

        public static bool Fits(byte[] key, byte[] question, byte[] answer)
        {
            if (key == null || question == null || question.Length != Length || answer == null)
                return false;
            byte[] right = Answer(key, question);
            if (answer.Length != right.Length)
                return false;
            int differ = 0;
            for (int i = 0; i < right.Length; i++)
                differ |= right[i] ^ answer[i];
            return differ == 0;
        }
    }
}
