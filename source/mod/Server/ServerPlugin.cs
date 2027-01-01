using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using Landfall.Network.GameModes;

namespace HungerGames.Server
{
    [BepInPlugin("hungergames.server", "Hunger Games Server", "3.28.2")]
    public sealed class ServerPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> SoloTest, KickWithoutMod, Spectate;
        internal static ConfigEntry<int> Seed, ChestItems, Respawns;
        internal static ConfigEntry<float> ZoneStart, CentreX, CentreY, CentreZ, Freeze, Grace, Shrink, Hold, ZoneDamage, ZoneDamageMore, CentreRefill;
        internal static ConfigEntry<WeaponSet> Weapons;
        internal static ConfigEntry<string> Map, RandomFrom, ModeName, ModesFrom;
        internal static ServerPlugin Instance;

        /// <summary>
        /// The id of the mode this match is played in; for the plugins of other modes. Set when the server makes its room,
        /// at the end of the constructor of GameRoom, and so known before anyone joins.
        /// </summary>
        public static string ModeId { get; internal set; } = "";

        internal static ServerClient Server;

        /// <summary>
        /// For the plugins of other modes, on the server's main thread: brings back every dead player who is still here.
        /// On this mod's maps at random places inside the zone, on the game's own map around this point.
        /// </summary>
        /// <returns>How many came back; 0 also in the final zone of this mod's maps, which has no safe place left.</returns>
        public static int ReviveEveryone(UnityEngine.Vector3 near)
        {
            try
            {
                return Revival.Everyone(Server, near);
            }
            catch (Exception e)
            {
                Log.LogError("Bringing everyone back: " + e);
                return 0;
            }
        }

        /// <summary>
        /// Random points on the ground of this match's map, inside its zone, where something 1.2 m wide and 2.2 m high can stand.
        /// Empty on the game's own map and on converted CS2 maps.
        /// </summary>
        public static List<UnityEngine.Vector3> FreePlaces(int count)
        {
            try
            {
                return Match.Current != null ? Match.Current.FreePlaces(count) : new List<UnityEngine.Vector3>();
            }
            catch (Exception e)
            {
                Log.LogError("Looking for free places: " + e);
                return new List<UnityEngine.Vector3>();
            }
        }

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            MapFile.Folder = System.IO.Path.Combine(Paths.PluginPath, MapFile.FolderName);
            SoloTest = Config.Bind("Test", "SoloTest", false, "One player is enough to start, and the match doesn't end while that player lives. For trying the map alone.");
            KickWithoutMod = Config.Bind("General", "KickWithoutMod", true, "Kick players who don't have the client mod: they would fall into the sea, because they have no arena.");
            Spectate = Config.Bind("General", "Spectators", true, "Whoever is out for good watches the others until the match ends, in every mode but the races. false: they go back to the menu, as in the plain game.");
            Weapons = Config.Bind("General", "Weapons", WeaponSet.Mixed, "Mixed: all weapons of the game. Medieval: only melee weapons, bows and crossbows, like in Minecraft. The Standard mode always has the game's own loot. Classic: all weapons of the game, but none of the new ones from HungerGames.Weapons.");
            ModeName = Config.Bind("Modes", "Mode", "Random", "Random: another mode every match, if there are more. Or the name of one mode: " + string.Join(", ", System.Linq.Enumerable.Select(ModeInfo.All, m => m.Id)) + ". A mode is played only on maps made for it, so a map that doesn't fit is replaced. A change counts from the next match on.");
            ModesFrom = Config.Bind("Modes", "RandomFrom", "", "Which modes Random picks from, with commas between them. Empty: all of them.");
            Map = Config.Bind("Maps", "Map", "Random", "Random: another map every match, without repeats until all were played. Or the name of one map, which is a file name in BepInEx/plugins/HungerGames.Maps without .hgmap, for example SurvivalGames4 or CatchingFire. Island is the mod's own round island, TABG the game's own map. A change counts from the next match on.");
            RandomFrom = Config.Bind("Maps", "RandomFrom", "", "Which maps Random picks from, with commas between them. Empty: all of them.");
            CentreRefill = Config.Bind("Loot", "CentreRefillSeconds", 120f, "How often the chests in the middle fill up again, counted from the start. 0: never.");
            ChestItems = Config.Bind("Loot", "ItemsPerChest", 3, "How many things a chest holds, 1 to 8. The first is always a weapon; ammunition for guns comes on top.");
            Seed = Config.Bind("Arena", "Seed", 2026, "Only for Island. Another number gives other hills, trees and loot spots. 0 picks a new one for every match.");
            CentreX = Config.Bind("Arena", "CentreX", 64f, "Keep CentreX and CentreZ at 64 + a multiple of 128, so that loot in the middle is always loaded.");
            CentreY = Config.Bind("Arena", "CentreY", 220f, "Height of the arena's ground.");
            CentreZ = Config.Bind("Arena", "CentreZ", -1600f, "The arena floats over the sea, away from the game's island.");
            ZoneStart = Config.Bind("Arena", "ZoneStartRadius", 0f, "Radius of the zone at the start, in metres. 0: the whole map (147 to 216, depending on the map). About 130 suits two to four players.");
            Freeze = Config.Bind("Timing", "FreezeSeconds", 10f, "How long players wait on their pedestals, inside the glass.");
            Grace = Config.Bind("Timing", "GraceSeconds", 75f, "From the start until the zone first shrinks.");
            Shrink = Config.Bind("Timing", "ShrinkSeconds", 35f, "How long one shrink takes.");
            Hold = Config.Bind("Timing", "HoldSeconds", 30f, "The pause between two shrinks.");
            ZoneDamage = Config.Bind("Timing", "ZoneDamagePerSecond", 4f, "Damage outside the zone while it shrinks for the first time. Players have 100 health.");
            Respawns = Config.Bind("Respawn", "Respawns", 1, "How often each player comes back to life in the HungerGames mode, 0 to 10: at a random place inside the zone, away from the others, with nothing in their hands. Not once the zone has stopped shrinking.");
            ZoneDamageMore = Config.Bind("Timing", "ZoneDamageGrowth", 3f, "How much more damage per second each further shrink brings: with 4 and 3 it is 4, 7, 10, 13. 0: always the same.");
            BringUpToDate(Config, (Freeze, 20f), (Grace, 120f), (Shrink, 45f), (Hold, 50f));

