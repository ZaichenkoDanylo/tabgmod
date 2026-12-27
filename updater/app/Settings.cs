using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace HungerGames.Updater
{
    /// <summary>What the program remembers between runs, in %APPDATA%\TabgHungerGames\settings.json.</summary>
    public sealed class Settings
    {
        /// <summary>Where updates come from. A "Source" in settings.json overrides it.</summary>
        public const string DefaultSource = "https://raw.githubusercontent.com/ZaichenkoDanylo/tabgmod/main/update/";

        public string Source { get; set; }
        /// <summary>This computer also has the dedicated server, so update that too.</summary>
        public bool? Host { get; set; }
        public string ServerFolder { get; set; }
        /// <summary>Steam's build of TABG that the modded copy was made from.</summary>
        public string GameBuild { get; set; }

        private string _folder;

        [ScriptIgnore]
        public string Folder => _folder;

        [ScriptIgnore]
        public string BaseUrl => (string.IsNullOrWhiteSpace(Source) ? DefaultSource : Source).TrimEnd('/') + "/";

        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TabgHungerGames");

        public static Settings Load(string folder)
        {
            Settings settings = null;
            try
            {
                settings = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(Path.Combine(folder, "settings.json")));
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException)
            {
                // First run, or a damaged file: start over.
            }
            settings = settings ?? new Settings();
            settings._folder = folder;
            return settings;
        }

        public void Save()
        {
            Directory.CreateDirectory(_folder);
            Files.WriteAtomic(Path.Combine(_folder, "settings.json"), Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(this)));
        }
    }
}
