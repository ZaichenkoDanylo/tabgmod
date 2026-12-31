using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Admin
{
    /// <summary>
    /// A panel for the owner of the server: pick a player, pick a punishment. The same file for the server and for every
    /// player. The server alone decides who the owner is (see <see cref="Key"/>), so having this file gives nobody any power.
    /// The jar, the throw and the curses are those of the tablet plugin.
    /// </summary>
    [BepInPlugin("hungergames.admin", "Hunger Games Admin", "1.0.0")]
    [BepInDependency("hungergames.tablet")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<KeyCode> PanelKey;
        internal static ConfigEntry<string> StampText;
        internal static ConfigEntry<bool> Announce;
        internal static ConfigEntry<float> JarSeconds, SlapDamage;

        private void Awake()
        {
            Log = Logger;
            PanelKey = Config.Bind("Panel", "Key", KeyCode.F8, "In a player's game: opens the panel, if the server knows this player as its owner.");
            StampText = Config.Bind("Punishments", "StampText", "БИДЛО", "On the server: what stands above the head of a branded player.");
            Announce = Config.Bind("Punishments", "Announce", true, "On the server: everyone reads who was punished and how. false: only the punished player.");
            JarSeconds = Config.Bind("Punishments", "JarSeconds", 30f, "On the server: how long the jar stays closed, 5 to 60.");
            SlapDamage = Config.Bind("Punishments", "SlapDamage", 15f, "On the server: damage of a slap, 0 to 90. It never kills.");
            var harmony = new Harmony("hungergames.admin");
            foreach (Type type in Types())
            {
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    // The player's game has no server in it, so half of these can only work on one side.
                    Logger.LogInfo(type.Name + " is off here: " + e.Message);
                }
            }
            Logger.LogInfo("Hunger Games admin panel is ready.");
        }

        private static Type[] Types()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null).ToArray();
            }
        }

        private void Update() => Client.Update();

        private void OnGUI() => Client.Draw();
    }

    [HarmonyPatch(typeof(ServerConnector), "OnEvent")]
    internal static class PlayerHears
    {
        private static bool Prefix(ClientPackage clientPackage)
        {
            if ((byte)clientPackage.Code != Message.EventCode)
                return true;
            try
            {
                Client.Hear(clientPackage.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PhotonServerHandler), "Awake")]
    internal static class PlayerEntersMatch
    {
        private static void Prefix() => Client.Clear();
    }

    /// <summary>While the panel is open the game frees the mouse and neither shoots nor turns, as with its own menus.</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.IsInterface))]
    internal static class PanelTakesMouse
    {
        private static void Postfix(ref bool __result) => __result |= Panel.Open;
    }

    [HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class ServerOpensRoom
    {
        private static void Prefix() => Server.NewRoom();
    }

    /// <summary>The panel's own messages, and the chat of those who are muted.</summary>
    [HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class ServerHears
    {
        private static bool Prefix(ServerClient __instance, ServerPackage networkEvent)
        {
            try
            {
                if ((byte)networkEvent.Code == Message.EventCode)
                {
                    Server.Hear(__instance, networkEvent.SenderPlayerID, networkEvent.Buffer);
                    return false;
                }
                return networkEvent.Code != EventCode.ChatMessage && networkEvent.Code != EventCode.ThrowChatMessage && networkEvent.Code != EventCode.SendCatchPhrase
                    || !Server.Silenced(__instance, networkEvent.SenderPlayerID);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
                return (byte)networkEvent.Code != Message.EventCode;
            }
        }
    }

    [HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerHasLoaded
    {
        private static void Postfix(ServerClient world) => Server.TellStamps(world);
    }

    [HarmonyPatch(typeof(ServerClient), "Update")]
    internal static class ServerTicks
    {
        private static void Postfix(ServerClient __instance) => Server.Tick(__instance);
    }
}