            new Harmony("hungergames.server").PatchAll(Assembly.GetExecutingAssembly());
            Logger.LogInfo("Hunger Games server mod is ready. Maps: " + string.Join(", ", MapFile.Ids()) + ", " + MapFile.Island + ".");
        }

        /// <summary>The file keeps every value it was once made with. Those that were never changed get today's defaults, once.</summary>
        private static void BringUpToDate(ConfigFile file, params (ConfigEntry<float> Entry, float Old)[] changed)
        {
            ConfigEntry<int> version = file.Bind("General", "SettingsVersion", 0, "Kept by the mod, so that it changes old default values only once. Leave it.");
            if (version.Value < 1)
                foreach (var (entry, old) in changed)
                    if (entry.Value == old)
                        entry.Value = (float)entry.DefaultValue;
            version.Value = 1;
        }
    }

    public enum WeaponSet { Mixed, Medieval, Classic }

    /// <summary>The server's room is made anew for every match, and the mod's match with it.</summary>
    [HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class RoomCreated
    {
        /// <summary>What is about to be played on the game's own map; noted as played when it begins.</summary>
        internal static Choice Upcoming;

        private static void Postfix(GameRoom __instance, ServerClient server)
        {
            FieldInfo field = AccessTools.Field(typeof(GameRoom), "m_GameSettings");
            object settings = field.GetValue(__instance);
            if (((GameSettings)settings).GameMode != GameMode.BattleRoyale)
            {
                ServerPlugin.Log.LogWarning("GameMode isn't BattleRoyale in game_settings.txt, so the arena is off.");
                return;
            }
            ServerPlugin.Server = server;
            // The match before went with its scene.
            Match.Current = null;
            Spectators.Current = null;
            ArenaConfig config = MapChooser.Pick(out ILayout layout, out Choice choice);
            ServerPlugin.ModeId = choice.Mode.Id;
            Upcoming = null;
            if (ServerPlugin.SoloTest.Value)
            {
                Set(settings, "PlayersBeforeStarting", 1);
                Set(settings, "UseTimedForceStart", false);
            }
            if (layout == null)
            {
                // The room keeps the host's own settings and the game does the rest.
                field.SetValue(__instance, settings);
                Upcoming = choice;
                if (ServerPlugin.Spectate.Value && choice.Mode.Spectators)
                    server.gameObject.AddComponent<Spectators>().Init(server, null);
                if (choice.Mode.OldWeaponsOnly || ServerPlugin.Weapons.Value != WeaponSet.Mixed)
                    LootTable.WithoutNewWeapons();
                ServerPlugin.Log.LogInfo("Mode " + choice.Mode.Id + " on the game's own map.");
                return;
            }
            Set(settings, "AllowRespawnMinigame", false);
            Set(settings, "AllowSpectating", true);
            Set(settings, "UseSouls", false);
            Set(settings, "Use_Ring", false);
            Set(settings, "CarSpawnRate", 0f);
            Set(settings, "Respawns", false);
            int pedestals = layout.Starts.Count;
            if (((GameSettings)settings).MaxPlayers > pedestals)
                Set(settings, "MaxPlayers", pedestals);
            field.SetValue(__instance, settings);
            Match match = server.gameObject.AddComponent<Match>();
            match.Init(server, config, layout, choice);
            if (ServerPlugin.Spectate.Value && choice.Mode.Spectators)
                server.gameObject.AddComponent<Spectators>().Init(server, match);
        }

        private static void Set(object settings, string property, object value)
        {
            MethodInfo setter = AccessTools.PropertySetter(typeof(GameSettings), property);
            if (setter == null)
                ServerPlugin.Log.LogWarning("This server has no setting called " + property + ".");
            else
                setter.Invoke(settings, new[] { value });
        }
    }

    /// <summary>No plane: everyone goes to a pedestal.</summary>
    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.RunStart))]
    internal static class StartOnPedestals
    {
        private static bool Prefix(BattleRoyaleGameMode __instance)
        {
            if (Match.Current == null)
            {
                if (RoomCreated.Upcoming != null)
                    MapChooser.Remember(RoomCreated.Upcoming);
                RoomCreated.Upcoming = null;
                return true;
            }
            AccessTools.PropertySetter(typeof(TABGBaseGameMode), "MatchStartTime").Invoke(__instance, new object[] { UnityEngine.Time.unscaledTime });
            Match.Current.Begin();
            return false;
        }
    }

    /// <summary>A team counts as beaten when all of it is dead; not if one of them comes back.</summary>
    [HarmonyPatch(typeof(GameStats), nameof(GameStats.KillPlayer))]
    internal static class SomeComeBack
    {
        private static bool Prefix(TABGPlayerServer player, bool didLeave, ref byte placement, ref bool __result)
        {
            if (Match.Current == null)
                return true;
            if (didLeave)
            {
                Match.Current.Left(player);
                return true;
            }
            if (!Match.Current.Died(player))
                return true;
            player.Kill();
            placement = byte.MaxValue;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameRoom), nameof(GameRoom.TickCountDown))]
    internal static class WaitForTheMap
    {
        private static bool Prefix(GameRoom __instance) => Match.Current == null || Match.Current.Room != __instance || !Match.Current.HoldCountdown();
    }

    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.GetNewSpawnPoint))]
    internal static class SpawnOnPedestal
    {
        private static bool Prefix(TABGPlayerServer player, ref SpawnPointWrapper __result)
        {
            if (Match.Current == null || !Match.Current.Running || player == null)
                return true;
            __result = Match.Current.SpawnPoint(player);
            return false;
        }
    }

    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.CanApplyDamage))]
    internal static class NoDamageInCages
    {
        private static void Postfix(ref bool __result)
        {
            if (Match.Current != null && Match.Current.Running && Match.Current.State.Phase == Phase.Freeze)
                __result = false;
        }
    }

    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.CheckGameState))]
    internal static class SoloTestGoesOn
    {
        private static bool Prefix(GameState state, GameRoom ___m_GameRoom)
        {
            return !(ServerPlugin.SoloTest.Value && state == GameState.Started && ___m_GameRoom.CurrentGameStats.GetAliveTeams() == 1);
        }
    }

    [HarmonyPatch(typeof(RoomInitRequestCommand), nameof(RoomInitRequestCommand.Run))]
    internal static class PlayerAccepted
    {
        private static void Postfix(ServerClient world, byte playerID)
        {
            if (Match.Current != null && world.GameRoomReference?.FindPlayer(playerID) != null)
                Match.Current.PlayerAccepted(playerID);
        }
    }

    [HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerLoaded
    {
        private static void Postfix(byte playerID)
        {
            if (Match.Current != null)
                Match.Current.PlayerLoaded(playerID);
        }
    }

    [HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class MessagesFromClients
    {
        private static bool Prefix(ServerPackage networkEvent)
        {
            if (Match.Current == null || (byte)networkEvent.Code != Protocol.EventCode)
                return true;
            try
            {
                Match.Current.Message(networkEvent.SenderPlayerID, networkEvent.Buffer);
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogWarning("Bad message from player " + networkEvent.SenderPlayerID + ": " + e.Message);
            }
            return false;
        }
    }
}
