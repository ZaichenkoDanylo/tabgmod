using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>
    /// Everything is decided here: who has a tablet, whom it can hit and where people are. A player's game only asks,
    /// and moves its own player when told to, because in TABG each game decides where its player is.
    /// </summary>
    internal static partial class Server
    {
        private const string Mode = "StandardPlus";
        // Counted from when the player's game has loaded: it can't answer while loading.
        private const float Patience = 10f;
        private const float SeenEvery = 0.2f;

        private static readonly Dictionary<byte, float> Waiting = new Dictionary<byte, float>();
        /// <summary>Who is revealed, and until when.</summary>
        private static readonly Dictionary<byte, float> Revealed = new Dictionary<byte, float>();
        /// <summary>Who has got the tablets for trying.</summary>
        private static readonly HashSet<byte> Given = new HashSet<byte>();
        private static float _nextSeen;

        /// <summary>Whether this match is Standard+. Known once the room is made.</summary>
        internal static bool On => Arena.ModeId == Mode;

        /// <summary>A map of the Hunger Games, if its owner wants lucky blocks there. No tablets and no cars.</summary>
        private static bool OnArena => Plugin.OnHungerGames.Value && Arena.ModeId == "HungerGames";

        private static bool HasLuck => On || OnArena;

        internal static void NewRoom()
        {
            Waiting.Clear();
            Revealed.Clear();
            Bounties.Clear();
            Jars.Clear();
            Given.Clear();
            CarPark.Clear();
            ClearLuck();
            Curses.Clear();
            Item.Fill();
        }

        // ------------------------------------------------------------------ who has the plugin

        internal static void Accepted(ServerClient server, byte player)
        {
            if (!HasLuck)
                return;
            Waiting[player] = float.MaxValue;
            Send(server, new Message { What = Message.Kind.AskVersion, Number = Message.Version }, player);
        }

        internal static void Loaded(byte player)
        {
            if (Waiting.ContainsKey(player))
                Waiting[player] = Time.unscaledTime + Patience;
            _unshown.Add(player);
        }

        private static void LetGo(ServerClient server)
        {
            if (Waiting.Count == 0)
                return;
            foreach (byte index in Waiting.Where(w => Time.unscaledTime > w.Value).Select(w => w.Key).ToList())
            {
                Waiting.Remove(index);
                TABGPlayerServer player = server.GameRoomReference?.FindPlayer(index);
                if (player == null || player.Bot)
                    continue;
                Plugin.Log.LogWarning(player.PlayerName + " doesn't have the tablet plugin (or has another version).");
                if (Plugin.KickWithoutTablet.Value)
                    PlayerKickCommand.Run(player, server, default(KickReason));
            }
        }

        // ------------------------------------------------------------------ tablets on the map

        /// <summary>The game has just laid out its loot; a few tablets go next to some of it, so they lie where things can lie.</summary>
        internal static void LayOut(ServerClient server, GameRoom room)
        {
            if (!On)
                return;
            List<NetworkGun> all = room.Weapons.ToList();
            Scatter(server, room, all, Item.Id, Plugin.OnePer.Value);
            Scatter(server, room, all, Item.CursedId, Plugin.CursedOnePer.Value);
        }

        private static void Scatter(ServerClient server, GameRoom room, List<NetworkGun> all, int item, int onePer)
        {
            if (onePer <= 0 || !LootDatabase.Instance.HasDataEntry(item))
                return;
            int count = Mathf.Min(all.Count, Mathf.Max(3, all.Count / onePer));
            for (int i = 0; i < count; i++)
            {
                int pick = UnityEngine.Random.Range(i, all.Count);
                NetworkGun near = all[pick];
                all[pick] = all[i];
                all[i] = near;
                Vector3 aside = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 0.35f;
                ItemManipulation.SpawnItemDrop(server, room, room.GetNewWeaponIndex(), item, 1, near.Position + aside);
            }
            Plugin.Log.LogInfo(count + (item == Item.Id ? " tablets" : " cursed tablets") + " lie among " + all.Count + " other things.");
        }

        /// <summary>For trying the mode.</summary>
        internal static void Landed(ServerClient server, byte sender)
        {
            GameRoom room = server.GameRoomReference;
            TABGPlayerServer player = room?.FindPlayer(sender);
            if (!On || !Plugin.Test.Value || player == null || player.HasLoot(Item.Id) > 0 || !Given.Add(sender))
                return;
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = player.PlayerPosition + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward;
                PutItem(server, room, player, Item.Id, 1, at);
                PutItem(server, room, player, Item.WeaponsId, 1, player.PlayerPosition + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 2.2f);
                PutItem(server, room, player, Item.CursedId, 1, player.PlayerPosition + Quaternion.Euler(0f, 45f + 90f * i, 0f) * Vector3.forward * 1.6f);
            }
        }

        // ------------------------------------------------------------------ using one

        internal static void Hear(ServerClient server, byte sender, byte[] data)
        {
            Message m = Message.Read(data);
            GameRoom room = server.GameRoomReference;
            if (m == null || room == null)
                return;
            if (m.What == Message.Kind.AnswerVersion)
            {
                if (m.Number != Message.Version)
                    Plugin.Log.LogWarning("Player " + sender + " has version " + m.Number + " of the tablet, but this server needs " + Message.Version + ".");
                else if (Waiting.Remove(sender))
                    Plugin.Log.LogInfo("Player " + sender + " has the tablet plugin.");
                ShowSpots(server, sender);
                return;
            }
            if (m.What == Message.Kind.Open)
            {
                Open(server, room, sender, m.Id);
                return;
            }
            if (m.What == Message.Kind.AskWeapons || m.What == Message.Kind.UseWeapon)
            {
                ChooseWeapon(server, room, room.FindPlayer(sender), sender, m);
                return;
            }
            bool cursed = m.What == Message.Kind.AskCurses || m.What == Message.Kind.UseCurse, asks = m.What == Message.Kind.Ask || m.What == Message.Kind.AskCurses;
            if (!cursed && !asks && m.What != Message.Kind.Use)
                return;
            int item = cursed ? Item.CursedId : Item.Id;
            TABGPlayerServer holder = room.FindPlayer(sender);
            Refusal no = !On || room.CurrentGameState != GameState.Started || !CanUse(holder) ? Refusal.NotNow
                : holder.HasLoot(item) < 1 ? Refusal.NoTablet : Refusal.None;
            if (no == Refusal.None && asks)
            {
                Choice[] players = room.Players.Where(Reachable)
                    .Select(p => new Choice { Index = p.PlayerIndex, Name = p.PlayerName, Self = p == holder, Friend = p != holder && p.GroupIndex == holder.GroupIndex })
                    .OrderBy(p => p.Self).ThenBy(p => p.Friend).ThenBy(p => p.Name).ToArray();
                Send(server, cursed ? new Message { What = Message.Kind.CurseChoices, Curses = Curses.All().ToArray(), Players = players } : new Message { What = Message.Kind.Choices, Players = players }, sender);
                return;
            }
            if (no == Refusal.None)
                no = cursed ? DoCurse(server, holder, m.Number, room.FindPlayer(m.First)) : Do(server, room, holder, (Effect)m.Number, room.FindPlayer(m.First), room.FindPlayer(m.Second));
            Plugin.Log.LogInfo("Player " + sender + (no == Refusal.None ? " uses a " : " can't use a ") + (cursed ? "cursed tablet: " : "tablet: ") + m.Number + ", " + m.First + ", " + m.Second + ", " + no + ".");
            Send(server, new Message { What = Message.Kind.Used, Number = (byte)no, First = (byte)(cursed ? 1 : 0) }, sender);
        }

        private static bool CanUse(TABGPlayerServer holder) => holder != null && !holder.IsDead && !holder.IsDowned && !InDuel(holder.PlayerIndex);

        /// <summary>The tablet from the lucky blocks. It works wherever those stand.</summary>
        private static void ChooseWeapon(ServerClient server, GameRoom room, TABGPlayerServer holder, byte sender, Message m)
        {
            Refusal no = !HasLuck || room.CurrentGameState != GameState.Started || !CanUse(holder) ? Refusal.NotNow : holder.HasLoot(Item.WeaponsId) < 1 ? Refusal.NoTablet : Refusal.None;
            if (no == Refusal.None && m.What == Message.Kind.AskWeapons)
            {
                Send(server, new Message { What = Message.Kind.WeaponChoices, Weapons = Goods.Weapons(room).ToArray() }, sender);
                return;
            }
            if (no == Refusal.None)
            {
                // Only what is on offer, whatever the player's game asks for.
                List<KeyValuePair<int, int>> things = m.Weapons.Length == 1 ? Goods.Weapon(room, m.Weapons[0]) : new List<KeyValuePair<int, int>>();
                if (things.Count == 0)
                    no = Refusal.NoWeapon;
                else
                {
                    holder.RemoveLoot(Item.WeaponsId, 1);
                    for (int i = 0; i < things.Count; i++)
                        PutItem(server, room, holder, things[i].Key, things[i].Value, holder.PlayerPosition + Quaternion.Euler(0f, 360f * i / things.Count, 0f) * Vector3.forward * 0.6f);
                }
            }
            Plugin.Log.LogInfo("Player " + sender + (no == Refusal.None ? " chooses weapon " : " can't choose weapon ") + string.Join(", ", m.Weapons.Select(w => w.ToString()).ToArray()) + ", " + no + ".");
            Send(server, new Message { What = Message.Kind.Used, Number = (byte)no, First = (byte)Array.IndexOf(Item.All, Item.WeaponsId) }, sender);
        }

        /// <summary>Bots have no game that would move them.</summary>
        private static bool Reachable(TABGPlayerServer p) => p != null && !p.IsDead && p.HasDropped && !p.Bot && !p.Disconnected && !InDuel(p.PlayerIndex);

        /// <summary>Two who duel with a grenade of the weapons plugin are left alone.</summary>
        private static bool InDuel(byte player)
        {
            if (!_lookedForDuel)
            {
                _lookedForDuel = true;
                if (Chainloader.PluginInfos.TryGetValue("hungergames.weapons", out BepInEx.PluginInfo weapons) && weapons.Instance != null)
                {
                    Type duel = weapons.Instance.GetType().Assembly.GetType("HungerGames.Weapons.Duel");
                    System.Reflection.MethodInfo has = duel == null ? null : AccessTools.Method(duel, "Has", new[] { typeof(byte) });
                    if (has != null && has.IsStatic && has.ReturnType == typeof(bool))
                        _hasDuel = (Func<byte, bool>)Delegate.CreateDelegate(typeof(Func<byte, bool>), has);
                }
            }
            return _hasDuel != null && _hasDuel(player);
        }

        private static bool _lookedForDuel;
        private static Func<byte, bool> _hasDuel;

        private static Refusal Do(ServerClient server, GameRoom room, TABGPlayerServer holder, Effect effect, TABGPlayerServer first, TABGPlayerServer second)
        {
            if (!Reachable(first) || Texts.ForTwo(effect) && (!Reachable(second) || first == second)
                || !Texts.ForTwo(effect) && first == holder && !Plugin.Test.Value)
                return Refusal.NoTarget;
            switch (effect)
            {
                case Effect.Reveal:
                    float seconds = Mathf.Clamp(Plugin.RevealSeconds.Value, 5f, 120f);
                    Revealed[first.PlayerIndex] = Time.unscaledTime + seconds;
                    break;
                case Effect.Cars:
                    if (!DropCars(server, room, first, holder.PlayerIndex))
                        return Refusal.NoCars;
                    break;
                case Effect.Bounty:
                    if (Bounties.ContainsKey(first.PlayerIndex))
                        return Refusal.HasBounty;
                    Bounties[first.PlayerIndex] = new Bounty { Victim = first, Until = Time.unscaledTime + BountyLasts, NextLook = Time.unscaledTime + LookEvery };
                    break;
                case Effect.Butter:
                    if (!Slip(server, room, first))
                        return Refusal.EmptyHands;
                    break;
                case Effect.Trade:
                    if (!Trade(server, first, second))
                        return Refusal.EmptyHands;
                    break;
                case Effect.Jar:
                    if (first.IsDowned)
                        return Refusal.NoTarget;
                    if (Jars.TryGetValue(first.PlayerIndex, out float open) && Time.unscaledTime < open)
                        return Refusal.InJar;
                    PutInJar(server, first);
                    break;
                case Effect.Toss:
                    Send(server, new Message { What = Message.Kind.Toss }, first.PlayerIndex);
                    break;
                case Effect.Swap:
                    Vector3 a = first.PlayerPosition, b = second.PlayerPosition;
                    Send(server, new Message { What = Message.Kind.Move, X = b.x, Y = b.y, Z = b.z }, first.PlayerIndex);
                    Send(server, new Message { What = Message.Kind.Move, X = a.x, Y = a.y, Z = a.z }, second.PlayerIndex);
                    break;
            }
            holder.RemoveLoot(Item.Id, 1);
            Send(server, new Message
            {
                What = Message.Kind.News, Number = (byte)effect, First = first.PlayerIndex, Second = Texts.ForTwo(effect) ? second.PlayerIndex : byte.MaxValue,
                Name = first.PlayerName, OtherName = Texts.ForTwo(effect) ? second.PlayerName : ""
            }, byte.MaxValue);
            return Refusal.None;
        }

        private static Refusal DoCurse(ServerClient server, TABGPlayerServer holder, byte code, TABGPlayerServer victim)
        {
            if (!Reachable(victim) || victim.IsDowned || victim == holder && !Plugin.Test.Value)
                return Refusal.NoTarget;
            CurseOffer curse = Curses.All().FirstOrDefault(c => c.Code == code);
            if (curse.Title == null)
                return Refusal.NotNow;
            if (!Curses.Give(victim.PlayerIndex, curse, m => Send(server, m, byte.MaxValue)))
                return Refusal.HasCurse;
            holder.RemoveLoot(Item.CursedId, 1);
            Send(server, new Message { What = Message.Kind.CurseNews, Number = code, First = victim.PlayerIndex, Seconds = curse.Seconds, Name = victim.PlayerName ?? "", OtherName = curse.Title }, byte.MaxValue);
            return Refusal.None;
        }

        private static bool DropCars(ServerClient server, GameRoom room, TABGPlayerServer victim, byte holder)
        {
            Message cars = CarPark.Drop(server, room, victim);
            if (cars == null)
                return false;
            cars.First = victim.PlayerIndex;
            cars.Second = holder;
            // Whoever is further away gets the cars with the rest of that part of the map when coming near.
            server.SendMessageToClients((EventCode)Message.EventCode, cars.Write(), Near(victim), true);
            return true;
        }

        /// <summary>The player and all whose game knows what is around them.</summary>
        private static byte[] Near(TABGPlayerServer player)
        {
            var near = new HashSet<byte> { player.PlayerIndex };
            foreach (TABGPlayerServer watcher in ServerChunks.Instance.GetWatchers(player.ChunkData) ?? new List<TABGPlayerServer>())
                near.Add(watcher.PlayerIndex);
            return near.ToArray();
        }

        /// <summary>A thing falls to the ground near this player, for everyone around.</summary>
        private static void PutItem(ServerClient server, GameRoom room, TABGPlayerServer by, int item, int count, Vector3 at)
        {
            int index = room.GetNewWeaponIndex();
            ItemManipulation.SpawnItemDrop(server, room, index, item, count, at);
            var stream = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(stream))
            {
                w.Write(index); w.Write(item); w.Write(count);
                w.Write(at.x); w.Write(at.y); w.Write(at.z);
            }
            server.SendMessageToClients(EventCode.ItemDrop, stream.ToArray(), Near(by), true);
        }

        // ------------------------------------------------------------------ every frame

        internal static void Tick(ServerClient server)
        {
            LetGo(server);
            TickLuck(server);
            TickBounties(server);
            if (Revealed.Count == 0 || Time.unscaledTime < _nextSeen)
                return;
            _nextSeen = Time.unscaledTime + SeenEvery;
            foreach (byte index in Revealed.Keys.ToList())
            {
                TABGPlayerServer player = server.GameRoomReference?.FindPlayer(index);
                float left = Revealed[index] - Time.unscaledTime;
                if (player == null || player.IsDead || left <= 0f || server.GameRoomReference.CurrentGameState != GameState.Started)
                {
                    Revealed.Remove(index);
                    continue;
                }
                Vector3 at = player.PlayerPosition;
                Send(server, new Message { What = Message.Kind.Seen, First = index, Seconds = left, X = at.x, Y = at.y, Z = at.z, Name = player.PlayerName }, byte.MaxValue, false);
            }
        }

        private static void Send(ServerClient server, Message m, byte to, bool reliable = true) =>
            server.SendMessageToClients((EventCode)Message.EventCode, m.Write(), to, reliable);
    }

    // ---------------------------------------------------------------------- where the server's game is joined

    [HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class ServerOpensRoom
    {
        private static void Prefix()
        {
            Server.NewRoom();
        }
    }

    [HarmonyPatch(typeof(GameRoom), nameof(GameRoom.SearchForGuns))]
    internal static class LootIsLaidOut
    {
        private static void Postfix(GameRoom __instance, ServerClient ___m_server)
        {
            try
            {
                Server.LayOut(___m_server, __instance);
                Server.PlaceSpots(__instance);
            }
            catch (Exception e)
            {
                // An exception here would end the match.
                Plugin.Log.LogError(e);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerSkydivingLandCommand), nameof(PlayerSkydivingLandCommand.Run))]
    internal static class PlayerLands
    {
        private static void Postfix(ServerClient world, byte sender)
        {
            Server.Landed(world, sender);
            Server.LandedLucky(world, sender);
        }
    }

    [HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class ServerHears
    {
        private static bool Prefix(ServerClient __instance, ServerPackage networkEvent)
        {
            if ((byte)networkEvent.Code != Message.EventCode)
                return true;
            try
            {
                Server.Hear(__instance, networkEvent.SenderPlayerID, networkEvent.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(RoomInitRequestCommand), nameof(RoomInitRequestCommand.Run))]
    internal static class PlayerIsAccepted
    {
        private static void Postfix(ServerClient world, byte playerID)
        {
            if (world.GameRoomReference?.FindPlayer(playerID) != null)
                Server.Accepted(world, playerID);
        }
    }

    [HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerHasLoaded
    {
        private static void Postfix(byte playerID) => Server.Loaded(playerID);
    }

    [HarmonyPatch(typeof(ServerClient), "Update")]
    internal static class ServerTicks
    {
        private static void Postfix(ServerClient __instance) => Server.Tick(__instance);
    }
}
