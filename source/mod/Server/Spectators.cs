using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    /// <summary>
    /// Those who are out for good watch the others until the match ends. The game can do that already, but only within a
    /// team, and it takes everyone whose team is beaten off the server. While a team is in the match, everything stays as
    /// the game does it: the fight in the underworld, teammates who watch each other, and bringing them back with a soul.
    /// </summary>
    internal sealed class Spectators : MonoBehaviour
    {
        // How long the view stays on someone who has just died.
        private const float Look = 3f;

        internal static Spectators Current;

        private ServerClient _server;
        private Match _match;
        private float _next;
        private readonly HashSet<TABGPlayerServer> _out = new HashSet<TABGPlayerServer>();
        private readonly Dictionary<TABGPlayerServer, float> _lost = new Dictionary<TABGPlayerServer, float>();
        private readonly Dictionary<TABGPlayerServer, float> _again = new Dictionary<TABGPlayerServer, float>();

        /// <param name="match">Null on the game's own map, where the game's own rules count.</param>
        internal void Init(ServerClient server, Match match)
        {
            _server = server;
            _match = match;
            Current = this;
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        private GameRoom Room => _server.GameRoomReference;
        private bool Started => Room != null && Room.CurrentGameState == GameState.Started;

        // ------------------------------------------------------------------ who is still in

        private bool Lives(TABGPlayerServer p) => _match != null ? _match.Lives(p) : !p.IsDead && !p.Disconnected && p.HasDropped;

        /// <summary>Dead, but fighting in the underworld or about to come back.</summary>
        private bool Returns(TABGPlayerServer p) => _match != null ? _match.WaitsToComeBack(p) : p.InBossFight;

        /// <summary>Whether someone who is dying right now gets another chance.</summary>
        private bool WillReturn(TABGPlayerServer p)
        {
            if (_match != null)
                return _match.WillComeBack(p);
            // The same question that the game asks a moment later.
            TheRing ring = _server.SpawnedRing;
            return Room.CurrentGameSettings.AllowRespawnMinigame && !p.HasDoneBossFight && ring != null && ring.currentRingID < ring.ringSizes.Length - 2;
        }

        /// <summary>Whoever lies on the ground can't be helped up any more once no teammate stands, but may still get another chance.</summary>
        private bool TeamIsOut(byte group, TABGPlayerServer dying = null) =>
            !Room.Players.Concat(Room.Spectators).Any(p => p != dying && p.GroupIndex == group && (Lives(p) && (!p.IsDowned || WillReturn(p)) || Returns(p) || p.Disconnected && !p.IsDead));

        /// <summary>Whether at least two teams are left without this one, so that there is something to watch.</summary>
        private bool GoesOnWithout(byte group)
        {
            int left = _match != null ? _match.TeamsLeftWithout(group) : Room.CurrentGameStats.GetAllTeams().Count(t => t.TeamIndex != group);
            return left > 1 && Next(null) != null;
        }

        /// <summary>Someone living, the nearest to this player.</summary>
        private TABGPlayerServer Next(TABGPlayerServer watcher)
        {
            IEnumerable<TABGPlayerServer> living = Room.Players.Where(p => p != watcher && !p.IsDowned && Lives(p));
            return watcher == null ? living.FirstOrDefault() : living.OrderBy(p => (p.PlayerPosition - watcher.PlayerPosition).sqrMagnitude).FirstOrDefault();
        }

        // ------------------------------------------------------------------ what happens

        /// <summary>Someone died. Whom they watch now, or byte.MaxValue if that is not for us to say.</summary>
        internal byte Begin(TABGPlayerServer player)
        {
            // Some deaths are reported twice.
            if (player.IsSpectatingPlayer != null)
                return player.IsSpectatingPlayer.PlayerIndex;
            if (!Started || player.Bot || player.NetworkPlayer == null || Returns(player) || WillReturn(player) || !TeamIsOut(player.GroupIndex, player) || !GoesOnWithout(player.GroupIndex))
                return byte.MaxValue;
            TABGPlayerServer target = Room.Players.FirstOrDefault(p => p.PlayerIndex == player.LastAttacker && p != player && Lives(p)) ?? Next(player);
            if (target == null)
                return byte.MaxValue;
            player.AssignNewPlayerToSpectate(target);
            target.AddSpectator(player);
            player.NetworkPlayer.StartSpectating();
            ServerPlugin.Log.LogInfo("Player " + player.PlayerIndex + " watches player " + target.PlayerIndex + ".");
            return target.PlayerIndex;
        }

        /// <summary>A team is beaten. True: its players stay and watch, and only the others were told.</summary>
        internal bool Stay(byte group, byte placement)
        {
            if (!Started || !TeamIsOut(group) || !GoesOnWithout(group))
                return false;
            List<TABGPlayerServer> team = Room.Players.Concat(Room.Spectators).Distinct().Where(p => p.GroupIndex == group && !p.Bot && !p.Disconnected).ToList();
            if (team.Count == 0 || team.Any(p => p.NetworkPlayer == null))
                return false;
            // The game leaves those on the ground to the clients of the others; here they have to die, or they would crawl on.
            // Before the others hear that the team is beaten: they forget whoever is still alive in it, and couldn't show them again.
            foreach (TABGPlayerServer player in team.Where(p => !p.IsDead))
                Room.CurrentGameMode.KillPlayer(player, null);
            byte[] others = Room.Players.Where(p => p.GroupIndex != group && !p.Bot).Select(p => p.PlayerIndex).ToArray();
            if (others.Length > 0)
                _server.SendMessageToClients(EventCode.TeamDead, new byte[] { group, placement, 0 }, others, true);
            foreach (TABGPlayerServer player in team)
            {
                _out.Add(player);
                if (!Room.Spectators.Contains(player))
                    Room.Spectators.Add(player);
                if (player.IsSpectatingPlayer == null)
                    _lost[player] = Time.unscaledTime - Look + 1f;
            }
            _server.SendMessageToClients((EventCode)Protocol.EventCode, new[] { Protocol.Watching }, team.Select(p => p.PlayerIndex).ToArray(), true);
            ServerPlugin.Log.LogInfo("Team " + group + " is out and stays to watch.");
            return true;
        }

        /// <summary>Whoever was out is in the match again.</summary>
        internal void NoLongerOut(TABGPlayerServer player)
        {
            _lost.Remove(player);
            _again.Remove(player);
            if (_out.Remove(player))
                _server.SendMessageToClients((EventCode)Protocol.EventCode, new byte[] { Protocol.Watching, 0 }, player.PlayerIndex, true);
        }

        internal bool IsOut(byte player) => _out.Any(p => p.PlayerIndex == player);

        /// <summary>Someone has a new body, so those who watch them have to be shown it.</summary>
        internal void CameBack(TABGPlayerServer player)
        {
            foreach (TABGPlayerServer watcher in Room.Spectators)
                if (watcher != player && (watcher.IsSpectatingPlayer == player || _match != null && watcher.IsSpectatingPlayer == null && watcher.GroupIndex == player.GroupIndex))
                {
                    if (watcher.IsSpectatingPlayer == null)
                        watcher.AssignNewPlayerToSpectate(player);
                    _again[watcher] = Time.unscaledTime + 0.5f;
                }
        }

        private void Update()
        {
            if (_server == null || !Started || Time.unscaledTime < _next)
                return;
            _next = Time.unscaledTime + 0.5f;
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogError("Spectators: " + e);
            }
        }

        private void Tick()
        {
            float now = Time.unscaledTime;
            foreach (TABGPlayerServer watcher in Room.Spectators.ToList())
            {
                if (!watcher.IsDead || watcher.Bot || watcher.Disconnected || watcher.NetworkPlayer == null || Returns(watcher))
                    continue;
                TABGPlayerServer target = watcher.IsSpectatingPlayer;
                if (target != null && Lives(target))
                {
                    _lost.Remove(watcher);
                    if (!_again.TryGetValue(watcher, out float at) || now < at)
                        continue;
                }
                else if (_out.Contains(watcher))
                {
                    if (!_lost.TryGetValue(watcher, out float since))
                        _lost[watcher] = since = now;
                    if (now - since < Look)
                        continue;
                    target = Next(watcher);
                    if (target == null)
                        continue;
                }
                else
                    continue;
                _again.Remove(watcher);
                _lost.Remove(watcher);
                AssignNewPlayerToSpectateCommand.Run(_server, watcher, target);
            }
        }

        /// <summary>If anything here fails, the game goes on as it would without it.</summary>
        internal static T Ask<T>(Func<Spectators, T> question, T otherwise)
        {
            if (Current == null)
                return otherwise;
            try
            {
                return question(Current);
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogError("Spectators: " + e);
                return otherwise;
            }
        }
    }

    [HarmonyPatch(typeof(GameRoom), nameof(GameRoom.InitSpectator))]
    internal static class WatchTheOthers
    {
        private static void Postfix(TABGPlayerServer player, ref byte __result)
        {
            if (__result == byte.MaxValue && player != null)
                __result = Spectators.Ask(s => s.Begin(player), byte.MaxValue);
        }
    }

    [HarmonyPatch(typeof(TeamDeadCommand), nameof(TeamDeadCommand.Run))]
    internal static class StayAndWatch
    {
        private static bool Prefix(byte group, byte placement) => !Spectators.Ask(s => s.Stay(group, placement), false);
    }

    /// <summary>However someone gets a new body: from the underworld, by a teammate's soul or by this mod.</summary>
    [HarmonyPatch(typeof(RespawnEntityCommand), nameof(RespawnEntityCommand.MakeCommand), typeof(ServerClient), typeof(List<TABGPlayerServer>), typeof(Vector3), typeof(byte))]
    internal static class ShowTheNewBody
    {
        private static void Postfix(List<TABGPlayerServer> players)
        {
            foreach (TABGPlayerServer player in players.Where(p => p != null))
                Spectators.Ask(s => { s.CameBack(player); return true; }, false);
        }
    }

    /// <summary>
    /// A soul brings back a teammate. The game doesn't find anyone whose team is beaten, because they have left; now they are
    /// still here, and coming back alone, without a team in the match, would leave the match without a winner.
    /// </summary>
    [HarmonyPatch(typeof(RequestTeamMateRespawnCommand), nameof(RequestTeamMateRespawnCommand.Run))]
    internal static class OutIsOut
    {
        private static bool Prefix(byte[] msgData, ServerClient world) => !Spectators.Ask(s =>
        {
            if (msgData == null || msgData.Length < 5)
                return false;
            int soul = BitConverter.ToInt32(msgData, 0);
            GameRoom room = world.GameRoomReference;
            return s.IsOut(room.HasSoul(soul) ? room.GetSoul(soul) : msgData[4]);
        }, false);
    }
}
