using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>
    /// The mode Standard+: the plain game, but a few tablets lie around, and each does one nasty thing to a player of its
    /// holder's choice. Lucky blocks and slot machines stand outside. The same file for the server and for every player. Which mode is played, the arena mod decides.
    /// </summary>
    [BepInPlugin("hungergames.tablet", "Hunger Games Tablet", "1.5.0")]
    [BepInDependency("hungergames.server", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<int> OnePer, CursedOnePer, Blocks, Machines, ArenaBlocks, ArenaMachines;
        internal static ConfigEntry<float> RevealSeconds;
        internal static ConfigEntry<bool> KickWithoutTablet, Test, TestLuck, OnHungerGames;

        private void Awake()
        {
            Log = Logger;
            OnePer = Config.Bind("Tablet", "OnePer", 120, "One tablet lies on the map for so many other things. A smaller number means more tablets. 0: none.");
            CursedOnePer = Config.Bind("Tablet", "CursedOnePer", 120, "The same for the cursed tablets, which put a curse on a chosen player. 0: none.");
            RevealSeconds = Config.Bind("Tablet", "RevealSeconds", 30f, "How long everyone sees the player who was revealed, 5 to 120.");
            KickWithoutTablet = Config.Bind("Tablet", "KickWithoutTablet", true, "In Standard+, players without this plugin, or with another version of it, are let go: their game would break near a tablet.");
            Blocks = Config.Bind("Lucky", "Blocks", 120, "In Standard+, how many lucky blocks stand on the map, 0 to 400.");
            Machines = Config.Bind("Lucky", "Machines", 25, "In Standard+, how many slot machines stand on the map, 0 to 100.");
            OnHungerGames = Config.Bind("Lucky", "OnHungerGames", false, "Lucky blocks and slot machines also stand on the maps of the Hunger Games mode.");
            ArenaBlocks = Config.Bind("Lucky", "HungerGamesBlocks", 15, "How many lucky blocks stand on a map of the Hunger Games, 0 to 100. Only with OnHungerGames.");
            ArenaMachines = Config.Bind("Lucky", "HungerGamesMachines", 4, "How many slot machines stand on a map of the Hunger Games, 0 to 30. Only with OnHungerGames.");
            TestLuck = Config.Bind("Test", "LuckyAtLanding", false, "In Standard+, six lucky blocks and a slot machine stand where each player lands. For trying them.");
            Test = Config.Bind("Test", "GiveTablets", false, "In Standard+, every player finds four of each tablet where they land, and may choose themselves. For trying the mode, also alone.");
            var harmony = new Harmony("hungergames.tablet");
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
            Logger.LogInfo("Hunger Games tablet is ready.");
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

    /// <summary>A player's game enters a match.</summary>
    [HarmonyPatch(typeof(PhotonServerHandler), "Awake")]
    internal static class PlayerEntersMatch
    {
        private static void Prefix()
        {
            Client.Clear();
            Item.Fill();
        }
    }

    /// <summary>The tablet is a gun to the game, but its trigger opens the menu.</summary>
    [HarmonyPatch(typeof(Gun), nameof(Gun.Shoot))]
    internal static class TriggerOpensMenu
    {
        private static bool Prefix(Gun __instance, HoldableObject ___m_holdableObject)
        {
            var pickup = __instance.GetComponent<Pickup>();
            if (pickup == null || !Item.Is(pickup.m_itemIndex))
                return true;
            if (___m_holdableObject != null && ___m_holdableObject.m_player != null && ___m_holdableObject.m_player == Player.localPlayer)
                Client.Ask(pickup.m_itemIndex);
            return false;
        }
    }

    /// <summary>While the menu is open the game frees the mouse and neither shoots nor turns, as with its own menus.</summary>
    [HarmonyPatch(typeof(Player), nameof(Player.IsInterface))]
    internal static class MenuTakesMouse
    {
        private static void Postfix(ref bool __result) => __result |= Menu.Open;
    }

    /// <summary>The inventory asks every gun for its ammunition, and the tablet has none.</summary>
    [HarmonyPatch(typeof(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent), nameof(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent.Setup))]
    internal static class NoAmmo
    {
        private static bool Prefix(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent __instance, Landfall.TABG.UI.Slot slot)
        {
            Pickup item = slot.GetItemInSlot();
            if (item == null || !Item.Is(item.m_itemIndex))
                return true;
            __instance.ammoText.text = "Works once";
            return false;
        }
    }
}
