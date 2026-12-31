using System.Collections.Generic;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>"Farewell Gift": a cat with a bomb. Everyone's game lets it run, and in the game of whoever it reaches it really goes off.</summary>
    internal sealed class GiftCat : MonoBehaviour
    {
        private const float Speed = 9f, Lasts = 8f, Touch = 1.5f;
        private byte _sender, _target;
        private Transform _root;
        private Light _light;
        private float _age, _meow, _look;
        private Player _to;

        internal static void Send(byte sender, Player from, byte target)
        {
            if (Arsenal.Headless)
                return;
            var cat = new GameObject("GiftCat").AddComponent<GiftCat>();
            cat._sender = sender;
            cat._target = target;
            cat._root = from.transform;
            cat.transform.position = from.m_hip.transform.position;
        }

        private void Start()
        {
            Look.Build("Cat", Models.Cat(), transform).transform.localScale = Vector3.one * 2.2f;
            Transform bomb = Look.Build("Bomb", Models.StickyBomb(), transform).transform;
            bomb.localPosition = new Vector3(0f, 0.34f, -0.05f);
            bomb.localScale = Vector3.one * 2f;
            _light = gameObject.AddComponent<Light>();
            _light.color = new Color(1f, 0.4f, 0.3f);
            _light.range = 5f;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (Time.time > _look)
            {
                _look = Time.time + 0.3f;
                _to = Party.Find(_target);
            }
            _light.intensity = 1f + Mathf.Sin(_age * (8f + 3f * _age));
            if (_age > _meow)
            {
                _meow = _age + Mathf.Lerp(1.1f, 0.35f, _age / Lasts);
                Sounds.Meow(transform.position);
            }
            bool there = _to != null && _to.m_hip != null && _to.gameObject.activeInHierarchy;
            Vector3 goal = there ? _to.m_hip.transform.position : transform.position;
            // It sits up for a moment first, so that one may run.
            if (_age > 0.8f && there)
            {
                Vector3 way = Vector3.ProjectOnPlane(goal - transform.position, Vector3.up);
                Vector3 next = transform.position + Vector3.ClampMagnitude(way, Speed * Time.deltaTime);
                // Up steps and over walls: it is a cat.
                Vector3 from = new Vector3(next.x, Mathf.Max(next.y, Mathf.Min(goal.y, next.y + 3f)) + 0.8f, next.z);
                float ground = Physics.Raycast(from, Vector3.down, out RaycastHit hit, 40f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? hit.point.y + 0.24f : goal.y - 0.6f;
                next.y = Mathf.MoveTowards(next.y, ground, 14f * Time.deltaTime) + 0.05f * Mathf.Abs(Mathf.Sin(_age * 16f));
                transform.position = next;
                if (way.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way) * Quaternion.Euler(10f * Mathf.Sin(_age * 16f), 0f, 0f), Time.deltaTime * 12f);
            }
            if (_age < Lasts && !(there && _age > 1.2f && Vector3.Distance(goal, transform.position) < Touch))
                return;
            Destroy(gameObject);
            if (!Arsenal.Blasts.TryGetValue(Extras.FarewellGift, out GameObject prefab))
                return;
            GameObject blast = Instantiate(prefab, transform.position + Vector3.up * 0.2f, Quaternion.identity);
            blast.AddComponent<NetworkOwner>().Init(_sender, _root != null ? _root : null);
        }
    }

    /// <summary>"Carrier Pigeon": it circles over its player and tells who has just hit.</summary>
    internal sealed class PigeonAbove : Power
    {
        private const float Shown = 4f;
        private static byte _who;
        private static float _until;
        private Transform _bird;
        private float _angle;

        internal static void Report(byte who)
        {
            if (Time.time > _until && Player.localPlayer != null && Player.localPlayer.m_head != null)
                Sounds.Coo(Player.localPlayer.m_head.transform.position);
            _who = who;
            _until = Time.time + Shown;
        }

        protected override void Start()
        {
            base.Start();
            if (Player == null || Mine || Arsenal.Headless)
                return;
            _bird = Look.Build("Pigeon", Models.Pigeon(), transform).transform;
            _bird.SetParent(null, true);
        }

        private void LateUpdate()
        {
            if (_bird == null)
                return;
            bool here = Player != null && Player.m_head != null && Player.gameObject.activeInHierarchy && Extras.IsFree(Player);
            _bird.gameObject.SetActive(here);
            if (!here)
                return;
            _angle += 130f * Time.deltaTime;
            Vector3 side = Quaternion.Euler(0f, _angle, 0f) * Vector3.forward;
            _bird.position = Player.m_head.transform.position + side * 0.9f + Vector3.up * (0.9f + 0.1f * Mathf.Sin(_angle * 0.12f));
            _bird.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, side)) * Quaternion.Euler(0f, 0f, -18f + 12f * Mathf.Sin(Time.time * 18f));
            _bird.localScale = Vector3.one * 1.8f;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_bird != null)
                Destroy(_bird.gameObject);
        }

        /// <summary>An arrow at whoever it was, or at the edge of the screen on that side.</summary>
        internal static void Draw()
        {
            if (Time.time > _until || Player.localPlayer == null || Player.localPlayer.m_playerCamera == null)
                return;
            string name = PhotonServerHandler.instance.GetPlayer(_who)?.PlayerName ?? "?";
            var red = new Color(1f, 0.45f, 0.35f);
            Player enemy = Party.Find(_who);
            var camera = Player.localPlayer.m_playerCamera.GetComponent<Camera>();
            if (enemy == null || enemy.m_head == null || camera == null || !enemy.gameObject.activeInHierarchy)
            {
                DuelArena.Text("Голуб бачив: " + name + ", але далеко", 0.30f, 28, red);
                return;
            }
            Vector3 head = enemy.m_head.transform.position;
            Vector3 seen = camera.WorldToViewportPoint(head + Vector3.up * 0.5f);
            var at = new Vector2(seen.x, 1f - seen.y);
            if (seen.z < 0f)
                // Behind one's back everything is the other way round.
                at = new Vector2(seen.x > 0.5f ? 0f : 1f, 0.55f);
            bool inside = seen.z > 0f && at.x > 0.04f && at.x < 0.96f && at.y > 0.06f && at.y < 0.94f;
            string arrow = inside ? "▼" : at.x < 0.5f ? "◄" : "►";
            at = new Vector2(Mathf.Clamp(at.x, 0.05f, 0.95f), Mathf.Clamp(at.y, 0.08f, 0.92f));
            Label(name + "  " + Mathf.RoundToInt(Vector3.Distance(head, camera.transform.position)) + " м\n" + arrow, at, red);
        }

        private static GUIStyle _style;

        private static void Label(string text, Vector2 at, Color colour)
        {
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            float scale = Screen.height / 1080f;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(26f * scale));
            var place = new Rect(Mathf.Clamp(Screen.width * at.x - 200f * scale, 0f, Screen.width - 400f * scale), Screen.height * at.y - 90f * scale, 400f * scale, 90f * scale);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(place.x + 2f * scale, place.y + 2f * scale, place.width, place.height), text, _style);
            _style.normal.textColor = colour;
            GUI.Label(place, text, _style);
        }
    }

    /// <summary>"Turtle Shell": crouch on the ground, and you are in it.</summary>
    internal sealed class Hide : Power
    {
        private InputHandler _keys;
        private bool _in;
        private float _next;

        protected override void Start()
        {
            base.Start();
            if (Player != null)
                _keys = Player.GetComponent<InputHandler>();
        }

        private void Update()
        {
            if (Player == null || !Mine || Arsenal.Headless || _keys == null || Time.time < _next)
                return;
            // The server may have ended it, as when one was knocked down.
            if (_in && Time.time > _next + 1f && Player.GetComponent<NetworkOwner>() is NetworkOwner me && Follower.Of<TurtleShell>(me.OwnerID()) == null)
                _in = false;
            bool wants = Ready && _keys.isCrouching && InAir < 0.3f;
            if (wants == _in)
                return;
            // Up and down again and again would only make noise.
            _next = Time.time + 0.25f;
            _in = wants;
            Party.Wish(_in ? TrickNote.Shell : TrickNote.ShellOff, TrickNote.Nobody);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_in && Mine)
                Party.Wish(TrickNote.ShellOff, TrickNote.Nobody);
        }
    }

    /// <summary>"Pocket Magnet": ammunition for one's own guns comes by itself.</summary>
    internal sealed class Pull : Power
    {
        internal const float Reach = 8f;
        private readonly Dictionary<int, float> _asked = new Dictionary<int, float>();
        private float _next;

        private void Update()
        {
            if (Player == null || !Mine || Arsenal.Headless || Time.time < _next || !Ready || Player.m_playerDeath != null && Player.m_playerDeath.isDown)
                return;
            _next = Time.time + 0.4f;
            Vector3 hip = Player.m_hip.transform.position;
            Pickup best = null;
            float nearest = Reach;
            foreach (Collider part in Physics.OverlapSphere(hip, Reach, -1, QueryTriggerInteraction.Collide))
            {
                Pickup thing = part.GetComponentInParent<Pickup>();
                if (thing == null || thing.weaponType != Pickup.WeaponType.Ammo || !thing.canInteract || thing.m_itemIndex == PhotonServerHandler.SOUL_ITEM_INDEX
                    || _asked.TryGetValue(thing.GetInstanceID(), out float again) && Time.time < again || !Player.m_inventory.IsUsingAmmoType(thing.m_itemIndex))
                    continue;
                float far = Vector3.Distance(hip, thing.transform.position);
                // Not through walls and floors: that would tell what lies in the next room.
                if (far >= nearest || Physics.Linecast(hip, thing.transform.position + Vector3.up * 0.25f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                    continue;
                best = thing;
                nearest = far;
            }
            if (best == null)
                return;
            _asked[best.GetInstanceID()] = Time.time + 3f;
            Crumb.Fly(best.transform.position, Player);
            Player.m_interactionHandler.PickUp(best);
        }

        /// <summary>A golden spark on its way into the pocket.</summary>
        private sealed class Crumb : MonoBehaviour
        {
            private Vector3 _from;
            private Player _to;
            private float _age;

            internal static void Fly(Vector3 from, Player to)
            {
                var crumb = Look.Build("Crumb", Models.GolfBall(), new GameObject("Magnet").transform).transform.parent.gameObject.AddComponent<Crumb>();
                crumb._from = from;
                crumb._to = to;
                crumb.transform.position = from;
                Sounds.Whirr(from);
            }

            private void Update()
            {
                _age += Time.deltaTime / 0.35f;
                if (_age >= 1f || _to == null || _to.m_torso == null)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.position = Vector3.Lerp(_from, _to.m_torso.transform.position - Vector3.up * 0.2f, _age * _age) + Vector3.up * (0.5f * Mathf.Sin(_age * Mathf.PI));
            }
        }
    }

    /// <summary>Two seconds of music around whoever has just won, and everyone else near has to jump.</summary>
    internal sealed class Dance : MonoBehaviour
    {
        private const float Radius = 10f, Beat = 0.5f;
        private const int Beats = 4;
        internal Player Leader;
        private float _age;
        private int _beat;
        private Light _light;

        private void Start()
        {
            _light = gameObject.AddComponent<Light>();
            _light.range = Radius * 1.5f;
        }

        private void Update()
        {
            if (Leader == null || Leader.m_hip == null || _beat >= Beats)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = Leader.m_hip.transform.position + Vector3.up;
            _light.intensity = Mathf.Lerp(3f, 0.5f, Mathf.Repeat(_age, Beat) / Beat);
            _age += Time.deltaTime;
            if (_age < _beat * Beat)
                return;
            Color colour = _beat % 2 == 0 ? new Color(1f, 0.3f, 0.7f) : new Color(0.3f, 0.9f, 1f);
            _light.color = colour;
            Sounds.Beat(transform.position, _beat);
            Flash.Show(transform.position, 1.5f, colour);
            Player me = Player.localPlayer;
            if (me != Leader && Extras.IsFree(me) && Vector3.Distance(me.m_hip.transform.position, transform.position) < Radius)
            {
                Vector3 step = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 1.5f;
                foreach (Rigidbody rig in Extras.Rigs(me))
                    rig.velocity = new Vector3(rig.velocity.x + step.x, Mathf.Max(rig.velocity.y, 5f), rig.velocity.z + step.z);
            }
            _beat++;
        }
    }

    /// <summary>A fountain of paper for the one who is out.</summary>
    internal sealed class Confetti : MonoBehaviour
    {
        private const int Count = 60;
        private const float Lasts = 3.5f;
        private static readonly Color[] Colours = { new Color(1f, 0.3f, 0.4f), new Color(1f, 0.85f, 0.2f), new Color(0.35f, 0.9f, 0.4f), new Color(0.3f, 0.7f, 1f), new Color(0.85f, 0.4f, 1f) };
        private readonly Transform[] _bits = new Transform[Count];
        private readonly Vector3[] _speed = new Vector3[Count];
        private readonly Material[] _paint = new Material[Colours.Length];
        private Transform _star;
        private float _age;

        internal static void Show(Vector3 at)
        {
            if (Arsenal.Headless)
                return;
            Sounds.Fanfare(at);
            new GameObject("Confetti").AddComponent<Confetti>().transform.position = at;
        }

        private void Start()
        {
            for (int i = 0; i < _paint.Length; i++)
                _paint[i] = new Material(Blast.Glow()) { color = Colours[i] };
            for (int i = 0; i < Count; i++)
            {
                _bits[i] = Cloud.Puff(transform, _paint[i % _paint.Length]);
                _bits[i].localScale = new Vector3(0.10f, 0.10f, 0.02f);
                _bits[i].localRotation = Random.rotation;
                _speed[i] = Random.insideUnitSphere * 2.6f + Vector3.up * Random.Range(5f, 9f);
            }
            _star = Look.Build("Star", Models.Star(), transform).transform;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts)
            {
                Destroy(gameObject);
                return;
            }
            float fade = Mathf.Clamp01(Lasts - _age);
            for (int i = 0; i < Count; i++)
            {
                // Paper soon stops flying and only sinks.
                _speed[i] = Vector3.Lerp(_speed[i], Vector3.down * 1.2f, Time.deltaTime * 2.4f);
                _bits[i].localPosition += _speed[i] * Time.deltaTime;
                _bits[i].Rotate(300f * Time.deltaTime, 170f * Time.deltaTime, 0f);
                _bits[i].localScale = new Vector3(0.10f, 0.10f, 0.02f) * fade;
            }
            _star.localPosition = Vector3.up * (1.6f + 0.5f * Mathf.Min(1f, _age));
            _star.Rotate(0f, 200f * Time.deltaTime, 0f);
            _star.localScale = Vector3.one * (4f * Mathf.Min(1f, _age * 4f) * fade);
        }

        private void OnDestroy()
        {
            foreach (Material paint in _paint)
                if (paint != null)
                    Destroy(paint);
        }
    }
}
