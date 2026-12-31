using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;
using UnityEngine.Events;

namespace HungerGames.Weapons
{
    /// <summary>
    /// On a grenade of ours, in every player's game. It sleeps while the grenade lies somewhere or is in a hand, and wakes
    /// when the game lights the fuse, which it does only for a thrown one.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    internal abstract class Lob : MonoBehaviour
    {
        protected Player Owner { get; private set; }
        protected bool Mine { get; private set; }
        protected float Age { get; private set; }
        private CountEvent _fuse;
        private bool _flies, _landed;
        private Vector3 _before;
        private float _still;

        protected abstract void Land(Vector3 at);
        protected virtual void Fly() { }

        private void Update()
        {
            if (_landed)
                return;
            if (!_flies)
            {
                if (_fuse == null)
                    _fuse = GetComponent<CountEvent>();
                if (_fuse == null || !_fuse.enabled)
                    return;
                Begin();
            }
            Age += Time.deltaTime;
            Fly();
            // In case the game doesn't say that it has hit the ground.
            _still = (transform.position - _before).sqrMagnitude < 1e-6f ? _still + Time.deltaTime : 0f;
            _before = transform.position;
            if (Age > 6f || _still > 0.4f)
                Landed();
        }

        private void Begin()
        {
            _flies = true;
            var network = GetComponent<NetworkOwner>();
            if (network != null)
            {
                Owner = network.OwnerRoot() != null ? network.OwnerRoot().GetComponent<Player>() : null;
                Mine = network.IsMine();
            }
            // Nobody picks it up again.
            var pickup = GetComponent<Pickup>();
            if (pickup != null)
                pickup.canInteract = false;
            var path = GetComponent<TrejectoryCalculator>();
            if (path == null)
                return;
            path.radius = 0.15f;
            if (path.firstCollisionEvent == null)
                path.firstCollisionEvent = new UnityEvent();
            path.firstCollisionEvent.AddListener(Landed);
        }

        private void Landed()
        {
            if (_landed)
                return;
            _landed = true;
            Land(transform.position);
            Destroy(gameObject);
        }

        /// <summary>It has done its work in the air.</summary>
        protected void Finish()
        {
            _landed = true;
            Destroy(gameObject);
        }

        protected static bool IsAlive(Player player) => player != null && player.m_hip != null && !(player.m_playerDeath != null && player.m_playerDeath.dead);

        protected static GameObject Thing(string name, Vector3 at)
        {
            var thing = new GameObject(name);
            thing.transform.position = at;
            return thing;
        }
    }

    /// <summary>A grenade for one player: whoever is hit, or stands where it lands.</summary>
    internal abstract class TargetLob : Lob
    {
        private const float Touch = 1.1f, Splash = 2.6f;
        private Vector3 _last;
        private Player[] _others;

        protected override void Fly()
        {
            if (_others == null)
            {
                _last = transform.position;
                _others = Mine ? FindObjectsOfType<Player>().Where(p => p != Owner && p != Player.localPlayer).ToArray() : new Player[0];
            }
            Vector3 now = transform.position;
            Player hit = _others.FirstOrDefault(p => IsAlive(p) && (Far(p.m_hip.transform.position, _last, now) < Touch || p.m_head != null && Far(p.m_head.transform.position, _last, now) < Touch));
            _last = now;
            if (hit == null)
                return;
            Show(now);
            Tell(hit);
            Finish();
        }

        protected override void Land(Vector3 at)
        {
            Show(at);
            if (!Mine)
                return;
            Player near = _others.Where(p => IsAlive(p) && Vector3.Distance(p.m_hip.transform.position, at) < Splash)
                .OrderBy(p => Vector3.Distance(p.m_hip.transform.position, at)).FirstOrDefault();
            Tell(near);
        }

        protected abstract void Show(Vector3 at);
        /// <summary>Only in the thrower's game.</summary>
        protected abstract void Reached(byte player);

