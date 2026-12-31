using System.Collections.Generic;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>Something that makes its player faster or slower for a while.</summary>
    internal abstract class Paced : Follower
    {
        private Player _changed;
        private CharacterStatMods _mods;

        protected void Pace(float speed)
        {
            if (_mods != null && _changed == Player && _mods.speedMultiplier == speed)
                return;
            Restore();
            if (Player == null)
                return;
            _mods = new CharacterStatMods { speedMultiplier = speed };
            _changed = Player;
            _changed.stats += _mods;
        }

        private void Restore()
        {
            if (_mods != null && _changed != null)
                _changed.stats -= _mods;
            _mods = null;
        }

        protected override void Leave() => Restore();
    }

    /// <summary>Fifteen seconds of running, and five of regret.</summary>
    internal sealed class EnergyRush : Paced
    {
        internal const float Fast = 15f, Slow = 5f;
        private float _spark;
        private bool _tired;

        internal bool IsFast => Left > Slow;

        protected override void Join()
        {
            if (Player.m_hip != null && !_tired)
                Sounds.Gulp(Player.m_hip.transform.position);
        }

        protected override void Follow(bool here)
        {
            if (Player == null)
                return;
            Pace(IsFast ? 1.55f : 0.5f);
            if (!IsFast && !_tired)
            {
                _tired = true;
                if (here)
                    Sounds.Slip(Player.m_hip.transform.position);
            }
            if (!here || !IsFast || Time.time < _spark)
                return;
            _spark = Time.time + 0.16f;
            Flash.Show(Player.m_hip.transform.position - Vector3.up * 0.4f, 0.28f, new Color(0.75f, 1f, 0.3f));
        }
    }

    /// <summary>Up, and where one looks, until it is over or somebody hits.</summary>
    internal sealed class HeliumBalloon : Follower
    {
        internal const float Lasts = 10f;
        private const float Up = 4f, Along = 4f;
        internal bool Popped;
        private Transform _model;
        private StandingDataHandler _ground;

        protected override void Begin()
        {
            _model = Look.Build("Model", Models.Balloon(), transform).transform;
            _model.localScale = Vector3.one * 7f;
        }

        protected override void Join() => _ground = Player.GetComponent<StandingDataHandler>();

        protected override void Follow(bool here)
        {
            _model.gameObject.SetActive(here);
            if (!here)
                return;
            // The hand is at the lower end of the string.
            transform.position = Player.m_torso.transform.position + Vector3.up * 1.15f;
            transform.rotation = Quaternion.Euler(5f * Mathf.Sin(Time.time * 1.7f), Time.time * 20f, 5f * Mathf.Sin(Time.time * 2.1f));
        }

        private void FixedUpdate()
        {
            if (!Mine || _ground == null || !Extras.IsFree(Player))
                return;
            _ground.sinceGrounded = Mathf.Min(_ground.sinceGrounded, 0.4f);
            Vector3 look = Player.m_playerCamera != null ? Player.m_playerCamera.transform.forward : Player.m_torso.transform.forward;
            Vector3 way = Vector3.ProjectOnPlane(look, Vector3.up).normalized * Along;
            foreach (Rigidbody rig in Extras.Rigs(Player))
                rig.velocity = new Vector3(Mathf.MoveTowards(rig.velocity.x, way.x, 6f * Time.fixedDeltaTime), Mathf.MoveTowards(rig.velocity.y, Up, 45f * Time.fixedDeltaTime), Mathf.MoveTowards(rig.velocity.z, way.z, 6f * Time.fixedDeltaTime));
        }

        protected override void End()
        {
            if (Player == null || Player.m_torso == null)
                return;
            Vector3 at = transform.position + Vector3.up * 0.4f;
            if (Popped)
            {
                Sounds.Pop(at);
                Flash.Show(at, 0.9f, new Color(1f, 0.3f, 0.25f));
            }
            else
            {
                Sounds.Slip(at);
                // The air goes out slowly, and one comes down in one piece.
                if (Mine)
                    Player.gameObject.AddComponent<SoftLanding>();
            }
        }
    }

    internal sealed class SoftLanding : MonoBehaviour
    {
        private const float Slowly = 6f, AtMost = 25f;
        private Player _player;
        private StandingDataHandler _ground;
        private float _age;

        private void Start()
        {
            _player = GetComponent<Player>();
            _ground = GetComponent<StandingDataHandler>();
        }

        private void FixedUpdate()
        {
            _age += Time.fixedDeltaTime;
            if (_ground == null || !Extras.IsFree(_player) || _age > AtMost || _age > 0.3f && _ground.isGrounded)
            {
                Destroy(this);
                return;
            }
            _ground.sinceGrounded = Mathf.Min(_ground.sinceGrounded, 0.4f);
            foreach (Rigidbody rig in Extras.Rigs(_player))
                if (rig.velocity.y < -Slowly)
                    rig.velocity = new Vector3(rig.velocity.x, -Slowly, rig.velocity.z);
        }
    }

    /// <summary>Nothing hurts, everyone flies aside, but there is no time to shoot.</summary>
    internal sealed class SuperShoes : Paced
    {
        internal const float Lasts = 8f;
        private static readonly Color[] Colours = { new Color(1f, 0.3f, 0.3f), new Color(1f, 0.8f, 0.2f), new Color(0.4f, 1f, 0.4f), new Color(0.3f, 0.8f, 1f), new Color(0.9f, 0.4f, 1f) };
        private readonly Transform[] _shoes = new Transform[2];
        private float _next, _pushed;
        private int _colour;

        protected override void Begin()
        {
            for (int i = 0; i < 2; i++)
            {
                _shoes[i] = Look.Build("Shoe", Models.SuperShoe(), transform).transform;
                _shoes[i].localScale = Vector3.one * 1.7f;
            }
            if (Player != null && Player.m_hip != null)
                Sounds.Fanfare(Player.m_hip.transform.position);
        }

        protected override void Follow(bool here)
        {
            if (Player == null)
                return;
            Pace(1.35f);
            here = here && Player.footLeft != null && Player.footRight != null;
            foreach (Transform shoe in _shoes)
                shoe.gameObject.SetActive(here);
            if (!here)
                return;
            Vector3 ahead = Vector3.ProjectOnPlane(Player.m_torso.transform.forward, Vector3.up);
            if (ahead.sqrMagnitude > 0.01f)
            {
                _shoes[0].SetPositionAndRotation(Player.footLeft.transform.position + Vector3.up * 0.03f, Quaternion.LookRotation(ahead));
                _shoes[1].SetPositionAndRotation(Player.footRight.transform.position + Vector3.up * 0.03f, Quaternion.LookRotation(ahead));
            }
            Vector3 hip = Player.m_hip.transform.position;
            if (Time.time > _next)
            {
                _next = Time.time + 0.12f;
                Flash.Show(hip - Vector3.up * 0.3f, 0.6f, Colours[_colour++ % Colours.Length]);
            }
            if (Mine)
            {
                Player.cantAttackFor = Mathf.Max(Player.cantAttackFor, 0.2f);
                return;
            }
            // Everyone looks after their own body: whoever is run into is thrown in their own game.
            Player me = Player.localPlayer;
            if (Player.isFriendly || Time.time < _pushed || !Extras.IsFree(me))
                return;
            Vector3 away = me.m_hip.transform.position - hip;
            if (away.magnitude > 1.7f || !Extras.IsFree(Player))
                return;
            _pushed = Time.time + 1f;
            Sounds.Bounce(hip);
            away = Vector3.ProjectOnPlane(away, Vector3.up).normalized * 12f + Vector3.up * 6.5f;
            foreach (Rigidbody rig in Extras.Rigs(me))
                rig.velocity = away;
        }
    }

    /// <summary>The shell over whoever crouches with it.</summary>
    internal sealed class TurtleShell : Follower
    {
        internal const float LetsThrough = 0.35f;
        private Transform _model;
        private float _age;

        protected override void Begin()
        {
            _model = Look.Build("Model", Models.Shell(), transform).transform;
            if (Player != null && Player.m_hip != null)
                Sounds.Clank(Player.m_hip.transform.position);
        }

        protected override void Follow(bool here)
        {
            // From inside one would see nothing.
            _model.gameObject.SetActive(here && !Mine);
            if (!here)
                return;
            if (Mine)
                Player.cantAttackFor = Mathf.Max(Player.cantAttackFor, 0.2f);
            _age += Time.deltaTime;
            Vector3 middle = (Player.m_hip.transform.position + Player.m_torso.transform.position) * 0.5f;
            transform.position = middle;
            Vector3 ahead = Vector3.ProjectOnPlane(Player.m_torso.transform.forward, Vector3.up);
            if (ahead.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(ahead);
            _model.localScale = Vector3.one * (7f * Mathf.SmoothStep(0.2f, 1f, _age * 6f));
        }
    }

    /// <summary>Every harm to a player goes through here, in the game of the one who shoots or of the one who is hurt.</summary>
    [HarmonyPatch(typeof(PlayerDeath), nameof(PlayerDeath.TakeDamage), typeof(Vector3), typeof(Vector3), typeof(bool), typeof(Rigidbody), typeof(bool), typeof(bool), typeof(ForceWrapper), typeof(InternalNetworkOwner), typeof(bool), typeof(bool), typeof(bool))]
    internal static class ShellHolds
    {
        private static bool Prefix(PlayerDeath __instance, ref Vector3 damage)
        {
            var owner = __instance.GetComponent<NetworkOwner>();
            if (owner == null || owner.InternalOwner == null)
                return true;
            byte index = owner.OwnerID();
            if (Follower.Of<SuperShoes>(index) != null)
                return false;
            if (Follower.Of<TurtleShell>(index) != null)
                damage *= TurtleShell.LetsThrough;
            return true;
        }
    }
}
