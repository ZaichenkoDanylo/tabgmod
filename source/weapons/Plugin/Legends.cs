using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>A bolt of hard light: walls throw it back, and each time it hits harder.</summary>
    internal sealed class Prism : Flyer
    {
        internal const float Speed = 150f;
        private const int Most = 3;
        internal override int Weapon => Arsenal.PrismRifle;
        protected override float Life => 1.8f;
        private int _turns;

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null && player == Owner)
                return HitEffect.MustReturn;
            if (player != null || _turns >= Most)
                return HitEffect.CanContinue;
            _turns++;
            transform.position = hit.point + hit.normal * 0.06f;
            Move.velocity = Vector3.Reflect(Move.velocity, hit.normal);
            GetComponent<ProjectileHit>().damage *= 1.35f;
            Sounds.Prism(hit.point, _turns);
            Flash.Show(hit.point, 0.18f + 0.06f * _turns, _turns == 1 ? new Color(0.4f, 1f, 1f) : _turns == 2 ? new Color(1f, 0.5f, 1f) : new Color(1f, 0.9f, 0.4f));
            return HitEffect.MustReturn;
        }
    }

    /// <summary>Its hits send lightning on to whoever is near. A miss does too, if it is close.</summary>
    internal sealed class ArcRound : Flyer
    {
        private const float FromBody = 8f, FromWall = 3.5f, Pause = 0.2f;
        private const int Most = 3;
        private static float _next;
        internal override int Weapon => Arsenal.ArcWeaver;
        protected override float Life => 1.5f;

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player struck = PlayerAt(hit);
            if (struck != null && struck == Owner)
                return HitEffect.MustReturn;
            // A second time through the same hit there is nothing more to do.
            if (!Mine || Time.time < _next)
                return HitEffect.CanContinue;
            _next = Time.time + Pause;
            Vector3 from = hit.point + hit.normal * 0.15f;
            float reach = struck != null ? FromBody : FromWall;
            List<Vector3> way = FindObjectsOfType<Player>()
                .Where(p => p != struck && p != Owner && !p.isFriendly && p.m_torso != null && !(p.m_playerDeath != null && p.m_playerDeath.dead))
                .Select(p => p.m_torso.transform.position).Where(at => Vector3.Distance(from, at) < reach && PhysicsFunctions.CanSee(from, at))
                .OrderBy(at => Vector3.Distance(from, at)).Take(struck != null ? Most : 1).ToList();
            if (way.Count > 0)
            {
                way.Insert(0, from);
                Burst.At(Weapon, GetComponentInParent<NetworkOwner>(), way.ToArray());
            }
            return HitEffect.CanContinue;
        }
    }

    /// <summary>A crooked line of light for a moment.</summary>
    internal sealed class Lightning : MonoBehaviour
    {
        private const float Lasts = 0.22f;
        private const int Parts = 9;
        private Vector3 _from, _to;
        private LineRenderer _line;
        private float _age, _shape;

        internal static void Show(Vector3 from, Vector3 to)
        {
            if (Arsenal.Headless)
                return;
            var bolt = new GameObject("Lightning").AddComponent<Lightning>();
            bolt._from = from;
            bolt._to = to;
        }

        private void Start()
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.sharedMaterial = Blast.Glow();
            _line.useWorldSpace = true;
            _line.positionCount = Parts + 1;
            Sounds.Zap(_to);
            Flash.Show(_to, 0.5f, new Color(0.5f, 0.75f, 1f));
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            float left = 1f - _age / Lasts;
            _line.startWidth = _line.endWidth = 0.09f * left;
            _line.startColor = new Color(0.9f, 0.95f, 1f, left);
            _line.endColor = new Color(0.35f, 0.65f, 1f, left);
            if (_age < _shape)
                return;
            _shape = _age + 0.04f;
            float wide = 0.07f * Vector3.Distance(_from, _to);
            for (int i = 0; i <= Parts; i++)
                _line.SetPosition(i, Vector3.Lerp(_from, _to, (float)i / Parts) + (i == 0 || i == Parts ? Vector3.zero : Random.insideUnitSphere * wide));
        }
    }

    /// <summary>What the blight launcher leaves behind: whoever stands in it is eaten away, the shooter too.</summary>
    internal sealed class Blight : MonoBehaviour
    {
        internal const float Radius = 3.4f;
        private const float Lasts = 8f, Pause = 0.5f;
        private const int Bubbles = 9;
        private Explosion _harm;
        private float _age, _next = Pause, _sound;
        private Material _pool, _foam;
        private Transform _disc, _middle;
        private readonly Transform[] _bubbles = new Transform[Bubbles];

        private void Start()
        {
            if (Arsenal.Headless)
            {
                Destroy(gameObject);
                return;
            }
            _harm = GetComponent<Explosion>();
            transform.rotation = Quaternion.identity;
            // Hit in the air or on a body, it drips to the ground.
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit ground, 6f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                transform.position = ground.point + Vector3.up * 0.5f;
            Sounds.Boom(transform.position, 2f);
            _pool = new Material(Blast.Glow());
            _foam = new Material(Blast.Glow());
            _disc = Cloud.Puff(transform, _pool);
            _middle = Cloud.Puff(transform, _pool);
            for (int i = 0; i < Bubbles; i++)
                _bubbles[i] = Cloud.Puff(transform, _foam);
            var light = gameObject.AddComponent<Light>();
            light.color = new Color(0.2f, 1f, 0.7f);
            light.range = 6f;
            light.intensity = 1.3f;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Min(_age / 0.35f, (Lasts - _age) / 0.8f)), wide = Radius * 2f * open * (1f + 0.03f * Mathf.Sin(_age * 4f));
            _disc.localPosition = Vector3.down * 0.45f;
            _disc.localScale = new Vector3(wide, 0.35f, wide);
            _middle.localPosition = Vector3.down * 0.42f;
            _middle.localScale = new Vector3(wide * 0.6f, 0.6f, wide * 0.6f);
            _pool.color = new Color(0.06f, 0.35f, 0.3f, 0.6f);
            _foam.color = new Color(0.35f, 1f, 0.7f, 0.5f);
            for (int i = 0; i < Bubbles; i++)
            {
                float t = Mathf.Repeat(_age * 0.7f + i * 0.37f, 1f), a = i * 2.4f, r = Radius * open * Mathf.Sqrt((i + 0.5f) / Bubbles) * 0.9f;
                _bubbles[i].localPosition = new Vector3(Mathf.Cos(a) * r, -0.4f + 1.1f * t, Mathf.Sin(a) * r);
                _bubbles[i].localScale = Vector3.one * (0.38f * Mathf.Sin(t * Mathf.PI) * open);
            }
            if (_age > _sound)
            {
                _sound = _age + 0.9f;
                Sounds.Bubbles(transform.position);
            }
            if (_age < _next || _harm == null)
                return;
            _next = _age + Pause;
            _harm.Explode();
        }

        private void OnDestroy()
        {
            Destroy(_pool);
            Destroy(_foam);
        }
    }
}