        private void Tell(Player player)
        {
            if (!PhotonServerConnector.IsNetworkMatch)
                return;
            // Nobody: the server takes that only while the weapons are being tried out.
            var network = player != null ? player.GetComponent<NetworkOwner>() : null;
            if (player != null && network == null)
                return;
            Reached(network != null ? network.OwnerID() : DuelNote.Nobody);
        }

        private static float Far(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            float t = way.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(point - a, way) / way.sqrMagnitude);
            return Vector3.Distance(point, a + way * t);
        }
    }

    /// <summary>Whoever it finds fights the thrower.</summary>
    internal sealed class DuelLob : TargetLob
    {
        protected override void Show(Vector3 at)
        {
            Flash.Show(at, 1.6f, new Color(1f, 0.35f, 0.25f));
            Sounds.Arrive(at);
        }

        protected override void Reached(byte player) =>
            ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, DuelNote.WriteChallenge(player), true);
    }

    internal sealed class DiscoLob : Lob
    {
        protected override void Land(Vector3 at) => Thing("Disco", at + Vector3.up * 0.3f).AddComponent<Disco>().By(gameObject.GetComponent<NetworkOwner>(), Owner);
    }

    /// <summary>A mirror ball. It draws everyone near it to the dance floor, where they jump to the beat and can't shoot, and at the end it bursts. The thrower only watches.</summary>
    internal sealed class Disco : MonoBehaviour
    {
        private const float Radius = 10f, Beat = 0.5f;
        private const int Beats = 10;
        private static readonly Color[] Colours = { new Color(1f, 0.25f, 0.6f), new Color(0.3f, 0.85f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.5f, 1f, 0.35f) };
        private Light _light;
        private Transform _ball;
        private Vector3 _from;
        private float _age;
        private int _beat;
        private byte _by = byte.MaxValue;
        private Player _host;

        internal void By(NetworkOwner owner, Player host)
        {
            _by = owner != null ? owner.OwnerID() : byte.MaxValue;
            _host = host;
        }

        private bool Dances(Player player) => Extras.IsFree(player) && player != _host && Vector3.Distance(player.m_hip.transform.position, _from) < Radius
            && !(_host != null && _host.isFriendly && Player.localPlayer == player);

        private void Finale()
        {
            Flash.Show(transform.position, 2.5f, Color.white);
            if (!Arsenal.Blasts.TryGetValue(Extras.DiscoGrenade, out GameObject prefab))
                return;
            GameObject blast = Instantiate(prefab, _from + Vector3.up * 0.8f, Quaternion.identity);
            blast.AddComponent<NetworkOwner>().Init(_by, _host != null ? _host.transform : null);
            if (_host != null)
                blast.AddComponent<SpawnerHolder>().spawner = _host.transform;
        }

        private void Start()
        {
            _from = transform.position;
            _light = gameObject.AddComponent<Light>();
            _light.range = Radius * 1.6f;
            _ball = Look.Build("Ball", Models.DiscoBall(), transform).transform;
            _ball.localScale = Vector3.one * 5f;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.position = _from + Vector3.up * Mathf.Min(2.6f, _age * 3f);
            _ball.Rotate(0f, 140f * Time.deltaTime, 0f);
            _light.intensity = Mathf.Lerp(3.5f, 0.8f, Mathf.Repeat(_age, Beat) / Beat);
            Player player = Player.localPlayer;
            if (_age < Beats * Beat && Dances(player))
                player.cantAttackFor = Mathf.Max(player.cantAttackFor, 0.15f);
            if (_age < (_beat + 1) * Beat)
                return;
            if (_beat >= Beats)
            {
                Finale();
                Destroy(gameObject);
                return;
            }
            Color colour = Colours[_beat % Colours.Length];
            _light.color = colour;
            Flash.Show(transform.position, 1.2f, colour);
            Sounds.Beat(transform.position, _beat);
            if (Dances(player))
            {
                // Towards the ball, and beside it from one foot to the other.
                Vector3 way = Vector3.ProjectOnPlane(_from - player.m_hip.transform.position, Vector3.up);
                Vector3 step = way.magnitude > 2f ? way.normalized * 5f : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 2f;
                foreach (Rigidbody rig in Extras.Rigs(player))
                    rig.velocity = new Vector3(step.x, Mathf.Max(rig.velocity.y, 5.5f), step.z);
            }
            _beat++;
        }
    }

    internal sealed class BananaLob : Lob
    {
        private const int Count = 7;

        protected override void Land(Vector3 at)
        {
            Flash.Show(at, 1.2f, new Color(1f, 0.85f, 0.2f));
            Sounds.Boom(at, 1f);
            // The same places for everyone, as far as the landing is the same.
            float turn = Mathf.Repeat(Mathf.Round(at.x) * 37f + Mathf.Round(at.z) * 53f, 360f);
            for (int i = 0; i < Count; i++)
            {
                Vector3 side = Quaternion.Euler(0f, turn + i * 360f / (Count - 1), 0f) * Vector3.forward * (i == 0 ? 0f : i % 2 == 0 ? 2.2f : 3.8f);
                Vector3 from = at + Vector3.up * 1.2f;
                int ground = LayerMask.GetMask("Map", "Terrain");
                if (Physics.Linecast(from, from + side, ground, QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(from + side, Vector3.down, out RaycastHit hit, 8f, ground, QueryTriggerInteraction.Ignore))
                    continue;
                GameObject peel = Thing("Banana", hit.point);
                peel.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, i * 77f, 0f);
                peel.AddComponent<Peel>();
            }
        }
    }

    /// <summary>Lies there until someone steps on it.</summary>
    internal sealed class Peel : MonoBehaviour
    {
        private const float Lasts = 45f, Rest = 0.8f;
        private float _age, _look;
        private Player[] _players = new Player[0];

        private void Start() => Look.Build("Model", Models.Peel(), transform);

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            if (_age < Rest)
                return;
            if (Time.time > _look)
            {
                _look = Time.time + 2f;
                _players = FindObjectsOfType<Player>();
            }
            foreach (Player player in _players)
            {
                if (player == null || !(Extras.Near(player.footLeft, transform.position) || Extras.Near(player.footRight, transform.position)) || !Extras.IsFree(player))
                    continue;
                Slip(player);
                Destroy(gameObject);
                return;
            }
        }

        private void Slip(Player player)
        {
            Sounds.Slip(transform.position);
            player.GetComponent<RagdollHandler>()?.Fall(1.8f);
            if (player != Player.localPlayer)
                return;
            Vector3 way = player.m_hip.GetComponent<Rigidbody>() is Rigidbody hip ? new Vector3(hip.velocity.x, 0f, hip.velocity.z) : Vector3.zero;
            way = way.magnitude > 0.5f ? way.normalized : player.m_torso.transform.forward;
            foreach (Rigidbody rig in Extras.Rigs(player))
                rig.velocity = way * 9f + Vector3.up * 5f;
        }
    }

    /// <summary>A ball of light that grows and goes, without any harm.</summary>
    internal sealed class Flash : MonoBehaviour
    {
        private float _age, _radius;
        private Material _material;

        internal static void Show(Vector3 at, float radius, Color colour)
        {
            var thing = new GameObject("Flash");
            thing.transform.position = at;
            thing.transform.localScale = Vector3.zero;
            thing.AddComponent<MeshFilter>().sharedMesh = Blast.Ball();
            var flash = thing.AddComponent<Flash>();
            flash._radius = radius;
            var renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Blast.Glow();
            flash._material = renderer.material;
            colour.a = 0.45f;
            flash._material.color = colour;
        }

        private void Update()
        {
            _age += Time.deltaTime / 0.35f;
            transform.localScale = Vector3.one * (_radius * 2f * Mathf.Sin(Mathf.Clamp01(_age) * Mathf.PI));
            if (_age > 1f)
                Destroy(gameObject);
        }

        private void OnDestroy() => Destroy(_material);
    }
}
