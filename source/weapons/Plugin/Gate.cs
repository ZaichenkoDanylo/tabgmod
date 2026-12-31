using System.Collections.Generic;
using System.Linq;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>
    /// The server asks every player for the version of this plugin, and lets go of those who don't answer: their game
    /// doesn't know the new weapons and would break as soon as one lies near them.
    /// </summary>
    public static class Gate
    {
        /// <summary>Raise it when weapons are added or their messages change.</summary>
        public const byte Version = 9;
        private const byte Ask = 3, Answer = 4;
        // Counted from when the player's game has loaded: it can't answer while loading.
        private const float Patience = 10f;

        private static readonly Dictionary<byte, float> Waiting = new Dictionary<byte, float>();

        public static byte[] WriteAsk() => new[] { Ask, Version };
        public static byte[] WriteAnswer() => new[] { Answer, Version };
        public static bool IsAsk(byte[] data) => data != null && data.Length == 2 && data[0] == Ask;
        public static bool IsAnswer(byte[] data) => data != null && data.Length == 2 && data[0] == Answer;

        /// <summary>A new room: the numbers of players begin anew.</summary>
        internal static void Clear() => Waiting.Clear();

        internal static void Accepted(ServerClient server, byte player)
        {
            Waiting[player] = float.MaxValue;
            server.SendMessageToClients((EventCode)Catch.EventCode, WriteAsk(), player, true);
        }

        internal static void Loaded(byte player)
        {
            if (Waiting.ContainsKey(player))
                Waiting[player] = Time.unscaledTime + Patience;
        }

        internal static void Answered(byte player, byte version)
        {
            if (version != Version)
                Plugin.Log.LogWarning("Player " + player + " has version " + version + " of the weapons, but this server needs " + Version + ".");
            else if (Waiting.Remove(player))
                Plugin.Log.LogInfo("Player " + player + " has the weapons.");
        }

        /// <summary>In a player's game.</summary>
        internal static void Asked(byte version)
        {
            ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, WriteAnswer(), true);
            if (version != Version)
                Plugin.Log.LogError("The server has version " + version + " of the weapons, this is " + Version + ". Update the mod.");
        }

        internal static void Watch(ServerClient server)
        {
            if (Waiting.Count == 0)
                return;
            foreach (byte index in Waiting.Where(w => Time.unscaledTime > w.Value).Select(w => w.Key).ToList())
            {
                Waiting.Remove(index);
                TABGPlayerServer player = server.GameRoomReference?.FindPlayer(index);
                if (player == null || player.Bot)
                    continue;
                Plugin.Log.LogWarning(player.PlayerName + " doesn't have the weapons plugin (or has another version).");
                if (Plugin.KickWithoutWeapons.Value)
                    PlayerKickCommand.Run(player, server, default(KickReason));
            }
        }
    }

    [HarmonyPatch(typeof(RoomInitRequestCommand), nameof(RoomInitRequestCommand.Run))]
    internal static class AskWhoComes
    {
        private static void Postfix(ServerClient world, byte playerID)
        {
            if (world.GameRoomReference?.FindPlayer(playerID) != null)
                Gate.Accepted(world, playerID);
        }
    }

    [HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerHasLoaded
    {
        private static void Postfix(byte playerID) => Gate.Loaded(playerID);
    }

    [HarmonyPatch(typeof(ServerClient), "Update")]
    internal static class WatchTheGate
    {
        private static void Postfix(ServerClient __instance) => Gate.Watch(__instance);
    }
}
