using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>A projectile of ours. It flies in every player's game, and the one who shot it decides what counts.</summary>
    internal abstract class Flyer : ProjectileHitEffect
    {
        internal static readonly List<Flyer> All = new List<Flyer>();

        /// <summary>The weapon it came from, for messages.</summary>
        internal abstract int Weapon { get; }
        protected abstract float Life { get; }

        protected Player Owner;
        protected bool Mine;
        protected float Age;
        protected MoveTransform Move;
        internal byte OwnerIndex = byte.MaxValue;
        private Transform _model;
        private Quaternion _turn = Quaternion.identity;
        private Vector3 _spin;

        protected virtual void Awake()
        {
            All.Add(this);
            Move = GetComponent<MoveTransform>();
            _model = transform.Find("Model");
        }

        protected virtual void Start() => FindOwner();

        internal void FindOwner()
        {
            var network = GetComponentInParent<NetworkOwner>();
            if (!PhotonServerConnector.IsNetworkMatch)
            {
                Owner = Player.localPlayer;
                Mine = true;
            }
            else if (network != null)
            {
                Owner = network.OwnerRoot() != null ? network.OwnerRoot().GetComponent<Player>() : null;
                OwnerIndex = network.OwnerID();
                Mine = network.IsMine();
            }
        }

        protected virtual void OnDestroy() => All.Remove(this);

        protected virtual void LateUpdate()
        {
            Age += Time.deltaTime;
            if (Age > Life)
                Destroy(gameObject);
            else if (_model != null && _spin != Vector3.zero && Move != null && Move.enabled)
            {
                _turn = Quaternion.Euler(_spin * Time.deltaTime) * _turn;
                _model.localRotation = _turn;
            }
        }

        protected void Spin(float x, float y, float z) => _spin = new Vector3(x, y, z);

        protected static Player PlayerAt(RaycastHit hit) => hit.transform.root.GetComponent<Player>();

        /// <summary>Heard only while it still has speed.</summary>
        protected void Knock(RaycastHit hit)
        {
            if (Move != null && Move.velocity.magnitude > 3f)
                Sounds.Bounce(hit.point);
        }

        /// <summary>Off the surface, with a part of the speed; comes to rest when there is little of it left.</summary>
        protected void Bounce(RaycastHit hit, float keep)
        {
            transform.position = hit.point + hit.normal * 0.09f;
            if (Move == null)
                return;
            Vector3 v = Vector3.Reflect(Move.velocity, hit.normal) * keep;
            if (v.magnitude < 1.5f && hit.normal.y > 0.5f)
                Move.enabled = false;
            else
                Move.velocity = v.sqrMagnitude > 0.01f ? v : Vector3.up * 0.1f;
        }
    }

    internal sealed class GolfBall : Flyer
    {
        internal override int Weapon => Arsenal.GolfClub;
        protected override float Life => 10f;

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null)
                return player == Owner && Age < 0.3f ? HitEffect.MustReturn : HitEffect.CanContinue;
            Knock(hit);
            Bounce(hit, 0.72f);
            return HitEffect.MustReturn;
        }
    }

    internal sealed class FlyingCat : Flyer
    {
        internal override int Weapon => Arsenal.CatGun;
        protected override float Life => 6f;
        private const float Sees = 10f, Leap = 26f;
        private const int Leaps = 2;
        private int _bounces;
        private Player _prey;

        private void Update()
        {
            if (_prey == null || _prey.m_torso == null || Move == null || !Move.enabled)
                return;
            Vector3 way = _prey.m_torso.transform.position - transform.position;
            if (Vector3.Dot(way, Move.velocity) > 0f)
                Move.velocity = Vector3.RotateTowards(Move.velocity, way.normalized * Leap, 2f * Time.deltaTime, 0f);
        }

        /// <summary>Off a wall or the floor a cat jumps at the nearest enemy that it can see.</summary>
        private void Pounce()
        {
            _prey = null;
            float best = Sees;
            foreach (Player player in FindObjectsOfType<Player>())
            {
                if (player == Owner || player.m_torso == null || player.m_playerDeath != null && player.m_playerDeath.dead || Owner != null && Owner == Player.localPlayer && player.isFriendly)
                    continue;
                Vector3 at = player.m_torso.transform.position;
                float far = Vector3.Distance(at, transform.position);
                if (far >= best || Physics.Linecast(transform.position, at, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    continue;
                best = far;
                _prey = player;
            }
            if (_prey == null || Move == null)
                return;
            Move.enabled = true;
            // A little high, because it falls on the way.
            Move.velocity = (_prey.m_torso.transform.position + Vector3.up * (0.012f * best * best * 0.4f) - transform.position).normalized * Leap;
        }

        protected override void Start()
        {
            base.Start();
            Spin(420f, 90f, 0f);
            Sounds.Meow(transform.position);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player == Owner && player != null && Age < 0.3f)
                return HitEffect.MustReturn;
            Sounds.Meow(hit.point);
            if (player != null)
                return HitEffect.CanContinue;
            Bounce(hit, 0.6f);
            _prey = null;
            if (++_bounces > 4)
                Destroy(gameObject);
            else if (_bounces <= Leaps)
                Pounce();
            return HitEffect.MustReturn;
        }
    }

    internal sealed class ChoirBell : Flyer
    {
        internal const float Fuse = 3.2f;
        internal override int Weapon => Arsenal.ChoirBell;
        // The one who threw it says when and where; if that message is lost, it just disappears.
        protected override float Life => Fuse + 3f;
        private bool _sung;

        protected override void Start()
        {
            base.Start();
            Spin(260f, 0f, 40f);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player == null || player != Owner)
            {
                Knock(hit);
                Bounce(hit, player != null ? 0.2f : 0.45f);
            }
            return HitEffect.MustReturn;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!_sung && Age > Fuse - 1.5f)
            {
                _sung = true;
                Sounds.Hallelujah(transform.position);
            }
            if (Mine && Age > Fuse)
                Burst.Now(Weapon, new List<Flyer> { this });
        }
    }

    internal sealed class StickyBomb : Flyer
    {
        internal const int Most = 8;
        private const float Arming = 0.7f;
        internal override int Weapon => Arsenal.StickyLauncher;
        protected override float Life => 90f;

        protected override void Start()
        {
            base.Start();
            Spin(300f, 0f, 120f);
            List<Flyer> same = All.Where(f => f is StickyBomb && f.OwnerIndex == OwnerIndex).ToList();
            if (same.Count > Most)
                Destroy(same[0].gameObject);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            // It doesn't stick to people.
            Player player = PlayerAt(hit);
            if (player != null)
            {
                if (player != Owner)
                    Bounce(hit, 0.15f);
                return HitEffect.MustReturn;
            }
            Sounds.Stick(hit.point);
            transform.position = hit.point + hit.normal * 0.14f;
            Move.enabled = false;
            GetComponent<RaycastTrail>().enabled = false;
            return HitEffect.MustReturn;
        }

        /// <summary>The second button with the launcher in hand.</summary>
        internal static void Detonate()
        {
            List<Flyer> ready = All.Where(f => f is StickyBomb s && s.Mine && s.Age > Arming).Take(Most).ToList();
            if (ready.Count > 0)
                Burst.Now(Arsenal.StickyLauncher, ready);
        }
    }

    internal sealed class Kunai : Flyer
    {
        internal override int Weapon => Arsenal.FeatherKnives;
        protected override float Life => 5f;

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            if (PlayerAt(hit) != null)
                return HitEffect.CanContinue;
            // Stays in the wall for a moment.
            Sounds.Stick(hit.point);
            transform.position = hit.point;
            Move.enabled = false;
            GetComponent<RaycastTrail>().enabled = false;
            Age = Life - 2f;
            return HitEffect.MustReturn;
        }
    }

    /// <summary>One of the small rockets that leave HornetNest's explosion and look for someone.</summary>
    internal sealed class Wolf : Flyer
    {
        internal const float Speed = 24f;
        private const float Sees = 35f;
        internal override int Weapon => Arsenal.HornetNest;
        protected override float Life => 3.5f;
        private Player _prey;

        protected override void Start()
        {
            base.Start();
            float best = Sees;
            foreach (Player player in FindObjectsOfType<Player>())
            {
                if (player == Owner || player.m_torso == null || player.m_playerDeath != null && player.m_playerDeath.dead)
                    continue;
                float far = Vector3.Distance(player.m_torso.transform.position, transform.position);
                if (far < best)
                {
                    best = far;
                    _prey = player;
                }
            }
        }

        private void Update()
        {
            // First apart, then after the prey.
            if (_prey == null || Age < 0.25f || Move == null || !Move.enabled)
                return;
            Vector3 way = (_prey.m_torso.transform.position - transform.position).normalized * Speed;
            Move.velocity = Vector3.RotateTowards(Move.velocity, way, 5f * Time.deltaTime, 60f * Time.deltaTime);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            return player != null && player == Owner ? HitEffect.MustReturn : HitEffect.CanContinue;
        }
    }

    /// <summary>Lies in HornetNest's explosion and lets the small rockets out.</summary>
    internal sealed class WolfPack : MonoBehaviour
    {
        private const int Count = 5;
        /// <summary>What the game gives every bullet of a gun.</summary>
        private const int BulletMask = -2015477761;

        private void Start()
        {
            GameObject wolf = Arsenal.WolfPrefab;
            var from = GetComponent<NetworkOwner>();
            if (wolf == null || Arsenal.Headless)
                return;
            for (int i = 0; i < Count; i++)
            {
                Quaternion way = Quaternion.Euler(-50f, i * 360f / Count, 0f);
                GameObject one = Instantiate(wolf, transform.position + Vector3.up * 0.3f + way * Vector3.forward * 0.3f, way);
                if (from != null)
                    one.AddComponent<NetworkOwner>().Init(from);
                one.GetComponent<ProjectileHit>().SetOwnership(!PhotonServerConnector.IsNetworkMatch || from != null && from.IsMine());
                one.GetComponent<RaycastTrail>().mask = BulletMask;
            }
        }
    }

    /// <summary>On the weapon in the hands: the club swings, and a thing that is thrown is gone until the next one is ready.</summary>
    internal sealed class InHand : MonoBehaviour
    {
        private Gun _gun;
        private Pickup _pickup;
        private Transform _model;
        private Quaternion _rest;
        private float _swing = 1f;

        private void Start()
        {
            _gun = GetComponent<Gun>();
            _pickup = GetComponent<Pickup>();
            _model = transform.Find("Model");
            if (_model != null)
                _rest = _model.localRotation;
            if (_gun != null)
                _gun.AddShootAction(() => _swing = 0f);
        }

        private void LateUpdate()
        {
            var held = GetComponent<HoldableObject>();
            if (_model == null || _gun == null || held == null || held.m_player == null)
                return;
            if (_pickup.m_itemIndex == Arsenal.GolfClub)
            {
                if (_swing >= 1f)
                    return;
                _swing = Mathf.Min(1f, _swing + Time.deltaTime / 0.55f);
                // Quickly up over the shoulder and slowly back.
                float up = _swing < 0.25f ? _swing / 0.25f : 1f - (_swing - 0.25f) / 0.75f;
                _model.localRotation = _rest * Quaternion.Euler(-115f * Mathf.SmoothStep(0f, 1f, up), 0f, 0f);
                return;
            }
            // Others' pauses aren't counted exactly here, so only one's own thing disappears.
            bool ready = _gun.counter >= _gun.rateOfFire || held.m_player != Player.localPlayer;
            if (_model.gameObject.activeSelf != ready)
                _model.gameObject.SetActive(ready);
        }
    }
}
