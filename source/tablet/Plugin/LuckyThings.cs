using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using TABGInput;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>A player's side of lucky blocks and slot machines: draws them, and asks the server when the player uses one.</summary>
    internal static class LuckyThings
    {
        private const float Reach = 3.6f, Seen = 350f;
        private static readonly Dictionary<ushort, LuckyThing> All = new Dictionary<ushort, LuckyThing>();
        private static LuckyThing _lookedAt;
        private static bool _wasPressed;
        private static float _asked = -10f, _nextSight;

        internal static void Clear()
        {
            foreach (LuckyThing thing in All.Values)
                if (thing != null)
                    UnityEngine.Object.Destroy(thing.gameObject);
            All.Clear();
            _lookedAt = null;
        }

        internal static void Add(Spot[] spots)
        {
            // Without a match around it there is nothing to stand on.
            if (PhotonServerHandler.instance == null || Item.Headless)
                return;
            foreach (Spot spot in spots)
                if (!All.TryGetValue(spot.Id, out LuckyThing known) || known == null)
                    All[spot.Id] = LuckyThing.Make(spot);
        }

        internal static void Came(Message m, bool mine)
        {
            var luck = (Luck)m.Number;
            All.TryGetValue(m.Id, out LuckyThing thing);
            Player player = Player.localPlayer;
            bool near = thing != null && player != null && player.m_hip != null && (player.m_hip.transform.position - thing.transform.position).sqrMagnitude < 40f * 40f;
            string text = mine ? LuckTexts.Mine(luck, thing != null && thing.Machine) : near || luck == Luck.Revive ? LuckTexts.Theirs(luck, m.Name) : null;
            if (text != null)
                Client.Tell(text, 4f);
            if (thing == null)
                return;
            Noises.Outcome(luck, thing.transform.position);
            if (thing.Machine)
                return;
            All.Remove(m.Id);
            thing.Open(luck == Luck.Dynamite);
        }

        internal static void Spin(ushort id, Luck luck)
        {
            if (All.TryGetValue(id, out LuckyThing thing) && thing != null)
                thing.Spin(luck, id * 31 + Time.frameCount);
        }

        internal static void Break(ushort id)
        {
            if (All.TryGetValue(id, out LuckyThing thing) && thing != null)
                thing.Break();
        }

        // ------------------------------------------------------------------ the key

        internal static void Update()
        {
            _lookedAt = null;
            if (All.Count == 0)
                return;
            bool pressed = Try(GameKey, false) || Try(PlainKey, false), now = pressed && !_wasPressed;
            _wasPressed = pressed;
            Camera eyes = Marks.Eye();
            if (eyes == null)
                return;
            Vector3 eye = eyes.transform.position, ahead = eyes.transform.forward;
            if (Time.unscaledTime > _nextSight)
            {
                _nextSight = Time.unscaledTime + 1f;
                foreach (LuckyThing thing in All.Values)
                    if (thing != null)
                        thing.gameObject.SetActive((thing.transform.position - eye).sqrMagnitude < Seen * Seen);
            }
            if (Player.localPlayer == null || Menu.Open || Try(Busy, false))
                return;
            float best = 1f;
            foreach (LuckyThing thing in All.Values)
            {
                if (thing == null || !thing.Usable)
                    continue;
                Vector3 to = thing.Middle - eye;
                if (to.sqrMagnitude > Reach * Reach)
                    continue;
                float along = Vector3.Dot(to, ahead), aside = (to - ahead * along).magnitude;
                if (along < 0f || aside >= best)
                    continue;
                if (Physics.Raycast(eye, to, out RaycastHit hit, to.magnitude, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(thing.transform))
                    continue;
                best = aside;
                _lookedAt = thing;
            }
            if (!now || _lookedAt == null || Time.unscaledTime - _asked < 0.4f || !PhotonServerConnector.IsNetworkMatch)
                return;
            _asked = Time.unscaledTime;
            Client.Send(new Message { What = Message.Kind.Open, Id = _lookedAt.Id });
        }

        internal static void Draw()
        {
            if (_lookedAt != null && Event.current.type == EventType.Repaint)
                Pen.Text("[ " + Try(GameKeyName, "F") + " ]  " + (_lookedAt.Machine ? "Крутити автомат" : "Відкрити лакі-блок"), 0.62f, 28, Color.white);
        }

        // The player's game may lack one of these; the rest still has to work, so each stands in a method of its own.
        private static readonly HashSet<string> Failed = new HashSet<string>();

        private static T Try<T>(Func<T> ask, T otherwise)
        {
            if (Failed.Contains(ask.Method.Name))
                return otherwise;
            try
            {
                return ask();
            }
            catch (Exception e)
            {
                Failed.Add(ask.Method.Name);
                Plugin.Log.LogWarning("The tablet plugin does without " + ask.Method.Name + ": " + e.Message);
                return otherwise;
            }
        }

        private static bool GameKey() => PlayerActions.Instance != null && PlayerActions.Instance.m_Interact.IsPressed;
        private static bool PlainKey() => Input.GetKey(KeyCode.F);
        private static string GameKeyName() => PlayerActions.GetCurrentBinds(PlayerActions.Instance.m_Interact);
        private static bool Busy()
        {
            PlayerDeath death = Player.localPlayer.m_playerDeath;
            return TABGChat.inChat || death != null && (death.dead || death.isDown);
        }
    }

    internal sealed class LuckyThing : MonoBehaviour
    {
        private static readonly float[] StopsAt = { 1.5f, 2.2f, 2.9f };
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        internal ushort Id;
        internal bool Machine;
        private bool _broken, _fuse, _spins;
        private float _since, _nextTurn;
        private int[] _stops;
        private Transform _body, _lever;
        private readonly MeshFilter[] _reels = new MeshFilter[3];
        private readonly int[] _shown = new int[3];

        internal Vector3 Middle => transform.position + Vector3.up * (Machine ? 1.3f : 1f);
        internal bool Usable => !_broken && !_spins && !_fuse;

        internal static LuckyThing Make(Spot spot)
        {
            int layer = LayerMask.NameToLayer("Map");
            var root = new GameObject(spot.Machine ? "HG_SlotMachine" : "HG_LuckyBlock") { layer = layer < 0 ? 0 : layer };
            root.transform.position = new Vector3(spot.X, spot.Y, spot.Z);
            root.transform.rotation = Quaternion.Euler(0f, spot.Turn, 0f);
            var solid = root.AddComponent<BoxCollider>();
            solid.center = spot.Machine ? new Vector3(0f, 1.05f, 0f) : new Vector3(0f, 0.95f, 0f);
            solid.size = spot.Machine ? new Vector3(1.1f, 2.1f, 0.8f) : Vector3.one * 0.95f;
            var thing = root.AddComponent<LuckyThing>();
            thing.Id = spot.Id;
            thing.Machine = spot.Machine;
            thing._body = thing.Part("Body", spot.Machine ? "machine" : "block", spot.Machine ? Vector3.zero : Vector3.up * 0.95f).transform;
            if (spot.Machine)
            {
                thing._lever = thing.Part("Lever", "lever", new Vector3(-0.6f, 1.15f, 0f)).transform;
                for (int i = 0; i < 3; i++)
                {
                    thing._reels[i] = thing.Part("Reel", "reel" + i, new Vector3((i - 1) * 0.28f, 1.42f, 0.42f)).GetComponent<MeshFilter>();
                    thing._shown[i] = i;
                }
                if (spot.Broken)
                    thing.Break();
            }
            return thing;
        }

        private GameObject Part(string name, string mesh, Vector3 at)
        {
            var part = new GameObject(name) { layer = gameObject.layer };
            part.transform.SetParent(transform, false);
            part.transform.localPosition = at;
            part.AddComponent<MeshFilter>().sharedMesh = MeshFor(mesh);
            part.AddComponent<MeshRenderer>().sharedMaterial = Look.PaintBox();
            return part;
        }

        private static Mesh MeshFor(string name)
        {
            if (!Meshes.TryGetValue(name, out Mesh mesh) || mesh == null)
                Meshes[name] = mesh = Look.MeshOf(name == "block" ? LuckyModels.Block() : name == "machine" ? LuckyModels.Machine() : name == "lever" ? LuckyModels.Lever()
                    : LuckyModels.Symbol(Odds.Reel[name[4] - '0']));
            return mesh;
        }

        internal void Open(bool dynamite)
        {
            gameObject.SetActive(true);
            GetComponent<Collider>().enabled = false;
            if (dynamite)
            {
                _fuse = true;
                _since = Time.time;
                Destroy(gameObject, 3.2f);
                return;
            }
            Flash.Show(Middle, 1.6f, new Color(1f, 0.85f, 0.3f, 0.5f));
            Destroy(gameObject);
        }

        internal void Spin(Luck luck, int chance)
        {
            _stops = Odds.Stops(luck, Mathf.Abs(chance));
            _spins = true;
            _since = Time.time;
        }

        internal void Break()
        {
            _broken = true;
            _spins = false;
            _body.localRotation = Quaternion.Euler(0f, 0f, 7f);
            foreach (MeshFilter reel in _reels)
                reel.gameObject.SetActive(false);
        }

        private void Update()
        {
            float age = Time.time - _since;
            if (_fuse)
            {
                // Faster and faster, and bigger.
                bool wide = Mathf.Repeat(age * (2f + age * 2f), 1f) < 0.5f;
                _body.localScale = Vector3.one * (wide ? 1.25f : 1f);
                if (Time.time > _nextTurn)
                {
                    _nextTurn = Time.time + Mathf.Max(0.08f, 0.4f - age * 0.11f);
                    Noises.Tick(transform.position, 1.6f);
                }
                return;
            }
            if (!Machine)
            {
                _body.localPosition = Vector3.up * (0.95f + 0.1f * Mathf.Sin(Time.time * 2f + Id));
                _body.localRotation = Quaternion.Euler(0f, Time.time * 40f + Id * 50f, 0f);
                return;
            }
            _lever.localRotation = Quaternion.Euler(_spins ? 75f * Mathf.Sin(Mathf.Clamp01(age / 0.9f) * Mathf.PI) : 0f, 0f, 0f);
            if (!_spins || Time.time < _nextTurn)
                return;
            _nextTurn = Time.time + 0.08f;
            for (int i = 0; i < 3; i++)
            {
                bool stopped = age > StopsAt[i];
                int show = stopped ? _stops[i] : (_shown[i] + 1) % Odds.Reel.Length;
                if (show != _shown[i])
                    _reels[i].sharedMesh = MeshFor("reel" + show);
                _shown[i] = show;
            }
            if (age > StopsAt[2])
                _spins = false;
            Noises.Tick(transform.position, 1f);
        }
    }

    /// <summary>One of the game's curses that goes away by itself.</summary>
    internal sealed class TimedCurse : MonoBehaviour
    {
        private static readonly List<TimedCurse> Mine = new List<TimedCurse>();
        private Curse _curse;
        private string _title;
        private float _until;

        internal static void Put(PhotonServerHandler game, Message m)
        {
            bool mine = game.LocalPlayer != null && game.LocalPlayer.PlayerIndex == m.First;
            Component body = mine ? (Component)Player.localPlayer : game.GetPlayer(m.First)?.NetworkPlayerHandler;
            Curse curse = CurseDatabase.Instance.GetCurseDataEntry(m.Number).curse;
            CurseHandler handler = body != null ? body.GetComponent<CurseHandler>() : null;
            // Others only need to see what changes a body, such as its size.
            if (handler == null || curse == null || !mine && !(curse is Blessing_CharacterStats))
                return;
            handler.ApplyCurse(curse, mine);
            var timed = body.gameObject.AddComponent<TimedCurse>();
            timed._curse = curse;
            timed._title = m.Name;
            if (mine)
                Mine.Add(timed);
            timed._until = Time.time + Mathf.Clamp(m.Seconds, 1f, 120f);
        }

        private void Update()
        {
            if (Time.time < _until)
                return;
            Destroy(this);
            GetComponent<CurseHandler>().RemoveCurse(_curse);
        }

        private void OnDestroy() => Mine.Remove(this);

        /// <summary>What one suffers from, and for how long.</summary>
        internal static void Draw()
        {
            if (Mine.Count > 0 && Event.current.type == EventType.Repaint)
                Pen.Text(string.Join(", ", Mine.Select(c => c._title + ": " + Mathf.CeilToInt(Mathf.Max(0f, c._until - Time.time)) + " с").ToArray()), 0.88f, 24, new Color(0.85f, 0.6f, 1f));
        }
    }

    /// <summary>The dynamite. Every player's game sees to its own player, as with the falling cars.</summary>
    internal static class Blast
    {
        private const float Radius = 7f;

        internal static void Go(Vector3 at)
        {
            if (Item.Headless)
                return;
            Flash.Show(at, Radius, new Color(1f, 0.55f, 0.15f, 0.55f));
            Noises.Boom(at);
            Player player = Player.localPlayer;
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (player == null || player.m_hip == null || game == null || game.LocalPlayer == null || player.m_playerDeath == null || player.m_playerDeath.dead || player.m_playerDeath.isDown)
                return;
            Vector3 away = player.m_hip.transform.position - at;
            float near = 1f - away.magnitude / Radius;
            // Behind a wall is safe.
            if (near <= 0f || Physics.Raycast(at, away, away.magnitude * 0.9f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                return;
            if (player.m_sitting == null || !player.m_sitting.isSeated)
            {
                player.GetComponent<RagdollHandler>()?.Fall(1.5f);
                Vector3 push = (away.normalized + Vector3.up) * Mathf.Lerp(5f, 14f, near);
                foreach (Rigidbody rig in player.GetComponent<RigidbodyHolder>().AllRigs)
                    if (rig != null && !rig.isKinematic)
                        rig.velocity += push;
            }
            player.m_playerDeath.TakeDamage(away.normalized * Mathf.Lerp(25f, 115f, near), player.m_hip.transform.position, dealSelfDamage: true, netOwner: new InternalNetworkOwner(game.LocalPlayer.PlayerIndex));
        }
    }

    /// <summary>A ball of light that swells and is gone.</summary>
    internal sealed class Flash : MonoBehaviour
    {
        private const float Lasts = 0.4f;
        private float _age, _radius;

        internal static void Show(Vector3 at, float radius, Color colour)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                return;
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(ball.GetComponent<Collider>());
            ball.name = "HG_Flash";
            ball.transform.position = at;
            ball.transform.localScale = Vector3.zero;
            ball.GetComponent<MeshRenderer>().material = new Material(shader) { color = colour, renderQueue = 3000 };
            ball.AddComponent<Flash>()._radius = radius;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.localScale = Vector3.one * (2f * _radius * Mathf.Sin(Mathf.Clamp01(_age / Lasts) * Mathf.PI));
            if (_age > Lasts)
                Destroy(gameObject);
        }

        private void OnDestroy() => Destroy(GetComponent<MeshRenderer>().material);
    }
}
