using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace HungerGames.Weapons
{
    /// <summary>One new weapon: which of the game's weapons it grows from, and what is changed.</summary>
    internal sealed class Recipe
    {
        /// <summary>Travels over the network, so it must be the same for everyone and never change.</summary>
        internal int Id;
        internal string Prefab, Name;
        /// <summary>The game's prefabs to start from; the first that exists is taken.</summary>
        internal string[] Bases;
        /// <summary>How often it lies in a chest; most guns of the game have 1 to 30.</summary>
        internal float Rarity;
        internal Action<Gun> Change;
        internal Action<GameObject> Dress;
        internal Func<KeyValuePair<Shape, P3>[]> Picture;
    }

    /// <summary>
    /// Makes the new weapons and puts them into the game's own list of items. From then on the game treats them
    /// like any other: picking up, inventory, shooting and what others see all go by the number in that list.
    /// </summary>
    internal static class Arsenal
    {
        internal const int Hook = 30001, GoldenRifle = 30002, Railgun = 30003, Blaster = 30004, Kickback = 30005,
            HornetNest = 30006, FeatherKnives = 30007, GolfClub = 30008, StickyLauncher = 30009, CatGun = 30010, ChoirBell = 30011, DoorGun = 30012,
            NeedleGun = 30031, SheepGun = 30032, NukeSlinger = 30033, Boomerang = 30034, FireFlower = 30035,
            PrismRifle = 30037, ArcWeaver = 30038, BlightLauncher = 30039;
        /// <summary>The nuke slinger's own ammunition. It lies nowhere but beside the slinger, one for each.</summary>
        internal const int MiniNuke = 30036;
        /// <summary>So that twice as many kinds don't mean twice as many of ours among the game's own.</summary>
        private const float Share = 0.75f;

        private static readonly List<Recipe> Recipes = new List<Recipe>
        {
            new Recipe { Id = Hook, Prefab = "HG_ChainHook", Name = "Chain Hook", Bases = new[] { "Grapple" }, Rarity = 12f, Change = MakeHook, Dress = DressHook,
                Picture = () => new[] { Part(Models.HookHandle()), new KeyValuePair<Shape, P3>(Models.HookHead(), Models.HookHandle().Muzzle) } },
            new Recipe { Id = GoldenRifle, Prefab = "HG_GoldenRifle", Name = "Golden AWP", Bases = new[] { "AWP", "Kar98K" }, Rarity = 5f, Change = MakeGoldenRifle, Dress = Look.Gild },
            new Recipe { Id = Railgun, Prefab = "HG_Railgun", Name = "Railgun", Bases = new[] { "Kar98K", "Garand" }, Rarity = 6f, Change = MakeRailgun,
                Dress = g => Look.Replace(g, Models.Railgun()), Picture = () => new[] { Part(Models.Railgun()) } },
            new Recipe { Id = Blaster, Prefab = "HG_Blaster", Name = "Bubble Blaster", Bases = new[] { "Deagle", "Revolver", "m1911" }, Rarity = 6f, Change = MakeBlaster,
                Dress = g => Look.Replace(g, Models.Blaster()), Picture = () => new[] { Part(Models.Blaster()) } },
            new Recipe { Id = Kickback, Prefab = "HG_Kickback", Name = "Kickback", Bases = new[] { "DoublebarrelShotgun", "Mossberg-500" }, Rarity = 7f, Change = MakeKickback,
                Dress = g => Look.Replace(g, Models.Kickback()), Picture = () => new[] { Part(Models.Kickback()) } },
            Simple(HornetNest, "HG_HornetNest", "Wolf Horn", 3f, MakeHornetNest, Models.HornetNest, Models.Rocket, "MissileLauncher", "Mossberg-500"),
            Simple(FeatherKnives, "HG_FeatherKnives", "Feather Knives", 7f, MakeFeatherKnives, Models.Knives, Models.Knife, "m1911", "Deagle"),
            Simple(GolfClub, "HG_GolfClub", "Golf Club", 7f, MakeGolfClub, Models.GolfClub, Models.GolfBall, "Mossberg-500", "DoublebarrelShotgun"),
            Simple(StickyLauncher, "HG_StickyLauncher", "Sticky Launcher", 6f, MakeStickyLauncher, Models.StickyLauncher, Models.StickyBomb, "Mossberg-500", "AA-12"),
            Simple(CatGun, "HG_CatGun", "Cat Launcher", 8f, MakeCatGun, Models.CatGun, Models.Cat, "AA-12", "Mossberg-500"),
            Simple(ChoirBell, "HG_ChoirBell", "Choir Orb", 3f, MakeChoirBell, Models.ChoirBellHeld, Models.ChoirBell, "m1911", "Deagle"),
            // The game's own spell already teleports to where it lands, so this makes doors.
            Simple(DoorGun, "HG_DoorGun", "Door Gun", 6f, MakeDoorGun, Models.DoorGun, Models.DoorSpark, "Mossberg-500", "AK-47"),
            Simple(NeedleGun, "HG_NeedleGun", "Needle Swarm", 6f, MakeNeedleGun, Models.NeedleGun, Models.Needle, "AK-47", "AA-12"),
            Simple(SheepGun, "HG_Sheep", "Runaway Sheep", 5f, MakeSheep, Models.SheepHeld, Models.Sheep, "m1911", "Deagle"),
            Simple(NukeSlinger, "HG_NukeSlinger", "Nuke Slinger", 1.25f, MakeNukeSlinger, Models.NukeSlinger, Models.Nuke, "MissileLauncher", "Mossberg-500"),
            Simple(Boomerang, "HG_Boomerang", "Boomerang", 7f, MakeBoomerang, Models.Boomerang, Models.BoomerangFlying, "m1911", "Deagle"),
            Simple(FireFlower, "HG_FireFlower", "Fire Flower", 7f, MakeFireFlower, Models.FireFlower, Models.Fireball, "m1911", "Deagle"),
            Simple(PrismRifle, "HG_PrismRifle", "Prism Rifle", 6f, MakePrismRifle, Models.PrismRifle, Models.PrismBolt, "AK-47", "AUG"),
            Simple(ArcWeaver, "HG_ArcWeaver", "Arc Weaver", 6f, MakeArcWeaver, Models.ArcWeaver, Models.ArcBolt, "Vector", "MP5K", "AK-47"),
            Simple(BlightLauncher, "HG_BlightLauncher", "Blight Launcher", 4f, MakeBlightLauncher, Models.BlightLauncher, Models.BlightBomb, "Mossberg-500", "AA-12")
        };

        private static KeyValuePair<Shape, P3> Part(Shape shape) => new KeyValuePair<Shape, P3>(shape, new P3());

        /// <summary>A weapon with our model that shoots things with our model.</summary>
        private static Recipe Simple(int id, string prefab, string name, float rarity, Action<Gun> change, Func<Shape> held, Func<Shape> shot, params string[] bases) => new Recipe
        {
            Id = id, Prefab = prefab, Name = name, Bases = bases, Rarity = rarity, Change = change, Picture = () => new[] { Part(held()) },
            Dress = g =>
            {
                Look.Replace(g, held());
                GameObject bullet = g.GetComponent<Gun>().projectile;
                Look.Hide(bullet);
                float unit = Mathf.Max(0.01f, bullet.transform.localScale.x);
                Transform model = Look.Build("Model", shot(), bullet.transform).transform;
                model.localScale = Vector3.one * ((id == CatGun || id == SheepGun ? 1.5f : id == NukeSlinger || id == Boomerang ? 1.3f : 1f) / unit);
            }
        };

        /// <summary>The explosions that go by message, by weapon.</summary>
        internal static readonly Dictionary<int, GameObject> Blasts = new Dictionary<int, GameObject>();
        internal static GameObject WolfPrefab;
        /// <summary>A plain rifle bullet of the game, from which our own projectiles are made.</summary>
        private static GameObject _bullet;

        private static LootDatabase _filled;
        private static Transform _shelf;

        internal static bool Has(int id) => id >= Hook && id <= DoorGun || id >= NeedleGun && id <= FireFlower || id >= PrismRifle && id <= BlightLauncher;
        /// <summary>What flies slowly enough for everyone to see where it goes.</summary>
        internal static bool IsThrown(int id) => id == Hook || id >= HornetNest && id <= DoorGun || id >= NeedleGun && id <= FireFlower || id >= PrismRifle && id <= BlightLauncher;
        internal static IEnumerable<int> Ids => Recipes.Select(r => r.Id);
        /// <summary>A dedicated server draws nothing.</summary>
        internal static bool Headless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

        /// <summary>Safe to call at any time; does its work once for each list the game loads.</summary>
        internal static void Fill()
        {
            LootDatabase database = LootDatabase.Instance;
            if (database == null || database == _filled)
                return;
            _filled = database;
            if (!(AccessTools.Field(typeof(LootDatabase), "items").GetValue(database) is Dictionary<int, ItemDataEntry> items))
            {
                Plugin.Log.LogError("The game's list of items isn't where it was: no new weapons.");
                return;
            }
            if (_shelf == null)
            {
                // Things on an inactive shelf never wake up, so they serve as prefabs.
                var shelf = new GameObject("HungerGames.Weapons");
                shelf.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(shelf);
                _shelf = shelf.transform;
            }
            ItemDataEntry[] all = items.Values.ToArray();
            _bullet = new[] { "Kar98K", "AK-47", "M14", "Garand", "m1911" }
                .Select(name => all.FirstOrDefault(e => IsGun(e) && string.Equals(e.prefab.name.Trim(), name, StringComparison.OrdinalIgnoreCase)).prefab)
                .FirstOrDefault(p => p != null)?.GetComponent<Gun>().projectile;
            foreach (Recipe recipe in Recipes)
            {
                if (items.ContainsKey(recipe.Id))
                    continue;
                ItemDataEntry? found = Find(all, recipe);
                if (found == null)
                {
                    Plugin.Log.LogError(recipe.Name + ": none of these is in the game: " + string.Join(", ", recipe.Bases));
                    continue;
                }
                try
                {
                    items[recipe.Id] = Make(recipe, found.Value);
                    if (recipe.Id == NukeSlinger)
                        OwnBomb(items, items[recipe.Id].prefab.GetComponent<Gun>());
                    Plugin.Log.LogInfo(recipe.Name + " is made from " + found.Value.prefab.name + ".");
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError(recipe.Name + ": " + e);
                }
            }
            Extras.Fill(items, all, _shelf);
        }

        /// <summary>With ordinary rockets it could be loaded again and again; so it takes only a bomb that comes with it.</summary>
        private static void OwnBomb(Dictionary<int, ItemDataEntry> items, Gun gun)
        {
            if (gun.m_ammoType == null || !items.TryGetValue(gun.m_ammoType.GetComponent<Pickup>().m_itemIndex, out ItemDataEntry from))
                throw new InvalidOperationException("no ammunition to make the bomb from");
            GameObject made = UnityEngine.Object.Instantiate(from.prefab, _shelf);
            made.name = "HG_MiniNuke";
            made.transform.localPosition = Vector3.zero;
            made.transform.localRotation = Quaternion.identity;
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = MiniNuke;
            pickup.itemName = "Mini Nuke";
            pickup.m_quanitity = 1;
            Sprite icon = from.icon, weaponIcon = from.weaponIcon;
            if (!Headless)
            {
                Look.Hide(made);
                Transform model = Look.Build("Model", Models.Nuke(), made.transform).transform;
                Vector3 size = made.transform.localScale;
                model.localScale = new Vector3(1f / Mathf.Max(0.01f, size.x), 1f / Mathf.Max(0.01f, size.y), 1f / Mathf.Max(0.01f, size.z));
                icon = weaponIcon = Look.Draw(new[] { Part(Models.Nuke()) }, from.icon != null ? from.icon : from.pickup.icon);
                pickup.icon = icon;
            }
            items[MiniNuke] = new ItemDataEntry(made, icon, weaponIcon, from.review);
            gun.m_ammoType = made;
        }

        private static ItemDataEntry? Find(ItemDataEntry[] all, Recipe recipe)
        {
            foreach (string name in recipe.Bases)
                foreach (ItemDataEntry entry in all)
                    if (IsGun(entry) && string.Equals(entry.prefab.name.Trim(), name, StringComparison.OrdinalIgnoreCase))
                        return entry;
            if (recipe.Id == Hook)
                foreach (ItemDataEntry entry in all)
                    if (IsGun(entry) && entry.prefab.GetComponent<Gun>().projectile.GetComponentInChildren<ProjectileHitGrapple>(true) != null)
                        return entry;
            return null;
        }

        private static bool IsGun(ItemDataEntry entry)
        {
            if (entry.prefab == null)
                return false;
            Gun gun = entry.prefab.GetComponent<Gun>();
            return gun != null && gun.projectile != null;
        }

        private static ItemDataEntry Make(Recipe recipe, ItemDataEntry from)
        {
            GameObject made = UnityEngine.Object.Instantiate(from.prefab, _shelf);
            made.name = recipe.Prefab;
            made.transform.localPosition = Vector3.zero;
            made.transform.localRotation = Quaternion.identity;
            var pickup = made.GetComponent<Pickup>();
            pickup.m_itemIndex = recipe.Id;
            pickup.itemName = recipe.Name;

            // Even if a step below fails here and not elsewhere, the weapon exists under its number for everyone.
            try
            {
                var gun = made.GetComponent<Gun>();
                gun.projectile = UnityEngine.Object.Instantiate(gun.projectile, _shelf);
                gun.projectile.name = recipe.Prefab + "_Bullet";
                recipe.Change(gun);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(recipe.Name + " shoots like the weapon it is made from: " + e);
            }
            Sprite icon = from.icon, weaponIcon = from.weaponIcon;
            if (!Headless)
            {
                try
                {
                    recipe.Dress(made);
                    if (recipe.Picture != null)
                    {
                        KeyValuePair<Shape, P3>[] parts = recipe.Picture();
                        weaponIcon = Look.Draw(parts, from.weaponIcon != null ? from.weaponIcon : from.icon);
                        icon = weaponIcon;
                        pickup.icon = weaponIcon;
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError(recipe.Name + " looks like the weapon it is made from: " + e);
                }
            }
            return new ItemDataEntry(made, icon, weaponIcon, from.review);
        }

        /// <summary>For the server: into the list that chests are filled from.</summary>
        internal static void AddToLoot(float frequency)
        {
            LootPreset preset = TABGLootPresetDatabase.Instance?.GetMatchModifier(0)?.Preset;
            if (preset == null || preset.loot == null)
            {
                Plugin.Log.LogError("The game's list of loot isn't where it was: the new weapons won't lie in chests.");
                return;
            }
            preset.loot.RemoveAll(e => e.m_loot != null && e.m_loot.Any(l => l.loot != null && l.loot.GetComponent<Pickup>() is Pickup p && Has(p.m_itemIndex)) || Extras.IsOurs(e));
            if (frequency <= 0f)
                return;
            foreach (Recipe recipe in Recipes)
            {
                if (!LootDatabase.Instance.HasDataEntry(recipe.Id))
                    continue;
                Gun gun = LootDatabase.Instance.GetDataEntry(recipe.Id).prefab.GetComponent<Gun>();
                var loot = new List<Loot> { new Loot { loot = gun.gameObject, quanitity = 1 } };
                if (gun.m_ammoType != null)
                    loot.Add(new Loot { loot = gun.m_ammoType, quanitity = recipe.Id == NukeSlinger ? 1 : Mathf.Clamp(gun.bulletsInMag * 3, 6, 60) });
                preset.loot.Add(new LootDropWrapper(null) { lootName = recipe.Prefab, m_loot = loot.ToArray(), spawnRate = recipe.Rarity * Share * frequency });
            }
        }

        // ------------------------------------------------------------------ what each weapon does

        private static void MakeHook(Gun gun)
        {
            // Checked before anything is changed, so that it stays a working grapple if the game was rebuilt.
            GameObject bullet = Core(gun.projectile);
            gun.projectile = bullet;
            var hit = bullet.GetComponent<ProjectileHit>();
            var move = bullet.GetComponent<MoveTransform>();
            var ray = bullet.GetComponent<RaycastTrail>();
            if (hit == null || move == null || ray == null)
                throw new InvalidOperationException("the projectile isn't built as expected");

            Single(gun, HookProjectile.Cooldown, 1, 0f);
            // The other hand is free for a pistol, or for a second hook.
            gun.GetComponent<Pickup>().OneHanded = true;
            foreach (LeftHandPos second in gun.GetComponentsInChildren<LeftHandPos>(true))
                UnityEngine.Object.DestroyImmediate(second);
            // Without ammunition: only the pause between throws limits it.
            gun.m_ammoType = null;
            // The game's own channel for projectiles isn't used: the hook has its own message.
            gun.networkSyncProjectile = false;

            foreach (ProjectileHitEffect effect in bullet.GetComponentsInChildren<ProjectileHitEffect>(true))
                UnityEngine.Object.DestroyImmediate(effect);
            foreach (LineEffect line in bullet.GetComponentsInChildren<LineEffect>(true))
                line.gameObject.SetActive(false);
            foreach (RemoveAfterSeconds remove in bullet.GetComponentsInChildren<RemoveAfterSeconds>(true))
                UnityEngine.Object.DestroyImmediate(remove);
            hit.damage = HookProjectile.Damage;
            hit.force = 0f;
            hit.destroyOnHit = false;
            hit.goThroughAll = false;
            hit.objectsToSpawnOnHit = new ProjectileHitSpawn[0];
            hit.damageDropOffCurve = AnimationCurve.Linear(0f, 1f, 1000f, 1f);
            move.startForce = Vector3.forward * HookProjectile.Speed;
            move.startForceWorld = Vector3.zero;
            move.gravity = move.scalingGravity = move.drag = 0f;
            ray.extraRadius = 0.25f;
            foreach (Landfall.Network.ProjectileSyncWatcher watcher in bullet.GetComponentsInChildren<Landfall.Network.ProjectileSyncWatcher>(true))
                UnityEngine.Object.DestroyImmediate(watcher);
            bullet.AddComponent<HookProjectile>();
        }

        private static void DressHook(GameObject made)
        {
            Transform handle = Look.Replace(made, Models.HookHandle());
            GameObject head = Look.Build("HookHead", Models.HookHead(), handle);
            P3 m = Models.HookHandle().Muzzle;
            head.transform.localPosition = new Vector3(m.X, m.Y, m.Z);
            GameObject bullet = made.GetComponent<Gun>().projectile;
            Look.Hide(bullet);
            Transform flying = Look.Build("HookHead", Models.HookHead(), bullet.transform).transform;
            float unit = Mathf.Max(0.01f, bullet.transform.localScale.x);
            flying.localScale = Vector3.one * (HookProjectile.HeadSize / unit);
            flying.localPosition = Vector3.back * (HookProjectile.HeadLength / unit);
            HookProjectile.LinkMesh = Look.MeshOf(Models.Link());
        }

        private static void MakeGoldenRifle(Gun gun)
        {
            Single(gun, 1.6f, 5, 0f);
            gun.reloadTime = 4.2f;
            foreach (ProjectileHit hit in Hits(gun.projectile))
            {
                // One hit in the head kills, in the body it almost does.
                hit.damage = 85f;
                hit.damageDropOffCurve = AnimationCurve.Linear(0f, 1f, 1000f, 1f);
            }
            Look.Trail(gun.projectile, new Color(1f, 0.78f, 0.25f));
        }

        private static void MakeRailgun(Gun gun)
        {
            Single(gun, 1.5f, 10, 0f);
            gun.hipSpreadValue = 0f;
            gun.reloadTime = 3f;
            foreach (ProjectileHit hit in Hits(gun.projectile))
            {
                hit.damage = 120f;
                hit.damageDropOffCurve = AnimationCurve.Linear(0f, 1f, 1000f, 1f);
            }
            // Fast enough to hit at once, without a drop.
            Fly(gun.projectile, 1200f);
            Look.Trail(gun.projectile, new Color(0.25f, 1f, 0.35f));
        }

        private static void MakeBlaster(Gun gun)
        {
            Single(gun, 0.33f, 20, 0f);
            gun.hipSpreadValue = 1f;
            gun.reloadTime = 3f;
            GameObject splash = Blast.Prefab(_shelf, "HG_Blaster_Blast", 2.2f, 12f, 0.4f, new Color(0.35f, 1f, 0.3f));
            // It fires fast: with even a short fall from each bubble nobody would get up again.
            splash.GetComponent<Explosion>().knockDownMultiplier = 0f;
            foreach (ProjectileHit hit in Hits(gun.projectile))
            {
                hit.damage = 45f;
                hit.force *= 0.15f;
                // The game throws down whoever loses more than 60 at once, as from a bubble in the head.
                hit.ignoreBodypartModifier = true;
                hit.damageDropOffCurve = AnimationCurve.Linear(0f, 1f, 1000f, 1f);
                hit.objectsToSpawnOnHit = new[] { new ProjectileHitSpawn { effectObject = splash, any = true, spawnRotation = ProjectileHitSpawn.SpawnRotation.up } };
            }
            Fly(gun.projectile, 90f);
            Look.Trail(gun.projectile, new Color(0.35f, 1f, 0.3f));
        }

        private static void MakeKickback(Gun gun)
        {
            Single(gun, 0.31f, 2, 0f);
            gun.reloadTime = 1.45f;
            foreach (ProjectileHit hit in Hits(gun.projectile))
            {
                hit.damage *= 0.75f;
                hit.force *= 3f;
            }
            // The shot throws the shooter back, so a shot at the ground is a second jump.
            var recoil = gun.GetComponent<Recoil>();
            if (recoil != null)
                recoil.forceToAllRigs = 7f;
            Look.Trail(gun.projectile, new Color(1f, 0.55f, 0.25f));
        }

        private static void MakeHornetNest(Gun gun)
        {
            Single(gun, 0.8f, 1, 0f);
            gun.hipSpreadValue = 0.5f;
            gun.reloadTime = 4.5f;
            var gold = new Color(1f, 0.75f, 0.25f);

            GameObject wolf = Projectile("HG_Wolf", 26f, 0f, Wolf.Speed, 0f, 0.15f);
            wolf.AddComponent<Wolf>();
            wolf.GetComponent<ProjectileHit>().objectsToSpawnOnHit = Leaves(Blast.Prefab(_shelf, "HG_Wolf_Blast", 1.2f, 4f, 0f, gold));
            if (!Headless)
                Look.Build("Model", Models.Rocket(), wolf.transform).transform.localScale = Vector3.one * (0.6f / Mathf.Max(0.01f, wolf.transform.localScale.x));
            Look.Trail(wolf, gold);
            WolfPrefab = wolf;

            GameObject blast = Blast.Prefab(_shelf, "HG_HornetNest_Blast", 4f, 15f, 5f, gold);
            blast.AddComponent<WolfPack>();
            GameObject rocket = Projectile("HG_HornetNest_Bullet", 70f, 900f, 42f, 0f, 0f);
            rocket.GetComponent<ProjectileHit>().objectsToSpawnOnHit = Leaves(blast);
            Look.Trail(rocket, gold);
            gun.projectile = rocket;
        }

        private static void MakeFeatherKnives(Gun gun)
        {
            Single(gun, 0.28f, 5, 0f);
            gun.reloadTime = 2f;
            Thrown(gun, false);
            gun.projectile = Projectile("HG_FeatherKnives_Bullet", 65f, 250f, 85f, 2f, 0.03f);
            gun.projectile.AddComponent<Kunai>();
        }

        private static void MakeGolfClub(Gun gun)
        {
            Single(gun, 1.2f, 1, 0f);
            Thrown(gun, true);
            gun.projectile = Projectile("HG_GolfClub_Bullet", 70f, 2500f, 48f, 13f, 0.08f);
            gun.projectile.AddComponent<GolfBall>();
        }

        private static void MakeStickyLauncher(Gun gun)
        {
            Single(gun, 0.6f, 8, 0f);
            gun.reloadTime = 3.2f;
            gun.projectile = Projectile("HG_StickyLauncher_Bullet", 0f, 0f, 26f, 16f, 0.05f);
            gun.projectile.AddComponent<StickyBomb>();
            Blasts[StickyLauncher] = Blast.Prefab(_shelf, "HG_StickyLauncher_Blast", 3.4f, 16f, 9f, new Color(1f, 0.45f, 0.2f));
        }

        private static void MakeCatGun(Gun gun)
        {
            // Nine lives.
            Single(gun, 0.5f, 9, 0f);
            gun.reloadTime = 2.8f;
            gun.projectile = Projectile("HG_CatGun_Bullet", 38f, 800f, 46f, 10f, 0.14f);
            gun.projectile.AddComponent<FlyingCat>();
        }

        private static void MakeChoirBell(Gun gun)
        {
            Single(gun, 15f, 1, 0f);
            Thrown(gun, true);
            gun.projectile = Projectile("HG_ChoirBell_Bullet", 0f, 0f, 20f, 15f, 0.05f);
            gun.projectile.AddComponent<ChoirBell>();
            Blasts[ChoirBell] = Blast.Prefab(_shelf, "HG_ChoirBell_Blast", 8f, 45f, 14f, new Color(1f, 0.9f, 0.5f));
        }

        private static void MakeDoorGun(Gun gun)
        {
            Single(gun, 0.6f, 1, 0f);
            Gentle(gun, true);
            gun.projectile = Projectile("HG_DoorGun_Bullet", 0f, 0f, 90f, 0f, 0f);
            gun.projectile.AddComponent<DoorSpark>();
        }

        private static void MakeNeedleGun(Gun gun)
        {
            Single(gun, 0.13f, 24, 0.9f);
            gun.hasSingleFire = false;
            gun.hasFullAuto = true;
            gun.reloadTime = 2.4f;
            Gentle(gun, false);
            gun.projectile = Projectile("HG_NeedleGun_Bullet", 7f, 60f, Needle.Speed, 0f, 0.05f);
            gun.projectile.GetComponent<ProjectileHit>().ignoreBodypartModifier = true;
            gun.projectile.AddComponent<Needle>();
            var pink = new Color(1f, 0.35f, 0.85f);
            Look.Trail(gun.projectile, pink);
            GameObject blast = Blast.Prefab(_shelf, "HG_NeedleGun_Blast", 2.6f, 10f, 5f, pink);
            blast.GetComponent<Explosion>().knockDownMultiplier = 0f;
            Blasts[NeedleGun] = blast;
        }

        private static void MakeSheep(Gun gun)
        {
            Single(gun, 14f, 1, 0f);
            Thrown(gun, true);
            gun.projectile = Projectile("HG_Sheep_Bullet", 0f, 0f, 11f, 16f, 0.1f);
            gun.projectile.AddComponent<Sheep>();
            Blasts[SheepGun] = Blast.Prefab(_shelf, "HG_Sheep_Blast", 5.5f, 34f, 13f, new Color(1f, 0.6f, 0.3f));
        }

        private static void MakeNukeSlinger(Gun gun)
        {
            Single(gun, 1f, 1, 0f);
            gun.reloadTime = 2.5f;
            GameObject blast = Blast.Prefab(_shelf, "HG_NukeSlinger_Blast", 16f, 60f, 20f, new Color(1f, 0.7f, 0.3f));
            blast.AddComponent<Mushroom>();
            gun.projectile = Projectile("HG_NukeSlinger_Bullet", 80f, 900f, 34f, 13f, 0.05f);
            gun.projectile.GetComponent<ProjectileHit>().objectsToSpawnOnHit = Leaves(blast);
        }

        private static void MakeBoomerang(Gun gun)
        {
            // Caught, it is ready at once; this is for when it can't be.
            Single(gun, 2.6f, 1, 0f);
            Thrown(gun, true);
            gun.projectile = Projectile("HG_Boomerang_Bullet", 40f, 500f, HungerGames.Weapons.Boomerang.Speed, 0f, 0.22f);
            var hit = gun.projectile.GetComponent<ProjectileHit>();
            hit.destroyOnHit = false;
            hit.goThroughAll = true;
            hit.ignoreBodypartModifier = true;
            gun.projectile.AddComponent<Boomerang>();
        }

        private static void MakeFireFlower(Gun gun)
        {
            Single(gun, 0.32f, 12, 0f);
            gun.reloadTime = 2f;
            Gentle(gun, false);
            var fire = new Color(1f, 0.55f, 0.2f);
            gun.projectile = Projectile("HG_FireFlower_Bullet", 30f, 150f, 27f, 20f, 0.08f);
            gun.projectile.GetComponent<ProjectileHit>().ignoreBodypartModifier = true;
            gun.projectile.AddComponent<Fireball>();
            Look.Trail(gun.projectile, fire);
        }

        private static void MakePrismRifle(Gun gun)
        {
            Automatic(gun, 0.125f, 30, 0.35f, 2.3f);
            gun.projectile = Projectile("HG_PrismRifle_Bullet", 19f, 120f, Prism.Speed, 0f, 0.03f);
            gun.projectile.AddComponent<Prism>();
            Look.Trail(gun.projectile, new Color(0.45f, 1f, 1f));
        }

        private static void MakeArcWeaver(Gun gun)
        {
            Automatic(gun, 0.08f, 36, 1.1f, 2f);
            gun.projectile = Projectile("HG_ArcWeaver_Bullet", 13f, 60f, 170f, 0f, 0.02f);
            gun.projectile.AddComponent<ArcRound>();
            Look.Trail(gun.projectile, new Color(0.45f, 0.7f, 1f));
            // Felt by the one it reaches, but it neither throws nor knocks down.
            GameObject spark = Blast.Prefab(_shelf, "HG_ArcWeaver_Blast", 1.1f, 6f, 0f, new Color(0.45f, 0.7f, 1f));
            spark.GetComponent<Explosion>().knockDownMultiplier = 0f;
            Blasts[ArcWeaver] = spark;
        }

        private static void MakeBlightLauncher(Gun gun)
        {
            Single(gun, 1.1f, 4, 0f);
            gun.reloadTime = 3.2f;
            Gentle(gun, false);
            var pool = new GameObject("HG_BlightLauncher_Pool");
            pool.transform.SetParent(_shelf, false);
            var harm = pool.AddComponent<Explosion>();
            harm.checkForOwner = true;
            harm.radius = Blight.Radius;
            harm.damage = 2.2f;
            harm.flatDamage = true;
            harm.force = harm.unscalingForce = 0f;
            harm.knockDownMultiplier = 0f;
            pool.AddComponent<Blight>();
            gun.projectile = Projectile("HG_BlightLauncher_Bullet", 35f, 200f, 36f, 13f, 0.06f);
            gun.projectile.GetComponent<ProjectileHit>().ignoreBodypartModifier = true;
            gun.projectile.GetComponent<ProjectileHit>().objectsToSpawnOnHit = Leaves(pool);
            Look.Trail(gun.projectile, new Color(0.25f, 1f, 0.7f));
        }

        private static void Automatic(Gun gun, float pause, int magazine, float spread, float reload)
        {
            Single(gun, pause, magazine, spread);
            gun.hasSingleFire = false;
            gun.hasFullAuto = true;
            gun.reloadTime = reload;
            Gentle(gun, false);
        }

        private static ProjectileHitSpawn[] Leaves(GameObject thing) =>
            new[] { new ProjectileHitSpawn { effectObject = thing, any = true, spawnRotation = ProjectileHitSpawn.SpawnRotation.up } };

        /// <summary>Thrown or hit by hand: gone from the hands until the next one is ready.</summary>
        private static void Thrown(Gun gun, bool withoutAmmo)
        {
            Gentle(gun, withoutAmmo);
            gun.gameObject.AddComponent<InHand>();
        }

        /// <summary>No powder in it: no flash, no bang, no kick, one in the hands.</summary>
        private static void Gentle(Gun gun, bool withoutAmmo)
        {
            if (withoutAmmo)
                gun.m_ammoType = null;
            gun.GetComponent<Pickup>().OneHanded = false;
            foreach (ParticleSystem part in gun.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.EmissionModule emission = part.emission;
                emission.enabled = false;
            }
            var recoil = gun.GetComponent<Recoil>();
            if (recoil != null)
                recoil.publicMultiplier *= 0.2f;
            var sound = gun.GetComponent<GunSFX>();
            GunSFX quiet = LootDatabase.Instance.GetPickups().Where(IsGun).Where(e => e.prefab.name.IndexOf("crossbow", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(e => e.prefab.GetComponent<GunSFX>()).FirstOrDefault(q => q != null && !string.IsNullOrEmpty(q.shootSound));
            if (sound != null && quiet != null)
                sound.shootSound = quiet.shootSound;
        }

        /// <summary>The object that flies and hits, without what may be around it.</summary>
        private static GameObject Core(GameObject bullet)
        {
            GameObject core = Hits(bullet)[0].gameObject;
            if (core != bullet)
                core.transform.SetParent(_shelf, false);
            return core;
        }

        private static GameObject Projectile(string name, float damage, float force, float speed, float gravity, float fat)
        {
            if (_bullet == null)
                throw new InvalidOperationException("no plain bullet found");
            GameObject bullet = Core(UnityEngine.Object.Instantiate(_bullet, _shelf));
            bullet.name = name;
            bullet.SetActive(true);
            foreach (ProjectileHitEffect effect in bullet.GetComponentsInChildren<ProjectileHitEffect>(true))
                UnityEngine.Object.DestroyImmediate(effect);
            foreach (ProjectileHitSticky sticky in bullet.GetComponentsInChildren<ProjectileHitSticky>(true))
                UnityEngine.Object.DestroyImmediate(sticky);
            foreach (RemoveAfterSeconds remove in bullet.GetComponents<RemoveAfterSeconds>())
                UnityEngine.Object.DestroyImmediate(remove);
            foreach (RandomizeRotation random in bullet.GetComponentsInChildren<RandomizeRotation>(true))
                random.spread = 0f;
            var hit = bullet.GetComponent<ProjectileHit>();
            hit.damage = damage;
            hit.force = force;
            hit.destroyOnHit = true;
            hit.goThroughAll = false;
            hit.objectsToSpawnOnHit = new ProjectileHitSpawn[0];
            hit.damageDropOffCurve = AnimationCurve.Linear(0f, 1f, 1000f, 1f);
            var move = bullet.GetComponent<MoveTransform>();
            move.startForce = Vector3.forward * speed;
            move.startForceWorld = Vector3.zero;
            move.gravity = gravity;
            move.scalingGravity = move.drag = 0f;
            bullet.GetComponent<RaycastTrail>().extraRadius = fat;
            if (!Headless)
                Look.Hide(bullet);
            return bullet;
        }

        private static void Single(Gun gun, float pause, int magazine, float spread)
        {
            gun.hasSingleFire = true;
            gun.hasBurst = gun.hasFullAuto = gun.alwaysAllowHoldToFireGun = gun.hasWindUp = false;
            gun.burst = 0;
            gun.lastBurstProjectile = null;
            gun.rateOfFire = pause;
            gun.bulletsInMag = magazine;
            gun.extraSpread = spread;
        }

        private static ProjectileHit[] Hits(GameObject bullet)
        {
            ProjectileHit[] hits = bullet.GetComponentsInChildren<ProjectileHit>(true);
            if (hits.Length == 0)
                throw new InvalidOperationException("the projectile hits nothing");
            return hits;
        }

        private static void Fly(GameObject bullet, float speed)
        {
            foreach (MoveTransform move in bullet.GetComponentsInChildren<MoveTransform>(true))
            {
                move.startForce = Vector3.forward * speed;
                move.gravity = move.scalingGravity = move.drag = 0f;
            }
        }
    }
}
