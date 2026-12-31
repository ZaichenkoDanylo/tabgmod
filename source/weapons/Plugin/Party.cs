using System;
using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>In every player's game: what the server said about potatoes, potions, chili and boxes.</summary>
    internal static class Party
    {
        internal static void Clear()
        {
            Follower.RemoveAll();
            Potioned.Names.Clear();
            Fun.Clear();
        }

        internal static Player Find(byte index)
        {
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game == null || game.LocalPlayer == null)
                return null;
            if (game.LocalPlayer.PlayerIndex == index)
                return Player.localPlayer;
            NetworkPlayer other = game.GetPlayer(index)?.NetworkPlayerHandler;
            return other != null ? other.GetComponent<Player>() : null;
        }

        internal static void Hear(TrickNote n)
        {
            Player player = Find(n.Player);
            switch (n.What)
            {
                case TrickNote.Potato:
                    Follower.Put<HotPotato>(n.Player, n.Seconds);
                    break;
                case TrickNote.PotatoGone:
                    Follower.Remove<HotPotato>(n.Player);
                    break;
                case TrickNote.PotatoBoom:
                    Follower.Remove<HotPotato>(n.Player);
                    // The holder's game says where, as for every explosion.
                    if (player != null && player == Player.localPlayer && player.m_hip != null)
                        Burst.At(Extras.HotPotato, player.GetComponent<NetworkOwner>(), player.m_hip.transform.position - Vector3.up * 0.4f);
                    break;
                case TrickNote.Curse:
                case TrickNote.Blessing:
                    if (player != null)
                        Potioned.Drink(player, n);
                    break;
                case TrickNote.Chili:
                    if (player == null || player.m_hip == null)
                        break;
                    Sounds.Gulp(player.m_hip.transform.position);
                    if (player == Player.localPlayer)
                        Breath.Begin(player, n.Seconds);
                    break;
                case TrickNote.Box:
                    Follower.Put<PaperBox>(n.Player, n.Seconds);
                    break;
                case TrickNote.BoxOff:
                    Follower.Remove<PaperBox>(n.Player);
                    break;
                default:
                    Fun.Hear(n, player);
                    break;
            }
        }

        internal static void Wish(byte what, byte player)
        {
            if (PhotonServerConnector.IsNetworkMatch)
                ServerConnector.Instance.SendMessageToServer((EventCode)Catch.EventCode, TrickNote.WriteWish(what, player), true);
        }

        internal static void Draw()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            PhotonServerHandler game = PhotonServerHandler.instance;
            if (game == null || game.LocalPlayer == null)
                return;
            byte me = game.LocalPlayer.PlayerIndex;
            Fun.Draw(me);
            if (Follower.Of<PaperBox>(me) != null)
                PaperBox.Slit();
            if (Follower.Of<HotPotato>(me) is HotPotato potato)
                DuelArena.Text("Гаряча картопля: " + Mathf.CeilToInt(potato.Left) + " с. Влуч у когось!", 0.14f, 32, potato.Left < 10f ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.8f, 0.35f));
            Potioned.Names.RemoveAll(p => Time.time > p.Value);
            if (Potioned.Names.Count > 0)
                DuelArena.Text(string.Join(", ", Potioned.Names.Select(p => p.Key + ": " + Mathf.CeilToInt(p.Value - Time.time) + " с").ToArray()), 0.84f, 26, new Color(0.9f, 0.7f, 1f));
        }
    }

    /// <summary>Something that goes along with a player, whether that player is near enough to be seen just now or not.</summary>
    internal abstract class Follower : MonoBehaviour
    {
        private static readonly Dictionary<KeyValuePair<Type, byte>, Follower> All = new Dictionary<KeyValuePair<Type, byte>, Follower>();
        private byte _index;
        internal byte Index => _index;
        private float _until, _look;
        protected Player Player { get; private set; }
        protected bool Mine => Player != null && Player == Player.localPlayer;
        internal float Left => Mathf.Max(0f, _until - Time.time);

        internal static T Of<T>(byte index) where T : Follower =>
            All.TryGetValue(new KeyValuePair<Type, byte>(typeof(T), index), out Follower one) && one != null ? (T)one : null;

        internal static void Put<T>(byte index, float seconds) where T : Follower
        {
            T one = Of<T>(index);
            if (one == null)
            {
                one = new GameObject(typeof(T).Name).AddComponent<T>();
                one._index = index;
                All[new KeyValuePair<Type, byte>(typeof(T), index)] = one;
                one.Meet();
                one.Begin();
            }
            one._until = Time.time + seconds;
        }

        internal static void Remove<T>(byte index) where T : Follower
        {
            T one = Of<T>(index);
            if (one == null)
                return;
            All.Remove(new KeyValuePair<Type, byte>(typeof(T), index));
            one.End();
            Destroy(one.gameObject);
        }

        internal static void RemoveAll()
        {
            foreach (Follower one in All.Values.ToArray())
                if (one != null)
                    Destroy(one.gameObject);
            All.Clear();
        }

        private void Meet()
        {
            Player found = Party.Find(_index);
            if (found == Player)
                return;
            Leave();
            Player = found;
            if (Player != null)
                Join();
        }

        protected virtual void Begin() { }
        protected virtual void End() { }
        protected virtual void Join() { }
        protected virtual void Leave() { }
        /// <summary>"Here" is false while the player is out of sight.</summary>
        protected abstract void Follow(bool here);

        private void LateUpdate()
        {
            // The server says when it ends; this is only for a message that never came.
            if (Time.time > _until + 5f)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time > _look)
            {
                _look = Time.time + 0.3f;
                Meet();
            }
            Follow(Player != null && Player.m_hip != null && Player.m_torso != null && Player.gameObject.activeInHierarchy);
        }

        private void OnDestroy()
        {
            Leave();
            var key = new KeyValuePair<Type, byte>(GetType(), _index);
            if (All.TryGetValue(key, out Follower one) && ReferenceEquals(one, this))
                All.Remove(key);
        }
    }

    /// <summary>It ticks over somebody's head.</summary>
    internal sealed class HotPotato : Follower
    {
        private Transform _model;
        private Light _light;
        private float _tick;
        private int _ticks;

        protected override void Begin()
        {
            _model = Look.Build("Model", Models.HotPotato(), transform).transform;
            _light = gameObject.AddComponent<Light>();
            _light.color = new Color(1f, 0.5f, 0.15f);
            _light.range = 4f;
        }

        protected override void Join()
        {
            if (Player.m_hip == null)
                return;
            Sounds.Slip(Player.m_hip.transform.position);
            Flash.Show(Player.m_hip.transform.position, 1.2f, new Color(1f, 0.55f, 0.2f));
        }

        protected override void Follow(bool here)
        {
            // In front of one's own eyes it would only be in the way.
            _model.gameObject.SetActive(here && !Mine);
            _light.enabled = here;
            if (!here)
                return;
            Transform head = Player.m_head != null ? Player.m_head.transform : Player.m_torso.transform;
            transform.position = head.position + Vector3.up * 0.75f;
            float pause = Mathf.Lerp(0.18f, 1f, Left / 30f);
            _tick += Time.deltaTime / pause;
            if (_tick >= 1f)
            {
                _tick = 0f;
                Sounds.Tick(transform.position, _ticks++);
            }
            transform.Rotate(0f, 120f * Time.deltaTime, 0f);
            _model.localScale = Vector3.one * (3.2f + 0.7f * (1f - _tick));
            _light.intensity = 0.6f + 1.6f * (1f - _tick);
        }
    }

    /// <summary>A box over somebody. Others see only the box; whoever is inside looks out through a slit.</summary>
    internal sealed class PaperBox : Follower
    {
        private const float Size = 4.6f, High = 0.28f * Size;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private Transform _model;
        private float _next, _asked;
        private Vector3 _last;
        private float _way;

        protected override void Begin()
        {
            _model = Look.Build("Model", Models.PaperBox(), transform).transform;
            _model.localScale = Vector3.one * Size;
            if (Player != null && Player.m_hip != null)
                Sounds.Paper(Player.m_hip.transform.position);
        }

        protected override void Join()
        {
            if (Player == Player.localPlayer)
                Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Combine(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }

        protected override void Leave()
        {
            foreach (Renderer renderer in _hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            _hidden.Clear();
            if (Player != null)
                Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Remove(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }

        private void Shoots(ProjectileHit[] shots, Gun gun, int burst)
        {
            if (Time.time < _asked)
                return;
            _asked = Time.time + 0.5f;
            Party.Wish(TrickNote.BoxOff, TrickNote.Nobody);
        }

        protected override void Follow(bool here)
        {
            _model.gameObject.SetActive(here && !Mine);
            if (!here || Mine)
                return;
            Vector3 hip = Player.m_hip.transform.position;
            Vector3 floor = Physics.Raycast(hip, Vector3.down, out RaycastHit hit, 1.6f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? hit.point : hip - Vector3.up;
            _way += Vector3.ProjectOnPlane(floor - _last, Vector3.up).magnitude;
            _last = floor;
            // It hobbles along like a box with feet.
            float hop = Mathf.Sin(_way * 5f);
            transform.position = floor + Vector3.up * (High * 0.5f + 0.05f * Mathf.Abs(hop));
            Vector3 ahead = Vector3.ProjectOnPlane(Player.m_torso.transform.forward, Vector3.up);
            if (ahead.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, hop * 4f), Time.deltaTime * 12f);
            if (Time.time < _next)
                return;
            // Again and again: a weapon taken in hand meanwhile must vanish too.
            _next = Time.time + 0.2f;
            foreach (Renderer renderer in Player.GetComponentsInChildren<Renderer>())
                if (!renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = true;
                    _hidden.Add(renderer);
                }
        }

        protected override void End()
        {
            if (Player == null || Player.m_hip == null)
                return;
            Vector3 at = Player.m_hip.transform.position;
            Sounds.Paper(at);
            var thrown = new GameObject("Box");
            thrown.transform.position = at;
            thrown.AddComponent<FlyingBox>();
        }

        internal static void Slit()
        {
            float w = Screen.width, h = Screen.height;
            var paper = new Color(0.42f, 0.29f, 0.17f);
            var edge = new Color(0.22f, 0.14f, 0.08f);
            Fill(new Rect(0f, 0f, w, h * 0.13f), paper);
            Fill(new Rect(0f, h * 0.13f, w, h * 0.012f), edge);
            Fill(new Rect(0f, h * 0.87f, w, h * 0.13f), paper);
            Fill(new Rect(0f, h * 0.858f, w, h * 0.012f), edge);
        }

        private static void Fill(Rect place, Color colour) => GUI.DrawTexture(place, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, colour, 0f, 0f);

        /// <summary>It flies off and is gone.</summary>
        private sealed class FlyingBox : MonoBehaviour
        {
            private float _age;

            private void Start() => Look.Build("Model", Models.PaperBox(), transform).transform.localScale = Vector3.one * Size;

            private void Update()
            {
                _age += Time.deltaTime;
                transform.position += Vector3.up * ((7f - 9f * _age) * Time.deltaTime);
                transform.Rotate(260f * Time.deltaTime, 90f * Time.deltaTime, 0f);
                transform.localScale = Vector3.one * Mathf.Clamp01((1.3f - _age) * 3f);
                if (_age > 1.3f)
                    Destroy(gameObject);
            }
        }
    }

    /// <summary>A curse or a blessing of the game's own that ends by itself. It isn't in the player's lists, so the altar and the blessings in the bag know nothing of it.</summary>
    internal sealed class Potioned : MonoBehaviour
    {
        /// <summary>For the screen: what I have drunk, and until when.</summary>
        internal static readonly List<KeyValuePair<string, float>> Names = new List<KeyValuePair<string, float>>();
        private Curse _curse;
        private float _until;
        private bool _bad;

        internal static void Drink(Player player, TrickNote n)
        {
            bool bad = n.What == TrickNote.Curse;
            CurseDatabase all = CurseDatabase.Instance;
            Curse from = all == null ? null : (bad ? all.GetCurseDataEntry(n.Which) : all.GetBlessingDataEntry(n.Which)).curse;
            var handler = player.GetComponentInChildren<CurseHandler>();
            if (!Lottery.Takes(from, bad) || handler == null)
                return;
            GameObject made = Instantiate(from.gameObject, handler.transform);
            made.AddComponent<PublicInt>().publicInt = 0;
            var potion = made.AddComponent<Potioned>();
            potion._until = Time.time + n.Seconds;
            potion._bad = bad;
            Curse curse = made.GetComponent<Curse>();
            curse.CurseInit();
            // Only what has begun has to be taken back.
            potion._curse = curse;
            if (player.m_hip != null)
            {
                Vector3 at = player.m_hip.transform.position;
                Sounds.Gulp(at);
                if (bad)
                    Sounds.Quack(at);
                else
                    Sounds.Fanfare(at);
                Flash.Show(at, 1.3f, bad ? new Color(0.6f, 0.3f, 0.8f) : new Color(1f, 0.9f, 0.4f));
            }
            if (player != Player.localPlayer)
                return;
            Names.Add(new KeyValuePair<string, float>(from.curseName, potion._until));
            player.GetComponentInChildren<CurseVisual>()?.PlayCurse(curse, bad);
        }

        /// <summary>The holy cupcake helps against a bad potion too.</summary>
        internal static bool Cure(Player player)
        {
            bool any = false;
            foreach (Potioned potion in player.GetComponentsInChildren<Potioned>())
                if (potion._bad && potion._curse != null && Time.time < potion._until)
                {
                    float until = potion._until;
                    Names.RemoveAll(n => player == Player.localPlayer && n.Value == until);
                    potion._until = 0f;
                    any = true;
                }
            return any;
        }

        private void Update()
        {
            if (Time.time < _until || _curse == null)
                return;
            Curse curse = _curse;
            _curse = null;
            Destroy(gameObject);
            curse.ReleaseCurse();
        }
    }

    /// <summary>The chili, in the game of the one who has eaten it: twice a second a small blast in front of the mouth.</summary>
    internal sealed class Breath : MonoBehaviour
    {
        internal const float Lasts = 8f;
        private const float Pause = 0.5f, Reach = 2.7f;
        private Player _player;
        private float _until, _next;

        internal static void Begin(Player player, float seconds)
        {
            Breath breath = player.GetComponent<Breath>() ?? player.gameObject.AddComponent<Breath>();
            breath._player = player;
            breath._until = Time.time + seconds;
        }

        private void Update()
        {
            if (Time.time > _until || _player == null || _player.m_playerDeath != null && _player.m_playerDeath.dead)
            {
                Destroy(this);
                return;
            }
            if (Time.time < _next || !Extras.IsFree(_player) || _player.m_head == null)
                return;
            _next = Time.time + Pause;
            Vector3 mouth = _player.m_head.transform.position;
            Vector3 look = _player.m_playerCamera != null ? _player.m_playerCamera.transform.forward : _player.m_torso.transform.forward;
            float reach = Physics.Raycast(mouth, look, out RaycastHit wall, Reach, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? Mathf.Max(0.3f, wall.distance - 0.3f) : Reach;
            Burst.At(Extras.Chili, _player.GetComponent<NetworkOwner>(), mouth + look * reach);
        }
    }

    /// <summary>Puffs of fire from a mouth to where the blast is, in everybody's game.</summary>
    internal sealed class Flame : MonoBehaviour
    {
        private const int Puffs = 5;
        private Player _player;
        private Vector3 _way;
        private float _age;
        private int _done;

        internal static void Show(Player player, Vector3 to)
        {
            if (Arsenal.Headless || player == null || player.m_head == null)
                return;
            var flame = new GameObject("Flame").AddComponent<Flame>();
            flame._player = player;
            flame._way = to - player.m_head.transform.position;
            Sounds.Hiss(player.m_head.transform.position);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            while (_done < Puffs && _age > _done * 0.07f)
            {
                _done++;
                if (_player == null || _player.m_head == null)
                    break;
                float t = (_done + 0.5f) / (Puffs + 0.5f);
                Flash.Show(_player.m_head.transform.position + _way * t + UnityEngine.Random.insideUnitSphere * (0.2f * t), 0.2f + 0.5f * t, Color.Lerp(new Color(1f, 0.85f, 0.25f), new Color(1f, 0.3f, 0.1f), t));
            }
            if (_done >= Puffs)
                Destroy(gameObject);
        }
    }

    /// <summary>The potato in flight: whoever it touches, or stands next to where it lands, has it.</summary>
    internal sealed class PotatoLob : TargetLob
    {
        protected override void Show(Vector3 at)
        {
            Flash.Show(at, 1f, new Color(1f, 0.55f, 0.2f));
            Sounds.Stick(at);
        }

        protected override void Reached(byte player) => Party.Wish(TrickNote.Potato, player);
    }
}
