using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using TABGInput;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>A buff of ours that does something the game's own don't. It sits on its player in every player's game; only the player's own moves them.</summary>
    public abstract class Power : MonoBehaviour
    {
        protected Player Player;
        protected bool Mine;
        protected StandingDataHandler Ground;
        protected float InAir;
        private GameObject _worn;

        protected virtual void Start()
        {
            Player = GetComponentInParent<Player>();
            if (Player == null)
                return;
            Mine = Player == Player.localPlayer;
            Ground = Player.GetComponent<StandingDataHandler>();
        }

        /// <summary>On its own feet or flying about, not in a car, under a parachute or before a duel.</summary>
        protected bool Ready => Extras.IsFree(Player) && !(Player.skyDiving != null && Player.skyDiving.enabled);

        protected static bool HoldsJump => !TABGChat.inChat && PlayerActions.Instance != null && PlayerActions.Instance.Jump.IsPressed;

        protected Rigidbody Hip => Player.m_hip.GetComponent<Rigidbody>();

        protected virtual void FixedUpdate()
        {
            if (Player == null || Ground == null)
                return;
            InAir = Ground.isGrounded ? 0f : InAir + Time.fixedDeltaTime;
            if (Mine && Ready && !Arsenal.Headless)
                Act();
        }

        protected virtual void Act() { }

        /// <summary>Who flies on purpose doesn't fall over on landing.</summary>
        protected void NoFall() => Ground.sinceGrounded = Mathf.Min(Ground.sinceGrounded, 0.4f);

        protected void Each(Func<Vector3, Vector3> change)
        {
            foreach (Rigidbody rig in Extras.Rigs(Player))
                rig.velocity = change(rig.velocity);
        }

        /// <summary>Something others see on the player; it would only be in the way of one's own eyes.</summary>
        protected Transform Wear(Shape shape, Component on, Vector3 at, Quaternion turn, float size)
        {
            if (Mine || Arsenal.Headless || on == null || Player.m_torso == null)
                return null;
            _worn = Look.Build("Worn", shape, on.transform);
            Vector3 unit = on.transform.lossyScale;
            Transform body = Player.m_torso.transform;
            _worn.transform.localScale = new Vector3(size / unit.x, size / unit.y, size / unit.z);
            _worn.transform.position = on.transform.position + body.rotation * at;
            _worn.transform.rotation = body.rotation * turn;
            return _worn.transform;
        }

        protected virtual void OnDestroy()
        {
            if (_worn != null)
                Destroy(_worn);
        }
    }

    /// <summary>"Rubber Duck": the harder one lands, the higher one bounces.</summary>
    internal sealed class DuckBounce : Power
    {
        private float _fall;

        protected override void Start()
        {
            base.Start();
            if (Player != null)
                Wear(Models.Duck(), Player.m_head, new Vector3(0f, 0.28f, 0f), Quaternion.identity, 1f);
        }

        protected override void FixedUpdate()
        {
            float before = _fall, air = InAir;
            base.FixedUpdate();
            if (Player == null || !Ready)
                return;
            _fall = Ground.isGrounded ? 0f : Mathf.Max(0f, -Hip.velocity.y);
            if (!Ground.isGrounded || air < 0.2f || before < 5f)
                return;
            Sounds.Quack(Player.m_hip.transform.position);
            // Crouching stops it.
            if (!Mine || Player.GetComponent<InputHandler>().isCrouching)
                return;
            NoFall();
            Each(v => new Vector3(v.x * 1.1f, Mathf.Min(before * 0.85f, 17f), v.z * 1.1f));
        }
    }

    /// <summary>"Jetpack": hold jump in the air, and it throws one up high at once. Then it has to fill up on the ground.</summary>
    public sealed class JetFlight : Power
    {
        /// <summary>Seconds: how long it burns, how long it slows down at the end of that, and how long it fills up.</summary>
        public const float Burns = 1.2f, Slows = 0.5f, Fills = 3f;
        private const float Fastest = 38f;
        private float _full = 1f, _burnt, _hiss;
        private bool _on, _flown;

        /// <summary>Metres a second upwards. It slows down by itself, so the height doesn't depend on what the air does afterwards.</summary>
        public static float Speed(float burnt) => burnt >= Burns ? 0f : Mathf.Lerp(5f, Fastest, Mathf.Min(1f, (Burns - burnt) / Slows));

        protected override void Start()
        {
            base.Start();
            if (Player != null)
                Wear(Models.Jetpack(), Player.m_torso, new Vector3(0f, 0f, -0.24f), Quaternion.Euler(0f, 90f, 0f), 1.8f);
        }

        protected override void Act()
        {
            if (Ground.isGrounded)
            {
                _full = Mathf.Min(1f, _full + Time.fixedDeltaTime / Fills);
                _on = _flown = false;
            }
            else if (_flown)
                // Down as fast as anyone, but on one's feet.
                Ground.sinceGrounded = Mathf.Min(Ground.sinceGrounded, 2.5f);
            if (!_on && !_flown && InAir > 0.25f && _full >= 1f && HoldsJump)
            {
                _on = _flown = true;
                _full = _burnt = 0f;
                Vector3 feet = Player.m_hip.transform.position - Vector3.up * 0.8f;
                Sounds.Boom(feet, 3f);
                Flash.Show(feet, 1.6f, new Color(1f, 0.6f, 0.2f));
            }
            if (!_on)
                return;
            _burnt += Time.fixedDeltaTime;
            if (!HoldsJump || _burnt >= Burns)
            {
                _on = false;
                return;
            }
            NoFall();
            float up = Speed(_burnt);
            // Not through the roof.
            if (Physics.Raycast(Player.m_hip.transform.position, Vector3.up, 1.5f + up * 0.08f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                up = 3f;
            Each(v => new Vector3(v.x, Mathf.MoveTowards(v.y, up, 300f * Time.fixedDeltaTime), v.z));
        }

        private void Update()
        {
            if (Player == null || !Ready || InAir < 0.25f || Time.time < _hiss)
                return;
            // Others see and hear it by the way it goes up.
            if (Mine ? _on : Hip.velocity.y > 3f)
            {
                _hiss = Time.time + 0.1f;
                Vector3 at = Player.m_torso.transform.position - Player.m_torso.transform.forward * 0.3f - Vector3.up * 0.35f;
                Sounds.Hiss(at);
                if (!Mine)
                    Flash.Show(at, 0.35f, new Color(1f, 0.6f, 0.2f));
            }
        }
    }

    /// <summary>"Paper Glider": hold jump while falling, and look where you want to go.</summary>
    internal sealed class Glide : Power
    {
        private Transform _wing;

        protected override void Start()
        {
            base.Start();
            if (Player != null)
                _wing = Wear(Models.PaperPlane(), Player.m_torso, new Vector3(0f, 1.1f, 0f), Quaternion.identity, 6f);
        }

        private void Update()
        {
            if (_wing != null)
                _wing.gameObject.SetActive(Ready && InAir > 0.4f && Hip.velocity.y < -0.5f && Hip.velocity.y > -5f);
        }

        protected override void Act()
        {
            if (InAir < 0.3f || !HoldsJump || Hip.velocity.y > -0.5f)
                return;
            NoFall();
            Vector3 look = Player.m_playerCamera != null ? Player.m_playerCamera.transform.forward : Player.m_torso.transform.forward;
            Vector3 way = new Vector3(look.x, 0f, look.z).normalized * 12f;
            Each(v => new Vector3(Mathf.MoveTowards(v.x, way.x, 14f * Time.fixedDeltaTime), Mathf.MoveTowards(v.y, -2.2f, 50f * Time.fixedDeltaTime), Mathf.MoveTowards(v.z, way.z, 14f * Time.fixedDeltaTime)));
        }
    }

    /// <summary>"Gecko Gloves": hold jump at a wall.</summary>
    internal sealed class Climb : Power
    {
        private const float Strength = 6f;
        private float _left = Strength;
        private bool _climbs;

        protected override void Act()
        {
            if (Ground.isGrounded)
                _left = Strength;
            Vector3 look = Player.m_playerCamera != null ? Player.m_playerCamera.transform.forward : Player.m_torso.transform.forward;
            Vector3 ahead = new Vector3(look.x, 0f, look.z).normalized;
            int walls = LayerMask.GetMask("Map", "Terrain");
            Vector3 hip = Player.m_hip.transform.position;
            bool wall = _left > 0f && HoldsJump && Physics.Raycast(hip, ahead, out RaycastHit hit, 1f, walls, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.4f;
            if (wall && InAir > 0.12f)
            {
                _climbs = true;
                _left -= Time.fixedDeltaTime;
                NoFall();
                Each(v => new Vector3(ahead.x, Mathf.MoveTowards(v.y, 4.5f, 60f * Time.fixedDeltaTime), ahead.z));
                return;
            }
            // Over the edge.
            if (_climbs && HoldsJump && !wall && _left > 0f)
                Each(v => ahead * 4f + Vector3.up * 5.5f);
            _climbs = false;
        }
    }

    /// <summary>"Meteor Stomp": crouch high in the air, and the ground will know.</summary>
    internal sealed class Stomp : Power
    {
        internal const float Pause = 4f;
        private bool _falls;
        private float _last = -Pause, _began;

        protected override void Act()
        {
            if (_falls)
            {
                NoFall();
                if (!Ground.isGrounded && Time.time - _began < 3f)
                {
                    Each(v => new Vector3(v.x * 0.9f, -28f, v.z * 0.9f));
                    return;
                }
                _falls = false;
                if (!Ground.isGrounded)
                    return;
                Vector3 feet = Player.m_hip.transform.position - Vector3.up * 0.8f;
                Each(v => Vector3.zero);
                Burst.At(Extras.Stomp, Player.GetComponent<NetworkOwner>(), feet);
                return;
            }
            if (InAir < 0.3f || Time.time - _last < Pause || TABGChat.inChat || PlayerActions.Instance == null || !PlayerActions.Instance.Crouch.IsPressed)
                return;
            // From a doorstep it would be no meteor.
            if (Physics.Raycast(Player.m_hip.transform.position, Vector3.down, 2.4f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                return;
            _falls = true;
            _began = _last = Time.time;
            Sounds.Whirr(Player.m_hip.transform.position);
        }
    }

    /// <summary>"Chameleon": who stands still for a moment can't be seen by others until they move or shoot.</summary>
    internal sealed class Camouflage : Power
    {
        private const float After = 1.6f, Slow = 0.7f;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private Vector3 _place;
        private float _still, _look;

        internal static bool IsMineHidden { get; private set; }

        protected override void Start()
        {
            base.Start();
            if (Player == null)
                return;
            _place = Player.m_hip != null ? Player.m_hip.transform.position : Vector3.zero;
            Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Combine(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }

        private void Shoots(ProjectileHit[] shots, Gun gun, int burst) => _still = 0f;

        private void Update()
        {
            if (Player == null || Arsenal.Headless)
                return;
            bool here = Ready;
            Vector3 now = here ? Player.m_hip.transform.position : _place;
            // Breathing sways the body a little, so the place is only moved on when it is really left.
            if (!here || (now - _place).magnitude > Slow)
            {
                _place = now;
                _still = 0f;
            }
            _still += Time.deltaTime;
            bool hide = here && _still > After;
            if (Mine)
                IsMineHidden = hide;
            else if (!hide)
                Show();
            else if (Time.time > _look)
            {
                // Now and then again: a weapon taken in hand meanwhile must vanish too.
                _look = Time.time + 0.3f;
                foreach (Renderer renderer in Player.GetComponentsInChildren<Renderer>())
                    if (!renderer.forceRenderingOff)
                    {
                        renderer.forceRenderingOff = true;
                        _hidden.Add(renderer);
                    }
            }
        }

        private void Show()
        {
            if (_hidden.Count == 0)
                return;
            foreach (Renderer renderer in _hidden.Where(r => r != null))
                renderer.forceRenderingOff = false;
            _hidden.Clear();
            _look = 0f;
            Flash.Show(Player.m_hip != null ? Player.m_hip.transform.position : _place, 0.8f, new Color(0.7f, 1f, 0.5f));
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Mine)
                IsMineHidden = false;
            foreach (Renderer renderer in _hidden.Where(r => r != null))
                renderer.forceRenderingOff = false;
            if (Player != null)
                Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Remove(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }
    }

    internal sealed class RewindLob : Lob
    {
        protected override void Land(Vector3 at) => Thing("Rewind", at + Vector3.up * 0.8f).AddComponent<TurnBack>();
    }

    /// <summary>Remembers where everyone near it stood, and four seconds later puts them back there.</summary>
    internal sealed class TurnBack : MonoBehaviour
    {
        private const float Radius = 9f, Lasts = 4f;
        private Vector3? _mine;
        private Transform _clock;
        private readonly List<Transform> _marks = new List<Transform>();
        private float _age;
        private int _ticks;

        private void Start()
        {
            _clock = Look.Build("Clock", Models.Rewind(), transform).transform;
            _clock.localScale = Vector3.one * 5f;
            Flash.Show(transform.position, Radius, new Color(0.4f, 0.9f, 1f));
            foreach (Player player in FindObjectsOfType<Player>())
            {
                if (!Extras.IsFree(player) || Vector3.Distance(player.m_hip.transform.position, transform.position) > Radius)
                    continue;
                Vector3 at = player.m_hip.transform.position;
                if (player == Player.localPlayer)
                    _mine = at;
                Transform mark = Look.Build("Mark", Models.Rewind(), transform).transform;
                mark.position = at;
                mark.localScale = Vector3.one * 2f;
                _marks.Add(mark);
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float turn = -(120f + 260f * _age / Lasts) * Time.deltaTime;
            _clock.Rotate(0f, turn, 0f);
            foreach (Transform mark in _marks)
                mark.Rotate(0f, turn, 0f);
            // Faster and faster.
            if (_age > Lasts * (1f - Mathf.Pow(1f - (_ticks + 1) / 13f, 1.6f)) && _ticks < 12)
            {
                Sounds.Tick(transform.position, _ticks++);
            }
            if (_age < Lasts)
                return;
            Player player = Player.localPlayer;
            if (_mine != null && Extras.IsFree(player) && !DuelArena.IsAway(player.m_hip.transform))
            {
                Flash.Show(player.m_hip.transform.position, 1.2f, new Color(0.4f, 0.9f, 1f));
                player.MovePlayer(_mine.Value + Vector3.up * 0.1f);
                foreach (Rigidbody rig in Extras.Rigs(player))
                    rig.velocity = Vector3.zero;
            }
            foreach (Transform mark in _marks)
                Flash.Show(mark.position, 1.2f, new Color(0.4f, 0.9f, 1f));
            Sounds.Arrive(transform.position);
            Destroy(gameObject);
        }
    }
}
