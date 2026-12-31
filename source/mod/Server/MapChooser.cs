using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;

namespace HungerGames.Server
{
    /// <summary>Picks the mode and the map of a match: what the host named, or something that wasn't played lately.</summary>
    internal static class MapChooser
    {
        private static readonly System.Random Random = new System.Random();
        private static readonly string PlayedMaps = Path.Combine(Paths.ConfigPath, "hungergames.played.txt");
        private static readonly string PlayedModes = Path.Combine(Paths.ConfigPath, "hungergames.played-modes.txt");

        /// <summary>The maps that can be read, and what they are for.</summary>
        internal static Dictionary<string, MapStyle> Maps()
        {
            var maps = new Dictionary<string, MapStyle>();
            foreach (string id in MapFile.Ids())
            {
                try
                {
                    maps[id] = MapSpots.Load(id).Style;
                }
                catch (Exception e)
                {
                    ServerPlugin.Log.LogError("The map " + id + " can't be read: " + e.Message);
                }
            }
            maps[MapFile.Island] = MapStyle.HungerGames;
            maps[MapFile.Original] = MapStyle.Original;
            return maps;
        }

        /// <summary>
        /// For the host's program: a line for each mode that can be played, with its name. Not before the first match is
        /// prepared: the plugins of other modes load after this one, and until then they can't be seen.
        /// </summary>
        private static void WriteModes(Dictionary<string, MapStyle> maps)
        {
            try
            {
                File.WriteAllLines(Path.Combine(Paths.ConfigPath, "hungergames.modes.txt"),
                    Choice.Playable(maps, HasPlugin).Select(m => m.Id + " = " + m.Title), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogWarning("The list of modes can't be saved: " + e.Message);
            }
        }

        private static bool HasPlugin(string id) => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(id);

        /// <param name="layout">Null on the game's own map, where this mod does nothing.</param>
        internal static ArenaConfig Pick(out ILayout layout, out Choice choice)
        {
            // Changes in the file count from the next match on, without a restart.
            ServerPlugin.Instance.Config.Reload();
            Dictionary<string, MapStyle> maps = Maps();
            WriteModes(maps);
            choice = Choice.Of(maps, HasPlugin, ServerPlugin.ModeName.Value, ServerPlugin.ModesFrom.Value, ServerPlugin.Map.Value, ServerPlugin.RandomFrom.Value,
                Read(PlayedModes), Read(PlayedMaps), Random, ServerPlugin.Log.LogWarning);
            layout = null;
            if (choice.Mode.Maps == MapStyle.Original)
                return new ArenaConfig { Mode = choice.Mode.Id, Map = choice.Map };
            bool island = choice.Map == MapFile.Island;
            int seed = ServerPlugin.Seed.Value != 0 ? ServerPlugin.Seed.Value : Random.Next(1, int.MaxValue);
            layout = island ? (ILayout)new Arena(seed) : MapSpots.Load(choice.Map);
            return new ArenaConfig
            {
                Mode = choice.Mode.Id,
                Map = choice.Map,
                Hash = island ? 0 : MapFile.Hash(choice.Map),
                Seed = seed,
                Centre = new V3(ServerPlugin.CentreX.Value, ServerPlugin.CentreY.Value, ServerPlugin.CentreZ.Value),
            };
        }

        /// <summary>A match of this began.</summary>
        internal static void Remember(Choice choice)
        {
            Save(PlayedModes, choice.ModePool, choice.Mode.Id);
            Save(PlayedMaps, choice.MapPool, choice.Map);
        }

        private static List<string> Read(string file)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllLines(file).Where(l => l.Length > 0).ToList() : new List<string>();
            }
            catch (IOException)
            {
                return new List<string>();
            }
        }

        private static void Save(string file, List<string> pool, string now)
        {
            List<string> played = Read(file);
            Rotation.Played(played, pool, now);
            try
            {
                File.WriteAllLines(file, played);
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogWarning("What was played can't be saved: " + e.Message);
            }
        }
    }
}
