using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    /// <summary>Brings back everyone who is dead, for the lucky blocks of the plugin with the tablets.</summary>
    internal static class Revival
    {
        // As high as the game drops those whom a teammate brings back with a soul.
        private const float Height = 20f;

        internal static int Everyone(ServerClient server, Vector3 near)
        {
            GameRoom room = server != null ? server.GameRoomReference : null;
            Match match = Match.Current;
            if (room == null || room.CurrentGameState != GameState.Started || match != null && (!match.Running || match.State.Phase == Phase.Final))
                return 0;
            int back = 0;
            foreach (TABGPlayerServer player in room.Players.Concat(room.Spectators).Distinct().Where(p => CanComeBack(p, match)).ToList())
                try
                {
                    Spectators.Ask(s => { s.NoLongerOut(player); return true; }, false);
                    if (match != null)
                        match.PutOnTheMap(player);
                    else
                    {
                        PutOnTheLists(room, player);
                        float angle = UnityEngine.Random.value * 2f * Mathf.PI, far = UnityEngine.Random.Range(8f, 15f);
                        RespawnEntityCommand.Run(server, player, near + new Vector3(Mathf.Sin(angle) * far, Height, Mathf.Cos(angle) * far));
                    }
                    back++;
                }
                catch (Exception e)
                {
                    // The others still come back.
                    ServerPlugin.Log.LogError("Player " + player.PlayerIndex + " couldn't be brought back: " + e);
                }
            ServerPlugin.Log.LogInfo(back + " players were brought back.");
            return back;
        }

        private static bool CanComeBack(TABGPlayerServer p, Match match) =>
            p.IsDead && !p.Disconnected && !p.Bot && p.NetworkPlayer != null && p.PlayerObject != null && !p.InBossFight && !InDuel(p.PlayerIndex)
            && (match == null || match.WasPlaced(p) && !match.WaitsToComeBack(p));

        /// <summary>The game takes some of the dead, and teams with nobody left, off its lists.</summary>
        internal static void PutOnTheLists(GameRoom room, TABGPlayerServer player)
        {
            if (!room.Players.Contains(player))
                room.Players.Add(player);
            TeamStanding team = room.CurrentGameStats.GetTeam(player.GroupIndex);
            if (team == null)
                room.CurrentGameStats.AddPlayerToTeam(player.GroupIndex, player, false);
            else if (!team.PlayersInTeam.Contains(player))
                team.AddPlayer(player);
        }

        private static bool _looked;
        private static MethodInfo _inDuel;

        /// <summary>The weapons' plugin sends duellists back by itself, also the one who lost.</summary>
        private static bool InDuel(byte player)
        {
            if (!_looked)
            {
                _looked = true;
                _inDuel = AccessTools.Method("HungerGames.Weapons.Duel:Has", new[] { typeof(byte) });
            }
            return _inDuel != null && (bool)_inDuel.Invoke(null, new object[] { player });
        }
    }
}
