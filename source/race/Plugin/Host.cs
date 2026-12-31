using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using Landfall.Network;
using Landfall.Network.GameModes;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>One race on the server. Lives on the server's object, so a new match starts clean.</summary>
    internal sealed class Host : MonoBehaviour
    {
        // How long to wait for everyone to sit in a car, counting down, and showing the results.
        private const float Seating = 20f, Countdown = 5f, Results = 6f;
        // Counted from when the player's game has loaded: it can't answer while loading.
        private const float HelloTimeout = 10f;
        /// <summary>The track's centre: over the sea, on a corner of the game's 128 m grid, see <see cref="Track"/>.</summary>
        private static readonly Vector3 Centre = new Vector3(128f, 220f, -1536f);
        // Where cars go that nobody drives: under the sea, but in the same part of the map.
        private static readonly Vector3 Away = new Vector3(0f, -260f, 0f);

        internal static Host Current;

        internal bool Running => _phase != Phase.Lobby;

        private ServerClient _server;
        private GameRoom Room => _server.GameRoomReference;
        private readonly Track _track = new Track();
        private Rules _rules;
        private Phase _phase = Phase.Lobby;
        private float _began, _phaseAt, _nextTick, _nextLook;
        private float _carUp = 1.2f;
        private bool _ended;
        private int _pictures;
        private readonly Dictionary<byte, TABGPlayerServer> _players = new Dictionary<byte, TABGPlayerServer>();
        private readonly Dictionary<byte, TABGCarServer> _cars = new Dictionary<byte, TABGCarServer>();
        private readonly Dictionary<byte, float> _waitingForHello = new Dictionary<byte, float>();
        private readonly Dictionary<byte, float> _placedAt = new Dictionary<byte, float>();

        internal void Init(ServerClient server)
        {
            if (Current != null)
                Destroy(Current);
            _server = server;
            Current = this;
            _rules = new Rules(_track, Mathf.Clamp(Plugin.Laps.Value, 1, 9), new System.Random())
            {
                Given = (racer, item, charges) => Send(Protocol.WriteHolding(item, charges), racer.Id),
                Happened = (racer, effect, seconds, by, with) => Send(Protocol.WriteHappening(racer.Id, effect, seconds, by, with)),
                Arrived = racer => Plugin.Log.LogInfo(Name(racer.Id) + " arrives, place " + racer.Place + ", " + racer.FinishedAt.ToString("0.0") + " s.")
            };
            Plugin.Log.LogInfo("The next match is a race of " + _rules.Laps + " laps.");
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        private static Vector3 World(V3 at) => Centre + new Vector3(at.X, at.Y, at.Z);
        private static V3 Local(Vector3 at) => new V3(at.x - Centre.x, at.y - Centre.y, at.z - Centre.z);

        private void Send(byte[] data, byte to = byte.MaxValue, bool reliable = true) => _server.SendMessageToClients((EventCode)Protocol.EventCode, data, to, reliable);

        private string Name(byte id) => _players.TryGetValue(id, out TABGPlayerServer player) ? player.PlayerName : "Player " + id;

        // ------------------------------------------------------------------ the cars

        /// <summary>The room looks for the map's cars before anyone joins; these are all it gets.</summary>
        internal void MakeCars(GameRoom room)
        {
            room.Cars.Clear();
            CarDatabase cars = CarDatabase.Instance;
            int chosen = -1, wheelsOfChosen = 0;
            float sizeOfChosen = float.MaxValue;
            for (int i = 0; i < cars.ItemCount; i++)
            {
                GameObject prefab = cars.GetDataEntry(i).prefab;
                if (prefab == null)
                    continue;
                GameObject thing = Instantiate(prefab, Away, Quaternion.identity);
                Car car = thing.GetComponent<Car>();
                int wheels = thing.GetComponentsInChildren<Wheel>().Length, seats = thing.GetComponentsInChildren<Seat>().Length;
                Bounds box = Size(car, out float up);
                float size = box.size.x * box.size.z;
                bool drives = car.driverSeat != null;
                Plugin.Log.LogInfo("Car \"" + prefab.name + "\": " + wheels + " wheels, " + seats + " seats, " + box.size.x.ToString("0.0") + " x " + box.size.y.ToString("0.0") + " x " + box.size.z.ToString("0.0")
                    + " m, middle " + up.ToString("0.0") + " m up, " + car.mainRig.mass.ToString("0") + " kg" + (drives ? "" : ", no driver's seat"));
                Destroy(thing);
                bool named = prefab.name.Equals(Plugin.CarName.Value.Trim(), StringComparison.OrdinalIgnoreCase);
                // Four wheels or more count the same; fewer fall over more easily.
                wheels = named ? 1000 : Mathf.Min(wheels, 4);
                if (!drives || wheels < wheelsOfChosen || wheels == wheelsOfChosen && size >= sizeOfChosen)
                    continue;
                chosen = i;
                wheelsOfChosen = wheels;
                sizeOfChosen = size;
                _carUp = Mathf.Clamp(up, 0.2f, 3f) + 0.25f;
            }
            if (chosen < 0)
            {
                Plugin.Log.LogError("The game has no car that can be driven.");
                return;
            }
            GameObject model = cars.GetDataEntry(chosen).prefab;
            if (Plugin.CarName.Value.Trim().Length > 0 && wheelsOfChosen < 1000)
                Plugin.Log.LogWarning("There is no car called \"" + Plugin.CarName.Value + "\".");
            Plugin.Log.LogInfo("Everyone drives \"" + model.name + "\".");
            for (int i = 0; i < Track.Grid; i++)
            {
                GameObject thing = Instantiate(model, Away, Quaternion.identity);
                Car car = thing.GetComponent<Car>();
                AccessTools.Method(typeof(GameRoom), "PopulateSeatNetworkIndexes").Invoke(room, new object[] { car });
                var made = new TABGCarServer(car, thing.GetComponentsInChildren<Seat>(), chosen, i);
                Destroy(thing);
                Track.Spot start = Track.Start(i);
                Put(made, start.Along, start.Aside);
                room.Cars.Add(made);
                Instantiate(_server.DebugVisuals.VehicleVisualPrefab).FetchComponent<ServerNetworkVehicle>().Init(made);
            }
        }

        private static Bounds Size(Car car, out float up)
        {
            Physics.SyncTransforms();
            Bounds? all = null;
            foreach (Collider part in car.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled))
            {
                Bounds box = part.bounds;
                if (all != null)
                    box.Encapsulate(all.Value);
                all = box;
            }
            up = all == null ? 1f : car.mainRig.position.y - all.Value.min.y;
            return all ?? new Bounds(car.transform.position, new Vector3(2f, 1.5f, 4f));
        }

        private void Put(TABGCarServer car, float along, float aside)
        {
            Track.Slice road = _track.Around(along);
            car.UpdatePosition(World(_track.At(along, aside, _carUp)));
            car.UpdateRotation(Quaternion.LookRotation(new Vector3(road.Along.X, road.Along.Y, road.Along.Z)));
        }

        /// <summary>Nobody drives it any more: out of the way, in everyone's game.</summary>
        private void PutAway(TABGCarServer car)
        {
            car.UpdatePosition(World(new V3(car.CarPosition.x - Centre.x, 0, car.CarPosition.z - Centre.z)) + Away);
            // The room tells players about cars without a driver only if they belong to someone for a while. Nobody has this number.
            car.GiveTemporaryOwner(254, 1f);
            car.WasChanged();
        }

        // ------------------------------------------------------------------ players

        internal void PlayerAccepted(byte player)
        {
            _waitingForHello[player] = float.MaxValue;
            Send(Protocol.WriteWelcome(new Settings { Laps = (byte)_rules.Laps, TopSpeed = Mathf.Clamp(Plugin.TopSpeed.Value, 12f, 45f), Centre = new V3(Centre.x, Centre.y, Centre.z) }), player);
        }

        internal void PlayerLoaded(byte player)
        {
            if (_waitingForHello.ContainsKey(player))
                _waitingForHello[player] = Time.unscaledTime + HelloTimeout;
        }

        internal void Message(byte sender, byte[] data)
        {
            if (data == null || data.Length == 0)
                return;
            switch (data[0])
            {
                case Protocol.Hello:
                    if (data.Length > 1 && data[1] == Protocol.Version)
                        _waitingForHello.Remove(sender);
                    else
                        Plugin.Log.LogWarning("Player " + sender + " has another version of the race.");
                    break;
                case Protocol.Use:
                    Racer racer = _rules.Find(sender);
                    if (racer != null && _phase == Phase.Race)
                        _rules.Use(racer);
                    break;
                case Protocol.NoCar:
                    if (Running)
                        Seat(sender);
                    break;
            }
        }

        private void KickThoseWithoutTheMod()
        {
            foreach (byte index in _waitingForHello.Where(w => Time.unscaledTime > w.Value).Select(w => w.Key).ToList())
            {
                _waitingForHello.Remove(index);
                TABGPlayerServer player = Room.FindPlayer(index);
                if (player == null || player.Bot)
                    continue;
                // Without the track they would fall into the sea.
                Plugin.Log.LogWarning(player.PlayerName + " doesn't have the race plugin (or has another version).");
                PlayerKickCommand.Run(player, _server, default(KickReason));
            }
        }

        internal SpawnPointWrapper SpawnPoint(TABGPlayerServer player)
        {
            float along = _rules.Find(player.PlayerIndex)?.Total ?? Track.Start(0).Along, aside = 0f;
            if (_cars.TryGetValue(player.PlayerIndex, out TABGCarServer car))
                aside = Mathf.Sign(Track.Start(car.CarIndex).Aside) * 6.2f;
            Track.Slice road = _track.Around(along);
            // The player's position is the hips, about 0.94 m over the feet.
            return new SpawnPointWrapper(World(_track.At(along, aside, 1.05f)), Mathf.Repeat(Mathf.Atan2(road.Along.X, road.Along.Z) * Mathf.Rad2Deg, 360f));
        }

        // ------------------------------------------------------------------ the race

        internal void Begin()
        {
            if (Running)
                return;
            _server.ClosePhotonRoom();
            AccessTools.Method(typeof(GameRoom), "ValidatePlayerObjects").Invoke(Room, null);
            Go(Phase.Grid);
            Room.ChangeGameState(GameState.Started);
            _server.SendGameStateChanged(GameState.Started);
            var random = new System.Random();
            List<TABGPlayerServer> players = Ready().OrderBy(p => random.Next()).ToList();
            foreach (TABGCarServer car in Room.Cars.Skip(players.Count))
                PutAway(car);
            foreach (TABGPlayerServer player in players)
                Join(player);
            Plugin.Log.LogInfo("The race begins with " + _rules.Racers.Count + " players.");
        }

        private List<TABGPlayerServer> Ready() =>
            Room.Players.Where(p => p.Inited && p.PlayerObject != null && !p.Bot && !p.Disconnected && !_waitingForHello.ContainsKey(p.PlayerIndex) && !_players.ContainsKey(p.PlayerIndex)).ToList();

        /// <summary>Gives a player a car behind all others on the start, also if the race is already on.</summary>
        private void Join(TABGPlayerServer player)
        {
            TABGCarServer car = Room.Cars.FirstOrDefault(c => !_cars.ContainsValue(c));
            if (car == null)
            {
                Plugin.Log.LogWarning("There is no car left for " + player.PlayerName + ".");
                return;
            }
            byte id = player.PlayerIndex;
            _players[id] = player;
            _cars[id] = car;
            _placedAt[id] = Time.unscaledTime;
            Track.Spot start = Track.Start(car.CarIndex);
            Put(car, start.Along, start.Aside);
            car.WasChanged();
            _rules.Add(id, start.Along, _track.At(start, _carUp));
            player.Dropped();
            // The server notices within half a second that they changed place, and sends them the cars there.
            RespawnEntityCommand.Run(_server, player);
            Send(Protocol.WriteNames(_players.ToDictionary(p => p.Key, p => p.Value.PlayerName)));
        }

        private void Leave(byte id)
        {
            Plugin.Log.LogInfo(Name(id) + " has left the race.");
            Racer racer = _rules.Find(id);
            if (racer != null)
                _rules.Remove(racer);
            if (_cars.TryGetValue(id, out TABGCarServer car))
            {
                for (int i = 0; i < car.NumberOfSeats; i++)
                    if (car.GetSeat(i).Occupant == _players[id])
                        car.GetSeat(i).EjectOccupant();
                PutAway(car);
            }
            _players.Remove(id);
            _cars.Remove(id);
        }

        /// <summary>The same as if the player had asked for the driver's seat.</summary>
        private void Seat(byte id)
        {
            if (!_cars.TryGetValue(id, out TABGCarServer car) || Time.unscaledTime - _placedAt[id] < 2f)
                return;
            _placedAt[id] = Time.unscaledTime;
            for (int i = 0; i < car.NumberOfSeats; i++)
            {
                if (!car.GetSeat(i).DriverSeat)
                    continue;
                var stream = new MemoryStream();
                using (var w = new BinaryWriter(stream))
                {
                    w.Write(id); w.Write(car.CarIndex); w.Write(car.GetSeat(i).NetworkIndex); w.Write((byte)SeatAction.GetIn);
                }
                try
                {
                    RequestSeatCommand.Run(stream.ToArray(), _server);
                }
                catch (Exception e)
                {
                    // It is tried again soon.
                    Plugin.Log.LogWarning(Name(id) + " could not get into the car yet: " + e.Message);
                }
                return;
            }
        }

        private void Go(Phase phase)
        {
            _phase = phase;
            _phaseAt = Time.unscaledTime;
            Plugin.Log.LogInfo("Now: " + phase + ". In a car: " + _players.Count(p => p.Value.IsDriving) + " of " + _players.Count + ".");
        }

        private void Update()
        {
            if (_server == null || Room == null)
                return;
            KickThoseWithoutTheMod();
            if (!Running || _ended)
                return;
            float now = Time.unscaledTime, since = now - _phaseAt;
            if (now >= _nextLook)
            {
                _nextLook = now + 0.5f;
                foreach (byte id in _players.Where(p => !Room.Players.Contains(p.Value) || p.Value.Disconnected).Select(p => p.Key).ToList())
                    Leave(id);
                if (_phase != Phase.Over)
                    foreach (TABGPlayerServer late in Ready())
                        Join(late);
                foreach (KeyValuePair<byte, TABGPlayerServer> player in _players.Where(p => !p.Value.IsDriving).ToList())
                    Seat(player.Key);
            }
            switch (_phase)
            {
                case Phase.Grid:
                    // A moment more, so that the last one sees the car before it counts.
                    if (since > Seating || since > 4f && _players.Count > 0 && _players.All(p => p.Value.IsDriving))
                        Go(Phase.Countdown);
                    break;
                case Phase.Countdown:
                    if (since >= Countdown)
                    {
                        Go(Phase.Race);
                        _began = now;
                    }
                    break;
                case Phase.Race:
                    if (_players.Count == 0 || _rules.AllArrived || _rules.FirstFinish > 0f && now - _began - _rules.FirstFinish > Plugin.FinishSeconds.Value)
                        Go(Phase.Over);
                    break;
                case Phase.Over:
                    if (since > Results)
                        End();
                    break;
            }
            if (now < _nextTick)
                return;
            _nextTick = now + 0.1f;
            if (_phase == Phase.Race)
            {
                foreach (Racer racer in _rules.Racers)
                    if (_players[racer.Id].IsDriving)
                        racer.At = Local(_cars[racer.Id].CarPosition);
                _rules.Tick(now - _began);
            }
            // The first pictures of a phase must arrive, or a car would keep waiting; during the race one in ten.
            Send(Protocol.WritePicture(Now()), byte.MaxValue, _phase != Phase.Race || since < 1f || _pictures++ % 10 == 0);
        }

        private Picture Now()
        {
            float since = Time.unscaledTime - _phaseAt;
            var picture = new Picture { Phase = _phase };
            if (_phase == Phase.Countdown)
                picture.SecondsLeft = Mathf.Max(0f, Countdown - since);
            else if (_phase == Phase.Race && _rules.FirstFinish > 0f)
                picture.SecondsLeft = Mathf.Max(0f, Plugin.FinishSeconds.Value - (Time.unscaledTime - _began - _rules.FirstFinish));
            for (int i = 0; i < _track.Boxes.Count; i++)
                if (_rules.BoxThere(i))
                    picture.Boxes |= 1UL << i;
            foreach (Racer racer in _rules.Racers)
                picture.Cars.Add(new Picture.Car { Id = racer.Id, Place = (byte)racer.Place, Lap = (byte)_rules.LapOf(racer), At = _phase == Phase.Race ? racer.At : Local(_cars[racer.Id].CarPosition), Tenths = (ushort)Mathf.Clamp(racer.FinishedAt * 10f, 0f, 65535f) });
            picture.Lying.AddRange(_rules.Hazards.Select(h => new Picture.Thing { Id = h.Id, Kind = h.Kind, At = h.At }));
            picture.Flying.AddRange(_rules.Flyers.Select(f => new Picture.Thing { Id = f.Id, Kind = f.Kind, At = f.At }));
            return picture;
        }

        private void End()
        {
            _ended = true;
            Racer winner = _rules.Racers.OrderBy(r => r.Place).FirstOrDefault();
            TeamStanding team = winner == null ? null : Room.CurrentGameStats.GetTeam(_players[winner.Id].GroupIndex);
            Plugin.Log.LogInfo("The race is over" + (winner == null ? "." : ", " + Name(winner.Id) + " wins."));
            Room.EndMatch(team);
            Room.ChangeGameState(GameState.Ended);
        }
    }

    // ---------------------------------------------------------------------- patches of the server

    /// <summary>The arena mod chooses the mode at the end of the same constructor, so this has to come after it.</summary>
    [ForServer, HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class RoomForARace
    {
        [HarmonyPostfix, HarmonyAfter("hungergames.server"), HarmonyPriority(Priority.Last)]
        private static void Postfix(GameRoom __instance, ServerClient server)
        {
            Host.Current = null;
            Type arena = AccessTools.TypeByName("HungerGames.Server.ServerPlugin");
            var mode = arena == null ? null : AccessTools.Property(arena, "ModeId")?.GetValue(null, null) as string;
            if (mode != Plugin.Mode)
                return;
            Plugin.Instance.Config.Reload();
            System.Reflection.FieldInfo field = AccessTools.Field(typeof(GameRoom), "m_GameSettings");
            // A structure: change the copy and put it back.
            object settings = field.GetValue(__instance);
            Set(settings, "AllowRespawnMinigame", false);
            Set(settings, "UseSouls", false);
            Set(settings, "Use_Ring", false);
            Set(settings, "CarSpawnRate", 0f);
            Set(settings, "Respawns", false);
            Set(settings, "AllowRejoins", false);
            Set(settings, "SpawnBots", 0);
            if (((GameSettings)settings).MaxPlayers > Track.Grid)
                Set(settings, "MaxPlayers", Track.Grid);
            field.SetValue(__instance, settings);
            server.gameObject.AddComponent<Host>().Init(server);
        }

        private static void Set(object settings, string property, object value)
        {
            System.Reflection.MethodInfo setter = AccessTools.PropertySetter(typeof(GameSettings), property);
            if (setter == null)
                Plugin.Log.LogWarning("This server has no setting called " + property + ".");
            else
                setter.Invoke(settings, new[] { value });
        }
    }

    [ForServer, HarmonyPatch(typeof(GameRoom), "SearchForCars")]
    internal static class CarsOfTheRace
    {
        private static void Postfix(GameRoom __instance)
        {
            try
            {
                Host.Current?.MakeCars(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("The cars could not be made: " + e);
            }
        }
    }

    /// <summary>No plane. The arena mod's own prefix comes first and notes what is played.</summary>
    [ForServer, HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.RunStart))]
    internal static class StartOnTheGrid
    {
        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(BattleRoyaleGameMode __instance)
        {
            if (Host.Current == null)
                return true;
            AccessTools.PropertySetter(typeof(TABGBaseGameMode), "MatchStartTime").Invoke(__instance, new object[] { Time.unscaledTime });
            Host.Current.Begin();
            return false;
        }
    }

    [ForServer, HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.GetNewSpawnPoint))]
    internal static class SpawnNextToTheCar
    {
        private static bool Prefix(TABGPlayerServer player, ref SpawnPointWrapper __result)
        {
            if (Host.Current == null || !Host.Current.Running || player == null)
                return true;
            __result = Host.Current.SpawnPoint(player);
            return false;
        }
    }

    /// <summary>The race itself decides when it is over, not the number of teams.</summary>
    [ForServer, HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.CheckGameState))]
    internal static class RaceGoesOn
    {
        private static bool Prefix(GameState state) => Host.Current == null || state != GameState.Started;
    }

    [ForServer, HarmonyPatch(typeof(BattleRoyaleGameMode), nameof(BattleRoyaleGameMode.CanApplyDamage))]
    internal static class NobodyIsHurt
    {
        private static void Postfix(ref bool __result) => __result &= Host.Current == null;
    }

    [ForServer, HarmonyPatch(typeof(CarDamageCommand), nameof(CarDamageCommand.Run))]
    internal static class CarsStayWhole
    {
        private static bool Prefix() => Host.Current == null;
    }

    /// <summary>Whoever gets out would be left standing on the road.</summary>
    [ForServer, HarmonyPatch(typeof(RequestSeatCommand), nameof(RequestSeatCommand.Run))]
    internal static class StayInTheCar
    {
        private static bool Prefix(byte[] msgData) => Host.Current == null || !Host.Current.Running || msgData.Length < 10 || (SeatAction)msgData[9] != SeatAction.GetOut;
    }

    [ForServer, HarmonyPatch(typeof(RoomInitRequestCommand), nameof(RoomInitRequestCommand.Run))]
    internal static class PlayerAccepted
    {
        private static void Postfix(ServerClient world, byte playerID)
        {
            if (Host.Current != null && world.GameRoomReference?.FindPlayer(playerID) != null)
                Host.Current.PlayerAccepted(playerID);
        }
    }

    [ForServer, HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerLoaded
    {
        private static void Postfix(byte playerID) => Host.Current?.PlayerLoaded(playerID);
    }

    [ForServer, HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class MessagesFromPlayers
    {
        private static bool Prefix(ServerPackage networkEvent)
        {
            if ((byte)networkEvent.Code != Protocol.EventCode)
                return true;
            try
            {
                Host.Current?.Message(networkEvent.SenderPlayerID, networkEvent.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Bad message from player " + networkEvent.SenderPlayerID + ": " + e.Message);
            }
            return false;
        }
    }
}
