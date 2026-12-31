using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;
using UnityEngine.Events;

namespace HungerGames.Weapons
{
    /// <summary>Grenades and buffs that only lie on the map in the mode "Standard+".</summary>
    internal static class Extras
    {
        // They travel over the network. The tablet of the same mode has 30101.
        internal const int DuelGrenade = 30013, DiscoGrenade = 30014, RewindGrenade = 30015, BananaGrenade = 30016, HotPotato = 30017, CursedDoll = 30018;
        private const int FirstBuff = 30021;
        internal const int Stomp = FirstBuff + 1;
        /// <summary>Things that are used from the bag, like a bandage.</summary>
        internal const int Potion = 30027, Chili = 30028, Box = 30029, EnergyDrink = 30051, Balloon = 30052, Cupcake = 30053, SuperShoes = 30054;
        /// <summary>Buffs of version 1.10.</summary>
        internal const int FarewellGift = 30041, Pigeon = 30042, Turtle = 30043, StarHour = 30044, Magnet = 30045, Dance = 30046;
        internal const string Mode = "StandardPlus";

        /// <summary>With every version there are more of them, but together they shouldn't crowd out the guns.</summary>
        private const float Share = 0.65f;

        private sealed class Lobbed
        {
            internal int Id, Quantity;
            internal string Prefab, Name;
            internal float Rarity;
            internal Func<Shape> Model;
            internal Type Does;
        }

        private sealed class Buff
        {
            internal int Id;
            internal string Prefab, Name;
            internal float Rarity;
            internal Curse.Rarity Rank;
            internal Func<Shape> Picture;
            /// <summary>Amount, what of, and whether that is good.</summary>
            internal (string, string, bool)[] Says;
            internal Type Does;
        }

        private static readonly Lobbed[] Grenades =
        {
            new Lobbed { Id = DuelGrenade, Prefab = "HG_DuelGrenade", Name = "Duel Grenade", Quantity = 1, Rarity = 8f, Model = Models.DuelGrenade, Does = typeof(DuelLob) },
            new Lobbed { Id = DiscoGrenade, Prefab = "HG_DiscoGrenade", Name = "Disco Grenade", Quantity = 2, Rarity = 7f, Model = Models.DiscoBall, Does = typeof(DiscoLob) },
            new Lobbed { Id = RewindGrenade, Prefab = "HG_RewindGrenade", Name = "Rewind Grenade", Quantity = 2, Rarity = 7f, Model = Models.Rewind, Does = typeof(RewindLob) },
            new Lobbed { Id = BananaGrenade, Prefab = "HG_BananaGrenade", Name = "Banana Bunch", Quantity = 2, Rarity = 8f, Model = Models.Bananas, Does = typeof(BananaLob) },
            new Lobbed { Id = HotPotato, Prefab = "HG_HotPotato", Name = "Hot Potato", Quantity = 1, Rarity = 7f, Model = Models.HotPotato, Does = typeof(PotatoLob) },
            new Lobbed { Id = CursedDoll, Prefab = "HG_CursedDoll", Name = "Cursed Doll", Quantity = 1, Rarity = 8f, Model = Models.Doll, Does = typeof(DollLob) }
        };

        private static readonly Lobbed[] Treats =
        {
            new Lobbed { Id = Potion, Prefab = "HG_LotteryPotion", Name = "Lottery Potion", Quantity = 1, Rarity = 8f, Model = Models.Potion },
            new Lobbed { Id = Chili, Prefab = "HG_ChiliPepper", Name = "Chili Pepper", Quantity = 1, Rarity = 7f, Model = Models.Chili },
            new Lobbed { Id = Box, Prefab = "HG_CardboardBox", Name = "Cardboard Box", Quantity = 1, Rarity = 7f, Model = Models.PaperBox },
            new Lobbed { Id = EnergyDrink, Prefab = "HG_EnergyDrink", Name = "Energy Drink", Quantity = 1, Rarity = 6f, Model = Models.EnergyCan },
            new Lobbed { Id = Balloon, Prefab = "HG_HeliumBalloon", Name = "Helium Balloon", Quantity = 1, Rarity = 6f, Model = Models.Balloon },
            new Lobbed { Id = Cupcake, Prefab = "HG_HolyCupcake", Name = "Holy Cupcake", Quantity = 1, Rarity = 6f, Model = Models.Cupcake },
            new Lobbed { Id = SuperShoes, Prefab = "HG_SuperShoes", Name = "Super Shoes", Quantity = 1, Rarity = 3f, Model = Models.SuperShoe }
        };

