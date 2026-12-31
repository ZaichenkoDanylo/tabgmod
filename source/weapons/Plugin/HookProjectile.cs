using System.Collections.Generic;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>
    /// The flying hook. It runs in every player's game. Only the thrower's game decides whom it caught and tells the
    /// others through the server; then every game, the victim's too, pulls.
    /// </summary>
    internal sealed class HookProjectile : ProjectileHitEffect
    {
        internal const float Speed = 55f, Range = 42f, Damage = 45f, Cooldown = 4f;
        private const float PullSpeed = 22f, LetGo = 2.4f, LongestPull = 3f, LinkEvery = 0.17f;
        /// <summary>The flying head is drawn bigger than the one in the hands, and its bend, not its ring, is where the hook is.</summary>
        internal const float HeadSize = 1.6f, HeadLength = 0.45f;

        internal static Mesh LinkMesh;

        private enum Flight { Out, Pulling, Slowing, Back }

        private Flight _flight;
        private Player _owner, _victim;
        private Transform _hand, _part;
        private GameObject _headInHand;
        private RigidbodyHolder _body;
        private StandingDataHandler _standing;
        private Vector3 _start, _local;
        private float _age, _phaseAge;
        private bool _othersDecide;
        private byte _thrower = byte.MaxValue;
        private readonly List<Transform> _links = new List<Transform>();

        private static readonly List<HookProjectile> Flying = new List<HookProjectile>();

        private void Awake() => Flying.Add(this);

        private void Start()
        {
            _start = transform.position;
            var network = GetComponent<NetworkOwner>();
            _owner = !PhotonServerConnector.IsNetworkMatch ? Player.localPlayer
                : network != null && network.OwnerRoot() != null ? network.OwnerRoot().GetComponent<Player>() : null;
            if (_owner == null)
            {
                Destroy(gameObject);
                return;
            }
            Weapon weapon = HookInHand(_owner.m_weaponHandler);
            if (weapon != null)
            {
                var muzzle = weapon.GetComponentInChildren<ShootPosition>();
                _hand = muzzle != null ? muzzle.transform : weapon.transform;
                foreach (Transform child in weapon.GetComponentsInChildren<Transform>())
                    if (child.name == "HookHead")
                        _headInHand = child.gameObject;
                if (_headInHand != null)
                    _headInHand.SetActive(false);
            }
            FindThrower();
        }

        /// <summary>It can be in either hand, beside a pistol or another hook; of two hooks it left the nearer one.</summary>
        private Weapon HookInHand(WeaponHandler hands)
        {
            if (hands == null)
                return null;
            Weapon best = null;
            foreach (Weapon weapon in new[] { hands.rightWeapon, hands.leftWeapon })
            {
                var pickup = weapon != null ? weapon.GetComponent<Pickup>() : null;
                if (pickup != null && pickup.m_itemIndex == Arsenal.Hook
                    && (best == null || (weapon.transform.position - _start).sqrMagnitude < (best.transform.position - _start).sqrMagnitude))
                    best = weapon;
            }
            return best != null ? best : hands.rightWeapon;
        }

        private void FindThrower()
        {
            var network = GetComponent<NetworkOwner>();
            if (!PhotonServerConnector.IsNetworkMatch || network == null)
                return;
            _thrower = network.OwnerID();
            _othersDecide = !network.IsMine();
        }

        /// <summary>The server says that somebody's hook caught somebody.</summary>
        internal static void Hear(Catch c)
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game == null || game.LocalPlayer == null || game.LocalPlayer.PlayerIndex == c.Thrower)
                return;
            NetworkPlayer victim = game.GetPlayer(c.Victim)?.NetworkPlayerHandler, thrower = game.GetPlayer(c.Thrower)?.NetworkPlayerHandler;
            Rigidbody part = victim != null ? victim.GetRigidBody(c.Part) : null;
            if (part == null || thrower == null)
                return;
            HookProjectile hook = null;
            foreach (HookProjectile h in Flying)
            {
                h.FindThrower();
                if (h._thrower == c.Thrower && (hook == null || h._flight == Flight.Out))
                    hook = h;
            }
            if (hook == null)
            {
                // Here the hook wasn't seen or has already come back, but the victim must be pulled all the same.
                GameObject bullet = Instantiate(LootDatabase.Instance.GetDataEntry(Arsenal.Hook).prefab.GetComponent<Gun>().projectile, part.position, Quaternion.identity);
                bullet.AddComponent<NetworkOwner>().Init(c.Thrower, thrower.transform);
                bullet.GetComponent<ProjectileHit>().SetOwnership(false);
                hook = bullet.GetComponent<HookProjectile>();
                hook.FindThrower();
            }
            hook.Caught(part, new Vector3(c.X, c.Y, c.Z));
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            if (_flight != Flight.Out || _owner == null)
                return HitEffect.MustReturn;
            var victim = hit.transform.root.GetComponent<Player>();
            if (victim == _owner)
                return HitEffect.MustReturn;
            if (victim == null)
            {
                transform.position = hit.point;
                Turn(Flight.Back);
                return HitEffect.MustReturn;
            }
            if (_othersDecide)
                return HitEffect.MustReturn;

            Rigidbody part = hit.rigidbody;
            RigidBodyIndex index = part != null ? part.GetComponent<RigidBodyIndex>() : null;
            if (index == null)
            {
                part = victim.m_torso.GetComponent<Rigidbody>();
                index = part.GetComponent<RigidBodyIndex>();
            }
            Vector3 local = part.transform.InverseTransformPoint(hit.point);
            if (PhotonServerConnector.IsNetworkMatch && index != null)
            {
                var c = new Catch { Thrower = _thrower, Victim = index.Player, Part = index.Index, X = local.x, Y = local.y, Z = local.z };
                ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, c.Write(), true);
            }
            Caught(part, local);
            // The game goes on to do the damage.
            return HitEffect.CanContinue;
        }

        private void Caught(Rigidbody part, Vector3 local)
        {
            if (part == null || _flight == Flight.Pulling || _flight == Flight.Slowing)
                return;
            _victim = part.transform.root.GetComponent<Player>();
            if (_victim == null)
                return;
            Sounds.Clank(transform.position);
            _part = part.transform;
            _local = local;
            _body = _victim.GetComponent<RigidbodyHolder>();
            _standing = _victim.GetComponent<StandingDataHandler>();
            bool stuck = _body == null || _victim.m_sitting != null && _victim.m_sitting.isSeated;
            Turn(stuck ? Flight.Back : Flight.Pulling);
        }

        private void Turn(Flight to)
        {
            _flight = to;
            _phaseAge = 0f;
            var move = GetComponent<MoveTransform>();
            if (move != null)
                move.enabled = false;
            var ray = GetComponent<RaycastTrail>();
            if (ray != null)
                ray.enabled = false;
        }

        private void FixedUpdate()
        {
            if (_flight != Flight.Pulling && _flight != Flight.Slowing)
                return;
            bool over = _victim == null || _owner == null || _body == null || _victim.m_playerDeath != null && _victim.m_playerDeath.dead;
            if (over)
            {
                Turn(Flight.Back);
                return;
            }
            if (_flight == Flight.Slowing)
            {
                foreach (Rigidbody rig in _body.AllRigs)
                    if (rig != null)
                        rig.velocity *= 0.85f;
                if (_phaseAge > 0.25f)
                    Turn(Flight.Back);
                return;
            }
            // Aim a little above, so that the victim slides over the ground and low steps.
            Vector3 way = _owner.m_torso.transform.position + Vector3.up * 0.35f - _victim.m_torso.transform.position;
            if (way.magnitude < LetGo || _phaseAge > LongestPull || _hand == null)
            {
                Turn(Flight.Slowing);
                return;
            }
            Vector3 velocity = way.normalized * PullSpeed;
            foreach (Rigidbody rig in _body.AllRigs)
                if (rig != null)
                    rig.velocity = Vector3.Lerp(rig.velocity, velocity, 0.4f);
            if (_standing != null)
                _standing.sinceGrounded = 0f;
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            _phaseAge += Time.deltaTime;
            if (_owner == null || _hand == null || _age > 12f)
            {
                Destroy(gameObject);
                return;
            }
            Vector3 home = _hand.position;
            switch (_flight)
            {
                case Flight.Out:
                    if (Vector3.Distance(transform.position, _start) > Range)
                        Turn(Flight.Back);
                    break;
                case Flight.Pulling:
                case Flight.Slowing:
                    if (_part != null)
                        transform.position = _part.TransformPoint(_local);
                    break;
                case Flight.Back:
                    transform.position = Vector3.MoveTowards(transform.position, home, Speed * 1.6f * Time.deltaTime);
                    if (Vector3.Distance(transform.position, home) < 0.3f)
                    {
                        Destroy(gameObject);
                        return;
                    }
                    break;
            }
            Vector3 away = transform.position - home;
            if (away.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(away);
            DrawChain(home, away);
        }

        private void DrawChain(Vector3 home, Vector3 away)
        {
            if (LinkMesh == null)
                return;
            float whole = away.magnitude, length = Mathf.Max(0f, whole - HeadLength);
            int count = Mathf.Min(220, Mathf.FloorToInt(length / LinkEvery));
            Quaternion along = whole > 0.01f ? Quaternion.LookRotation(away) : Quaternion.identity;
            Vector3 step = whole > 0.01f ? away / whole * LinkEvery : Vector3.zero;
            for (int i = _links.Count; i < count; i++)
            {
                var link = new GameObject("Link");
                link.transform.SetParent(transform, true);
                link.AddComponent<MeshFilter>().sharedMesh = LinkMesh;
                var renderer = link.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Look.PaintBox();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _links.Add(link.transform);
            }
            for (int i = 0; i < _links.Count; i++)
            {
                bool shown = i < count;
                if (_links[i].gameObject.activeSelf != shown)
                    _links[i].gameObject.SetActive(shown);
                if (shown)
                    _links[i].SetPositionAndRotation(home + step * (i + 0.5f), along * Quaternion.Euler(0f, 0f, i % 2 * 90f));
            }
        }

        private void OnDestroy()
        {
            Flying.Remove(this);
            if (_headInHand != null)
                _headInHand.SetActive(true);
        }
    }
}
