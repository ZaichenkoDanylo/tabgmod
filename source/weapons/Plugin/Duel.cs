using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Landfall.Network;
using Landfall.Network.GameModes;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>The server's side of the duel grenade.</summary>
    public static class Duel
    {
        private const float Reach = 130f, Flight = 10f;
        private static Duels _duels = new Duels();
        /// <summary>Who threw a duel grenade, and when: nobody starts a duel without one.</summary>
        private static readonly Dictionary<byte, float> Thrown = new Dictionary<byte, float>();

        /// <summary>For other plugins, on the server: this player is in a duel or has just come back from one.</summary>
        public static bool Has(byte playerIndex) => _duels.Has(playerIndex, Time.time);

        internal static void Clear()
        {
            _duels = new Duels();
            Thrown.Clear();
        }

        internal static void WasThrown(byte player, byte[] message)
        {
            if (message != null && message.Length >= 5 && BitConverter.ToInt32(message, 1) == Extras.DuelGrenade)
                Thrown[player] = Time.time;
        }

        internal static void Challenge(ServerClient world, byte sender, byte victim)
        {
            GameRoom room = world.GameRoomReference;
            if (room == null || room.CurrentGameState != GameState.Started || !Extras.Allowed
                || !Thrown.TryGetValue(sender, out float at) || Time.time > at + Flight)
                return;
            Thrown.Remove(sender);
            TABGPlayerServer a = room.FindPlayer(sender), b = room.FindPlayer(victim);
            bool trial = victim == DuelNote.Nobody && Plugin.GiveAll.Value;
            if (a == null || b == null && !trial)
                return;
            Duels.Bout bout = null;
            if (Ready(a) && (trial || Ready(b) && a.GroupIndex != b.GroupIndex && Vector3.Distance(a.PlayerPosition, b.PlayerPosition) < Reach))
                bout = _duels.Start(a.PlayerIndex, victim, Point(a.PlayerPosition), trial ? Point(a.PlayerPosition) : Point(b.PlayerPosition), Time.time);
            if (bout == null)
            {
                Send(world, new DuelNote { Kind = DuelNote.Refused, A = sender, B = victim }, sender);
                return;
            }
            Plugin.Log.LogInfo("Duel: " + a.PlayerName + " against " + (trial ? "nobody (test)" : b.PlayerName) + ", arena " + bout.Place + ".");
            Send(world, bout.Note(DuelNote.Begin), byte.MaxValue);
            Heal(world, a);
            if (!trial)
                Heal(world, b);
        }

        private static bool Ready(TABGPlayerServer p) => Fit(p) && p.HasDropped && !p.IsSkyDiving && !p.IsInsideCar;
        internal static bool Fit(TABGPlayerServer p) => p != null && !p.IsDead && !p.IsDowned && !p.Disconnected;

        internal static void Tick(ServerClient world)
        {
            GameRoom room = world.GameRoomReference;
            if (room == null)
                return;
            if (_duels.IsQuiet)
                return;
            var fit = new HashSet<byte>();
            foreach (TABGPlayerServer player in room.Players)
                if (Fit(player))
                    fit.Add(player.PlayerIndex);
            foreach (DuelNote note in _duels.Tick(Time.time, fit.Contains))
                Send(world, note, byte.MaxValue);
        }

        internal static bool MayHurt(TABGPlayerServer damager, TABGPlayerServer victim) =>
            damager == null || victim == null || _duels.MayHurt(damager.PlayerIndex, victim.PlayerIndex, Time.time);

        /// <summary>The loser's things have to fall where that player was taken from, not into the sea under the arena.</summary>
        internal static void PutBack(TABGPlayerServer player)
        {
            Duels.Bout bout = player == null ? null : _duels.Of(player.PlayerIndex);
            if (bout == null)
                return;
            P3 from = bout.A == player.PlayerIndex ? bout.FromA : bout.FromB;
            player.UpdatePosition(new Vector3(from.X, from.Y, from.Z));
            // The players near that place are the ones who have to hear of it.
            if (player.NetworkPlayer != null)
                player.NetworkPlayer.CheckPositionTiles();
        }

        private static P3 Point(Vector3 v) => new P3(v.x, v.y, v.z);

        private static void Send(ServerClient world, DuelNote note, byte to) =>
            world.SendMessageToClients((EventCode)Catch.EventCode, note.Write(), to, true);

        private static void Heal(ServerClient world, TABGPlayerServer player)
        {
            if (player.Health >= 100f)
                return;
            player.UpdateHealth(100f);
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(player.PlayerIndex);
                w.Write(player.Health);
            }
            world.SendMessageToClients(EventCode.PlayerHealed, stream.ToArray(), byte.MaxValue, true);
        }
    }

    [HarmonyPatch(typeof(ItemThrownCommand), nameof(ItemThrownCommand.Run))]
    internal static class DuelGrenadeIsThrown
    {
        private static void Prefix(byte[] msgData, byte sender) 
        {
            Duel.WasThrown(sender, msgData);
            TrickServer.WasThrown(sender, msgData);
        }
    }

    [HarmonyPatch(typeof(ServerClient), "Update")]
    internal static class WatchTheDuels
    {
        private static void Postfix(ServerClient __instance)
        {
            try
            {
                Duel.Tick(__instance);
                TrickServer.Tick(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
                Duel.Clear();
                TrickServer.Clear();
            }
        }
    }

    [HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.CanApplyDamage))]
    internal static class NobodyMeddles
    {
        private static void Postfix(TABGPlayerServer damager, TABGPlayerServer victim, ref bool __result)
        {
            if (__result && (!Duel.MayHurt(damager, victim) || TrickServer.IsSafe(victim)))
                __result = false;
            if (__result)
                TrickServer.WasHit(damager, victim);
        }
    }

    [HarmonyPatch(typeof(PlayerDeadWithDownBehaviourCommand), nameof(PlayerDeadWithDownBehaviourCommand.Run))]
    internal static class LootFallsAtHome
    {
        private static void Prefix(TABGPlayerServer victimPlayer) => Duel.PutBack(victimPlayer);
    }

    [HarmonyPatch(typeof(PlayerLeaveCommand), nameof(PlayerLeaveCommand.Run))]
    internal static class LootOfTheOneWhoLeaves
    {
        private static void Prefix(TABGPlayerServer player) => Duel.PutBack(player);
    }
}