        private static readonly Buff[] Buffs =
        {
            new Buff { Id = FirstBuff, Prefab = "HG_Chameleon", Name = "Chameleon", Rank = Curse.Rarity.Epic, Rarity = 5f, Picture = Models.Chameleon, Does = typeof(Camouflage),
                Says = new[] { ("100%", "Unseen after standing still for 1.6 s", true), ("0%", "Unseen while moving or shooting", false) } },
            new Buff { Id = Stomp, Prefab = "HG_MeteorStomp", Name = "Meteor Stomp", Rank = Curse.Rarity.Epic, Rarity = 5f, Picture = Models.StompBoot, Does = typeof(HungerGames.Weapons.Stomp),
                Says = new[] { ("4.5 m", "Blast on landing: crouch high in the air", true), ("4 s", "Pause", false) } },
            new Buff { Id = FirstBuff + 2, Prefab = "HG_PaperGlider", Name = "Paper Glider", Rank = Curse.Rarity.Rare, Rarity = 6f, Picture = Models.PaperPlane, Does = typeof(Glide),
                Says = new[] { ("12 m/s", "Glide: hold jump while falling", true) } },
            new Buff { Id = FirstBuff + 3, Prefab = "HG_Jetpack", Name = "Jetpack", Rank = Curse.Rarity.Epic, Rarity = 5f, Picture = Models.Jetpack, Does = typeof(JetFlight),
                Says = new[] { ("35 m", "Burst upwards: hold jump in the air", true), ("3 s", "To fill up on the ground", false) } },
            new Buff { Id = FirstBuff + 4, Prefab = "HG_RubberDuck", Name = "Rubber Duck", Rank = Curse.Rarity.Rare, Rarity = 6f, Picture = Models.Duck, Does = typeof(DuckBounce),
                Says = new[] { ("85%", "Bounce back up after a fall", true), ("100%", "Quack", false) } },
            new Buff { Id = FirstBuff + 5, Prefab = "HG_GeckoGloves", Name = "Gecko Gloves", Rank = Curse.Rarity.Rare, Rarity = 6f, Picture = Models.GeckoHand, Does = typeof(Climb),
                Says = new[] { ("6 s", "Climb: hold jump at a wall", true) } },
            new Buff { Id = FarewellGift, Prefab = "HG_FarewellGift", Name = "Farewell Gift", Rank = Curse.Rarity.Rare, Rarity = 5f, Picture = Models.Gift,
                Says = new[] { ("1", "Cat with a bomb runs to whoever knocks you down", true) } },
            new Buff { Id = Pigeon, Prefab = "HG_CarrierPigeon", Name = "Carrier Pigeon", Rank = Curse.Rarity.Rare, Rarity = 5f, Picture = Models.Pigeon, Does = typeof(PigeonAbove),
                Says = new[] { ("4 s", "Shows whoever hits you", true), ("100%", "Others see the pigeon", false) } },
            new Buff { Id = Turtle, Prefab = "HG_TurtleShell", Name = "Turtle Shell", Rank = Curse.Rarity.Epic, Rarity = 4f, Picture = Models.Turtle, Does = typeof(Hide),
                Says = new[] { ("-65%", "Damage while crouching", true), ("0", "Shots while crouching", false) } },
            new Buff { Id = StarHour, Prefab = "HG_StarHour", Name = "Star Hour", Rank = Curse.Rarity.Epic, Rarity = 4f, Picture = Models.Star,
                Says = new[] { ("1", "Random prize for every knockdown", true), ("100%", "Fanfare", false) } },
            new Buff { Id = Magnet, Prefab = "HG_PocketMagnet", Name = "Pocket Magnet", Rank = Curse.Rarity.Rare, Rarity = 5f, Picture = Models.Magnet, Does = typeof(Pull),
                Says = new[] { ("8 m", "Ammunition for your guns flies to you", true) } },
            new Buff { Id = Dance, Prefab = "HG_InfectiousDance", Name = "Infectious Dance", Rank = Curse.Rarity.Rare, Rarity = 5f, Picture = Models.Note,
                Says = new[] { ("2 s", "Everyone near you dances when you knock someone down", true) } }
        };

        internal static bool Has(int id) => id >= DuelGrenade && id <= CursedDoll || Buffs.Any(b => b.Id == id) || IsTreat(id);
        internal static bool IsTreat(int id) => id >= Potion && id <= Box || id >= EnergyDrink && id <= SuperShoes;
        internal static IEnumerable<int> Ids => Grenades.Concat(Treats).Select(g => g.Id).Concat(Buffs.Select(b => b.Id));

