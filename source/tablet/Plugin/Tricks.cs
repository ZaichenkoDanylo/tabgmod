using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>The server's side of the bounty and of what the tablet does with weapons in people's hands.</summary>
    internal static partial class Server
    {
        // ------------------------------------------------------------------ the bounty

        // Everyone sees the place for a moment now and then: enough to hunt, less than the tablet's own reveal.
        private const float BountyLasts = 60f, LookEvery = 15f, LookLasts = 3f;

        private sealed class Bounty
        {
            internal TABGPlayerServer Victim;
            internal float Until, NextLook;
        }

        private static readonly Dictionary<byte, Bounty> Bounties = new Dictionary<byte, Bounty>();

        private static void TickBounties(ServerClient server)
        {
            GameRoom room = server.GameRoomReference;
            if (Bounties.Count == 0 || room == null)
                return;
            if (room.CurrentGameState != GameState.Started)
            {
                Bounties.Clear();
                return;
            }
            foreach (KeyValuePair<byte, Bounty> one in Bounties.ToList())
            {
                TABGPlayerServer victim = one.Value.Victim;
                float now = Time.unscaledTime;
                if (victim.IsDead)
                {
                    TABGPlayerServer killer = room.FindPlayer(victim.LastAttacker);
                    bool earned = killer != null && killer != victim && killer.GroupIndex != victim.GroupIndex;
                    EndBounty(server, room, one.Key, victim, earned ? killer : null, earned ? BountyEnd.Killed : BountyEnd.Nobody);
                }
                else if (victim.Disconnected || room.FindPlayer(one.Key) != victim)
                    EndBounty(server, room, one.Key, victim, null, BountyEnd.Nobody);
                // Whoever lies on the ground hasn't made it yet.
                else if (now >= one.Value.Until && !victim.IsDowned)
                    EndBounty(server, room, one.Key, victim, victim, BountyEnd.Lived);
                else if (now >= one.Value.NextLook)
                {
                    one.Value.NextLook = now + LookEvery;
                    if (!Revealed.TryGetValue(one.Key, out float until) || until < now + LookLasts)
                        Revealed[one.Key] = now + LookLasts;
                }
            }
        }

        private static void EndBounty(ServerClient server, GameRoom room, byte index, TABGPlayerServer victim, TABGPlayerServer winner, BountyEnd end)
        {
            Bounties.Remove(index);
            Plugin.Log.LogInfo("The bounty on player " + index + " is over: " + end + (winner != null ? ", player " + winner.PlayerIndex + " gets it." : "."));
            Send(server, new Message
            {
                What = Message.Kind.BountyOver, Number = (byte)end, First = index, Second = winner != null ? winner.PlayerIndex : byte.MaxValue,
                Name = victim.PlayerName ?? "", OtherName = winner?.PlayerName ?? ""
            }, byte.MaxValue);
            if (winner == null || winner.IsDead)
                return;
            List<KeyValuePair<int, int>> prize = Goods.Some(room, Goods.Sort.RareGun, 1).Concat(Goods.Some(room, Goods.Sort.Buff, 1)).ToList();
            for (int i = 0; i < prize.Count; i++)
                PutItem(server, room, winner, prize[i].Key, prize[i].Value, winner.PlayerPosition + Quaternion.Euler(0f, 360f * i / prize.Count, 0f) * Vector3.forward * 0.8f);
        }

        // ------------------------------------------------------------------ the jar

        private const float JarLasts = 15f;
        /// <summary>Who sits in one, and until when.</summary>
        private static readonly Dictionary<byte, float> Jars = new Dictionary<byte, float>();

        private static void PutInJar(ServerClient server, TABGPlayerServer victim)
        {
            // On the floor under them. Whoever is high in the air gets a jar there: it has a floor of its own.
            Vector3 at = victim.PlayerPosition + Vector3.down;
            if (Physics.Raycast(victim.PlayerPosition + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 12f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                at = floor.point;
            Jars[victim.PlayerIndex] = Time.unscaledTime + JarLasts;
            Send(server, new Message { What = Message.Kind.Jar, First = victim.PlayerIndex, Seconds = JarLasts, X = at.x, Y = at.y, Z = at.z }, byte.MaxValue);
        }

        // ------------------------------------------------------------------ weapons in the hands

        /// <summary>What this player holds, or has on the back if the hands are empty. Our own tablets don't count.</summary>
        private static List<int> Held(TABGPlayerServer player)
        {
            short[] all = player.Equipment;
            var slots = new[] { new[] { 0, 1 }, new[] { 2, 3 }, new[] { 4 } };
            // Slots are counted from 1.
            foreach (int[] slot in slots.OrderBy(s => System.Array.IndexOf(slots, s) + 1 == all[5] ? 0 : 1))
            {
                List<int> items = slot.Select(i => (int)all[i]).Where(i => i >= 0 && !Item.Is(i) && LootDatabase.Instance.HasDataEntry(i)).ToList();
                if (items.Count > 0)
                    return items;
            }
            return new List<int>();
        }

        /// <summary>The weapon flies some metres away, or both if there is one in each hand.</summary>
        private static bool Slip(ServerClient server, GameRoom room, TABGPlayerServer victim)
        {
            List<int> held = Held(victim);
            foreach (int item in held)
            {
                victim.RemoveLoot(item, 1);
                Send(server, new Message { What = Message.Kind.Hands, Weapons = new[] { item } }, victim.PlayerIndex);
                Vector3 from = victim.PlayerPosition + Vector3.up * 0.3f, way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                float far = Random.Range(4f, 6f);
                // Not through a wall.
                if (Physics.Raycast(from, way, out RaycastHit wall, far + 0.4f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    far = Mathf.Max(0f, wall.distance - 0.4f);
                PutItem(server, room, victim, item, 1, from + way * far);
            }
            return held.Count > 0;
        }

        private static bool Trade(ServerClient server, TABGPlayerServer a, TABGPlayerServer b)
        {
            List<int> ofA = Held(a), ofB = Held(b);
            if (ofA.Count == 0 || ofB.Count == 0)
                return false;
            Change(server, a, ofA[0], ofB[0]);
            Change(server, b, ofB[0], ofA[0]);
            return true;
        }

        private static void Change(ServerClient server, TABGPlayerServer who, int old, int made)
        {
            who.RemoveLoot(old, 1);
            TABGPlayerLootItem same = who.Loot.Find(l => l.ItemIdentifier == made);
            if (same != null)
                same.Add(1);
            else
                who.Loot.Add(new TABGPlayerLootItem(made, 1, server.GameRoomReference.GetNewWeaponIndex()));
            Send(server, new Message { What = Message.Kind.Hands, Weapons = new[] { old, made } }, who.PlayerIndex);
        }
    }
}
