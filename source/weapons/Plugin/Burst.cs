using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>
    /// "These things of mine blow up now, here." Bouncing and sticking may end a little apart in different games,
    /// so the places go along, and everyone gets the same explosion.
    /// </summary>
    public struct Burst
    {
        internal const byte Kind = 2;
        private const int Most = 8;

        public byte Owner;
        public int Weapon;
        public float[] Places;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Kind); w.Write(Owner); w.Write(Weapon); w.Write((byte)(Places.Length / 3));
                foreach (float f in Places)
                    w.Write(f);
            }
            return stream.ToArray();
        }

        public static bool TryRead(byte[] data, out Burst b)
        {
            b = default(Burst);
            if (data == null || data.Length < 7 || data[0] != Kind || data[6] == 0 || data[6] > Most || data.Length != 7 + data[6] * 12)
                return false;
            using (var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
            {
                b.Owner = r.ReadByte();
                b.Weapon = r.ReadInt32();
                b.Places = new float[r.ReadByte() * 3];
                for (int i = 0; i < b.Places.Length; i++)
                {
                    b.Places[i] = r.ReadSingle();
                    if (!(System.Math.Abs(b.Places[i]) < 20000f))
                        return false;
                }
            }
            return b.Weapon == Arsenal.StickyLauncher || b.Weapon == Arsenal.ArcWeaver && b.Places.Length >= 6 && b.Places.Length <= 12 || b.Places.Length == 3 && (b.Weapon == Arsenal.ChoirBell || b.Weapon == Arsenal.NeedleGun || b.Weapon == Arsenal.SheepGun || b.Weapon == Extras.Stomp || b.Weapon == Extras.HotPotato || b.Weapon == Extras.Chili);
        }

        /// <summary>In the game of the one whose things they are.</summary>
        internal static void Now(int weapon, List<Flyer> things)
        {
            var b = new Burst { Owner = things[0].OwnerIndex, Weapon = weapon, Places = things.SelectMany(t => new[] { t.transform.position.x, t.transform.position.y, t.transform.position.z }).ToArray() };
            var owner = things[0].GetComponentInParent<NetworkOwner>();
            foreach (Flyer thing in things)
                Object.Destroy(thing.gameObject);
            if (PhotonServerConnector.IsNetworkMatch)
                ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, b.Write(), true);
            b.Explode(owner);
        }

        /// <summary>The same without a thing that flew there.</summary>
        internal static void At(int weapon, NetworkOwner owner, params Vector3[] at)
        {
            var b = new Burst { Owner = owner != null ? owner.OwnerID() : byte.MaxValue, Weapon = weapon, Places = at.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray() };
            if (PhotonServerConnector.IsNetworkMatch && owner != null)
                ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, b.Write(), true);
            b.Explode(owner);
        }

        /// <summary>In everyone else's.</summary>
        internal static void Hear(Burst b)
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game == null || game.LocalPlayer == null || game.LocalPlayer.PlayerIndex == b.Owner)
                return;
            foreach (Flyer thing in Flyer.All.ToArray())
            {
                thing.FindOwner();
                if (thing.Weapon != b.Weapon || thing.OwnerIndex != b.Owner)
                    continue;
                // Bombs that are left for later stay.
                Vector3 at = thing.transform.position;
                if (b.Weapon == Arsenal.ChoirBell || b.Weapon == Arsenal.SheepGun || b.Points().Any(p => Vector3.Distance(p, at) < 1.5f))
                    Object.Destroy(thing.gameObject);
            }
            NetworkPlayer owner = game.GetPlayer(b.Owner)?.NetworkPlayerHandler;
            b.Explode(owner != null ? owner.transform : null);
        }

        private IEnumerable<Vector3> Points()
        {
            for (int i = 0; i < Places.Length; i += 3)
                yield return new Vector3(Places[i], Places[i + 1], Places[i + 2]);
        }

        private void Explode(NetworkOwner owner)
        {
            foreach (GameObject blast in Blasts())
                if (owner != null)
                {
                    blast.AddComponent<NetworkOwner>().Init(owner);
                    Spare(blast, owner.OwnerRoot());
                }
        }

        private void Explode(Transform root)
        {
            foreach (GameObject blast in Blasts())
            {
                blast.AddComponent<NetworkOwner>().Init(Owner, root);
                Spare(blast, root);
            }
        }

        /// <summary>Who comes down like a meteor isn't thrown up by it, and a breath of fire doesn't burn the one who breathes.</summary>
        private void Spare(GameObject blast, Transform root)
        {
            if (Weapon == Extras.Chili && root != null)
                Flame.Show(root.GetComponent<Player>(), blast.transform.position);
            if ((Weapon == Extras.Stomp || Weapon == Extras.Chili) && root != null)
                blast.AddComponent<SpawnerHolder>().spawner = root;
        }

        private List<GameObject> Blasts()
        {
            var made = new List<GameObject>();
            if (!Arsenal.Blasts.TryGetValue(Weapon, out GameObject prefab))
                return made;
            Vector3? from = null;
            foreach (Vector3 at in Points())
            {
                // Lightning begins where the shot hit, and only its ends burn.
                if (Weapon == Arsenal.ArcWeaver && from == null)
                {
                    from = at;
                    continue;
                }
                if (from != null)
                    Lightning.Show(from.Value, at);
                made.Add(Object.Instantiate(prefab, at, Quaternion.identity));
            }
            return made;
        }
    }

    [HarmonyPatch(typeof(WeaponHandler), "AltFireClick")]
    internal static class SecondButton
    {
        private static void Postfix(WeaponHandler __instance)
        {
            Weapon weapon = __instance.rightWeapon;
            if (weapon == null || Player.localPlayer == null || __instance != Player.localPlayer.m_weaponHandler)
                return;
            var pickup = weapon.GetComponent<Pickup>();
            if (pickup != null && pickup.m_itemIndex == Arsenal.StickyLauncher)
                StickyBomb.Detonate();
            else if (pickup != null && pickup.m_itemIndex == Arsenal.SheepGun)
                Sheep.Detonate();
        }
    }
}
