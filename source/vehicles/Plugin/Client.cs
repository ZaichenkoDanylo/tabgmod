using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using TABGInput;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>A player's side: shows what the server says, and reports hits.</summary>
    internal static class Client
    {
        internal static readonly bool Headless = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        /// <summary>Which of the game's cars are ours.</summary>
        internal static readonly Dictionary<int, Thing> Known = new Dictionary<int, Thing>();

        private static readonly AccessTools.FieldRef<PhotonServerHandler, List<TABGCarClient>> Cars = AccessTools.FieldRefAccess<PhotonServerHandler, List<TABGCarClient>>("m_Cars");
        private static readonly System.Reflection.MethodInfo Respawn = AccessTools.Method(typeof(PhotonServerHandler), "RespawnVisualCar", new[] { typeof(int), typeof(Vector3), typeof(Quaternion), typeof(float) });

        private static string _news;
        private static float _newsUntil, _lookedAt, _satAt, _nextHits;
        private static Vehicle _looked, _sat;
        private static readonly Dictionary<KeyValuePair<int, Message.Blow>, float> Hits = new Dictionary<KeyValuePair<int, Message.Blow>, float>();

        internal static void Clear()
        {
            if (Known.Count > 0)
                Plugin.Log.LogInfo("The vehicles of the last match are forgotten.");
            Known.Clear();
            Tried.Clear();
            Hits.Clear();
            Vehicle.Clear();
            Falling.Clear();
            Shots.Clear();
            _news = null;
            _looked = _sat = null;
        }

        internal static void Send(Message m, bool sure = true) => ServerConnector.Instance.SendMessageToServer((EventCode)Message.EventCode, m.Write(), sure);

        internal static void Hear(byte[] data)
        {
            Message m = Message.Read(data);
            if (m == null)
            {
                Plugin.Log.LogWarning("A message of " + (data == null ? 0 : data.Length) + " bytes can't be read" + (data != null && data.Length > 0 ? ", kind " + data[0] : "") + ".");
                return;
            }
            PhotonServerHandler game = PhotonServerHandler.instance;
            Thing thing = m.Things.Length > 0 ? m.Things[0] : default(Thing);
            Vector3 at = new Vector3(thing.X, thing.Y, thing.Z);
            Vehicle vehicle = m.Things.Length > 0 ? Vehicle.Of(thing.Car) : null;
            // Every message about a vehicle says which one it is, so that a lost list does no harm.
            if (m.Type >= Message.Kind.Falls && !Known.ContainsKey(thing.Car))
            {
                Plugin.Log.LogWarning("Vehicle " + thing.Car + " " + thing.What + " wasn't on the server's list (" + Known.Count + " are).");
                Known[thing.Car] = thing;
            }
            // Every message from the server also says what is left to fire.
            foreach (Thing t in m.Things)
            {
                if (Known.TryGetValue(t.Car, out Thing known))
                {
                    known.Rockets = t.Rockets;
                    known.Missiles = t.Missiles;
                    Known[t.Car] = known;
                }
                Vehicle.Of(t.Car)?.Load(t.Rockets, t.Missiles);
            }
            switch (m.Type)
            {
                case Message.Kind.AskVersion:
                    Send(new Message { Type = Message.Kind.AnswerVersion, Number = Message.Version });
                    if (m.Number != Message.Version)
                        Tell("Транспорт має іншу версію, ніж на сервері. Онови мод.", 30f);
                    break;
                case Message.Kind.List:
                    foreach (Thing t in m.Things)
                        Known[t.Car] = t;
                    Plugin.Log.LogInfo("The server has " + m.Things.Length + " vehicles: " + string.Join(", ", m.Things.Select(t => t.Car + " " + t.What)) + ".");
                    break;
                case Message.Kind.Falls:
                    Falling.Begin(thing, m.Seconds);
                    Tell(Texts.Falls(thing.What), 6f);
                    break;
                case Message.Kind.Down:
                    Falling.End(thing);
                    break;
                case Message.Kind.Stands:
                    if (game == null || Find(game, thing.Car) == null)
                    {
                        Plugin.Log.LogWarning("This game doesn't know car " + thing.Car + ", so " + thing.What + " can't stand here.");
                        break;
                    }
                    Respawn.Invoke(game, new object[] { thing.Car, at, Quaternion.Euler(0f, thing.Turn, 0f), 100f });
                    Ensure(thing.Car);
                    vehicle = Vehicle.Of(thing.Car);
                    Plugin.Log.LogInfo(thing.What + " " + thing.Car + " stands at " + at + (vehicle == null ? ", but wasn't changed." : "."));
                    if (vehicle != null && !vehicle.Driven)
                        vehicle.Car.Freeze();
                    break;
                case Message.Kind.Hull:
                    if (vehicle != null)
                    {
                        if (thing.Hull < vehicle.Hull)
                            Noises.Clang(vehicle.Middle);
                        vehicle.Hull = thing.Hull;
                    }
                    Remember(thing.Car, thing.Hull);
                    break;
                case Message.Kind.Sinks:
                    if (vehicle != null && !vehicle.Gone && !vehicle.IsMine && !vehicle.Driven)
                        vehicle.Car.NetworkUpdate(at, vehicle.Car.mainRig.rotation, Vector3.zero, CarDrivingState.None);
                    break;
                case Message.Kind.Flies:
                case Message.Kind.Guides:
                case Message.Kind.Bursts:
                    Shots.Hear(m, at, vehicle);
                    break;
                case Message.Kind.Gone:
                    Remember(thing.Car, 0f);
                    Falling.End(thing);
                    if (vehicle != null)
                        vehicle.Vanish();
                    BlowUp(at, thing.What, m.Number, game);
                    break;
            }
        }

        private static TABGCarClient Find(PhotonServerHandler game, int car) => game == null ? null : Cars(game)?.Find(c => c.CarIndex == car);

        private static readonly HashSet<Car> Tried = new HashSet<Car>();
        private static float _nextSweep;

        /// <summary>If the car is one of ours and there is one, it becomes what it should be. More than one place asks for this, because the player's game may make cars in ways that the server's code doesn't show.</summary>
        internal static void Ensure(int number)
        {
            if (!Known.TryGetValue(number, out Thing thing))
                return;
            Car car = Find(PhotonServerHandler.instance, number)?.CarReference;
            if (car == null || Vehicle.Of(car) != null || !Tried.Add(car))
                return;
            try
            {
                Vehicle.Convert(car, thing);
            }
            catch (Exception e)
            {
                // It stays the game's car then, and can still be driven.
                Plugin.Log.LogError(thing.What + " " + number + " could not be made: " + e);
            }
        }

        private static void Sweep()
        {
            if (Time.unscaledTime < _nextSweep)
                return;
            _nextSweep = Time.unscaledTime + 0.25f;
            foreach (int number in Known.Keys.ToList())
                Ensure(number);
        }

        private static void Remember(int car, float hull)
        {
            if (!Known.TryGetValue(car, out Thing thing))
                return;
            thing.Hull = hull;
            Known[car] = thing;
        }

        private static void BlowUp(Vector3 at, What what, byte by, PhotonServerHandler game)
        {
            Flash.Show(at, 6f, new Color(1f, 0.55f, 0.15f, 0.85f));
            Flash.Show(at + Vector3.up, 9f, new Color(0.25f, 0.23f, 0.22f, 0.5f));
            Noises.Boom(at);
            HurtMe(at, Rules.Blast(what, Far(at)), by, false);
        }

        /// <summary>How far this player is from there.</summary>
        internal static float Far(Vector3 at)
        {
            Player me = Player.localPlayer;
            return me == null || me.m_torso == null ? float.MaxValue : Vector3.Distance(me.m_torso.transform.position, at);
        }

        /// <summary>Every game hurts its own player, as with the game's own explosions.</summary>
        internal static void HurtMe(Vector3 at, float cost, byte by, bool wallsHelp)
        {
            Player me = Player.localPlayer;
            if (cost <= 0f || me == null || me.m_playerDeath == null || me.m_playerDeath.dead || me.m_torso == null)
                return;
            Vector3 away = me.m_torso.transform.position - at;
            if (wallsHelp && Physics.Linecast(at, me.m_torso.transform.position, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                return;
            PhotonServerHandler game = PhotonServerHandler.instance;
            Transform root = game?.GetPlayer(by)?.PlayerObject != null ? game.GetPlayer(by).PlayerObject.transform : null;
            Vector3 way = (away + Vector3.up).normalized;
            me.m_playerDeath.TakeDamage(way * cost, me.m_torso.transform.position, false, null, false, true, null, by == byte.MaxValue ? null : new InternalNetworkOwner(by, root));
        }

        // ------------------------------------------------------------------ hits

        /// <summary>Gathered for a moment, so that a shotgun is one message.</summary>
        internal static void Hit(Vehicle vehicle, float amount, Message.Blow how)
        {
            var key = new KeyValuePair<int, Message.Blow>(vehicle.Number, how);
            Hits.TryGetValue(key, out float before);
            Hits[key] = before + amount;
        }

        /// <summary>A bullet or an explosion of the game has met one of our vehicles in this game.</summary>
        internal static void Struck(Vehicle vehicle, float amount, bool explosion, NetworkOwner by)
        {
            if (vehicle.Gone || amount <= 0f || float.IsNaN(amount))
                return;
            Player me = Player.localPlayer;
            bool owned = by != null && by.InternalOwner != null && by.OwnerID() != byte.MaxValue;
            // Every game sees every explosion, but only one may report it.
            if (explosion && !(owned ? by.IsMine() : vehicle.Drives(me)))
                return;
            // Bullets of those inside, on their way out.
            if (!explosion && Vehicle.Of(me) == vehicle)
                return;
            Hit(vehicle, amount, explosion ? Message.Blow.Explosion : Message.Blow.Shot);
        }

        private static void SendHits()
        {
            if (Hits.Count == 0 || Time.unscaledTime < _nextHits)
                return;
            _nextHits = Time.unscaledTime + 0.1f;
            foreach (KeyValuePair<KeyValuePair<int, Message.Blow>, float> hit in Hits)
                Send(new Message { Type = Message.Kind.Hit, How = hit.Key.Value, Seconds = Mathf.Min(hit.Value, 10000f), Things = new[] { new Thing { Car = hit.Key.Key } } });
            Hits.Clear();
        }

        // ------------------------------------------------------------------ every frame

        internal static void Update()
        {
            if (Headless)
                return;
            if (PhotonServerHandler.instance == null)
                // The next match clears what is left of this one.
                return;
            Sweep();
            SendHits();
            Falling.Update();
            Vehicle now = Vehicle.Of(Player.localPlayer);
            if (now != _sat)
            {
                _sat = now;
                _satAt = Time.unscaledTime;
            }
            Chase.Update(_sat);
            Shots.Update(_sat);
        }

        internal static void LooksAt(Vehicle vehicle)
        {
            _looked = vehicle;
            _lookedAt = Time.unscaledTime;
        }

        internal static void Tell(string text, float seconds)
        {
            _news = text;
            _newsUntil = Time.unscaledTime + seconds;
        }

        internal static void Draw()
        {
            if (Headless || Event.current.type != EventType.Repaint)
                return;
            Falling.Draw();
            if (_news != null && Time.unscaledTime < _newsUntil)
                Pen.Text(_news, 0.23f, 30, Color.white);
            if (_looked != null && !_looked.Gone && _sat == null && Time.unscaledTime - _lookedAt < 0.15f)
                Pen.Text(Texts.Enter(_looked.What, _looked.Free, _looked.Seats, PlayerActions.GetCurrentBinds(PlayerActions.Instance.m_Interact)), 0.62f, 24, Color.white);
            if (_sat == null || _sat.Gone)
                return;
            float scale = Screen.height / 1080f, wide = 220f * scale, high = 10f * scale;
            var bar = new Rect((Screen.width - wide) / 2f, Screen.height * 0.86f, wide, high);
            Pen.Box(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), new Color(0f, 0f, 0f, 0.55f));
            Pen.Box(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(_sat.Hull), bar.height), _sat.Hull > 0.35f ? new Color(0.75f, 0.85f, 0.55f) : new Color(1f, 0.35f, 0.2f));
            if (_sat.What == What.Motorcycle && _sat.Drives(Player.localPlayer))
            {
                bar.y += high * 1.7f;
                Pen.Box(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), new Color(0f, 0f, 0f, 0.55f));
                Pen.Box(new Rect(bar.x, bar.y, bar.width * _sat.Fuel, bar.height), new Color(1f, 0.6f, 0.15f));
            }
            if (_sat.What == What.Helicopter && _sat.Drives(Player.localPlayer))
                Weapons(_sat, bar, scale);
            if (_sat.What == What.Rocket)
            {
                if (_sat.Countdown > 0)
                    Pen.Text(Texts.Countdown(_sat.Countdown), 0.40f, 60, Color.white);
            }
            else if (_sat.Drives(Player.localPlayer) && Time.unscaledTime - _satAt < 10f)
                Pen.Text(Texts.Keys(_sat.What), 0.80f, 24, Color.white);
        }

        private static void Weapons(Vehicle sat, Rect bar, float scale)
        {
            bool steers = Shots.Steers(sat);
            if (steers)
            {
                bar.y += bar.height * 1.7f;
                Pen.Box(new Rect(bar.x - 2f, bar.y - 2f, bar.width + 4f, bar.height + 4f), new Color(0f, 0f, 0f, 0.55f));
                Pen.Box(new Rect(bar.x, bar.y, bar.width * Shots.Left(sat), bar.height), new Color(1f, 0.6f, 0.15f));
            }
            Pen.Text(steers ? Texts.Steering : Texts.Loaded(sat.Rockets, sat.Missiles), 0.90f, 22, Color.white);
            if (!steers && sat.Rockets + sat.Missiles <= 0)
                return;
            // A cross where it will go; grey where the tubes can't reach.
            Color colour = steers || Shots.CanAim(sat) ? new Color(1f, 0.85f, 0.4f, 0.9f) : new Color(0.7f, 0.7f, 0.7f, 0.5f);
            float x = Screen.width / 2f, y = Screen.height / 2f, thin = Mathf.Max(2f, 2f * scale), gap = 6f * scale, arm = 12f * scale;
            Pen.Box(new Rect(x - gap - arm, y - thin / 2f, arm, thin), colour);
            Pen.Box(new Rect(x + gap, y - thin / 2f, arm, thin), colour);
            Pen.Box(new Rect(x - thin / 2f, y - gap - arm, thin, arm), colour);
            Pen.Box(new Rect(x - thin / 2f, y + gap, thin, arm), colour);
        }
    }

    /// <summary>Whoever steers sees the vehicle from behind. Only the picture moves: aiming and all else in the game still use the real camera.</summary>
    internal static class Chase
    {
        private static bool _off, _hooked, _moved;
        private static Vehicle _of;
        private static Vector3 _place;
        private static Quaternion _turn;
        private static float _far;

        internal static void Update(Vehicle sat)
        {
            Player me = Player.localPlayer;
            _of = sat != null && !sat.Gone && sat.Drives(me) ? sat : null;
            if (_of == null)
                return;
            if (Input.GetKeyDown(KeyCode.C) && !TABGChat.inChat)
                _off = !_off;
            if (_hooked)
                return;
            _hooked = true;
            Camera.onPreCull += Before;
            Camera.onPostRender += After;
        }

        private static Camera Eye()
        {
            Player me = Player.localPlayer;
            return me != null && me.m_playerCamera != null ? me.m_playerCamera.GetComponent<Camera>() : null;
        }

        /// <summary>Which way this player looks.</summary>
        internal static bool Looks(out Vector3 way)
        {
            Camera eye = Eye();
            way = eye != null ? eye.transform.forward : Vector3.forward;
            return eye != null;
        }

        private static Vector3 Limited(Vehicle of, Vector3 way)
        {
            // Not from under the ground.
            way.y = Mathf.Clamp(way.y, -0.9f, of.Height > 15f ? 0.9f : 0.25f);
            return way.normalized;
        }

        private static Vector3 Centre(Vehicle of) => of.Middle + Vector3.up * (of.What == What.Motorcycle || of.What == What.Clown ? 1f : 1.8f);

        /// <summary>The line through the middle of the pilot's picture, from the helicopter on.</summary>
        internal static void Aim(Vehicle of, out Vector3 from, out Vector3 way)
        {
            Looks(out way);
            Camera eye = Eye();
            from = _off && eye != null ? eye.transform.position : Centre(of);
            if (!_off)
                way = Limited(of, way);
        }

        private static void Before(Camera camera)
        {
            if (_moved || _of == null || _of.Gone || camera != Eye())
                return;
            Transform t = camera.transform;
            if (Shots.Eye(_of, out Vector3 missile))
            {
                _place = t.position;
                _turn = t.rotation;
                Vector3 look = _turn * Vector3.forward, back = -look * 4.5f + Vector3.up * 0.9f;
                float behind = Physics.SphereCast(missile, 0.2f, back.normalized, out RaycastHit close, back.magnitude, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore) ? close.distance : back.magnitude;
                t.SetPositionAndRotation(missile + back.normalized * behind, Quaternion.LookRotation(look));
                _moved = true;
                return;
            }
            if (_off)
                return;
            _place = t.position;
            _turn = t.rotation;
            Vector3 way = Limited(_of, _turn * Vector3.forward), middle = Centre(_of);
            float far = _of.What == What.Btr ? 9.5f : _of.What == What.Helicopter ? 12f : _of.What == What.Motorcycle || _of.What == What.Clown ? 5.5f : 15f;
            if (Physics.SphereCast(middle, 0.3f, -way, out RaycastHit wall, far, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                far = Mathf.Max(1f, wall.distance);
            _far = far < _far ? far : Mathf.MoveTowards(_far, far, 12f * Time.deltaTime);
            t.SetPositionAndRotation(middle - way * _far, Quaternion.LookRotation(way));
            _moved = true;
        }

        private static void After(Camera camera)
        {
            if (!_moved || camera != Eye())
                return;
            _moved = false;
            camera.transform.SetPositionAndRotation(_place, _turn);
        }
    }

    public static class Texts
    {
        public static string Name(What what) => what == What.Btr ? "БТР" : what == What.Helicopter ? "Вертоліт" : what == What.Motorcycle ? "Мотоцикл" : what == What.Clown ? "Клоунська машинка" : "Ракета";
        public static string Falls(What what) => what == What.Btr ? "З неба падає БТР!" : "З неба падає вертоліт!";
        public static string Enter(What what, int free, int seats, string key) => free <= 0 ? Name(what) + ": місць немає"
            : "[" + key + "] Сісти " + (what == What.Btr ? "в БТР" : what == What.Helicopter ? "у вертоліт" : what == What.Motorcycle ? "на мотоцикл" : what == What.Clown ? "у клоунську машинку" : "на ракету") + " (вільно " + free + " з " + seats + ")";
        public static string Countdown(int seconds) => "Старт через " + seconds;
        public static string Keys(What what) => what == What.Btr ? "C: камера"
            : what == What.Motorcycle ? "Shift: прискорювач     C: камера"
            : what == What.Clown ? "H: гудок     C: камера"
            : what == What.Rocket ? ""
            : "Пробіл: вгору     Shift: вниз     W, A, S, D: летіти     C: камера     Q: ракета     R: керована ракета";
        public static string Loaded(int rockets, int missiles) => "[Q] Ракети: " + rockets + "     [R] Керовані: " + missiles;
        public const string Steering = "Миша: керувати ракетою     R: підірвати";
    }
}