        /// <summary>On the server: the mode the arena mod has chosen, or null without that mod.</summary>
        internal static string ModeId
        {
            get
            {
                PropertyInfo mode = AccessTools.TypeByName("HungerGames.Server.ServerPlugin")?.GetProperty("ModeId", BindingFlags.Public | BindingFlags.Static);
                return mode?.GetValue(null) as string;
            }
        }

        internal static bool Allowed { get; private set; }
        /// <summary>The first of the game's lists of loot, with ours in it.</summary>
        internal static LootPreset Ordinary { get; private set; }

        internal static IEnumerable<Rigidbody> Rigs(Player player)
        {
            var body = player.GetComponent<RigidbodyHolder>();
            return body == null ? Enumerable.Empty<Rigidbody>() : body.AllRigs.Where(r => r != null && !r.isKinematic);
        }

        /// <summary>Alive and on their own feet: whoever sits in a car is left alone.</summary>
        internal static bool IsFree(Player player) => player != null && player.m_hip != null && !(player.m_playerDeath != null && player.m_playerDeath.dead)
            && !(player.m_sitting != null && player.m_sitting.isSeated);

        internal static bool Near(Component foot, Vector3 at) => foot != null && (foot.transform.position - at).sqrMagnitude < 0.55f * 0.55f;

        // ------------------------------------------------------------------ making them

        internal static void Fill(Dictionary<int, ItemDataEntry> items, ItemDataEntry[] all, Transform shelf)
        {
            ItemDataEntry? grenade = Simplest(all.Where(IsGrenade)), blessing = Simplest(all.Where(IsBlessing)), bandage = Simplest(all.Where(IsBandage));
            if (grenade == null)
                Plugin.Log.LogError("No grenade of the game to start from: no new grenades.");
            if (blessing == null)
                Plugin.Log.LogError("No blessing of the game to start from: no new buffs.");
            if (bandage == null)
                Plugin.Log.LogError("No bandage of the game to start from: nothing new to use from the bag.");
            foreach (Lobbed g in Grenades)
                if (grenade != null && !items.ContainsKey(g.Id))
                    Try(g.Name, () => items[g.Id] = Make(g, grenade.Value, shelf));
            foreach (Buff b in Buffs)
                if (blessing != null && !items.ContainsKey(b.Id))
                    Try(b.Name, () => items[b.Id] = Make(b, blessing.Value, shelf));
            foreach (Lobbed t in Treats)
                if (bandage != null && !items.ContainsKey(t.Id))
                    Try(t.Name, () => items[t.Id] = MakeTreat(t, bandage.Value, shelf));
            Arsenal.Blasts[HotPotato] = Blast.Prefab(shelf, "HG_HotPotato_Blast", 5f, 40f, 13f, new Color(1f, 0.55f, 0.2f));
            Arsenal.Blasts[FarewellGift] = Blast.Prefab(shelf, "HG_FarewellGift_Blast", 4.5f, 18f, 11f, new Color(1f, 0.5f, 0.7f));
            GameObject finale = Blast.Prefab(shelf, "HG_DiscoGrenade_Blast", 6f, 20f, 12f, new Color(1f, 0.4f, 0.8f));
            finale.GetComponent<Explosion>().ignoreOwner = true;
            Arsenal.Blasts[DiscoGrenade] = finale;
            // A breath burns, but it doesn't knock anyone down.
            GameObject breath = Blast.Prefab(shelf, "HG_Chili_Blast", 2.4f, 4f, 0.6f, new Color(1f, 0.4f, 0.1f));
            breath.GetComponent<Explosion>().ignoreOwner = true;
            breath.GetComponent<Explosion>().knockDownMultiplier = 0f;
            Arsenal.Blasts[Chili] = breath;
            GameObject crater = Blast.Prefab(shelf, "HG_MeteorStomp_Blast", 4.5f, 30f, 10f, new Color(1f, 0.6f, 0.3f));
            crater.GetComponent<Explosion>().ignoreOwner = true;
            Arsenal.Blasts[Stomp] = crater;
            if (grenade != null && blessing != null)
                Plugin.Log.LogInfo("The new grenades are made from " + grenade.Value.prefab.name + ", the buffs from " + blessing.Value.prefab.name + ".");
        }

        private static void Try(string name, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(name + ": " + e);
            }
        }

