using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>The server's side of lucky blocks and slot machines: where they stand and what comes out.</summary>
    internal static partial class Server
    {
        private const float Reach = 7f, Fuse = 3f, SpinLasts = 3f, Between = 45f;
        private const int SpinsInMachine = 8;

        private sealed class Stand
        {
            internal Spot Spot;
            internal int Left;
            internal float FreeAt;
            internal Vector3 At => new Vector3(Spot.X, Spot.Y, Spot.Z);
        }

        /// <summary>Something that happens in a moment.</summary>
        private sealed class Later { internal float At; internal System.Action<ServerClient, GameRoom> Do; }

        private static readonly Dictionary<ushort, Stand> Stands = new Dictionary<ushort, Stand>();
        private static readonly List<Later> Soon = new List<Later>();
        private static readonly HashSet<byte> _unshown = new HashSet<byte>(), LandedOnce = new HashSet<byte>();
        private static ushort _nextId;
        private static bool _arenaIsReady;

        private static void ClearLuck()
        {
            Stands.Clear();
            Soon.Clear();
            _unshown.Clear();
            LandedOnce.Clear();
            _nextId = 0;
            _arenaIsReady = false;
        }

        // ------------------------------------------------------------------ where they stand

        internal static void PlaceSpots(GameRoom room)
        {
            Stands.Clear();
            int blocks = Mathf.Clamp(Plugin.Blocks.Value, 0, 400), machines = Mathf.Clamp(Plugin.Machines.Value, 0, 100);
            List<Vector3> loot = room.Weapons.Select(w => w.Position).ToList();
            if (!On || blocks + machines == 0 || loot.Count == 0)
                return;
            var taken = new List<Vector3>();
            int open = 0;
            for (int attempt = 0; attempt < (blocks + machines) * 60 && taken.Count < blocks + machines; attempt++)
            {
                Vector3 near = loot[Random.Range(0, loot.Count)];
                Vector3 at = near + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4f, 14f);
                if (!Outside(at, near.y, out Vector3 ground))
                    continue;
                open++;
                if (taken.Any(t => (t - ground).sqrMagnitude < Between * Between))
                    continue;
                // Machines first, so that they aren't what is missing when space runs out.
                Build(taken.Count < machines, ground);
                taken.Add(ground);
            }
            Plugin.Log.LogInfo(Stands.Values.Count(s => !s.Spot.Machine) + " lucky blocks and " + Stands.Values.Count(s => s.Spot.Machine) + " slot machines stand on the map (" + open + " places outside were found).");
        }

        /// <summary>The maps of the Hunger Games are built by the arena mod, which knows where there is room on them.</summary>
        private static void PlaceOnArena(ServerClient server)
        {
            int blocks = Mathf.Clamp(Plugin.ArenaBlocks.Value, 0, 100), machines = Mathf.Clamp(Plugin.ArenaMachines.Value, 0, 30);
            if (blocks + machines == 0)
                return;
            List<Vector3> places = Arena.Places((blocks + machines) * 10);
            List<int> taken = Spread.Pick(places.Select(p => new[] { p.x, p.y, p.z }).ToList(), blocks + machines, 18f, 12f, 7f);
            // In a random order already. Of too few places the machines get no more than their share.
            machines = Mathf.Min(machines, Mathf.CeilToInt(taken.Count * (float)machines / (blocks + machines)));
            for (int i = 0; i < taken.Count; i++)
                Build(i < machines, places[taken[i]]);
            Plugin.Log.LogInfo((taken.Count - Mathf.Min(machines, taken.Count)) + " lucky blocks and " + Mathf.Min(machines, taken.Count) + " slot machines stand on this map (" + places.Count + " places were free).");
            ShowSpots(server, byte.MaxValue);
        }

        private static Stand Build(bool machine, Vector3 at)
        {
            var stand = new Stand { Left = SpinsInMachine, Spot = new Spot { Id = _nextId++, Machine = machine, X = at.x, Y = at.y, Z = at.z, Turn = Random.Range(0f, 360f) } };
            Stands[stand.Spot.Id] = stand;
            return stand;
        }

        /// <summary>Flat ground under the open sky, about as high as the things that lie nearby, with room to stand.</summary>
        private static bool Outside(Vector3 at, float level, out Vector3 ground)
        {
            int solid = LayerMask.GetMask("Map", "Terrain");
            ground = at;
            if (!Physics.Raycast(new Vector3(at.x, level + 80f, at.z), Vector3.down, out RaycastHit hit, 90f, solid, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(hit.point.y - level) > 2.5f || hit.normal.y < 0.96f)
                return false;
            ground = hit.point;
            return !Physics.CheckBox(ground + Vector3.up * 1.4f, new Vector3(0.8f, 1.1f, 0.8f), Quaternion.identity, solid, QueryTriggerInteraction.Ignore);
        }

        private static void ShowSpots(ServerClient server, byte to, IEnumerable<Stand> some = null)
        {
            if (!HasLuck)
                return;
            Spot[] all = (some ?? Stands.Values).Select(s => s.Spot).ToArray();
            // In small parcels.
            for (int i = 0; i < all.Length; i += 40)
                Send(server, new Message { What = Message.Kind.Spots, Spots = all.Skip(i).Take(40).ToArray() }, to);
        }

        internal static void LandedLucky(ServerClient server, byte sender)
        {
            TABGPlayerServer player = server.GameRoomReference?.FindPlayer(sender);
            if (!On || player == null)
                return;
            // Once more, in case the player's game wasn't ready at first. It skips those it knows.
            ShowSpots(server, sender);
            if (!Plugin.TestLuck.Value || !LandedOnce.Add(sender))
                return;
            var made = new List<Stand>();
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = player.PlayerPosition + Quaternion.Euler(0f, 360f / 7f * i, 0f) * Vector3.forward * 5f;
                if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 30f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    at = hit.point;
                made.Add(Build(i == 0, at));
            }
            ShowSpots(server, byte.MaxValue, made);
        }

        // ------------------------------------------------------------------ using them

        private static void Open(ServerClient server, GameRoom room, byte sender, ushort id)
        {
            TABGPlayerServer player = room.FindPlayer(sender);
            if (!HasLuck || room.CurrentGameState != GameState.Started || !Reachable(player) || player.IsDowned
                || !Stands.TryGetValue(id, out Stand stand) || Vector3.Distance(player.PlayerPosition, stand.At) > Reach)
                return;
            if (!stand.Spot.Machine)
            {
                Stands.Remove(id);
                Give(server, room, player, id, Odds.Pick(On ? Odds.Block : Odds.ArenaBlock, Random.value), stand);
                return;
            }
            if (stand.Spot.Broken || Time.unscaledTime < stand.FreeAt)
                return;
            Luck luck = Odds.Pick(Odds.Machine, Random.value);
            stand.FreeAt = Time.unscaledTime + SpinLasts + 1.5f;
            Send(server, new Message { What = Message.Kind.Spin, Id = id, Number = (byte)luck, First = sender }, byte.MaxValue);
            After(SpinLasts, (s, r) =>
            {
                // Whoever left or died meanwhile gets nothing; the machine still counts the turn.
                TABGPlayerServer then = r.FindPlayer(sender);
                if (Reachable(then))
                    Give(s, r, then, id, luck, stand);
                if (--stand.Left > 0)
                    return;
                stand.Spot.Broken = true;
                Send(s, new Message { What = Message.Kind.Broken, Id = id }, byte.MaxValue);
            });
        }

        private static void Give(ServerClient server, GameRoom room, TABGPlayerServer player, ushort id, Luck luck, Stand stand)
        {
            try
            {
                if (!Happen(server, room, player, luck, stand))
                {
                    luck = stand.Spot.Machine ? Luck.Heal : luck == Luck.Revive || luck == Luck.AnyWeapon ? Luck.Guns : Luck.Toss;
                    Happen(server, room, player, luck, stand);
                }
            }
            finally
            {
                // The block is gone on the server, so it has to go everywhere.
                Plugin.Log.LogInfo("Player " + player.PlayerIndex + " gets " + luck + " from " + (stand.Spot.Machine ? "machine " : "block ") + id + ".");
                Send(server, new Message { What = Message.Kind.Luck, Id = id, Number = (byte)luck, First = player.PlayerIndex, Name = player.PlayerName ?? "" }, byte.MaxValue);
            }
        }

        /// <returns>False if it can't happen now, for example because there is nobody else.</returns>
        private static bool Happen(ServerClient server, GameRoom room, TABGPlayerServer player, Luck luck, Stand stand)
        {
            bool machine = stand.Spot.Machine;
            switch (luck)
            {
                case Luck.Guns: return Pour(server, room, player, stand, Goods.Some(room, Goods.Sort.Gun, machine ? 1 : 2));
                case Luck.Rain: return Pour(server, room, player, stand, Goods.Some(room, Goods.Sort.Any, 8));
                case Luck.Grenades: return Pour(server, room, player, stand, Goods.Some(room, Goods.Sort.Grenade, machine ? 2 : 4));
                case Luck.Buffs: return Pour(server, room, player, stand, Goods.Some(room, Goods.Sort.Buff, machine ? 1 : 2));
                case Luck.Medicine: return Pour(server, room, player, stand, Goods.Some(room, Goods.Sort.Health, 2).Concat(Goods.Some(room, Goods.Sort.Armour, 1)).ToList());
                case Luck.Treasure:
                    List<KeyValuePair<int, int>> best = Goods.Some(room, Goods.Sort.RareGun, 2).Concat(Goods.Some(room, Goods.Sort.Buff, 1)).ToList();
                    if (On)
                        best.AddRange(Tablet());
                    return Pour(server, room, player, stand, best);
                case Luck.Tablet:
                    return Pour(server, room, player, stand, Tablet());
                case Luck.AnyWeapon:
                    return LootDatabase.Instance.HasDataEntry(Item.WeaponsId) && Goods.Weapons(room).Count > 0
                        && Pour(server, room, player, stand, new List<KeyValuePair<int, int>> { new KeyValuePair<int, int>(Item.WeaponsId, 1) });
                case Luck.Heal:
                    Send(server, new Message { What = Message.Kind.Heal }, player.PlayerIndex);
                    return true;
                case Luck.Cars: return DropCars(server, room, player, player.PlayerIndex);
                case Luck.Toss:
                    Send(server, new Message { What = Message.Kind.Toss }, player.PlayerIndex);
                    return true;
                case Luck.Visit:
                case Luck.Swap:
                    List<TABGPlayerServer> others = room.Players.Where(p => p != player && Reachable(p) && !p.IsDowned && p.GroupIndex != player.GroupIndex).ToList();
                    if (others.Count == 0)
                        return false;
                    TABGPlayerServer other = others[Random.Range(0, others.Count)];
                    Vector3 here = player.PlayerPosition, there = other.PlayerPosition;
                    if (luck == Luck.Swap)
                    {
                        MoveTo(server, other, here);
                        Send(server, new Message { What = Message.Kind.News, Number = (byte)Effect.Swap, First = other.PlayerIndex, Second = player.PlayerIndex, Name = other.PlayerName, OtherName = player.PlayerName }, other.PlayerIndex);
                    }
                    else
                        there = Beside(there);
                    MoveTo(server, player, there);
                    return true;
                case Luck.Reveal:
                    Revealed[player.PlayerIndex] = Time.unscaledTime + Mathf.Clamp(Plugin.RevealSeconds.Value, 5f, 120f);
                    return true;
                case Luck.Curse:
                    CurseOffer? curse = Curses.Any(player.PlayerIndex);
                    return curse != null && Curses.Give(player.PlayerIndex, curse.Value, m => Send(server, m, byte.MaxValue));
                case Luck.Revive:
                    int back = Arena.Revive(stand.At);
                    Plugin.Log.LogInfo(back + " dead players come back.");
                    return back > 0;
                case Luck.Dynamite:
                    Vector3 at = stand.At + Vector3.up * 0.8f;
                    After(Fuse, (s, r) => Send(s, new Message { What = Message.Kind.Boom, X = at.x, Y = at.y, Z = at.z }, byte.MaxValue));
                    return true;
                default:
                    return true;
            }
        }

        /// <summary>One of the two nasty kinds.</summary>
        private static List<KeyValuePair<int, int>> Tablet() =>
            new[] { Item.Id, Item.CursedId }.Where(LootDatabase.Instance.HasDataEntry).OrderBy(i => Random.value).Take(1).Select(i => new KeyValuePair<int, int>(i, 1)).ToList();

        private static void MoveTo(ServerClient server, TABGPlayerServer who, Vector3 to) =>
            Send(server, new Message { What = Message.Kind.Move, X = to.x, Y = to.y, Z = to.z }, who.PlayerIndex);

        /// <summary>Some steps away, if there is free ground; otherwise the very place.</summary>
        private static Vector3 Beside(Vector3 at)
        {
            if (!On)
            {
                List<Vector3> near = Arena.Places(400).Where(p => Mathf.Abs(p.y - at.y) < 4f && (p - at).sqrMagnitude > 4f * 4f && (p - at).sqrMagnitude < 20f * 20f).ToList();
                return near.Count == 0 ? at : near[Random.Range(0, near.Count)] + Vector3.up;
            }
            for (int i = 0; i < 20; i++)
                if (Outside(at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(8f, 16f), at.y, out Vector3 ground))
                    return ground + Vector3.up;
            return at;
        }

        /// <summary>Things fall out in a ring; a machine throws them out in front.</summary>
        private static bool Pour(ServerClient server, GameRoom room, TABGPlayerServer by, Stand stand, List<KeyValuePair<int, int>> things)
        {
            Quaternion front = Quaternion.Euler(0f, stand.Spot.Turn, 0f);
            for (int i = 0; i < things.Count; i++)
            {
                Vector3 aside = stand.Spot.Machine ? front * new Vector3((i - (things.Count - 1) / 2f) * 0.45f, 0f, 1.1f)
                    : Quaternion.Euler(0f, 360f * i / things.Count, 0f) * Vector3.forward * (things.Count > 6 ? 1.6f : 0.9f);
                PutItem(server, room, by, things[i].Key, things[i].Value, stand.At + aside + Vector3.up * 0.6f);
            }
            return things.Count > 0;
        }

        private static void After(float seconds, System.Action<ServerClient, GameRoom> what) => Soon.Add(new Later { At = Time.unscaledTime + seconds, Do = what });

        private static void TickLuck(ServerClient server)
        {
            GameRoom room = server.GameRoomReference;
            if (room == null)
                return;
            if (_unshown.Count > 0)
            {
                foreach (byte player in _unshown)
                    ShowSpots(server, player);
                _unshown.Clear();
            }
            if (!_arenaIsReady && room.CurrentGameState == GameState.Started)
            {
                _arenaIsReady = true;
                if (OnArena)
                    PlaceOnArena(server);
            }
            for (int i = Soon.Count - 1; i >= 0; i--)
            {
                Later later = Soon[i];
                if (Time.unscaledTime < later.At)
                    continue;
                Soon.RemoveAt(i);
                try
                {
                    later.Do(server, room);
                }
                catch (System.Exception e)
                {
                    Plugin.Log.LogError(e);
                }
            }
        }
    }

    /// <summary>What can come out, taken from the list of loot that the match itself uses, new weapons and buffs included.</summary>
    internal static class Goods
    {
        /// <summary>Of the weapons plugin.</summary>
        private const int NukeSlinger = 30033;

        internal enum Sort { Any, Gun, RareGun, Grenade, Buff, Health, Armour }

        private static List<LootDropWrapper> InMatch(GameRoom room, System.Func<LootDropWrapper, bool> fits)
        {
            bool arena = !Server.On;
            string weapons = arena ? Arena.Weapons : "Mixed";
            // On a map of the Hunger Games the same list as for its chests.
            var modifier = arena ? null : AccessTools.Field(typeof(GameRoom), "m_CurrentMatchModifier")?.GetValue(room) as MatchModifier;
            LootPreset preset = modifier?.Preset ?? TABGLootPresetDatabase.Instance?.GetMatchModifier(0)?.Preset;
            return preset == null || preset.loot == null ? new List<LootDropWrapper>() : preset.loot.Where(l => l.spawnRate > 0f && fits(l) && (!arena || Belongs(l, weapons))).ToList();
        }

        /// <summary>Whatever shoots or hits and can be found in this match. The Nuke Slinger isn't for the asking.</summary>
        internal static List<int> Weapons(GameRoom room) => InMatch(room, IsWeapon).Select(l => First(l).m_itemIndex).Distinct().ToList();

        /// <summary>This weapon with its ammunition; nothing if this match doesn't have it.</summary>
        internal static List<KeyValuePair<int, int>> Weapon(GameRoom room, int item)
        {
            LootDropWrapper one = InMatch(room, l => IsWeapon(l) && First(l).m_itemIndex == item).FirstOrDefault();
            return one == null ? new List<KeyValuePair<int, int>>() : Contents(one);
        }

        private static bool IsWeapon(LootDropWrapper l)
        {
            Pickup p = First(l);
            return p != null && p.weaponType == Pickup.WeaponType.Weapon && p.m_itemIndex != NukeSlinger && !Item.Is(p.m_itemIndex)
                && LootDatabase.Instance.HasDataEntry(p.m_itemIndex) && (p.GetComponent<Gun>() != null || p.GetComponent<MeleeWeapon>() != null);
        }

        /// <summary>Items and how many of each. A gun comes with ammunition.</summary>
        internal static List<KeyValuePair<int, int>> Some(GameRoom room, Sort sort, int count)
        {
            var things = new List<KeyValuePair<int, int>>();
            List<LootDropWrapper> fits = InMatch(room, l => Fits(l, sort));
            if (sort == Sort.RareGun && fits.Count > 4)
                fits = fits.OrderBy(l => l.spawnRate).Take(Mathf.Max(4, fits.Count / 4)).ToList();
            for (int i = 0; i < count && fits.Count > 0; i++)
            {
                LootDropWrapper one = Draw(fits, sort != Sort.RareGun);
                if (fits.Count > 1)
                    fits.Remove(one);
                things.AddRange(Contents(one));
            }
            return things;
        }

        private static List<KeyValuePair<int, int>> Contents(LootDropWrapper one)
        {
            var things = new List<KeyValuePair<int, int>>();
            bool ammunition = false;
            foreach (Loot l in one.m_loot)
            {
                Pickup p = l.loot != null ? l.loot.GetComponent<Pickup>() : null;
                if (p == null || !LootDatabase.Instance.HasDataEntry(p.m_itemIndex))
                    continue;
                ammunition |= p.weaponType == Pickup.WeaponType.Ammo;
                things.Add(new KeyValuePair<int, int>(p.m_itemIndex, Mathf.Max(1, l.quanitity)));
            }
            GameObject needs = First(one)?.Gun?.m_ammoType;
            Pickup rounds = needs != null ? needs.GetComponent<Pickup>() : null;
            if (!ammunition && rounds != null && LootDatabase.Instance.HasDataEntry(rounds.m_itemIndex))
                things.Add(new KeyValuePair<int, int>(rounds.m_itemIndex, 40));
            return things;
        }

        private static Pickup First(LootDropWrapper l) => l.m_loot != null && l.m_loot.Length > 0 && l.m_loot[0].loot != null ? l.m_loot[0].loot.GetComponent<Pickup>() : null;

        /// <summary>The same choice as the arena mod makes for its chests: its owner may want no new or no modern weapons.</summary>
        private static bool Belongs(LootDropWrapper l, string weapons)
        {
            Pickup p = First(l);
            if (Ours(p))
                return weapons == "Mixed" && p.weaponType == Pickup.WeaponType.Weapon;
            if (weapons != "Medieval")
                return true;
            if (p.GetComponent<Gun>() != null)
                return (p.name + " " + p.itemName).IndexOf("bow", System.StringComparison.OrdinalIgnoreCase) >= 0;
            return p.weaponType != Pickup.WeaponType.Ammo && p.weaponType != Pickup.WeaponType.WeaponAttatchment;
        }

        private static bool Fits(LootDropWrapper l, Sort sort)
        {
            Pickup p = First(l);
            if (p == null || !LootDatabase.Instance.HasDataEntry(p.m_itemIndex))
                return false;
            switch (sort)
            {
                case Sort.Any: return true;
                case Sort.Grenade: return p.weaponType == Pickup.WeaponType.Grenade;
                case Sort.Buff: return p.weaponType == Pickup.WeaponType.Blessing || Ours(p) && p.weaponType == Pickup.WeaponType.Health;
                case Sort.Health: return !Ours(p) && p.weaponType == Pickup.WeaponType.Health;
                case Sort.Armour: return p.weaponType == Pickup.WeaponType.Armor;
                // One shot that ends everything has to stay as rare as its place in the list says, so no even draw for it.
                case Sort.RareGun: return p.m_itemIndex != NukeSlinger && Fits(l, Sort.Gun);
                default: return p.weaponType == Pickup.WeaponType.Weapon && p.GetComponent<Gun>() != null;
            }
        }

        private static LootDropWrapper Draw(List<LootDropWrapper> from, bool byRate)
        {
            if (!byRate)
                return from[Random.Range(0, from.Count)];
            float left = Random.Range(0f, from.Sum(l => l.spawnRate));
            foreach (LootDropWrapper l in from)
                if ((left -= l.spawnRate) <= 0f)
                    return l;
            return from[from.Count - 1];
        }

        /// <summary>The weapons plugin makes its potions and the like from bandages, but they don't heal.</summary>
        private static bool Ours(Pickup p) => p.m_itemIndex >= 30001 && p.m_itemIndex <= 30999;
    }
}
