using System.Collections.Generic;
using System.IO;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>"My door of this colour is here now": the shooter tells the server, the server tells everyone.</summary>
    public struct DoorNote
    {
        internal const byte Kind = 10;
        private const int Length = 27;

        public byte Owner, Colour;
        /// <summary>The place, and the direction out of the wall.</summary>
        public float X, Y, Z, NX, NY, NZ;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Kind); w.Write(Owner); w.Write(Colour);
                w.Write(X); w.Write(Y); w.Write(Z); w.Write(NX); w.Write(NY); w.Write(NZ);
            }
            return stream.ToArray();
        }

        public static bool TryRead(byte[] data, out DoorNote n)
        {
            n = default(DoorNote);
            if (data == null || data.Length != Length || data[0] != Kind || data[2] > 1)
                return false;
            using (var r = new BinaryReader(new MemoryStream(data, 1, Length - 1)))
            {
                n.Owner = r.ReadByte(); n.Colour = r.ReadByte();
                n.X = r.ReadSingle(); n.Y = r.ReadSingle(); n.Z = r.ReadSingle();
                n.NX = r.ReadSingle(); n.NY = r.ReadSingle(); n.NZ = r.ReadSingle();
            }
            float length = n.NX * n.NX + n.NY * n.NY + n.NZ * n.NZ;
            return System.Math.Abs(n.X) < 20000f && System.Math.Abs(n.Y) < 20000f && System.Math.Abs(n.Z) < 20000f && length > 0.9f && length < 1.1f;
        }
    }

    /// <summary>What the door gun shoots. The shooter's game decides where the door is.</summary>
    internal sealed class DoorSpark : Flyer
    {
        private static byte _next;
        internal override int Weapon => Arsenal.DoorGun;
        protected override float Life => 2f;

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null && player == Owner)
                return HitEffect.MustReturn;
            // Only what stands still can have a door in it, and nobody leaves a duel through one.
            if (Mine && player == null && hit.rigidbody == null && !DuelArena.IsNear(hit.point))
            {
                var n = new DoorNote { Owner = OwnerIndex, Colour = _next, X = hit.point.x, Y = hit.point.y, Z = hit.point.z, NX = hit.normal.x, NY = hit.normal.y, NZ = hit.normal.z };
                _next = (byte)(1 - _next);
                if (PhotonServerConnector.IsNetworkMatch)
                    ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, n.Write(), true);
                Door.Open(n);
            }
            Destroy(gameObject);
            return HitEffect.MustReturn;
        }
    }

    /// <summary>One of a pair: whoever steps into it comes out of the other. Everyone may use everyone's.</summary>
    internal sealed class Door : MonoBehaviour
    {
        private const float Lasts = 90f, Rest = 0.8f, Farthest = 250f;
        private static readonly Dictionary<int, Door> All = new Dictionary<int, Door>();
        private static float _passed;

        private int _key;
        private float _age;
        private Vector3 _out;
        private Transform _frame, _inside;
        private bool _blue;

        internal static void Clear()
        {
            foreach (Door door in All.Values)
                if (door != null)
                    Destroy(door.gameObject);
            All.Clear();
        }

        internal static void Hear(DoorNote n)
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game != null && game.LocalPlayer != null && game.LocalPlayer.PlayerIndex != n.Owner)
                Open(n);
        }

        internal static void Open(DoorNote n)
        {
            int key = n.Owner * 2 + n.Colour;
            if (All.TryGetValue(key, out Door old) && old != null)
                Destroy(old.gameObject);
            var thing = new GameObject("Door");
            var door = thing.AddComponent<Door>();
            door._key = key;
            door._blue = n.Colour == 0;
            door._out = new Vector3(n.NX, n.NY, n.NZ).normalized;
            thing.transform.position = new Vector3(n.X, n.Y, n.Z) + door._out * 0.06f;
            thing.transform.rotation = Quaternion.LookRotation(door._out, Mathf.Abs(door._out.y) > 0.9f ? Vector3.forward : Vector3.up);
            All[key] = door;
        }

        private Door Other => All.TryGetValue(_key ^ 1, out Door other) && other != null && Vector3.Distance(other.transform.position, transform.position) < Farthest ? other : null;

        private void Start()
        {
            Sounds.DoorOpens(transform.position);
            Paint paint = _blue ? Paint.Blue : Paint.Orange;
            _frame = Look.Build("Frame", Models.DoorFrame(paint), transform).transform;
            _inside = Look.Build("Inside", Models.DoorInside(paint), transform).transform;
            var light = gameObject.AddComponent<Light>();
            light.color = _blue ? new Color(0.3f, 0.6f, 1f) : new Color(1f, 0.6f, 0.2f);
            light.range = 4f;
            light.intensity = 1.5f;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            float open = Mathf.SmoothStep(0f, 1f, _age / 0.25f);
            _frame.localScale = Vector3.one * open * (1f + 0.02f * Mathf.Sin(_age * 5f));
            Door other = Other;
            // Alone it leads nowhere and is almost shut.
            _inside.localScale = Vector3.one * open * (other != null ? 1f : 0.35f + 0.05f * Mathf.Sin(_age * 7f));
            if (other != null && Time.time - _passed > Rest && _age > 0.3f)
                Watch(other);
        }

        private void Watch(Door other)
        {
            Player player = Player.localPlayer;
            if (!Extras.IsFree(player) || player.skyDiving != null && player.skyDiving.enabled || DuelArena.IsAway(player.m_hip.transform))
                return;
            Vector3 way = player.m_hip.transform.position - transform.position;
            float deep = Vector3.Dot(way, _out);
            // Into a door in the floor one goes with the feet, and the hip is still high.
            float reach = _out.y > 0.7f ? 1.25f : 0.8f;
            float side = Vector3.Dot(way, transform.right) / 0.8f, up = Vector3.Dot(way, transform.up) / 1.35f;
            if (deep < -0.8f || deep > reach || side * side + up * up > 1f)
                return;
            _passed = Time.time;
            other.Release(player);
        }

        private void Release(Player player)
        {
            Vector3 at = transform.position + _out * (_out.y < -0.7f ? 1.9f : 1.2f);
            // The hip is about a metre above the floor.
            if (_out.y > -0.7f && Physics.Raycast(at, Vector3.down, out RaycastHit floor, 1f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                at = floor.point + Vector3.up;
            float speed = player.m_hip.GetComponent<Rigidbody>() is Rigidbody hip ? hip.velocity.magnitude : 0f;
            player.MovePlayer(at);
            // As fast out as in.
            foreach (Rigidbody rig in Extras.Rigs(player))
                rig.velocity = _out * Mathf.Clamp(speed, 3f, 22f);
            Sounds.Arrive(at);
        }

        private void OnDestroy()
        {
            if (All.TryGetValue(_key, out Door door) && door == this)
                All.Remove(_key);
        }
    }
}
