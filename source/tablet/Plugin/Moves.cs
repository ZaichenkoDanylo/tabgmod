using System.Collections.Generic;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>What a tablet does to one's own player. Others see it as any other move.</summary>
    internal sealed class Shove : MonoBehaviour
    {
        // Up for so long at such a speed: about 45 m.
        private const float Rise = 1.5f, Speed = 30f;
        // After a swap the ground may still have to be loaded.
        private const float LongestWait = 6f, ShortestWait = 0.3f, LongestLeaving = 2f;

        private Player _player;
        private bool _toss, _begun;
        private Vector3 _to;
        private float _age;

        internal static void Toss()
        {
            Shove shove = Begin();
            if (shove != null)
                shove._toss = true;
        }

        internal static void Move(Vector3 to)
        {
            Shove shove = Begin();
            if (shove != null)
                shove._to = to;
        }

        private static Shove Begin()
        {
            Player player = Player.localPlayer;
            if (player == null || player.m_playerDeath != null && player.m_playerDeath.dead)
                return null;
            foreach (Shove old in player.GetComponents<Shove>())
                Destroy(old);
            var shove = player.gameObject.AddComponent<Shove>();
            shove._player = player;
            // Out of the car first. The server has to agree, which takes a moment.
            if (player.m_sitting != null && player.m_sitting.isSeated)
                player.m_sitting.GetOut(null);
            return shove;
        }

        private void FixedUpdate()
        {
            if (_player == null || _player.m_playerDeath != null && _player.m_playerDeath.dead)
            {
                Destroy(this);
                return;
            }
            _age += Time.fixedDeltaTime;
            if (!_begun)
            {
                if (_player.m_sitting != null && _player.m_sitting.isSeated)
                {
                    if (_age > LongestLeaving)
                        Destroy(this);
                    return;
                }
                _begun = true;
                _age = 0f;
                if (_toss)
                    ThroughTheRoof();
            }
            if (_toss)
                Fly();
            else
                Wait();
        }

        /// <summary>Whoever is inside begins on the roof, or the ceiling would stop them.</summary>
        private void ThroughTheRoof()
        {
            Vector3 at = _player.m_hip.transform.position;
            if (Physics.Raycast(at + Vector3.up * 70f, Vector3.down, out RaycastHit roof, 68f, Ground, QueryTriggerInteraction.Ignore))
                _player.MovePlayer(roof.point + Vector3.up * 1.3f);
        }

        private void Fly()
        {
            foreach (Rigidbody rig in Rigs())
                rig.velocity = Vector3.Lerp(rig.velocity, new Vector3(rig.velocity.x, Speed, rig.velocity.z), 0.5f);
            if (_age < Rise)
                return;
            _player.GetComponent<RagdollHandler>()?.Fall(1.5f);
            Destroy(this);
        }

        private void Wait()
        {
            _player.MovePlayer(_to);
            foreach (Rigidbody rig in Rigs())
                rig.velocity = Vector3.zero;
            bool ground = Physics.Raycast(_to + Vector3.up * 0.3f, Vector3.down, 40f, Ground, QueryTriggerInteraction.Ignore);
            if (ground && _age > ShortestWait || _age > LongestWait)
                Destroy(this);
        }

        private static int Ground => LayerMask.GetMask("Map", "Terrain");

        private IEnumerable<Rigidbody> Rigs()
        {
            foreach (Rigidbody rig in _player.GetComponent<RigidbodyHolder>().AllRigs)
                if (rig != null && !rig.isKinematic)
                    yield return rig;
        }
    }

    /// <summary>On every part of a falling car, in the victim's own game: the game itself doesn't hurt with cars that nobody drives.</summary>
    internal sealed class FallingCar : MonoBehaviour
    {
        /// <summary>How long the victim's game says where the car is.</summary>
        internal const float Lasts = 9f;
        private const float StartSpeed = 14f, Slowest = 6f;

        /// <summary>A car hits once, whichever of its parts it is.</summary>
        private sealed class Blow { internal bool Struck; internal float Since; internal byte From; }
        private Blow _blow;

        internal static void Fall(PhotonServerHandler game, Message m)
        {
            bool mine = game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == m.First;
            var respawn = AccessTools.Method(typeof(PhotonServerHandler), "RespawnVisualCar", new[] { typeof(int), typeof(Vector3), typeof(Quaternion), typeof(float) });
            foreach (FallingThing thing in m.Things)
            {
                var known = respawn?.Invoke(game, new object[] { thing.Car, new Vector3(thing.X, thing.Y, thing.Z), Quaternion.Euler(0f, thing.Turn, 0f), 0f }) as TABGCarClient;
                Car car = known?.CarReference;
                if (car == null)
                {
                    Plugin.Log.LogWarning("The falling car " + thing.Car + " isn't known here.");
                    continue;
                }
                car.UnFreeze();
                var blow = new Blow { Since = Time.time, From = m.Second };
                foreach (Rigidbody rig in car.GetComponentsInChildren<Rigidbody>())
                {
                    rig.velocity = Vector3.down * StartSpeed;
                    if (mine)
                        rig.gameObject.AddComponent<FallingCar>()._blow = blow;
                }
                if (mine)
                    car.AssignLocalTemporaryOwner(game, Lasts);
                else
                    // Or it would freeze in the air at once: nothing has been heard of it yet.
                    car.NetworkUpdate(new Vector3(thing.X, thing.Y, thing.Z), Quaternion.Euler(0f, thing.Turn, 0f), Vector3.zero, CarDrivingState.None);
            }
        }

        private void Update()
        {
            if (Time.time - _blow.Since > Lasts)
                Destroy(this);
        }

        private void OnCollisionEnter(Collision collision)
        {
            Player player = Player.localPlayer;
            float speed = collision.relativeVelocity.magnitude;
            if (_blow.Struck || player == null || speed < Slowest || collision.transform.root != player.transform.root
                || player.m_sitting != null && player.m_sitting.isSeated || player.m_playerDeath == null || player.m_playerDeath.isDown)
                return;
            _blow.Struck = true;
            player.GetComponent<RagdollHandler>()?.Fall(2f);
            // The holder of the tablet gets the kill, if they are still there.
            PhotonServerHandler game = PhotonServerHandler.instance;
            byte from = game.GetPlayer(_blow.From) != null ? _blow.From : game.LocalPlayer.PlayerIndex;
            player.m_playerDeath.TakeDamage(Vector3.down * Mathf.Clamp(speed * 3f, 40f, 75f), collision.contacts[0].point, dealSelfDamage: true, netOwner: new InternalNetworkOwner(from));
        }
    }
}
