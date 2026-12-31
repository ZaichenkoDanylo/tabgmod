using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>A crystal that turns a little after whoever is in front of it. Seven in one body go off together.</summary>
    internal sealed class Needle : Flyer
    {
        internal const float Speed = 46f;
        private const int Enough = 7;
        private const float Within = 2.5f, Sees = 35f, Angle = 8f;
        private static readonly Dictionary<Player, List<float>> Stuck = new Dictionary<Player, List<float>>();

        internal override int Weapon => Arsenal.NeedleGun;
        protected override float Life => 2.2f;
        private Player _prey;

        protected override void Start()
        {
            base.Start();
            float best = Angle;
            foreach (Player player in FindObjectsOfType<Player>())
            {
                if (player == Owner || player.m_torso == null || player.m_playerDeath != null && player.m_playerDeath.dead)
                    continue;
                Vector3 way = player.m_torso.transform.position - transform.position;
                float off = Vector3.Angle(transform.forward, way);
                if (way.magnitude < Sees && off < best)
                {
                    best = off;
                    _prey = player;
                }
            }
        }

        private void Update()
        {
            if (_prey == null || _prey.m_torso == null || Move == null || Age < 0.05f)
                return;
            Vector3 way = _prey.m_torso.transform.position - transform.position;
            // What has flown past doesn't come back.
            if (Vector3.Dot(way, Move.velocity) > 0f)
                Move.velocity = Vector3.RotateTowards(Move.velocity, way.normalized * Speed, 1.1f * Time.deltaTime, 0f);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null && player == Owner)
                return HitEffect.MustReturn;
            Sounds.Crystal(hit.point);
            if (player == null || !Mine)
                return HitEffect.CanContinue;
            foreach (Player gone in Stuck.Keys.Where(p => p == null).ToList())
                Stuck.Remove(gone);
            if (!Stuck.TryGetValue(player, out List<float> times))
                Stuck[player] = times = new List<float>();
            times.RemoveAll(t => Time.time - t > Within);
            times.Add(Time.time);
            if (times.Count < Enough)
                return HitEffect.CanContinue;
            times.Clear();
            transform.position = hit.point + hit.normal * 0.3f;
            Burst.Now(Weapon, new List<Flyer> { this });
            return HitEffect.MustReturn;
        }
    }

    /// <summary>Hops along by itself and turns towards whoever is near. The second button, a body in its way or time set it off.</summary>
    internal sealed class Sheep : Flyer
    {
        internal const float Fuse = 7f;
        private const float Sees = 25f, Step = 7.5f, Hop = 5.5f;
        internal override int Weapon => Arsenal.SheepGun;
        protected override float Life => Fuse + 3f;
        private Vector3 _way;
        private int _hops;

        protected override void Start()
        {
            base.Start();
            _way = new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;
            Sounds.Baa(transform.position);
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null)
            {
                if (player != Owner && Mine)
                    Burst.Now(Weapon, new List<Flyer> { this });
                return HitEffect.MustReturn;
            }
            transform.position = hit.point + hit.normal * 0.28f;
            if (hit.normal.y < 0.4f)
            {
                Vector3 off = Vector3.Reflect(_way, hit.normal);
                _way = new Vector3(off.x, 0f, off.z).normalized;
                Move.velocity = _way * Step * 0.6f + Vector3.up * (hit.normal.y < -0.4f ? -1f : 3f);
                return HitEffect.MustReturn;
            }
            Turn();
            Move.velocity = _way * Step + Vector3.up * Hop;
            if (_hops++ % 3 == 1)
                Sounds.Baa(transform.position);
            return HitEffect.MustReturn;
        }

        private void Turn()
        {
            float best = Sees;
            Vector3 to = _way;
            foreach (Player player in FindObjectsOfType<Player>())
            {
                if (player == Owner || !Extras.IsFree(player))
                    continue;
                Vector3 way = player.m_hip.transform.position - transform.position;
                if (way.magnitude < best)
                {
                    best = way.magnitude;
                    to = new Vector3(way.x, 0f, way.z).normalized;
                }
            }
            _way = Vector3.RotateTowards(_way, to, 0.9f, 0f).normalized;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (Mine && Age > Fuse)
                Burst.Now(Weapon, new List<Flyer> { this });
        }

        /// <summary>The second button with the next sheep in hand.</summary>
        internal static void Detonate()
        {
            Flyer sheep = All.FirstOrDefault(f => f is Sheep s && s.Mine && s.Age > 0.6f);
            if (sheep != null)
                Burst.Now(Arsenal.SheepGun, new List<Flyer> { sheep });
        }
    }

    /// <summary>Flies out, cuts through everyone, and comes back to the hand, where it is ready at once.</summary>
    internal sealed class Boomerang : Flyer
    {
        internal const float Speed = 34f;
        private const float Out = 0.7f;
        internal override int Weapon => Arsenal.Boomerang;
        protected override float Life => 5f;
        private readonly HashSet<Player> _cut = new HashSet<Player>();
        private bool _back;
        private float _whirr;

        protected override void Start()
        {
            base.Start();
            Spin(0f, 1300f, 0f);
        }

        private void Update()
        {
            if (Move == null)
                return;
            if (Time.time > _whirr)
            {
                _whirr = Time.time + 0.22f;
                Sounds.Whirr(transform.position);
            }
            if (!_back && Age > Out)
                TurnBack();
            if (!_back)
                return;
            if (Owner == null || Owner.m_torso == null)
            {
                Destroy(gameObject);
                return;
            }
            Vector3 way = Owner.m_torso.transform.position - transform.position;
            Move.velocity = Vector3.MoveTowards(Move.velocity, way.normalized * Speed, 160f * Time.deltaTime);
            // The faster it is, the wider the hand reaches.
            if (way.magnitude > 1.4f)
                return;
            Sounds.Stick(transform.position);
            Weapon held = Owner.m_weaponHandler != null ? Owner.m_weaponHandler.rightWeapon : null;
            var pickup = held != null ? held.GetComponent<Pickup>() : null;
            if (pickup != null && pickup.m_itemIndex == Arsenal.Boomerang && held.GetComponent<Gun>() is Gun gun)
                gun.counter = Mathf.Max(gun.counter, gun.rateOfFire);
            Destroy(gameObject);
        }

        private void TurnBack()
        {
            _back = true;
            // On the way back it cuts once more.
            _cut.Clear();
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null)
                return player != Owner && _cut.Add(player) ? HitEffect.CanContinue : HitEffect.MustReturn;
            // On the way home nothing stops it.
            if (_back)
                return HitEffect.MustReturn;
            Knock(hit);
            transform.position = hit.point + hit.normal * 0.1f;
            Move.velocity = Vector3.Reflect(Move.velocity, hit.normal) * 0.4f;
            TurnBack();
            return HitEffect.MustReturn;
        }
    }

    /// <summary>Skips over the ground and goes out at a wall.</summary>
    internal sealed class Fireball : Flyer
    {
        private const int Most = 6;
        internal override int Weapon => Arsenal.FireFlower;
        protected override float Life => 4f;
        private int _skips;

        protected override void Start()
        {
            base.Start();
            if (Arsenal.Headless)
                return;
            var light = gameObject.AddComponent<Light>();
            light.color = new Color(1f, 0.6f, 0.2f);
            light.range = 5f;
            light.intensity = 1.6f;
        }

        public override HitEffect Hit(RaycastHit hit, GameObject bullet)
        {
            Player player = PlayerAt(hit);
            if (player != null && player == Owner)
                return HitEffect.MustReturn;
            if (player == null && hit.normal.y > 0.5f && ++_skips <= Most)
            {
                transform.position = hit.point + hit.normal * 0.1f;
                Vector3 along = new Vector3(Move.velocity.x, 0f, Move.velocity.z);
                Move.velocity = Vector3.ClampMagnitude(along * 1.02f, 30f) + Vector3.up * 5.5f;
                return HitEffect.MustReturn;
            }
            Flash.Show(hit.point, 0.7f, new Color(1f, 0.55f, 0.2f));
            Sounds.Boom(hit.point, 1f);
            return HitEffect.CanContinue;
        }
    }

    /// <summary>On the nuke's explosion: the cloud stays when the flash is over.</summary>
    internal sealed class Mushroom : MonoBehaviour
    {
        private void Start()
        {
            if (!Arsenal.Headless)
                new GameObject("Mushroom") { transform = { position = transform.position } }.AddComponent<Cloud>();
        }
    }

    /// <summary>A white flash, a ball of fire that rises, a wall of dust along the ground, a cap that rolls over itself, and glowing pieces that fall out of it.</summary>
    internal sealed class Cloud : MonoBehaviour
    {
        private const float Lasts = 8f, High = 24f;
        private const int Lobes = 9, Dust = 18, Pieces = 16, Stem = 5;
        private float _age;
        private Material _white, _fire, _core, _smoke, _dark, _sand;
        private Transform _flash, _ball, _heart, _halo;
        private Transform[] _lobes, _under, _dust, _stem, _pieces;
        private Light _light;

        private void Start()
        {
            Sounds.Doom(transform.position);
            _white = new Material(Blast.Glow()); _fire = new Material(Blast.Glow()); _core = new Material(Blast.Glow());
            _smoke = new Material(Blast.Glow()); _dark = new Material(Blast.Glow()); _sand = new Material(Blast.Glow());
            _stem = Puffs(Stem, _dark);
            _under = Puffs(Lobes, _fire);
            _lobes = Puffs(Lobes + 1, _smoke);
            _heart = Puff(transform, _core);
            _ball = Puff(transform, _fire);
            _halo = Puff(transform, _sand);
            _dust = Puffs(Dust, _sand);
            _pieces = Puffs(Pieces, _core);
            _flash = Puff(transform, _white);
            _light = gameObject.AddComponent<Light>();
            _light.range = 90f;
            var shake = gameObject.AddComponent<AddScreenShake>();
            shake.shake = new Vector3(2f, 7f, 2f);
            shake.friction = 0.92f;
            shake.rangeMultiplier = 4f;
            shake.auto = true;
        }

        private Transform[] Puffs(int count, Material material) => Enumerable.Range(0, count).Select(i => Puff(transform, material)).ToArray();

        internal static Transform Puff(Transform parent, Material material)
        {
            var puff = new GameObject("Puff");
            puff.transform.SetParent(parent, false);
            puff.transform.localScale = Vector3.zero;
            puff.AddComponent<MeshFilter>().sharedMesh = Blast.Ball();
            puff.AddComponent<MeshRenderer>().sharedMaterial = material;
            return puff.transform;
        }

        /// <summary>Always the same for the same number, between 0 and 1.</summary>
        private static float Any(int i, float of) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + of * 78.233f) * 43758.55f, 1f);

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            float t = _age / Lasts, grown = 1f - Mathf.Pow(1f - t, 4f), left = Mathf.Clamp01((1f - t) * 1.6f), height = High * grown;

            // The first moment is only light.
            float first = Mathf.Clamp01(_age / 0.35f);
            _flash.localScale = Vector3.one * (first < 1f ? 34f * Mathf.Sqrt(first) : 0f);
            _white.color = new Color(1f, 1f, 0.92f, 0.95f * (1f - first));
            _light.intensity = 7f * Mathf.Exp(-_age * 1.6f);
            _light.color = Color.Lerp(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.4f, 0.1f), Mathf.Clamp01(_age / 1.5f));

            // The fire rises into the cap and goes dark there.
            float burn = Mathf.Clamp01(1f - _age / 3.5f);
            _ball.localPosition = Vector3.up * (height * 0.9f);
            _ball.localScale = Vector3.one * (15f * Mathf.Sqrt(Mathf.Clamp01(_age / 0.5f)) * (0.35f + 0.65f * burn));
            _heart.localPosition = _ball.localPosition;
            _heart.localScale = _ball.localScale * 0.62f;
            _fire.color = new Color(1f, Mathf.Lerp(0.22f, 0.62f, burn), 0.08f, 0.62f * burn);
            _core.color = new Color(1f, Mathf.Lerp(0.45f, 0.95f, burn), Mathf.Lerp(0.1f, 0.55f, burn), 0.9f * Mathf.Clamp01(1f - _age / 4.5f));

            float wide = 3f + 8.5f * grown;
            for (int i = 0; i < Lobes; i++)
            {
                float a = i * Mathf.PI * 2f / Lobes, roll = Mathf.Sin(_age * 1.5f + i * 1.7f), size = (6f + 5.5f * grown) * (0.85f + 0.3f * Any(i, 1f));
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _lobes[i].localPosition = Vector3.up * (height + 0.8f * roll) + side * wide;
                _lobes[i].localScale = new Vector3(size, size * 0.8f, size);
                // Fire shows from below between them.
                _under[i].localPosition = Vector3.up * (height - 2f - 0.6f * roll) + side * (wide * 0.8f);
                _under[i].localScale = Vector3.one * (size * 0.72f);
            }
            _lobes[Lobes].localPosition = Vector3.up * (height + 2.4f);
            _lobes[Lobes].localScale = new Vector3(wide * 1.9f, wide * 1.15f, wide * 1.9f);
            for (int i = 0; i < Stem; i++)
            {
                float up = (i + 0.5f) / Stem, thick = 5.6f - 5f * up * (1f - up) + 0.5f * Mathf.Sin(_age * 3f + i * 2f);
                _stem[i].localPosition = Vector3.up * (height * up * 0.95f);
                _stem[i].localScale = new Vector3(thick, height / Stem * 1.7f, thick);
            }

            // Along the ground it runs as far as it hurts, and a little further.
            float run = 1f - Mathf.Exp(-_age * 2.2f), low = Mathf.Clamp01(1f - _age / 5f);
            for (int i = 0; i < Dust; i++)
            {
                float a = (i + 0.4f * Any(i, 2f)) * Mathf.PI * 2f / Dust, size = (2.2f + 3.6f * run) * (0.75f + 0.5f * Any(i, 3f));
                _dust[i].localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (20f * run) + Vector3.up * (size * 0.22f);
                _dust[i].localScale = new Vector3(size * 1.5f, size, size * 1.5f);
            }
            _halo.localPosition = Vector3.up * (height * 0.55f);
            _halo.localScale = new Vector3(10f + 16f * run, 0.7f, 10f + 16f * run) * (_age > 0.4f ? low : 0f);

            for (int i = 0; i < Pieces; i++)
            {
                float a = Any(i, 4f) * Mathf.PI * 2f, out_ = 6f + 11f * Any(i, 5f), up = 13f + 12f * Any(i, 6f), y = up * _age - 8f * _age * _age;
                _pieces[i].localPosition = new Vector3(Mathf.Cos(a) * out_ * _age, Mathf.Max(0.1f, y), Mathf.Sin(a) * out_ * _age);
                _pieces[i].localScale = Vector3.one * (y > 0f ? (0.35f + 0.5f * Any(i, 7f)) * Mathf.Clamp01(1.2f - _age / 3.4f) : 0f);
            }

            _smoke.color = new Color(Mathf.Lerp(0.34f, 0.62f, burn), Mathf.Lerp(0.31f, 0.42f, burn), Mathf.Lerp(0.29f, 0.3f, burn), 0.6f * left);
            _dark.color = new Color(0.36f + 0.4f * burn, 0.3f + 0.15f * burn, 0.26f, 0.55f * left);
            _sand.color = new Color(0.72f, 0.62f, 0.48f, 0.42f * low);
        }

        private void OnDestroy()
        {
            foreach (Material one in new[] { _white, _fire, _core, _smoke, _dark, _sand })
                Destroy(one);
        }
    }
}
