using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames
{
    /// <summary>
    /// What both sides have to know about a way to play. What happens in it is a class of the server,
    /// see Server/Modes. A new mode is an entry here and a class there.
    /// </summary>
    public sealed class ModeInfo
    {
        public string Id { get; private set; }
        /// <summary>For players and the host.</summary>
        public string Title { get; private set; }
        /// <summary>The maps it is played on.</summary>
        public MapStyle Maps { get; private set; }
        /// <summary>Players wait for the start in glass tubes.</summary>
        public bool Cages { get; private set; }
        /// <summary>Only there if the server has this plugin, which then does all the work; this mod steps aside. Null: always there.</summary>
        public string Plugin { get; private set; }
        /// <summary>None of the weapons that HungerGames.Weapons adds, whatever the host chose.</summary>
        public bool OldWeaponsOnly { get; private set; }
        /// <summary>Not tried in the game yet: it comes only when the host names it, alone or in the list, never by chance.</summary>
        public bool OnlyNamed { get; private set; }
        /// <summary>Whoever is out for good may stay and watch.</summary>
        public bool Spectators { get; private set; } = true;

        public static readonly ModeInfo[] All =
        {
            new ModeInfo { Id = "HungerGames", Title = "Голодні ігри", Maps = MapStyle.HungerGames, Cages = true },
            new ModeInfo { Id = "Scattered", Title = "Вільний бій", Maps = MapStyle.Scattered },
            // The game as it is, with the host's game_settings.txt. This mod does nothing in it.
            new ModeInfo { Id = "Standard", Title = "Стандартний TABG", Maps = MapStyle.Original, OldWeaponsOnly = true },
            new ModeInfo { Id = "StandardPlus", Title = "Стандарт+", Maps = MapStyle.Original, Plugin = "hungergames.tablet" },
            new ModeInfo { Id = "Race", Title = "Перегони", Maps = MapStyle.Original, Plugin = "hungergames.race", OnlyNamed = true, Spectators = false },
        };

        public static ModeInfo Find(string id) => All.FirstOrDefault(m => m.Id == id);
    }

    /// <summary>The mode and the map of a match, chosen by what the host set. Pure, so it can be tested.</summary>
    public sealed class Choice
    {
        public ModeInfo Mode;
        public string Map;
        /// <summary>What was in the shuffle; the next match goes on with these.</summary>
        public List<string> ModePool, MapPool;

        /// <summary>The modes that can be played with these maps and plugins.</summary>
        public static List<ModeInfo> Playable(Dictionary<string, MapStyle> maps, Func<string, bool> plugin) =>
            ModeInfo.All.Where(m => maps.ContainsValue(m.Maps) && (m.Plugin == null || plugin(m.Plugin))).ToList();

        /// <param name="maps">Every map that is there, and what it is for.</param>
        /// <param name="plugin">Tells whether the server has a plugin.</param>
        public static Choice Of(Dictionary<string, MapStyle> maps, Func<string, bool> plugin, string mode, string modesFrom, string map, string mapsFrom,
            List<string> playedModes, List<string> playedMaps, Random random, Action<string> warn)
        {
            List<string> all = maps.Keys.ToList();
            List<string> modes = Playable(maps, plugin).Select(m => m.Id).ToList();
            string namedMap = Named(all, map, "map", warn);
            string namedMode = Named(modes, mode, "mode with a map for it", warn);
            List<string> mapPool = Rotation.Pool(all, mapsFrom, name => warn("[Maps] RandomFrom names a map that isn't there: " + name));
            List<string> modePool;
            if (namedMode != null)
                modePool = new List<string> { namedMode };
            else
            {
                List<string> usual = modes.Where(m => !ModeInfo.Find(m).OnlyNamed).ToList();
                modePool = string.IsNullOrWhiteSpace(modesFrom) ? usual : Rotation.Pool(modes, modesFrom, name => warn("[Modes] RandomFrom names a mode that isn't there or has no map: " + name));
                // The maps the host asked for decide which modes can come. A map named outright counts for more than the list of modes.
                bool Possible(string m) => namedMap != null ? Fits(m, maps[namedMap]) : mapPool.Any(p => Fits(m, maps[p]));
                List<string> possible = usual.Where(Possible).ToList();
                List<string> both = modePool.Where(Possible).ToList();
                if (both.Count > 0)
                    modePool = both;
                else if (namedMap != null)
                    modePool = possible;
            }
            string chosen = Rotation.Next(modePool, playedModes, random);

            List<string> fitting = mapPool.Where(m => Fits(chosen, maps[m])).ToList();
            if (fitting.Count == 0)
            {
                if (namedMap == null)
                    warn("No map in [Maps] RandomFrom is for the mode " + chosen + ". Taking any that is.");
                fitting = all.Where(m => Fits(chosen, maps[m])).ToList();
            }
            if (namedMap != null && !Fits(chosen, maps[namedMap]))
            {
                warn("The map " + namedMap + " is not for the mode " + chosen + ". Taking another.");
                namedMap = null;
            }
            return new Choice { Mode = ModeInfo.Find(chosen), Map = namedMap ?? Rotation.Next(fitting, playedMaps, random), ModePool = modePool, MapPool = fitting };
        }

        private static bool Fits(string mode, MapStyle map) => ModeInfo.Find(mode).Maps == map;

        /// <summary>Null for Random, or if there is no such thing.</summary>
        private static string Named(List<string> all, string wanted, string what, Action<string> warn)
        {
            wanted = (wanted ?? "").Trim();
            if (wanted.Length == 0 || wanted.Equals("Random", StringComparison.OrdinalIgnoreCase))
                return null;
            string found = Rotation.Find(all, wanted);
            if (found == null)
                warn("There is no " + what + " called \"" + wanted + "\". There are: " + string.Join(", ", all) + ". Taking a random one.");
            return found;
        }
    }
}
