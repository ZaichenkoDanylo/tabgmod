using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    internal struct Drop
    {
        public Pickup Item;
        public int Quantity;
    }

    /// <summary>The game's own loot list with its rarities, sorted by kind so each spot can ask for one.</summary>
    internal sealed class LootTable
    {
        private enum Want { Gun, Melee, Armor, Health, Grenade, Ammo, Attachment, Blessing }

        private readonly Dictionary<Want, List<LootDropWrapper>> _pools = new Dictionary<Want, List<LootDropWrapper>>();
        private readonly System.Random _random = new System.Random();
        private readonly bool _medieval;
        // The ids of the weapons that the mod HungerGames.Weapons adds.
        private const int FirstNew = 30001, LastNew = 30999;

        internal LootTable(WeaponSet weapons)
        {
            _medieval = weapons == WeaponSet.Medieval;
            foreach (Want want in Enum.GetValues(typeof(Want)))
                _pools[want] = new List<LootDropWrapper>();
            LootPreset preset = TABGLootPresetDatabase.Instance.GetMatchModifier(0).Preset;
            var left = new List<string>();
            foreach (LootDropWrapper entry in preset.loot)
            {
                if (entry.m_loot == null || entry.m_loot.Length == 0 || entry.spawnRate <= 0f)
                    continue;
                Pickup[] items = entry.m_loot.Where(l => l.loot != null).Select(l => l.loot.GetComponent<Pickup>()).Where(p => p != null).ToArray();
                if (items.Length == 0 || items.Any(p => !LootDatabase.Instance.HasDataEntry(p.m_itemIndex)))
                    continue;
                if (weapons != WeaponSet.Mixed && items.Any(IsNew))
                    continue;
                Want? kind = KindOf(items);
                if (kind != null)
                    _pools[kind.Value].Add(entry);
                else
                    left.Add(items[0].name + " (" + items[0].weaponType + ")");
            }
            ServerPlugin.Log.LogInfo("Loot: " + string.Join(", ", _pools.Select(p => p.Key + " " + p.Value.Count)) + (left.Count == 0 ? "" : ". Left out: " + string.Join(", ", left)));
        }

        private static bool IsNew(Pickup item) => item != null && item.m_itemIndex >= FirstNew && item.m_itemIndex <= LastNew;

        /// <summary>Takes them off the game's own loot list; their plugin puts them back before the next match.</summary>
        internal static void WithoutNewWeapons() => TABGLootPresetDatabase.Instance.GetMatchModifier(0).Preset.loot.RemoveAll(
            e => e.m_loot != null && e.m_loot.Any(l => l.loot != null && IsNew(l.loot.GetComponent<Pickup>())));

        private Want? KindOf(Pickup[] items)
        {
            Pickup gun = items.FirstOrDefault(p => p.GetComponent<Gun>() != null);
            if (gun != null)
            {
                string name = gun.name + " " + gun.itemName;
                return !_medieval || name.IndexOf("bow", StringComparison.OrdinalIgnoreCase) >= 0 ? Want.Gun : (Want?)null;
            }
            if (items.Any(p => p.GetComponent<MeleeWeapon>() != null))
                return Want.Melee;
            // Not every one of these names its kind in weaponType.
            if (items.Any(p => p.GetComponent<GearPickup>() != null))
                return Want.Armor;
            if (items.Any(p => p.GetComponent<HealingItem>() != null))
                return Want.Health;
            switch (items[0].weaponType)
            {
                case Pickup.WeaponType.Armor: return Want.Armor;
                case Pickup.WeaponType.Health: return Want.Health;
                case Pickup.WeaponType.Grenade: return Want.Grenade;
                case Pickup.WeaponType.Ammo: return _medieval ? (Want?)null : Want.Ammo;
                case Pickup.WeaponType.WeaponAttatchment: return _medieval ? (Want?)null : Want.Attachment;
                case Pickup.WeaponType.Blessing: return Want.Blessing;
                default: return null;
            }
        }

        /// <summary>Gun, melee, armour, health, grenade, ammunition, attachment, blessing. Each line adds up to 100.</summary>
        private int[] Weights(Tier tier, bool weapon)
        {
            // Here the guns are bows, and what hits from close by is the point.
            if (_medieval)
                return weapon ? new[] { 65, 35, 0, 0, 0, 0, 0, 0 }
                    : tier == Tier.Cornucopia ? new[] { 38, 16, 18, 14, 8, 0, 0, 6 }
                    : tier == Tier.Scattered ? new[] { 46, 12, 14, 14, 9, 0, 0, 5 }
                    : tier == Tier.Chest ? new[] { 28, 22, 20, 18, 6, 0, 0, 6 }
                    : tier == Tier.Indoors ? new[] { 18, 22, 20, 24, 6, 0, 0, 10 }
                    : new[] { 8, 34, 12, 26, 8, 0, 0, 12 };
            return weapon ? new[] { 92, 8, 0, 0, 0, 0, 0, 0 }
                : tier == Tier.Cornucopia ? new[] { 30, 2, 15, 12, 15, 10, 4, 12 }
                : tier == Tier.Scattered ? new[] { 46, 8, 14, 12, 9, 5, 2, 4 }
                : tier == Tier.Chest ? new[] { 22, 3, 14, 13, 16, 16, 4, 12 }
                : tier == Tier.Indoors ? new[] { 20, 14, 18, 20, 8, 12, 3, 5 }
                : new[] { 14, 22, 12, 22, 8, 14, 3, 5 };
        }

        /// <param name="weapon">Only a gun or something to hit with.</param>
        internal List<Drop> Roll(Tier tier, bool weapon = false)
        {
            int[] weights = Weights(tier, weapon);
            int total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (_pools[(Want)i].Count == 0)
                    weights[i] = 0;
                total += weights[i];
            }
            var drops = new List<Drop>();
            if (total == 0)
                return drops;
            int roll = _random.Next(total), kind = 0;
            while (roll >= weights[kind])
                roll -= weights[kind++];

            LootDropWrapper entry = Pick(_pools[(Want)kind]);
            foreach (Loot loot in entry.m_loot)
            {
                Pickup item = loot.loot.GetComponent<Pickup>();
                drops.Add(new Drop { Item = item, Quantity = Math.Max(1, loot.quanitity) });
            }
            // A gun without a round to fire would be a poor prize.
            Gun gun = drops.Select(d => d.Item.GetComponent<Gun>()).FirstOrDefault(g => g != null);
            if (gun != null && gun.m_ammoType != null && drops.All(d => d.Item.weaponType != Pickup.WeaponType.Ammo))
            {
                Pickup ammo = gun.m_ammoType.GetComponent<Pickup>();
                if (ammo != null && LootDatabase.Instance.HasDataEntry(ammo.m_itemIndex))
                    drops.Add(new Drop { Item = ammo, Quantity = 30 });
            }
            return drops;
        }

        private LootDropWrapper Pick(List<LootDropWrapper> pool)
        {
            double roll = _random.NextDouble() * pool.Sum(e => (double)e.spawnRate);
            foreach (LootDropWrapper entry in pool)
            {
                roll -= entry.spawnRate;
                if (roll < 0)
                    return entry;
            }
            return pool[pool.Count - 1];
        }
    }
}
