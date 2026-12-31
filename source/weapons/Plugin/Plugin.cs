using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using Landfall.Network.GameModes;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>The same file for the server and for every player: both must know the new weapons.</summary>
    [BepInPlugin("hungergames.weapons", "Hunger Games Weapons", "1.13.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static ConfigEntry<float> Frequency;
        internal static ConfigEntry<bool> KickWithoutWeapons;
        internal static ConfigEntry<bool> GiveAll;

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            Frequency = Config.Bind("Server", "Frequency", 1f, "How often the new weapons lie in chests. 1 is about every fifth gun, 2 is twice as often, 0 turns them off.");
            KickWithoutWeapons = Config.Bind("Server", "KickWithoutWeapons", true, "Players without this plugin, or with another version of it, are let go: their game would break near the new weapons.");
            GiveAll = Config.Bind("Test", "GiveAll", false, "Every player finds all the new weapons, with ammunition, at the start of the match. For trying them.");
            var harmony = new Harmony("hungergames.weapons");
            foreach (Type type in Assembly.GetExecutingAssembly().GetTypes())
            {
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    // The player's game may differ a little from the server's; the rest still works.
                    Logger.LogError(type.Name + " is off: " + e.Message);
                }
            }
            Logger.LogInfo("Hunger Games weapons are ready.");
        }

        internal IEnumerator LayOut(ServerClient server, GameRoom room)
        {
            // Everyone has to be on a pedestal first.
            yield return new WaitForSeconds(4f);
            foreach (TABGPlayerServer player in room.Players.ToArray())
                LayOutFor(server, room, player);
            Log.LogInfo("Test: all the new weapons lie next to every player.");
        }

        internal void LayOutFor(ServerClient server, GameRoom room, TABGPlayerServer player)
        {
            int n = 0;
            foreach (int id in Extras.Allowed ? Arsenal.Ids.Concat(Extras.Ids) : Arsenal.Ids)
            {
                if (!LootDatabase.Instance.HasDataEntry(id))
                    continue;
                Vector3 at = player.PlayerPosition + Quaternion.Euler(0f, n < 17 ? 360f / 17 * n : 30f * n, 0f) * Vector3.forward * (n < 17 ? n % 2 == 0 ? 0.6f : 1f : n < 29 ? 1.6f : n < 41 ? 2.2f : 2.8f);
                n++;
                Gun gun = LootDatabase.Instance.GetDataEntry(id).prefab.GetComponent<Gun>();
                Drop(server, room, id, id == Extras.CursedDoll ? Hexes.Count : gun == null && (id < Extras.CursedDoll || Extras.IsTreat(id)) ? 3 : 1, at);
                Pickup ammo = gun != null && gun.m_ammoType != null ? gun.m_ammoType.GetComponent<Pickup>() : null;
                if (ammo != null)
                    Drop(server, room, ammo.m_itemIndex, id == Arsenal.NukeSlinger ? 1 : 40, at + Vector3.up * 0.4f);
            }
        }

        private void OnGUI()
        {
            Party.Draw();
            DuelArena.Draw();
        }

        internal static void Drop(ServerClient server, GameRoom room, int id, int quantity, Vector3 at)
        {
            int index = room.GetNewWeaponIndex();
            ItemManipulation.SpawnItemDrop(server, room, index, id, quantity, at);
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(index); w.Write(id); w.Write(quantity);
                w.Write(at.x); w.Write(at.y); w.Write(at.z);
            }
            server.SendMessageToClients(EventCode.ItemDrop, stream.ToArray(), byte.MaxValue, true);
        }
    }

    /// <summary>The server opens a room for a match: before it reads the items and before chests are filled.</summary>
    [HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class ServerOpensRoom
    {
        // The arena mod reads the loot in a postfix, so this comes first.
        private static void Prefix()
        {
            try
            {
                Gate.Clear();
                Duel.Clear();
                TrickServer.Clear();
                Arsenal.Fill();
                Arsenal.AddToLoot(Plugin.Frequency.Value);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }
    }

    /// <summary>A player's game enters a match.</summary>
    [HarmonyPatch(typeof(PhotonServerHandler), "Awake")]
    internal static class PlayerEntersMatch
    {
        private static void Prefix()
        {
            try
            {
                DuelArena.Clear();
                Door.Clear();
                Party.Clear();
                Arsenal.Fill();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }
    }

    /// <summary>
    /// Another player's shot arrives when that player has already waited out the pause. Counted here, the pause can
    /// seem a moment longer, and the shot would be dropped: a hook that isn't thrown here couldn't pull anyone.
    /// </summary>
    [HarmonyPatch(typeof(Gun), nameof(Gun.Shoot))]
    internal static class ShotsOfOthers
    {
        private static void Prefix(Gun __instance, bool isFirstShot, HoldableObject ___m_holdableObject)
        {
            if (!isFirstShot || ___m_holdableObject == null || ___m_holdableObject.m_player == null || ___m_holdableObject.m_player.m_hasControl.hasControl)
                return;
            var pickup = __instance.GetComponent<Pickup>();
            if (pickup != null && Arsenal.Has(pickup.m_itemIndex))
                __instance.counter = Mathf.Max(__instance.counter, __instance.rateOfFire);
        }
    }

    /// <summary>
    /// The pause of a weapon without ammunition goes on while it isn't in the hands. Otherwise it would begin anew each
    /// time it is taken out, or could be skipped by putting it away.
    /// </summary>
    [HarmonyPatch(typeof(Gun), "Start")]
    internal static class PauseIsRemembered
    {
        private static readonly System.Collections.Generic.Dictionary<int, float> Last = new System.Collections.Generic.Dictionary<int, float>();

        private static void Postfix(Gun __instance, HoldableObject ___m_holdableObject)
        {
            var pickup = __instance.GetComponent<Pickup>();
            if (pickup == null || !Arsenal.Has(pickup.m_itemIndex) || __instance.m_ammoType != null
                || ___m_holdableObject == null || ___m_holdableObject.m_player == null || ___m_holdableObject.m_player != Player.localPlayer)
                return;
            int id = pickup.m_itemIndex;
            __instance.counter = Last.TryGetValue(id, out float at) ? Mathf.Min(__instance.rateOfFire, Time.time - at) : __instance.rateOfFire;
            __instance.AddShootAction(() => Last[id] = Time.time);
        }
    }

    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.RunStart))]
    internal static class MatchStarts
    {
        private static void Postfix(ServerClient ___m_Server, GameRoom ___m_GameRoom)
        {
            // In the plain mode there are none, and in Standard+ everyone is still in the air.
            if (Plugin.GiveAll.Value && Extras.ModeId != "Standard" && !Extras.Allowed)
                Plugin.Instance.StartCoroutine(Plugin.Instance.LayOut(___m_Server, ___m_GameRoom));
        }
    }

    /// <summary>The inventory asks every gun for its ammunition, and the hook needs none.</summary>
    [HarmonyPatch(typeof(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent), nameof(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent.Setup))]
    internal static class HookNeedsNoAmmo
    {
        private static bool Prefix(Landfall.TABG.UI.Tooltip.WeaponAmmoTooltipComponent __instance, Landfall.TABG.UI.Slot slot)
        {
            Pickup item = slot.GetItemInSlot();
            if (item == null || !Arsenal.Has(item.m_itemIndex) || item.Gun.m_ammoType != null)
                return true;
            __instance.ammoText.text = "No ammunition needed";
            return false;
        }
    }
}
