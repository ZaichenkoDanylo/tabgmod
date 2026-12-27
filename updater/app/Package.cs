using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace HungerGames.Updater
{
    public sealed class PackageFile
    {
        /// <summary>Where it goes, from the game's or the server's folder, with "/".</summary>
        public string path { get; set; }
        /// <summary>Also the file's name in the repository's update/files.</summary>
        public string sha256 { get; set; }
        public long size { get; set; }
    }

    public sealed class UpdaterFile
    {
        public string version { get; set; }
        public string sha256 { get; set; }
    }

    /// <summary>A separate program that makes maps.</summary>
    public sealed class ToolFile
    {
        public string name { get; set; }
        public string sha256 { get; set; }
        public long size { get; set; }
    }

    public sealed class Package
    {
        public string version { get; set; }
        public string notes { get; set; }
        public List<PackageFile> client { get; set; } = new List<PackageFile>();
        public List<PackageFile> server { get; set; } = new List<PackageFile>();
        public UpdaterFile updater { get; set; }
        public List<ToolFile> tools { get; set; } = new List<ToolFile>();
    }

    /// <summary>manifest.json in the update folder.</summary>
    public sealed class Manifest
    {
        public const int SupportedFormat = 1;

        public int format { get; set; }
        public Package package { get; set; }

        public static Package Parse(byte[] json)
        {
            Manifest manifest;
            try
            {
                manifest = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Manifest>(Encoding.UTF8.GetString(json));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                throw new UserException("Опис оновлення пошкоджений. Спробуй за кілька хвилин.", e);
            }
            if (manifest == null || manifest.format < 1)
                throw new UserException("Опис оновлення пошкоджений. Спробуй за кілька хвилин.");
            if (manifest.format > SupportedFormat)
                throw new UserException("Ця програма застара для нового оновлення. Завантаж її заново з GitHub.");
            Package result = manifest.package;
            if (result?.version == null || result.client == null || result.server == null)
                throw new UserException("Опис оновлення пошкоджений. Спробуй за кілька хвилин.");
            return result;
        }
    }
}