        private static bool IsGrenade(ItemDataEntry e) => e.prefab != null && e.pickup != null && e.pickup.weaponType == Pickup.WeaponType.Grenade
            && e.prefab.GetComponent<Grenade>() != null && e.prefab.GetComponent<CountEvent>() != null && e.prefab.GetComponent<Rigidbody>() != null
            && e.prefab.GetComponentInChildren<Collider>(true) != null;

        private static bool IsBlessing(ItemDataEntry e) => e.prefab != null && e.pickup != null && e.pickup.weaponType == Pickup.WeaponType.Blessing
            && e.prefab.GetComponent<BlessingPickup>() is BlessingPickup b && b.currentBlessing != null && b.currentBlessing.GetType() == typeof(Blessing_CharacterStats);

        private static bool IsBandage(ItemDataEntry e) => e.prefab != null && e.pickup != null && e.pickup.weaponType == Pickup.WeaponType.Health && e.prefab.GetComponent<HealingItem>() != null;

        /// <summary>The one with the fewest parts has the least that could get in the way.</summary>
        private static ItemDataEntry? Simplest(IEnumerable<ItemDataEntry> some) =>
            some.OrderBy(e => e.prefab.GetComponentsInChildren<Component>(true).Length).ThenBy(e => e.pickup.m_itemIndex).Select(e => (ItemDataEntry?)e).FirstOrDefault();

        private static GameObject Copy(GameObject of, string name, Transform shelf)
        {
            GameObject made = UnityEngine.Object.Instantiate(of, shelf);
            made.name = name;
            made.transform.localPosition = Vector3.zero;
            made.transform.localRotation = Quaternion.identity;
            return made;
        }

        private static ItemDataEntry Make(Lobbed grenade, ItemDataEntry from, Transform shelf)
        {
            GameObject made = Copy(from.prefab, grenade.Prefab, shelf);
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = grenade.Id;
            pickup.itemName = grenade.Name;
            pickup.NetworkSyncThis = false;
            pickup.m_quanitity = 1;
            // Only what makes it a thing that can be carried and thrown stays. Twice, because some parts need each other.
            for (int i = 0; i < 2; i++)
                foreach (MonoBehaviour part in made.GetComponentsInChildren<MonoBehaviour>(true))
                    if (part != null && !(part is Pickup || part is Grenade || part is CountEvent && part.gameObject == made))
                        UnityEngine.Object.DestroyImmediate(part);
            foreach (ParticleSystem smoke in made.GetComponentsInChildren<ParticleSystem>(true))
                smoke.gameObject.SetActive(smoke.gameObject == made);
            foreach (Light light in made.GetComponentsInChildren<Light>(true))
                light.enabled = false;
            // The game takes one from the stack only if there is a fuse; ours burns to no effect.
            var fuse = made.GetComponent<CountEvent>();
            fuse.enabled = false;
            fuse.countEvent = new UnityEvent();
            fuse.secondsToCount = 600f;
            fuse.additionalRandomSeconds = 0f;
            fuse.repeating = false;
            made.AddComponent(grenade.Does);

            return Dressed(made, grenade, from);
        }

        private static ItemDataEntry MakeTreat(Lobbed treat, ItemDataEntry from, Transform shelf)
        {
            GameObject made = Copy(from.prefab, treat.Prefab, shelf);
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = treat.Id;
            pickup.itemName = treat.Name;
            pickup.m_quanitity = 1;
            var use = made.GetComponent<HealingItem>();
            use.healingAmount = 0f;
            use.healingTime = 0.8f;
            return Dressed(made, treat, from);
        }

