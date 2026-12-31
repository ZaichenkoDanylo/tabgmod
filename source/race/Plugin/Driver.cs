using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>The race in a player's game: what the server says, the player's keys and what happens to the car.</summary>
    internal static class Driver
    {
        internal static Settings? Race;
        internal static Picture Now = new Picture();
        internal static float NowAt;
        internal static readonly Dictionary<byte, string> Names = new Dictionary<byte, string>();
        internal static Item Held;
        internal static int Charges;
        internal static Track Track { get; private set; }
        internal static float Total, Aside;
        internal static bool WrongWay { get; private set; }

        private static readonly Dictionary<Effect, float> Until = new Dictionary<Effect, float>();
        private static View _view;
        private static readonly Hud Hud = new Hud();
        private static float _askedForCar, _offRoad, _onRoof, _held, _resetAt;
        private static Vector3 _camera;
        private static bool _cameraSet, _found;
        private static Camera _moved;
        private static Vector3 _eye;
        private static Quaternion _look;
        private static int _beeps;
        private static bool? _chase;

        internal static bool InMatch => Race != null && PhotonServerHandler.instance != null;
        /// <summary>From getting into the cars on.</summary>
        internal static bool Driving => InMatch && Now.Phase != Phase.Lobby;
        internal static Vector3 Centre => new Vector3(Race.Value.Centre.X, Race.Value.Centre.Y, Race.Value.Centre.Z);
        internal static Vector3 World(V3 at) => Centre + new Vector3(at.X, at.Y, at.Z);
        internal static byte Me => PhotonServerHandler.instance.LocalPlayer?.PlayerIndex ?? byte.MaxValue;
        internal static bool Has(Effect effect) => Until.TryGetValue(effect, out float until) && Time.time < until;
        internal static float Left(Effect effect) => Until.TryGetValue(effect, out float until) ? until - Time.time : 0f;
        /// <summary>The car stands still for a moment: before the start and after a reset.</summary>
        internal static bool Waits => Now.Phase < Phase.Race || Time.time < _held;
        internal static string NameOf(byte id) => Names.TryGetValue(id, out string name) ? name : "Гравець " + id;

        internal static Car MyCar
        {
            get
            {
                Player player = Player.localPlayer;
                Seat seat = player != null && player.m_sitting != null && player.m_sitting.isSeated ? player.m_sitting.currentSeat : null;
                return seat != null ? seat.GetComponentInParent<Car>() : null;
            }
        }

        private static readonly System.Reflection.MethodInfo FindPlayer = AccessTools.Method(typeof(PhotonServerHandler), "FindAlivePlayer");

        internal static Car CarOf(byte id)
        {
            if (id == Me)
                return MyCar;
            var player = FindPlayer?.Invoke(PhotonServerHandler.instance, new object[] { id }) as TABGPlayerClient;
            return player?.CurrentCar?.CarReference;
        }

        internal static void Forget()
        {
            Race = null;
            Now = new Picture();
            Held = Item.None;
            Until.Clear();
            Names.Clear();
            Hud.Clear();
            _found = false;
        }

        private static void Send(byte[] data) => ServerConnector.Instance.SendMessageToServer((EventCode)Protocol.EventCode, data, true);

        // ------------------------------------------------------------------ from the server

        internal static void Receive(byte[] data)
        {
            if (data == null || data.Length < 2)
                return;
            BinaryReader r = Plugin.Read(data, 1);
            switch (data[0])
            {
                case Protocol.Welcome:
                    Send(new[] { Protocol.Hello, Protocol.Version });
                    if (r.ReadByte() != Protocol.Version)
                    {
                        Hud.Tell("Режим перегонів іншої версії, ніж на сервері. Онови мод", 30f);
                        return;
                    }
                    Forget();
                    Race = Protocol.ReadWelcome(r);
                    Track = Track ?? new Track();
                    Total = Aside = 0f;
                    _beeps = 0;
                    _resetAt = 0f;
                    Plugin.Log.LogInfo("This server plays a race of " + Race.Value.Laps + " laps.");
                    break;
                case Protocol.Shot:
                    if (Race == null)
                        return;
                    Picture picture = Protocol.ReadPicture(r);
                    // Some of these come unreliably: an old one can't turn back time.
                    if (picture.Phase < Now.Phase)
                        return;
                    if (picture.Phase != Now.Phase)
                    {
                        Car car = MyCar;
                        Plugin.Log.LogInfo("Now: " + picture.Phase + (car == null ? ", not in a car." : ", in a car, driven here: " + car.isSimulatedByMe + ", control " + car.input.hasControl + "."));
                    }
                    Now = picture;
                    NowAt = Time.unscaledTime;
                    break;
                case Protocol.Names:
                    foreach (KeyValuePair<byte, string> name in Protocol.ReadNames(r))
                        Names[name.Key] = name.Value;
                    break;
                case Protocol.Holding:
                    var item = (Item)r.ReadByte();
                    int charges = r.ReadByte();
                    if (item != Item.None && Held == Item.None)
                        Sounds.Mine(Sounds.Pick);
                    Held = item;
                    Charges = charges;
                    break;
                case Protocol.Happening:
                    Happens(r.ReadByte(), (Effect)r.ReadByte(), r.ReadSingle(), r.ReadByte(), (Item)r.ReadByte());
                    break;
            }
        }

        private static void Happens(byte who, Effect effect, float seconds, byte by, Item with)
        {
            _view?.Show(who, effect, seconds);
            Car car = CarOf(who);
            Vector3 at = car != null ? car.mainRig.position : Vector3.zero;
            if (car != null)
                Sounds.At(effect == Effect.Boost ? Sounds.Boost : effect == Effect.Shield || effect == Effect.ShieldGone ? Sounds.Shield : effect == Effect.Spin ? Sounds.Hit : Sounds.Bad, at);
            if (who != Me)
            {
                if (by == Me)
                    Hud.Tell(effect == Effect.ShieldGone ? NameOf(who) + ": щит урятував" : "Влучання: " + NameOf(who), 2.5f);
                return;
            }
            if (effect == Effect.ShieldGone)
                Until.Remove(Effect.Shield);
            else
                Until[effect] = Time.time + seconds;
            if (effect == Effect.Boost || effect == Effect.Shield)
                return;
            Hud.Tell(Hud.NameOf(with) + (by == who ? " (власна)" : " від " + NameOf(by)) + (effect == Effect.ShieldGone ? ": щит урятував" : ""), 3f);
        }

        // ------------------------------------------------------------------ every frame

        internal static void Update()
        {
            if (!InMatch)
            {
                if (_view != null)
                {
                    _view.Destroy();
                    _view = null;
                }
                return;
            }
            // A new match is a new scene, which takes the old track with it.
            if (_view != null && !_view.Alive)
            {
                _view.Destroy();
                _view = null;
            }
            if (_view == null)
                _view = new View(Track, Centre);
            _view.Update(Now);
            if (!Driving)
                return;
            Beep();
            Car car = MyCar;
            if (car == null)
            {
                // The server puts everyone into a car; if that got lost, ask again.
                if (Time.unscaledTime - _askedForCar > 3f && Now.Phase < Phase.Over)
                {
                    _askedForCar = Time.unscaledTime;
                    Send(new[] { Protocol.NoCar, (byte)0 });
                }
                return;
            }
            Where(car);
            if (TABGChat.inChat)
                return;
            if (Held != Item.None && Now.Phase == Phase.Race && (Input.GetKeyDown(Plugin.UseKey.Value) || Input.GetKeyDown(Plugin.UseKey2.Value)))
            {
                if (Held == Item.Rocket || Held == Item.Ball)
                    Sounds.At(Sounds.Launch, car.mainRig.position);
                Send(new[] { Protocol.Use, (byte)0 });
            }
            if (Input.GetKeyDown(Plugin.CameraKey.Value))
                _chase = !(_chase ?? Plugin.ChaseCamera.Value);
            if (Input.GetKeyDown(Plugin.ResetKey.Value) && Now.Phase == Phase.Race && Time.time - _resetAt > 2f)
                BackOnTheRoad(car);
        }

        private static void Beep()
        {
            if (Now.Phase == Phase.Countdown)
            {
                int left = Mathf.CeilToInt(Now.SecondsLeft - (Time.unscaledTime - NowAt));
                if (left <= 3 && left >= 1 && _beeps < 4 - left)
                {
                    _beeps = 4 - left;
                    Sounds.Mine(Sounds.Beep);
                }
            }
            else if (Now.Phase == Phase.Race && _beeps < 4)
            {
                _beeps = 4;
                Sounds.Mine(Sounds.Go);
            }
        }

        /// <summary>Follows the own car along the road, and brings it back if it is lost.</summary>
        private static void Where(Car car)
        {
            Vector3 at = car.mainRig.position - Centre;
            if (Now.Phase < Phase.Race || !_found)
            {
                // Behind the start line; also someone who comes later. The server knows the exact place.
                foreach (Picture.Car mine in Now.Cars.Where(c => c.Id == Me))
                {
                    Total = -32f;
                    _found = Track.Follow(mine.At, ref Total, out Aside);
                }
                _offRoad = _onRoof = 0f;
                return;
            }
            bool found = Track.Follow(new V3(at.x, at.y, at.z), ref Total, out float aside);
            Track.Slice road = Track.Around(Total);
            if (found)
                Aside = aside;
            _offRoad = found ? 0f : _offRoad + Time.deltaTime;
            _onRoof = car.mainRig.transform.up.y > 0.35f ? 0f : _onRoof + Time.deltaTime;
            WrongWay = found && Vector3.Dot(car.mainRig.velocity, new Vector3(road.Along.X, road.Along.Y, road.Along.Z)) < -4f && Vector3.Dot(car.mainRig.transform.forward, new Vector3(road.Along.X, 0f, road.Along.Z)) < -0.3f;
            if ((_offRoad > 1.2f || _onRoof > 1.8f || at.y < road.At.Y - 12f) && Time.time - _resetAt > 2f)
                BackOnTheRoad(car);
        }

        private static void BackOnTheRoad(Car car)
        {
            _resetAt = Time.time;
            _held = Time.time + 0.7f;
            _offRoad = _onRoof = 0f;
            Until.Remove(Effect.Boost);
            Track.Slice road = Track.Around(Total);
            Handling.Move(car, World(Track.At(Total, Mathf.Clamp(Aside, -4.5f, 4.5f), Handling.Height(car))), Quaternion.LookRotation(new Vector3(road.Along.X, road.Along.Y, road.Along.Z)));
            _cameraSet = false;
        }

        // ------------------------------------------------------------------ camera and screen

        internal static void LateUpdate()
        {
            Car car = Driving && (_chase ?? Plugin.ChaseCamera.Value) ? MyCar : null;
            _moved = null;
            Camera camera = car != null && Player.localPlayer.m_playerCamera != null ? Player.localPlayer.m_playerCamera.GetComponent<Camera>() : null;
            if (camera == null)
            {
                _cameraSet = false;
                return;
            }
            Vector3 forward = car.mainRig.transform.forward, moves = car.mainRig.velocity;
            forward.y = moves.y = 0f;
            // Looks where the car goes rather than where it points, so that a spin doesn't turn the head.
            Vector3 ahead = moves.magnitude > 5f && (Has(Effect.Spin) || Has(Effect.Slip)) ? moves.normalized : forward.normalized;
            _camera = _cameraSet ? Vector3.Slerp(_camera, ahead, 1f - Mathf.Exp(-6f * Time.deltaTime)) : ahead;
            _cameraSet = true;
            Vector3 target = car.mainRig.transform.position + Vector3.up * 1.4f, eye = target - _camera * 7.2f + Vector3.up * 1.9f;
            // Not above a bridge while driving below it. Unseen walls don't count.
            if (Physics.Raycast(target, eye - target, out RaycastHit hit, (eye - target).magnitude, LayerMask.GetMask("Terrain"), QueryTriggerInteraction.Ignore))
                eye = Vector3.Lerp(hit.point, target, 0.1f);
            _eye = eye;
            _look = Quaternion.LookRotation(target + _camera * 6f - eye);
            _moved = camera;
            BeforeDrawing(camera);
        }

        /// <summary>The game moves its camera every frame too, maybe after this did.</summary>
        internal static void BeforeDrawing(Camera camera)
        {
            if (_moved != null && camera == _moved)
                camera.transform.SetPositionAndRotation(_eye, _look);
        }

        internal static void Draw()
        {
            if (Event.current.type == EventType.Repaint)
                Hud.Draw();
        }
    }

    // ---------------------------------------------------------------------- patches of a player's game

    [ForPlayer, HarmonyPatch(typeof(ServerConnector), "OnEvent")]
    internal static class MessagesFromServer
    {
        private static bool Prefix(ClientPackage clientPackage)
        {
            if ((byte)clientPackage.Code != Protocol.EventCode)
                return true;
            try
            {
                Driver.Receive(clientPackage.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    /// <summary>Joining a server: whatever the last one said is over.</summary>
    [ForPlayer, HarmonyPatch(typeof(ServerConnector), "SendInitRequest")]
    internal static class JoiningServer
    {
        private static void Prefix() => Driver.Forget();
    }

    [ForPlayer, HarmonyPatch(typeof(Sitting), nameof(Sitting.GetOut), typeof(Transform), typeof(float), typeof(bool))]
    internal static class NoGettingOut
    {
        private static bool Prefix(bool networkForce) => networkForce || !Driver.Driving;
    }

    /// <summary>Lifts players who fell through the island's ground; under a bridge it would throw them onto it.</summary>
    [ForPlayer, HarmonyPatch(typeof(UnderMapFix), "Update")]
    internal static class NoLifting
    {
        private static bool Prefix() => !Driver.Driving;
    }

    [ForPlayer, HarmonyPatch(typeof(GenericInputHandler), "Update")]
    internal static class TheWheel
    {
        private static void Postfix(GenericInputHandler __instance)
        {
            if (!Driver.Driving || !__instance.hasControl)
                return;
            if (Driver.Waits || TABGChat.inChat || Driver.Now.Phase == Phase.Over)
                __instance.inputDirection = Vector3.zero;
            else if (Driver.Has(Effect.Reversed))
                __instance.inputDirection.x = -__instance.inputDirection.x;
        }
    }

    [ForPlayer, HarmonyPatch(typeof(Car), "FixedUpdate")]
    internal static class CarMoves
    {
        private static void Prefix(Car __instance)
        {
            if (Driver.Driving)
                Handling.Calm(__instance);
        }

        private static void Postfix(Car __instance)
        {
            if (Driver.Driving && __instance.isSimulatedByMe && !__instance.isFrozen)
                Handling.Drive(__instance);
        }
    }

    [ForPlayer, HarmonyPatch(typeof(Car), nameof(Car.NetworkUpdate))]
    internal static class OthersAreAhead
    {
        private static void Postfix(Car __instance, Vector3 carPos)
        {
            if (Driver.Driving && !__instance.isSimulatedByMe)
                Handling.Guess(__instance, carPos);
        }
    }
}
