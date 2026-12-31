using System.IO;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>"This player's hook caught that player here": the thrower tells the server, the server tells everyone.</summary>
    public struct Catch
    {
        /// <summary>The arena mod uses 238; the game uses neither.</summary>
        public const byte EventCode = 237;
        private const byte Kind = 1, Length = 16;

        public byte Thrower, Victim, Part;
        /// <summary>On the caught part of the body, in its own space.</summary>
        public float X, Y, Z;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Kind); w.Write(Thrower); w.Write(Victim); w.Write(Part); w.Write(X); w.Write(Y); w.Write(Z);
            }
            return stream.ToArray();
        }

        public static bool TryRead(byte[] data, out Catch c)
        {
            c = default(Catch);
            if (data == null || data.Length != Length || data[0] != Kind)
                return false;
            using (var r = new BinaryReader(new MemoryStream(data, 1, Length - 1)))
            {
                c.Thrower = r.ReadByte(); c.Victim = r.ReadByte(); c.Part = r.ReadByte();
                c.X = r.ReadSingle(); c.Y = r.ReadSingle(); c.Z = r.ReadSingle();
            }
            // A point far off the body would only be a broken message.
            return c.Thrower != c.Victim && Mathf.Abs(c.X) < 5f && Mathf.Abs(c.Y) < 5f && Mathf.Abs(c.Z) < 5f;
        }
    }

    [HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class ServerHearsCatch
    {
        private static bool Prefix(ServerClient __instance, ServerPackage networkEvent)
        {
            if ((byte)networkEvent.Code != Catch.EventCode)
                return true;
            if (Gate.IsAnswer(networkEvent.Buffer))
            {
                Gate.Answered(networkEvent.SenderPlayerID, networkEvent.Buffer[1]);
                return false;
            }
            if (DuelNote.IsChallenge(networkEvent.Buffer))
            {
                Duel.Challenge(__instance, networkEvent.SenderPlayerID, networkEvent.Buffer[1]);
                return false;
            }
            GameRoom room = __instance.GameRoomReference;
            if (TrickNote.IsWish(networkEvent.Buffer))
            {
                TrickServer.Wish(room, networkEvent.SenderPlayerID, networkEvent.Buffer[1], networkEvent.Buffer[2]);
                return false;
            }
            if (room != null && Burst.TryRead(networkEvent.Buffer, out Burst b))
            {
                // The damage is checked by the game when it is reported, as for any explosion.
                if (b.Owner == networkEvent.SenderPlayerID && room.FindPlayer(b.Owner) != null)
                    __instance.SendMessageToClients((EventCode)Catch.EventCode, networkEvent.Buffer, byte.MaxValue, true);
                return false;
            }
            if (room != null && DoorNote.TryRead(networkEvent.Buffer, out DoorNote door))
            {
                TABGPlayerServer opener = room.FindPlayer(door.Owner);
                if (door.Owner == networkEvent.SenderPlayerID && opener != null && !opener.IsDead)
                    __instance.SendMessageToClients((EventCode)Catch.EventCode, networkEvent.Buffer, byte.MaxValue, true);
                return false;
            }
            if (room == null || !Catch.TryRead(networkEvent.Buffer, out Catch c) || c.Thrower != networkEvent.SenderPlayerID)
                return false;
            TABGPlayerServer thrower = room.FindPlayer(c.Thrower), victim = room.FindPlayer(c.Victim);
            if (thrower == null || victim == null || thrower.IsDead || victim.IsDead)
                return false;
            if (Vector3.Distance(thrower.PlayerPosition, victim.PlayerPosition) > HookProjectile.Range + 15f)
                return false;
            // The same rule as for damage: nobody is pulled out of a cage.
            float health = victim.Health;
            if (!room.CurrentGameMode.CanApplyDamage(thrower, victim, ref health))
                return false;
            __instance.SendMessageToClients((EventCode)Catch.EventCode, networkEvent.Buffer, byte.MaxValue, true);
            return false;
        }
    }

    [HarmonyPatch(typeof(ServerConnector), "OnEvent")]
    internal static class PlayerHearsCatch
    {
        private static bool Prefix(ClientPackage clientPackage)
        {
            if ((byte)clientPackage.Code != Catch.EventCode)
                return true;
            try
            {
                if (Gate.IsAsk(clientPackage.Buffer))
                    Gate.Asked(clientPackage.Buffer[1]);
                else if (Catch.TryRead(clientPackage.Buffer, out Catch c))
                    HookProjectile.Hear(c);
                else if (Burst.TryRead(clientPackage.Buffer, out Burst b))
                    Burst.Hear(b);
                else if (DoorNote.TryRead(clientPackage.Buffer, out DoorNote door))
                    Door.Hear(door);
                else if (TrickNote.TryRead(clientPackage.Buffer, out TrickNote trick))
                    Party.Hear(trick);
                else if (DuelNote.TryRead(clientPackage.Buffer, out DuelNote n))
                    DuelArena.Hear(n);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    /// <summary>The place and direction of a throw go along with it, as for the game's rocket launcher, so that it looks the same to all.</summary>
    [HarmonyPatch(typeof(Gun), "WeaponNeedsExtraInfo")]
    internal static class ThrowIsExact
    {
        private static void Postfix(Gun __instance, ref bool __result)
        {
            var pickup = __instance.GetComponent<Pickup>();
            if (pickup != null && Arsenal.IsThrown(pickup.m_itemIndex))
                __result = true;
        }
    }
}