        private static ItemDataEntry Dressed(GameObject made, Lobbed grenade, ItemDataEntry from)
        {
            var pickup = made.GetComponent<Pickup>();
            Sprite icon = from.icon, weaponIcon = from.weaponIcon;
            if (!Arsenal.Headless)
            {
                foreach (Renderer renderer in made.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = false;
                Transform model = Look.Build("Model", grenade.Model(), made.transform).transform;
                Vector3 size = made.transform.localScale;
                model.localScale = new Vector3(1f / Mathf.Max(0.01f, size.x), 1f / Mathf.Max(0.01f, size.y), 1f / Mathf.Max(0.01f, size.z));
                icon = Picture(grenade.Model(), from.icon != null ? from.icon : from.pickup.icon);
                weaponIcon = icon;
                pickup.icon = icon;
            }
            return new ItemDataEntry(made, icon, weaponIcon, from.review);
        }

        private static ItemDataEntry Make(Buff buff, ItemDataEntry from, Transform shelf)
        {
            GameObject made = Copy(from.prefab, buff.Prefab, shelf);
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = buff.Id;
            pickup.itemName = buff.Name;
            var holder = made.GetComponent<BlessingPickup>();
            var blessing = (Blessing_CharacterStats)Copy(holder.currentBlessing.gameObject, buff.Prefab + "_Blessing", shelf).GetComponent(typeof(Blessing_CharacterStats));
            holder.currentBlessing = blessing;
            blessing.statMods = new CharacterStatMods();
            blessing.curseName = buff.Name;
            blessing.rarity = buff.Rank;
            blessing.identityColor = Color.Lerp(Color.white, buff.Rank == Curse.Rarity.Epic ? Curse.epicColor : Curse.rareColor, 0.2f);
            blessing.statDescriptions = buff.Says.Select(s => new CurseStatDescription { specificText = "", amount = s.Item1, value = s.Item2, isPositive = s.Item3 }).ToArray();
            if (buff.Does != null)
                blessing.gameObject.AddComponent(buff.Does);

            Sprite icon = from.icon, weaponIcon = from.weaponIcon;
            if (!Arsenal.Headless)
            {
                icon = Picture(buff.Picture(), from.icon != null ? from.icon : from.pickup.icon);
                weaponIcon = icon;
                pickup.icon = icon;
                blessing.identitySprite = Picture(buff.Picture(), blessing.identitySprite);
            }
            return new ItemDataEntry(made, icon, weaponIcon, from.review);
        }

        private static Sprite Picture(Shape shape, Sprite like) => Look.Draw(new[] { new KeyValuePair<Shape, P3>(shape, new P3()) }, like);

        // ------------------------------------------------------------------ on the server

        internal static bool IsOurs(LootDropWrapper e) =>
            e.m_loot != null && e.m_loot.Any(l => l.loot != null && l.loot.GetComponent<Pickup>() is Pickup p && Has(p.m_itemIndex));

        /// <summary>Just before the game lays out the loot of a match: by now the mode is known.</summary>
        internal static void AddToLoot(float frequency)
        {
            Allowed = ModeId == Mode;
            // The game picks one of its lists for each match. The ordinary ones get ours; the rare special ones stay as they are.
            var presets = new List<LootPreset>();
            for (int i = 0; TABGLootPresetDatabase.Instance?.GetMatchModifier(i) is MatchModifier modifier; i++)
            {
                if (modifier.Preset == null || modifier.Preset.loot == null)
                    continue;
                modifier.Preset.loot.RemoveAll(IsOurs);
                if ((i == 0 || modifier.Rarity == Curse.Rarity.Common) && !presets.Contains(modifier.Preset))
                    presets.Add(modifier.Preset);
            }
            Ordinary = presets.FirstOrDefault();
            if (!Allowed || frequency <= 0f)
                return;
            int count = 0;
            foreach (var item in Grenades.Concat(Treats).Select(g => (g.Id, g.Prefab, g.Quantity, g.Rarity)).Concat(Buffs.Select(b => (b.Id, b.Prefab, 1, b.Rarity))))
            {
                if (!LootDatabase.Instance.HasDataEntry(item.Item1))
                    continue;
                var loot = new[] { new Loot { loot = LootDatabase.Instance.GetDataEntry(item.Item1).prefab, quanitity = item.Item3 } };
                foreach (LootPreset preset in presets)
                    preset.loot.Add(new LootDropWrapper(null) { lootName = item.Item2, m_loot = loot, spawnRate = item.Item4 * Share * frequency });
                count++;
            }
            Plugin.Log.LogInfo("Standard+: " + count + " new grenades, buffs and things to use are in " + presets.Count + " lists of loot.");
        }
    }

    [HarmonyPatch(typeof(GameRoom), nameof(GameRoom.SearchForGuns))]
    internal static class LootIsLaidOut
    {
        private static void Prefix()
        {
            try
            {
                Extras.AddToLoot(Plugin.Frequency.Value);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }
    }

    /// <summary>For trying them in Standard+, where the match begins in the air: everything lies where one lands.</summary>
    [HarmonyPatch(typeof(PlayerSkydivingLandCommand), nameof(PlayerSkydivingLandCommand.Run))]
    internal static class TesterLands
    {
        private static void Postfix(ServerClient world, byte sender)
        {
            if (!Plugin.GiveAll.Value || !Extras.Allowed)
                return;
            TABGPlayerServer player = world.GameRoomReference?.FindPlayer(sender);
            if (player != null)
                Plugin.Instance.LayOutFor(world, world.GameRoomReference, player);
        }
    }
}
