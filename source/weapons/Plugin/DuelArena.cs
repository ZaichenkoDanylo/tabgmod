using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>The duel in a player's game: everyone builds the arena, and the two who fight move themselves.</summary>
    internal sealed class DuelArena : MonoBehaviour
    {
        /// <summary>Half the way between the two at the start, and how far from the centre one can be.</summary>
        private const float Apart = 11f, Wide = 19f;
        private static readonly Dictionary<byte, DuelArena> All = new Dictionary<byte, DuelArena>();
        private static string _news;
        private static float _newsUntil;

        private DuelNote _note;
        private GameObject _wall;
        private float _began, _hold, _held, _gone = float.MaxValue;
        private bool _over, _fights, _back, _started;
        private Vector3 _to;

        /// <summary>Over the sea, three chunks apart, so that the arenas don't hear each other.</summary>
        internal static Vector3 Centre(int place) => new Vector3(64f + (place == 0 ? 0f : place == 1 ? 384f : -384f), 220f, -1600f);

        internal static bool IsNear(Vector3 at)
        {
            for (int i = 0; i < Duels.Places; i++)
                if ((Centre(i) - at).sqrMagnitude < 80f * 80f)
                    return true;
            return false;
        }

        /// <summary>The game's own rules of the island don't hold for someone who is up there or on the way back.</summary>
        internal static bool IsAway(Transform body) =>
            body != null && (IsNear(body.position) || All.Values.Any(a => a._fights && Player.localPlayer != null && body.root == Player.localPlayer.transform.root));

        internal static void Clear()
        {
            foreach (DuelArena arena in All.Values.ToArray())
                if (arena != null)
                    Destroy(arena.gameObject);
            All.Clear();
            _news = null;
        }

        internal static void Hear(DuelNote note)
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game == null || game.LocalPlayer == null)
                return;
            byte me = game.LocalPlayer.PlayerIndex;
            All.TryGetValue(note.Place, out DuelArena arena);
            if (note.Kind == DuelNote.Refused)
                Tell("Дуель не вийшла: ціль у машині, вже б'ється, з твоєї команди або всі арени зайняті");
            else if (note.Kind == DuelNote.Begin)
            {
                if (arena != null)
                    Destroy(arena.gameObject);
                All[note.Place] = Build(note, me);
            }
            else if (arena != null && note.Kind == DuelNote.Over)
                arena.End(note, me);
            else if (arena != null && note.Kind == DuelNote.Return)
                arena.Return(note, me);
        }

        private static DuelArena Build(DuelNote note, byte me)
        {
            var root = new GameObject("DuelArena");
            root.transform.position = Centre(note.Place);
            var arena = root.AddComponent<DuelArena>();
            arena._note = note;
            arena._began = Time.time;
            arena._fights = note.A == me || note.B == me;
            Solid(root.transform, "Floor", Models.ArenaFloor(), "Terrain", true);
            Solid(root.transform, "Cover", Models.ArenaCover(), "Map", true);
            // Nobody climbs, jumps or is blown out.
            Solid(root.transform, "Border", Models.ArenaBorder(), "Map", false);
            arena._wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arena._wall.transform.SetParent(root.transform, false);
            arena._wall.transform.localPosition = Vector3.up * 8f;
            arena._wall.transform.localScale = new Vector3(Wide * 2f, 16f, 0.4f);
            arena._wall.layer = Layer("Map");
            var paint = arena._wall.GetComponent<MeshRenderer>();
            paint.material = Blast.Glow();
            paint.material.color = new Color(0.45f, 0.8f, 1f, 0.35f);
            if (arena._fights)
            {
                Player player = Player.localPlayer;
                // Another plugin may be moving this player at the moment.
                foreach (MonoBehaviour other in player.GetComponents<MonoBehaviour>())
                    if (other != null && other.GetType().FullName == "HungerGames.Tablet.Shove")
                        Destroy(other);
                arena.Go(arena.Corner(note.A == me), 0.6f);
                Sounds.Gong(Centre(note.Place));
            }
            return arena;
        }

        private static int Layer(string name) => Mathf.Max(0, LayerMask.NameToLayer(name));

        private static void Solid(Transform root, string name, Shape shape, string layer, bool seen)
        {
            GameObject part = Look.Build(name, shape, root);
            part.layer = Layer(layer);
            part.AddComponent<MeshCollider>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            part.GetComponent<MeshRenderer>().enabled = seen;
        }

        private Vector3 Corner(bool first) => transform.position + new Vector3(0f, 1.3f, first ? -Apart : Apart);

        private void End(DuelNote note, byte me)
        {
            _over = true;
            if (!_fights)
                return;
            bool alone = note.B == DuelNote.Nobody;
            Tell(alone ? "Пробу арени закінчено" : note.Winner == DuelNote.Nobody ? "Нічия!" : note.Winner == me ? "Перемога! Повертаємось" : "Дуель програно");
            if (note.Winner == me)
                Sounds.Fanfare(transform.position);
        }

        private void Return(DuelNote note, byte me)
        {
            _over = true;
            _gone = Time.time + (_fights ? 8f : 2f);
            if (!_fights)
                return;
            P3 from = note.A == me ? note.FromA : note.FromB;
            _back = true;
            Go(new Vector3(from.X, from.Y + 0.4f, from.Z), 0.3f);
        }

        /// <summary>To a place, and held there until there is ground to stand on.</summary>
        private void Go(Vector3 to, float hold)
        {
            _to = to;
            _hold = hold;
            _held = 0f;
        }

        private void FixedUpdate()
        {
            Player player = Player.localPlayer;
            if (!_fights || player == null || player.m_hip == null || player.m_playerDeath != null && player.m_playerDeath.dead)
                return;
            if (_hold > 0f)
            {
                _held += Time.fixedDeltaTime;
                player.MovePlayer(_to);
                foreach (Rigidbody rig in Extras.Rigs(player))
                    rig.velocity = Vector3.zero;
                bool ground = Physics.Raycast(_to + Vector3.up * 0.3f, Vector3.down, 40f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore);
                if (_held > _hold && ground || _held > 6f)
                {
                    _hold = 0f;
                    if (_back)
                    {
                        Sounds.Arrive(_to);
                        _fights = false;
                        _gone = Time.time + 1f;
                    }
                }
                return;
            }
            // Whoever gets out all the same goes back to the corner.
            Vector3 at = player.m_hip.transform.position - transform.position;
            if (!_back && (at.y < -4f || at.y > 22f || new Vector2(at.x, at.z).magnitude > Wide + 3f))
                Go(Corner(_note.A == PhotonServerHandler.instance.LocalPlayer.PlayerIndex), 0.2f);
        }

        private void Update()
        {
            float age = Time.time - _began;
            if (!_started && age >= Duels.Countdown)
            {
                _started = true;
                Destroy(_wall);
                if (_fights)
                    Sounds.Gong(transform.position);
            }
            // If the server's word is lost, it doesn't stay for ever.
            if (Time.time > _gone || age > Duels.Countdown + Duels.Fight + 20f)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (All.TryGetValue(_note.Place, out DuelArena arena) && arena == this)
                All.Remove(_note.Place);
        }

        // ------------------------------------------------------------------ on the screen

        private static GUIStyle _style;

        private static void Tell(string text)
        {
            _news = text;
            _newsUntil = Time.time + 4f;
        }

        internal static void Draw()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            foreach (DuelArena arena in All.Values)
                if (arena != null && arena._fights && !arena._over)
                    arena.Clock();
            if (Camouflage.IsMineHidden)
                Text("Тебе не видно", 0.8f, 26, new Color(0.75f, 1f, 0.5f));
            if (_news != null && Time.time < _newsUntil)
                Text(_news, 0.26f, 34, Color.white);
        }

        private void Clock()
        {
            float age = Time.time - _began;
            if (age < Duels.Countdown)
            {
                byte me = PhotonServerHandler.instance.LocalPlayer.PlayerIndex, other = _note.A == me ? _note.B : _note.A;
                TABGPlayerClient rival = other == DuelNote.Nobody ? null : PhotonServerHandler.instance.GetPlayer(other);
                Text(other == DuelNote.Nobody ? "Проба арени" : "Дуель: " + (rival != null ? rival.PlayerName : "суперник"), 0.2f, 38, Color.white);
                Text(Mathf.CeilToInt(Duels.Countdown - age).ToString(), 0.3f, 90, new Color(1f, 0.85f, 0.35f));
                return;
            }
            if (age < Duels.Countdown + 1f)
                Text("Бій!", 0.3f, 80, new Color(1f, 0.85f, 0.35f));
            float left = Duels.Countdown + (_note.B == DuelNote.Nobody ? Duels.Trial : Duels.Fight) - age;
            Text("Дуель: " + Mathf.Max(0, Mathf.CeilToInt(left)) + " с", 0.1f, 28, Color.white);
        }

        internal static void Text(string text, float height, int size, Color colour)
        {
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            float scale = Screen.height / 1080f;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * scale));
            var place = new Rect(Screen.width * 0.1f, Screen.height * height, Screen.width * 0.8f, size * scale * 2.6f);
            _style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(place.x + 2f * scale, place.y + 2f * scale, place.width, place.height), text, _style);
            _style.normal.textColor = colour;
            GUI.Label(place, text, _style);
        }
    }

    /// <summary>The ring is around the island, and the arena is outside it.</summary>
    [HarmonyPatch(typeof(StayInRing), "Update")]
    internal static class NoRingInDuels
    {
        private static bool Prefix(Transform ___hip) => !DuelArena.IsAway(___hip);
    }

    /// <summary>The game lifts players it takes for fallen under the island.</summary>
    [HarmonyPatch(typeof(UnderMapFix), "Update")]
    internal static class NoLiftingInDuels
    {
        private static bool Prefix(Transform ___torso) => !DuelArena.IsAway(___torso);
    }
}
