using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using HungerGames.Tablet;
using Landfall.Network;
using UnityEngine;
using TabletMessage = HungerGames.Tablet.Message;

namespace HungerGames.Admin
{
    /// <summary>Decides who the owner is and carries out what the owner wants. A player's game only asks.</summary>
    internal static class Server
    {
        // Players are kept themselves, not by number: the number of someone who left goes to the next one.
        private static readonly HashSet<TABGPlayerServer> Owners = new HashSet<TABGPlayerServer>();
        private static readonly HashSet<TABGPlayerServer> Muted = new HashSet<TABGPlayerServer>();
        private static readonly HashSet<TABGPlayerServer> Stamped = new HashSet<TABGPlayerServer>();
        private static readonly Dictionary<TABGPlayerServer, byte[]> Questions = new Dictionary<TABGPlayerServer, byte[]>();
        private static readonly Dictionary<TABGPlayerServer, float> Jars = new Dictionary<TABGPlayerServer, float>();
        /// <summary>Accounts that were sent away stay out until the next match.</summary>
        private static readonly HashSet<string> Away = new HashSet<string>();
        private static readonly HashSet<TABGPlayerServer> Leaving = new HashSet<TABGPlayerServer>();
        private static byte[] _key;
        private static Bans _bans;
        private static float _nextLook;

