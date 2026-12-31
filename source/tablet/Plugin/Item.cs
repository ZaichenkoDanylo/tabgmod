using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Tablet
{
    /// <summary>Puts the tablet into the game's own list of items, so that picking up, dropping and holding work by themselves.</summary>
    internal static class Item
    {
        /// <summary>Travels over the network, so it must never change. The new weapons have 30001 to 30099.</summary>
        internal const int Id = 30101, CursedId = 30102, WeaponsId = 30103;
        /// <summary>In this order the server names the one that was used.</summary>
        internal static readonly int[] All = { Id, CursedId, WeaponsId };

        internal static bool Is(int item) => System.Array.IndexOf(All, item) >= 0;
        private static readonly string[] Bases = { "m1911", "Deagle", "Revolver" };
        private static LootDatabase _filled;
        private static Transform _shelf;

        /// <summary>A dedicated server draws nothing.</summary>
        internal static bool Headless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        internal static void Fill()
        {
            try
            {
                LootDatabase database = LootDatabase.Instance;
                if (database == null || database == _filled)
                    return;
                if (!(AccessTools.Field(typeof(LootDatabase), "items").GetValue(database) is Dictionary<int, ItemDataEntry> items))
                {
                    Plugin.Log.LogError("The game's list of items isn't where it was: no tablet.");
                    return;
                }
                _filled = database;
                if (All.All(items.ContainsKey))
                    return;
                ItemDataEntry from = Bases.Select(name => items.Values.FirstOrDefault(e => e.prefab != null && e.prefab.GetComponent<Gun>() != null
                    && string.Equals(e.prefab.name.Trim(), name, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(e => e.prefab != null);
                if (from.prefab == null)
                {
                    Plugin.Log.LogError("None of these is in the game, so there is no tablet: " + string.Join(", ", Bases));
                    return;
                }
                foreach (int id in All)
                    items[id] = Make(from, id);
                Plugin.Log.LogInfo("The tablets are made from " + from.prefab.name + ".");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }

        private static ItemDataEntry Make(ItemDataEntry from, int id)
        {
            var kind = (Models.Kind)System.Array.IndexOf(All, id);
            if (_shelf == null)
            {
                // Things on an inactive shelf never wake up, so they serve as prefabs.
                var shelf = new GameObject("HungerGames.Tablet");
                shelf.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(shelf);
                _shelf = shelf.transform;
            }
            GameObject made = UnityEngine.Object.Instantiate(from.prefab, _shelf);
            made.name = kind == Models.Kind.Cursed ? "HG_CursedTablet" : kind == Models.Kind.Weapons ? "HG_WeaponTablet" : "HG_Tablet";
            made.transform.localPosition = Vector3.zero;
            made.transform.localRotation = Quaternion.identity;
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = id;
            pickup.itemName = kind == Models.Kind.Cursed ? "Cursed Tablet" : kind == Models.Kind.Weapons ? "Weapon Tablet" : "Tablet";
            // The other hand is free for a pistol.
            pickup.OneHanded = true;
            foreach (LeftHandPos second in made.GetComponentsInChildren<LeftHandPos>(true))
                UnityEngine.Object.DestroyImmediate(second);
            var gun = made.GetComponent<Gun>();
            gun.m_ammoType = null;
            gun.hasSingleFire = true;
            gun.hasBurst = gun.hasFullAuto = gun.alwaysAllowHoldToFireGun = gun.hasWindUp = false;
            gun.burst = 0;
            gun.networkSyncProjectile = false;

            Sprite icon = from.icon, weaponIcon = from.weaponIcon;
            if (!Headless)
            {
                try
                {
                    Look.Replace(made, Models.Held(kind));
                    icon = weaponIcon = pickup.icon = Look.Draw(Models.Picture(kind), from.weaponIcon != null ? from.weaponIcon : from.icon);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("The tablet looks like the gun it is made from: " + e);
                }
            }
            return new ItemDataEntry(made, icon, weaponIcon, from.review);
        }
    }
}
