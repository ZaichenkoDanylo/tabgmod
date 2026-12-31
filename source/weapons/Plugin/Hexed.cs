using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Landfall.Network;
using TABG;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>In every player's game: what the server said about our own curses, the drinks and the blessings of version 1.10.</summary>
    internal static class Fun
    {
        private static string _said;
        private static Color _colour;
        private static float _until;
        private static readonly Color Bad = new Color(0.85f, 0.6f, 1f), Good = new Color(1f, 0.9f, 0.45f);

        internal static void Clear() => _said = null;

        private static void Say(string text, Color colour, float seconds = 4f)
        {
            _said = text;
            _colour = colour;
            _until = Time.time + seconds;
        }

        internal static void Hear(TrickNote n, Player player)
        {
            bool mine = player != null && player == Player.localPlayer, here = player != null && player.m_hip != null;
            Vector3 at = here ? player.m_hip.transform.position : Vector3.zero;
            switch (n.What)
            {
                case TrickNote.Hex:
                    Curse(n.Player, n.Which, n.Seconds);
                    if (here)
                    {
                        Sounds.Quack(at);
                        Flash.Show(at, 1.4f, new Color(0.55f, 0.2f, 0.8f));
                    }
                    if (mine)
                        Say("Прокляття: " + Hexes.Name(n.Which) + "\n" + About(n.Which), Bad, 5f);
                    break;
                case TrickNote.HexOff:
                    Lift(n.Player, n.Which);
                    break;
                case TrickNote.Energy:
                    Follower.Put<EnergyRush>(n.Player, n.Seconds);
                    break;
                case TrickNote.EnergyOff:
                    Follower.Remove<EnergyRush>(n.Player);
                    break;
                case TrickNote.Balloon:
                    Follower.Put<HeliumBalloon>(n.Player, n.Seconds);
                    break;
                case TrickNote.BalloonOff:
                    HeliumBalloon balloon = Follower.Of<HeliumBalloon>(n.Player);
                    if (balloon != null)
                        balloon.Popped = n.Which == 1;
                    Follower.Remove<HeliumBalloon>(n.Player);
                    break;
                case TrickNote.Shoes:
                    Follower.Put<SuperShoes>(n.Player, n.Seconds);
                    break;
                case TrickNote.ShoesOff:
                    Follower.Remove<SuperShoes>(n.Player);
                    break;
                case TrickNote.Shell:
                    Follower.Put<TurtleShell>(n.Player, n.Seconds);
                    break;
                case TrickNote.ShellOff:
                    Follower.Remove<TurtleShell>(n.Player);
                    break;
                case TrickNote.Sneeze:
                    if (here)
                        Sneeze.Begin(player);
                    break;
                case TrickNote.Gift:
                    if (here)
                        GiftCat.Send(n.Player, player, (byte)n.Which);
                    break;
                case TrickNote.Pigeon:
                    if (mine)
                        PigeonAbove.Report((byte)n.Which);
                    break;
                case TrickNote.Star:
                    if (here)
                        Confetti.Show(at);
                    if (Party.Find((byte)n.Which) == Player.localPlayer && Player.localPlayer != null)
                        Say("Зоряний час! Забирай приз", Good);
                    break;
                case TrickNote.Dance:
                    if (here)
                        new GameObject("Dance").AddComponent<Dance>().Leader = player;
                    break;
                case TrickNote.Holy:
                    bool helped = here && Potioned.Cure(player) || n.Which == 1;
                    if (here)
                    {
                        Sounds.Chime(at);
                        Flash.Show(at, 1.4f, new Color(1f, 0.95f, 0.6f));
                    }
                    if (mine)
                        Say(helped ? "Прокляття знято" : "Знімати нічого. Зате смачно", Good, 3f);
                    break;
            }
        }

        private static string About(int which)
        {
            switch (which)
            {
                case Hexes.Cat: return "Він з'явиться, коли захоче";
                case Hexes.Goose: return "Вона ходитиме за тобою й кричатиме";
                case Hexes.Upside: return "Час від часу все перевертається";
                case Hexes.Leak: return "Набої сиплються на бігу";
                case Hexes.Allergy: return "Від пострілів хочеться чхати";
                case Hexes.Ice: return "Підлога стала слизькою";
                case Hexes.Clown: return "Тебе чути здалеку";
                default: return "";
            }
        }

        private static void Curse(byte player, int which, float seconds)
        {
            switch (which)
            {
                case Hexes.Cat: Follower.Put<CatOnScreen>(player, seconds); break;
                case Hexes.Goose: Follower.Put<Goose>(player, seconds); break;
                case Hexes.Upside: Follower.Put<UpsideDown>(player, seconds); break;
                case Hexes.Leak: Follower.Put<LeakyPocket>(player, seconds); break;
                case Hexes.Allergy: Follower.Put<PowderAllergy>(player, seconds); break;
                case Hexes.Ice: Follower.Put<IceSkates>(player, seconds); break;
                case Hexes.Clown: Follower.Put<ClownShoes>(player, seconds); break;
            }
        }

        private static void Lift(byte player, int which)
        {
            switch (which)
            {
                case Hexes.Cat: Follower.Remove<CatOnScreen>(player); break;
                case Hexes.Goose: Follower.Remove<Goose>(player); break;
                case Hexes.Upside: Follower.Remove<UpsideDown>(player); break;
                case Hexes.Leak: Follower.Remove<LeakyPocket>(player); break;
                case Hexes.Allergy: Follower.Remove<PowderAllergy>(player); break;
                case Hexes.Ice: Follower.Remove<IceSkates>(player); break;
                case Hexes.Clown: Follower.Remove<ClownShoes>(player); break;
            }
        }

        private static IEnumerable<string> Lines(byte me)
        {
            var bad = new Follower[]
            {
                null, Follower.Of<CatOnScreen>(me), Follower.Of<Goose>(me), Follower.Of<UpsideDown>(me), Follower.Of<LeakyPocket>(me), Follower.Of<PowderAllergy>(me), Follower.Of<IceSkates>(me), Follower.Of<ClownShoes>(me)
            };
            for (int i = 1; i < bad.Length; i++)
                if (bad[i] != null)
                    yield return Hexes.Name(i) + ": " + Mathf.CeilToInt(bad[i].Left) + " с";
        }

        internal static void Draw(byte me)
        {
            Follower.Of<CatOnScreen>(me)?.Draw();
            PigeonAbove.Draw();
            string[] bad = Lines(me).ToArray();
            if (bad.Length > 0)
                DuelArena.Text(string.Join(", ", bad), 0.80f, 24, Bad);
            if (Follower.Of<TurtleShell>(me) != null)
                DuelArena.Text("У панцирі", 0.76f, 26, new Color(0.6f, 1f, 0.5f));
            else if (Follower.Of<SuperShoes>(me) is SuperShoes shoes)
                DuelArena.Text("Супервзуття: " + Mathf.CeilToInt(shoes.Left) + " с. Штовхай усіх!", 0.76f, 28, Good);
            else if (Follower.Of<HeliumBalloon>(me) is HeliumBalloon balloon)
                DuelArena.Text("Кулька: " + Mathf.CeilToInt(balloon.Left) + " с", 0.76f, 26, new Color(1f, 0.6f, 0.55f));
            else if (Follower.Of<EnergyRush>(me) is EnergyRush rush)
                DuelArena.Text(rush.IsFast ? "Енергія: " + Mathf.CeilToInt(rush.Left - EnergyRush.Slow) + " с" : "Сили скінчилися", 0.76f, 26, rush.IsFast ? new Color(0.75f, 1f, 0.35f) : new Color(0.7f, 0.7f, 0.75f));
            if (_said != null && Time.time < _until)
                DuelArena.Text(_said, 0.22f, 34, _colour);
        }
    }

    internal sealed class DollLob : TargetLob
    {
        protected override void Show(Vector3 at)
        {
            Flash.Show(at, 1.2f, new Color(0.55f, 0.2f, 0.8f));
            Sounds.Slip(at);
        }

        protected override void Reached(byte player) => Party.Wish(TrickNote.Hex, player);
    }

    /// <summary>
    /// The pictures for the curse with the cat: every .gif, .png and .jpg in the folder HungerGames.Cats next to this plugin.
    /// Only one is unpacked at a time, and aside, so that the game doesn't stumble and give the cat away.
    /// </summary>
    internal static class CatPictures
    {
        internal sealed class Loaded
        {
            internal Gif Moving;
            internal byte[] Still;
        }

        private const int MostBytes = 40 * 1024 * 1024;
        private static readonly List<string> Left = new List<string>();
        private static string _last;

        /// <returns>Each comes once before any comes again. Null if there are none.</returns>
        private static string Next()
        {
            if (Left.Count == 0)
            {
                string folder = Path.Combine(Path.GetDirectoryName(typeof(CatPictures).Assembly.Location), "HungerGames.Cats");
                if (Directory.Exists(folder))
                    Left.AddRange(Directory.GetFiles(folder).Where(f => new[] { ".gif", ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(f).ToLowerInvariant())));
                if (Left.Count > 1)
                    Left.Remove(_last);
            }
            if (Left.Count == 0)
                return null;
            _last = Left[UnityEngine.Random.Range(0, Left.Count)];
            Left.Remove(_last);
            return _last;
        }

        internal static Task<Loaded> Load()
        {
            string file = null;
            try
            {
                file = Next();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("The pictures of cats: " + e.Message);
            }
            return Task.Run(() =>
            {
                if (file == null || new FileInfo(file).Length > MostBytes)
                    return null;
                byte[] data = File.ReadAllBytes(file);
                Gif gif = Gif.Read(data);
                return gif != null ? new Loaded { Moving = gif } : new Loaded { Still = data };
            });
        }
    }

    /// <summary>A cat fills the screen now and then, and fades away.</summary>
    internal sealed class CatOnScreen : Follower
    {
        private const int Size = 512;
        private const float Soonest = 10f, Latest = 60f, Stays = 1.1f, Fades = 1.9f, Longest = 6.5f, High = 0.86f, Wide = 0.94f;
        private Task<CatPictures.Loaded> _loading;
        private Task<byte[]> _drawing;
        private Texture2D _picture;
        private Gif _gif;
        private int _frame;
        private float _next, _shown = -100f, _lasts, _tilt;

        protected override void Begin()
        {
            _next = Time.time + UnityEngine.Random.Range(Soonest, Latest);
            if (Mine && !Arsenal.Headless)
                _loading = CatPictures.Load();
        }

        protected override void Leave()
        {
            if (_picture != null)
                Destroy(_picture);
            _picture = null;
            _gif = null;
        }

        protected override void Follow(bool here)
        {
            if (!Mine || Arsenal.Headless)
                return;
            float age = Time.time - _shown;
            if (_picture != null && age > _lasts)
                Leave();
            if (_picture != null && _gif != null && _gif.FrameAt(age) is int frame && frame != _frame)
                Turn(frame);
            if (Time.time < _next || _picture != null)
                return;
            if (!Prepare())
                return;
            _next = Time.time + UnityEngine.Random.Range(Soonest, Latest) + _lasts;
            _shown = Time.time;
            _tilt = UnityEngine.Random.Range(-6f, 6f);
            _loading = CatPictures.Load();
            if (here)
                Sounds.Meow(Player.m_torso.transform.position + Player.m_torso.transform.forward);
        }

        /// <returns>False while it isn't unpacked yet.</returns>
        private bool Prepare()
        {
            if (_drawing == null)
            {
                if (_loading != null && !_loading.IsCompleted)
                    return false;
                CatPictures.Loaded loaded = _loading != null && _loading.Status == TaskStatus.RanToCompletion ? _loading.Result : null;
                if (loaded != null && loaded.Moving != null)
                {
                    _gif = loaded.Moving;
                    _picture = Empty(_gif.Width, _gif.Height);
                    Turn(0);
                    // It is seen to its end: that is where the joke is.
                    _lasts = _gif.Frames.Count == 1 ? Stays + Fades : Mathf.Clamp(_gif.Seconds, 2.5f, Longest);
                    return true;
                }
                if (loaded != null)
                {
                    _picture = Empty(2, 2);
                    _lasts = Stays + Fades;
                    if (ImageConversion.LoadImage(_picture, loaded.Still, true))
                        return true;
                    Leave();
                }
                // No folder, or a broken file: our own cat.
                _drawing = Task.Run(() => Icon.Draw(new[] { Models.CatFace() }, new[] { new P3() }, Size, Size));
            }
            if (!_drawing.IsCompleted)
                return false;
            byte[] drawn = _drawing.Status == TaskStatus.RanToCompletion ? _drawing.Result : new byte[Size * Size * 4];
            _drawing = null;
            _picture = Empty(Size, Size);
            _picture.LoadRawTextureData(drawn);
            _picture.Apply(false, true);
            _lasts = Stays + Fades;
            return true;
        }

        private static Texture2D Empty(int width, int height) => new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HungerGames.Weapons" };

        private void Turn(int frame)
        {
            _frame = frame;
            _picture.LoadRawTextureData(_gif.Frames[frame]);
            _picture.Apply(false, false);
        }

        internal void Draw()
        {
            float age = Time.time - _shown;
            if (_picture == null || age > _lasts)
                return;
            float scale = Mathf.Min(Screen.height * High / _picture.height, Screen.width * Wide / _picture.width) * (1f + 0.12f * Mathf.Exp(-age * 9f));
            float width = _picture.width * scale, height = _picture.height * scale;
            var middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Matrix4x4 before = GUI.matrix;
            Color colour = GUI.color;
            GUIUtility.RotateAroundPivot(_tilt, middle);
            GUI.color = new Color(1f, 1f, 1f, Opacity(age));
            GUI.DrawTexture(new Rect(middle.x - width * 0.5f, middle.y - height * 0.5f, width, height), _picture, ScaleMode.StretchToFill, true);
            GUI.color = colour;
            GUI.matrix = before;
        }

        private float Opacity(float age)
        {
            float fades = Mathf.Min(Fades, _lasts * 0.4f), t = Mathf.Clamp01((age - _lasts + fades) / fades);
            return 1f - t * t * (3f - 2f * t);
        }
    }

    /// <summary>It walks behind its player and tells everyone about it.</summary>
    internal sealed class Goose : Follower
    {
        private const float Behind = 1.7f;
        private Transform _model;
        private Vector3 _at;
        private float _honk, _way, _fall;
        private bool _there;

        protected override void Begin()
        {
            _model = Look.Build("Model", Models.Goose(), transform).transform;
            _honk = Time.time + 1f;
        }

        protected override void Follow(bool here)
        {
            _model.gameObject.SetActive(here);
            if (!here)
            {
                _there = false;
                return;
            }
            Vector3 hip = Player.m_hip.transform.position;
            Vector3 ahead = Vector3.ProjectOnPlane(Player.m_torso.transform.forward, Vector3.up);
            if (!_there || (hip - _at).sqrMagnitude > 30f * 30f)
            {
                _at = hip - ahead.normalized * Behind;
                _there = true;
            }
            Vector3 way = Vector3.ProjectOnPlane(hip - _at, Vector3.up);
            float far = way.magnitude, step = 0f;
            if (far > Behind)
                step = Mathf.Min(far - Behind, Mathf.Clamp((far - Behind) * 4f, 1.5f, 30f) * Time.deltaTime);
            if (far > 0.05f)
                _at += way / far * step;
            Vector3 from = new Vector3(_at.x, Mathf.Max(_at.y, hip.y) + 0.6f, _at.z);
            float ground = Physics.Raycast(from, Vector3.down, out RaycastHit hit, 60f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? hit.point.y : hip.y - 1f;
            // It flutters down rather than drop.
            _at.y = _at.y > ground ? Mathf.Max(ground, _at.y - 7f * Time.deltaTime) : ground;
            _way += step;
            float waddle = Mathf.Sin(_way * 9f);
            transform.position = _at + Vector3.up * (0.05f * Mathf.Abs(waddle));
            if (way.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way) * Quaternion.Euler(-14f * Mathf.Clamp01(_fall), 0f, waddle * 9f), Time.deltaTime * 10f);
            _fall = Mathf.Max(0f, _fall - Time.deltaTime * 3f);
            if (Time.time < _honk)
                return;
            _honk = Time.time + UnityEngine.Random.Range(3f, 6f);
            _fall = 1f;
            Sounds.Honk(_at + Vector3.up * 0.7f);
        }

        protected override void End()
        {
            if (!_there)
                return;
            Sounds.Honk(_at);
            Flash.Show(_at + Vector3.up * 0.4f, 0.9f, Color.white);
        }
    }

    /// <summary>Every now and then the picture turns over. Only the picture: one still shoots where the middle of the screen is.</summary>
    internal sealed class UpsideDown : Follower
    {
        private const float Pause = 16f, Lasts = 4f, Turning = 0.5f;
        private float _began;
        private bool _on;
        private static float _angle;

        protected override void Begin() => _began = Time.time - Pause + 2f;

        protected override void Join()
        {
            if (!Mine || _on || Arsenal.Headless)
                return;
            _on = true;
            Camera.onPreCull += Turn;
            Camera.onPostRender += TurnBack;
        }

        protected override void Leave()
        {
            if (!_on)
                return;
            _on = false;
            _angle = 0f;
            Camera.onPreCull -= Turn;
            Camera.onPostRender -= TurnBack;
        }

        protected override void Follow(bool here)
        {
            if (!Mine)
                return;
            float t = Mathf.Repeat(Time.time - _began, Pause + Lasts) - Pause;
            float part = t < 0f || !here ? 0f : Mathf.Clamp01(Mathf.Min(t, Lasts - t) / Turning);
            if (_angle == 0f && part > 0f)
                Sounds.Whirr(Player.m_torso.transform.position);
            _angle = 180f * part * part * (3f - 2f * part);
        }

        /// <summary>What goes to the screen; mirrors, scopes and pictures of things stay as they are.</summary>
        private static bool IsScreen(Camera camera) => camera != null && camera.cameraType == CameraType.Game && !camera.orthographic
            && (camera.targetTexture == null || Player.localPlayer != null && Player.localPlayer.m_playerCamera != null && camera.gameObject == Player.localPlayer.m_playerCamera.gameObject);

        private static void Turn(Camera camera)
        {
            if (_angle <= 0f || !IsScreen(camera))
                return;
            camera.ResetWorldToCameraMatrix();
            camera.worldToCameraMatrix = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, _angle)) * camera.worldToCameraMatrix;
        }

        private static void TurnBack(Camera camera)
        {
            if (_angle > 0f && IsScreen(camera))
                camera.ResetWorldToCameraMatrix();
        }
    }

    /// <summary>Some ammunition falls out on the run, and anyone may pick it up.</summary>
    internal sealed class LeakyPocket : Follower
    {
        private float _next;

        protected override void Follow(bool here)
        {
            if (!here || !Mine || Time.time < _next || !Extras.IsFree(Player) || !(Player.m_hip.GetComponent<Rigidbody>() is Rigidbody hip))
                return;
            if (new Vector3(hip.velocity.x, 0f, hip.velocity.z).magnitude < 2f)
                return;
            _next = Time.time + UnityEngine.Random.Range(2.5f, 4f);
            Inventory.ItemSlot[] full = Player.m_inventory.ItemSlots.Where(s => s != null && s.itemPrefab != null && s.quantity > 0 && s.itemPrefab.weaponType == Pickup.WeaponType.Ammo
                && s.itemPrefab.m_itemIndex != PhotonServerHandler.SOUL_ITEM_INDEX).ToArray();
            if (full.Length == 0)
                return;
            Inventory.ItemSlot slot = full[UnityEngine.Random.Range(0, full.Length)];
            // Never the last rocket, but a handful of cartridges.
            int count = Mathf.Min(UnityEngine.Random.Range(3, 7), slot.quantity / 3);
            if (count <= 0)
                return;
            Player.m_interactionHandler.Drop(slot.itemPrefab.m_itemIndex, count);
            InventoryUI.Redraw();
            Sounds.Clank(hip.position - Vector3.up * 0.8f);
        }
    }

    /// <summary>Now and then one's own shot makes one sneeze.</summary>
    internal sealed class PowderAllergy : Follower
    {
        private float _rest, _soon;

        protected override void Join()
        {
            if (Mine)
                Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Combine(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }

        protected override void Leave()
        {
            if (Player != null)
                Player.ShootProjectilesAction = (Action<ProjectileHit[], Gun, int>)Delegate.Remove(Player.ShootProjectilesAction, new Action<ProjectileHit[], Gun, int>(Shoots));
        }

        private void Shoots(ProjectileHit[] shots, Gun gun, int burst)
        {
            if (Time.time < _rest || _soon > 0f || UnityEngine.Random.value > 0.35f)
                return;
            _soon = Time.time + 0.25f;
            _rest = Time.time + 5f;
        }

        protected override void Follow(bool here)
        {
            if (_soon <= 0f || Time.time < _soon)
                return;
            _soon = 0f;
            Party.Wish(TrickNote.Sneeze, TrickNote.Nobody);
        }
    }

    /// <summary>"A-a-a", and at "choo" the head goes back and the weapon up.</summary>
    internal sealed class Sneeze : MonoBehaviour
    {
        private const float Breath = 0.5f;
        private Player _player;
        private float _age;

        internal static void Begin(Player player)
        {
            if (Arsenal.Headless || player.m_head == null)
                return;
            Sounds.Sneeze(player.m_head.transform.position);
            new GameObject("Sneeze").AddComponent<Sneeze>()._player = player;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age < Breath)
                return;
            Destroy(gameObject);
            if (_player == null || _player.m_head == null)
                return;
            bool mine = _player == Player.localPlayer;
            Vector3 look = mine && _player.m_playerCamera != null ? _player.m_playerCamera.transform.forward : _player.m_torso.transform.forward;
            Vector3 mouth = _player.m_head.transform.position;
            for (int i = 1; i <= 3; i++)
                Flash.Show(mouth + look * (0.45f * i), 0.12f + 0.12f * i, new Color(0.8f, 1f, 0.7f));
            if (!mine || !Extras.IsFree(_player))
                return;
            _player.cantAttackFor = Mathf.Max(_player.cantAttackFor, 0.6f);
            foreach (MouseYLook aim in _player.GetComponentsInChildren<MouseYLook>())
                aim.rotation -= UnityEngine.Random.Range(16f, 26f);
            _player.GetComponentInChildren<WobbleShake>()?.AddShake(new Vector3(-7f, UnityEngine.Random.Range(-3f, 3f), 0f), 0.85f, Vector3.zero);
            foreach (Rigidbody rig in Extras.Rigs(_player))
                rig.velocity -= Vector3.ProjectOnPlane(look, Vector3.up).normalized * 2.5f;
        }
    }

    /// <summary>What moves goes on moving.</summary>
    internal sealed class IceSkates : Follower
    {
        // How much of what the legs want happens in each step of the physics.
        private const float Grip = 0.09f, Fastest = 13f;
        private StandingDataHandler _ground;
        private Vector3 _slide;
        private float _mist;

        protected override void Join() => _ground = Player.GetComponent<StandingDataHandler>();

        private void FixedUpdate()
        {
            if (!Mine || _ground == null || !(Player.m_hip != null && Player.m_hip.GetComponent<Rigidbody>() is Rigidbody hip))
                return;
            Vector3 now = Vector3.ProjectOnPlane(hip.velocity, Vector3.up);
            if (!_ground.isGrounded || !Extras.IsFree(Player) || Player.skyDiving != null && Player.skyDiving.enabled)
            {
                _slide = now;
                return;
            }
            _slide = Vector3.ClampMagnitude(Vector3.Lerp(_slide, now, Grip), Fastest);
            Vector3 change = _slide - now;
            foreach (Rigidbody rig in Extras.Rigs(Player))
                rig.velocity += change;
        }

        protected override void Follow(bool here)
        {
            if (!here || Time.time < _mist || _ground == null || !_ground.isGrounded || !(Player.m_hip.GetComponent<Rigidbody>() is Rigidbody hip) || hip.velocity.magnitude < 2f)
                return;
            _mist = Time.time + 0.35f;
            Flash.Show(hip.position - Vector3.up * 0.85f, 0.35f, new Color(0.75f, 0.95f, 1f));
        }
    }

    /// <summary>Big shoes that squeak at every step.</summary>
    internal sealed class ClownShoes : Follower
    {
        private const float Step = 1.3f;
        private Transform _left, _right;
        private Vector3 _last;
        private float _way;
        private bool _isLeft;

        protected override void Begin()
        {
            _left = Look.Build("Left", Models.ClownShoe(), transform).transform;
            _right = Look.Build("Right", Models.ClownShoe(), transform).transform;
            _left.localScale = _right.localScale = Vector3.one * 1.7f;
        }

        protected override void Follow(bool here)
        {
            here = here && Player.footLeft != null && Player.footRight != null;
            _left.gameObject.SetActive(here);
            _right.gameObject.SetActive(here);
            if (!here)
                return;
            Vector3 ahead = Vector3.ProjectOnPlane(Player.m_torso.transform.forward, Vector3.up);
            Quaternion turn = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead) : _left.rotation;
            _left.SetPositionAndRotation(Player.footLeft.transform.position, turn * Quaternion.Euler(0f, -14f, 0f));
            _right.SetPositionAndRotation(Player.footRight.transform.position, turn * Quaternion.Euler(0f, 14f, 0f));
            Vector3 hip = Player.m_hip.transform.position;
            float moved = Vector3.ProjectOnPlane(hip - _last, Vector3.up).magnitude;
            _last = hip;
            // Whoever is moved to another place didn't walk there.
            if (moved > 3f || !Extras.IsFree(Player))
                return;
            _way += moved;
            if (_way < Step)
                return;
            _way = 0f;
            _isLeft = !_isLeft;
            Sounds.Squeak((_isLeft ? _left : _right).position, _isLeft);
        }
    }
}