        internal static void NewRoom()
        {
            Owners.Clear();
            Muted.Clear();
            Stamped.Clear();
            Questions.Clear();
            Jars.Clear();
            Away.Clear();
            Leaving.Clear();
            try
            {
                _key = Key.ReadOrMake(Key.DefaultPath);
            }
            catch (Exception e)
            {
                _key = null;
                Plugin.Log.LogError("There is no key for the admin panel, so nobody can open it: " + e.Message);
            }
            try
            {
                _bans = new Bans(Path.Combine(BepInEx.Paths.ConfigPath, "hungergames.banned.txt"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("The list of banned players can't be read: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ messages

        internal static void Hear(ServerClient server, byte sender, byte[] data)
        {
            Message m = Message.Read(data);
            GameRoom room = server.GameRoomReference;
            TABGPlayerServer who = room?.FindPlayer(sender);
            if (m == null || who == null)
                return;
            if (m.What == Message.Kind.Answer)
            {
                // Every question is good for one answer.
                if (!Questions.TryGetValue(who, out byte[] question))
                    return;
                Questions.Remove(who);
                if (!Key.Fits(_key, question, m.Bytes))
                {
                    Plugin.Log.LogWarning(who.PlayerName + " tried to open the admin panel with a wrong key.");
                    return;
                }
                Owners.Add(who);
                Plugin.Log.LogInfo(who.PlayerName + " is the owner of this server and opens the admin panel.");
                SendList(server, room, who);
                return;
            }
            if (!Owners.Contains(who))
            {
                if (m.What == Message.Kind.Knock && _key != null)
                    Send(server, new Message { What = Message.Kind.Question, Bytes = Questions[who] = Key.Random() }, sender);
                return;
            }
            switch (m.What)
            {
                case Message.Kind.Knock:
                    SendList(server, room, who);
                    break;
                case Message.Kind.Punish:
                    Refusal no;
                    try
                    {
                        no = Punish(server, room, who, (Punishment)m.Number, room.FindPlayer(m.First), m.Extra);
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogError(e);
                        no = Refusal.Failed;
                    }
                    Plugin.Log.LogInfo("Admin panel: " + (Punishment)m.Number + " for player " + m.First + ", " + no + ".");
                    Send(server, new Message { What = Message.Kind.Result, Number = (byte)no }, sender);
                    SendList(server, room, who);
                    break;
                case Message.Kind.Unban:
                    if (_bans != null && _bans.Remove(m.Text))
                    {
                        Away.Remove(m.Text);
                        Plugin.Log.LogInfo("Admin panel: " + m.Text + " may come back.");
                    }
                    SendList(server, room, who);
                    break;
            }
        }

        private static void Send(ServerClient server, Message m, byte to) => server.SendMessageToClients((EventCode)Message.EventCode, m.Write(), to, true);

        private static void SendList(ServerClient server, GameRoom room, TABGPlayerServer owner)
        {
            Send(server, new Message
            {
                What = Message.Kind.List,
                People = room.Players.Where(p => p != null && !p.Bot && !p.Disconnected && !Leaving.Contains(p)).OrderBy(p => p == owner).ThenBy(p => p.PlayerName).Take(250).Select(p => new Person
                {
                    Index = p.PlayerIndex, Name = p.PlayerName, Self = p == owner, Dead = p.IsDead, Muted = Muted.Contains(p), Stamped = Stamped.Contains(p), InJar = InJar(p)
                }).ToArray(),
                Curses = Tablets.Curses().Select(c => new CurseLine { Code = c.Code, Seconds = c.Seconds, Title = c.Title }).ToArray(),
                Bans = _bans != null ? _bans.All : new Banned[0]
            }, owner.PlayerIndex);
        }

        // ------------------------------------------------------------------ punishments

        private static bool InJar(TABGPlayerServer p) => Jars.TryGetValue(p, out float open) && Time.unscaledTime < open;

        private static Refusal Punish(ServerClient server, GameRoom room, TABGPlayerServer owner, Punishment what, TABGPlayerServer victim, byte extra)
        {
            if (victim == null || victim.Bot || victim.Disconnected || Leaving.Contains(victim))
                return Refusal.Gone;
            byte index = victim.PlayerIndex;
            // These touch the player's body, so there has to be one in the match. The rest works at any time.
            if (Texts.OnBody(what))
            {
                if (room.CurrentGameState != GameState.Started)
                    return Refusal.NotNow;
                if (victim.IsDead)
                    return Refusal.Dead;
                if (what != Punishment.Kill && (!victim.HasDropped || victim.IsDowned))
                    return Refusal.NotNow;
                if (what != Punishment.Kill && Tablets.InDuel(index))
                    return Refusal.Duel;
            }
            string text = "";
            bool off = false;
            switch (what)
            {
                case Punishment.Warn:
                    if (extra >= Texts.Warnings.Length)
                        return Refusal.Unknown;
                    break;
                case Punishment.Slap:
                    Send(server, new Message { What = Message.Kind.Slap, Amount = Limit(Plugin.SlapDamage.Value, 0f, 90f, 15f) }, index);
                    break;
                case Punishment.Toss:
                    if (InJar(victim))
                        return Refusal.InJar;
                    Tablets.Send(server, new TabletMessage { What = TabletMessage.Kind.Toss }, index);
                    break;
                case Punishment.Jar:
                    if (InJar(victim))
                        return Refusal.InJar;
                    float seconds = Limit(Plugin.JarSeconds.Value, 5f, 60f, 30f);
                    Jars[victim] = Time.unscaledTime + seconds;
                    Vector3 at = Floor(victim.PlayerPosition);
                    Tablets.Send(server, new TabletMessage { What = TabletMessage.Kind.Jar, First = index, Seconds = seconds, X = at.x, Y = at.y, Z = at.z }, byte.MaxValue);
                    break;
                case Punishment.Disarm:
                    if (!Disarm(server, victim))
                        return Refusal.EmptyHands;
                    break;
                case Punishment.Curse:
                    CurseOffer curse = Tablets.Curses().FirstOrDefault(c => c.Code == extra);
                    if (curse.Title == null)
                        return Refusal.Unknown;
                    if (!Tablets.Curse(index, curse, m => Tablets.Send(server, m, byte.MaxValue)))
                        return Refusal.HasCurse;
                    text = curse.Title;
                    break;
                case Punishment.Stamp:
                    off = !Toggle(Stamped, victim);
                    text = Stamp;
                    TellStamps(server);
                    break;
                case Punishment.Mute:
                    off = !Toggle(Muted, victim);
                    break;
                case Punishment.Kill:
                    ServerKillCommand.Run(server, victim);
                    break;
                case Punishment.Kick:
                case Punishment.Ban:
                    if (Owners.Contains(victim))
                        return Refusal.Yourself;
                    string id = Account(victim);
                    if (what == Punishment.Ban && (_bans == null || !_bans.Add(id, victim.PlayerName)))
                        return Refusal.Failed;
                    if (id.Length > 0)
                        Away.Add(id);
                    break;
                default:
                    return Refusal.Unknown;
            }
            var news = new Message { What = Message.Kind.News, Number = (byte)what, First = index, Extra = extra, Off = off, Name = victim.PlayerName ?? "", Text = text };
            Send(server, news, Plugin.Announce.Value ? byte.MaxValue : index);
            // Last, so that the news still reaches them.
            if (what == Punishment.Kick || what == Punishment.Ban)
                SendAway(server, victim);
            return Refusal.None;
        }

        private static float Limit(float value, float least, float most, float otherwise) => float.IsNaN(value) ? otherwise : Mathf.Clamp(value, least, most);

        private static string Stamp
        {
            get
            {
                string text = (Plugin.StampText.Value ?? "").Trim();
                return text.Length > 40 ? text.Substring(0, 40) : text;
            }
        }

        /// <returns>Whether the player is in it now.</returns>
        private static bool Toggle(HashSet<TABGPlayerServer> set, TABGPlayerServer player)
        {
            if (set.Remove(player))
                return false;
            set.Add(player);
            return true;
        }

        /// <summary>Under the player. Whoever is high in the air gets the jar there: it has a floor of its own.</summary>
        private static Vector3 Floor(Vector3 player) =>
            Physics.Raycast(player + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 12f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? floor.point : player + Vector3.down;

        /// <summary>Every weapon the player has with them is gone. Ammunition and the rest stay.</summary>
        private static bool Disarm(ServerClient server, TABGPlayerServer victim)
        {
            // The last number is which of the slots is in use.
            List<int> weapons = victim.Equipment.Take(TABGPlayerServer.EquipmentDataLength - 1).Select(i => (int)i).Where(i => i >= 0 && LootDatabase.Instance.HasDataEntry(i)).ToList();
            foreach (int weapon in weapons)
            {
                if (victim.HasLoot(weapon) > 0)
                    victim.RemoveLoot(weapon, 1);
                Tablets.Send(server, new TabletMessage { What = TabletMessage.Kind.Hands, Weapons = new[] { weapon } }, victim.PlayerIndex);
            }
            return weapons.Count > 0;
        }

        private static string Account(TABGPlayerServer player) => player.EpicUserName?.ToString() ?? "";

        private static void SendAway(ServerClient server, TABGPlayerServer player)
        {
            if (!Leaving.Add(player))
                return;
            Owners.Remove(player);
            PlayerKickCommand.Run(player, server, KickReason.TemporaryBanned);
        }

        /// <summary>A muted player says something.</summary>
        internal static bool Silenced(ServerClient server, byte sender)
        {
            if (Muted.Count == 0)
                return false;
            TABGPlayerServer player = server.GameRoomReference?.FindPlayer(sender);
            if (player == null || !Muted.Contains(player))
                return false;
            Send(server, new Message { What = Message.Kind.Silence }, sender);
            return true;
        }

        internal static void TellStamps(ServerClient server) =>
            Send(server, new Message { What = Message.Kind.Stamps, Text = Stamp, Bytes = Stamped.Where(p => server.GameRoomReference?.FindPlayer(p.PlayerIndex) == p).Select(p => p.PlayerIndex).ToArray() }, byte.MaxValue);

        /// <summary>Epic confirms an account some moments after the player has come in, so the door is watched all the time.</summary>
        internal static void Tick(ServerClient server)
        {
            if (Time.unscaledTime < _nextLook)
                return;
            _nextLook = Time.unscaledTime + 1f;
            GameRoom room = server.GameRoomReference;
            if (room == null || _bans == null)
                return;
            foreach (TABGPlayerServer player in room.Players.ToList())
            {
                if (player == null || player.Bot || Leaving.Contains(player) || Owners.Contains(player))
                    continue;
                string id = Account(player);
                if (id.Length == 0 || !Away.Contains(id) && !_bans.Has(id))
                    continue;
                Plugin.Log.LogInfo(player.PlayerName + " was sent away before and has to leave again.");
                SendAway(server, player);
            }
        }
    }

    /// <summary>What is borrowed from the tablet and the weapons. The tablet's list of curses isn't public, so it is found by name.</summary>
    internal static class Tablets
    {
        private static bool _looked;
        private static Func<List<CurseOffer>> _all;
        private static Func<byte, CurseOffer, Action<TabletMessage>, bool> _give;
        private static Func<byte, bool> _hasDuel;

        private static void Look()
        {
            if (_looked)
                return;
            _looked = true;
            Type curses = typeof(TabletMessage).Assembly.GetType("HungerGames.Tablet.Curses");
            _all = Find<Func<List<CurseOffer>>>(curses, "All");
            _give = Find<Func<byte, CurseOffer, Action<TabletMessage>, bool>>(curses, "Give");
            if (_all == null || _give == null)
                Plugin.Log.LogWarning("This version of the tablet doesn't lend its curses to the admin panel.");
            if (Chainloader.PluginInfos.TryGetValue("hungergames.weapons", out BepInEx.PluginInfo weapons) && weapons.Instance != null)
                _hasDuel = Find<Func<byte, bool>>(weapons.Instance.GetType().Assembly.GetType("HungerGames.Weapons.Duel"), "Has");
        }

        internal static T Find<T>(Type type, string name) where T : Delegate
        {
            MethodInfo wanted = typeof(T).GetMethod("Invoke");
            MethodInfo method = type == null ? null : AccessTools.Method(type, name, wanted.GetParameters().Select(p => p.ParameterType).ToArray());
            return method == null || !method.IsStatic ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        internal static List<CurseOffer> Curses()
        {
            Look();
            return _all != null && _give != null ? _all() : new List<CurseOffer>();
        }

        internal static bool Curse(byte player, CurseOffer curse, Action<TabletMessage> tell)
        {
            Look();
            return _give != null && _give(player, curse, tell);
        }

        /// <summary>Two who duel with a grenade of the weapons plugin are somewhere else for a while.</summary>
        internal static bool InDuel(byte player)
        {
            Look();
            return _hasDuel != null && _hasDuel(player);
        }

        internal static void Send(ServerClient server, TabletMessage m, byte to) => server.SendMessageToClients((EventCode)TabletMessage.EventCode, m.Write(), to, true);
    }
}
