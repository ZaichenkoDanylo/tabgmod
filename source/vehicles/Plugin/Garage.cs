using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Bootstrap;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>
    /// The server's side: when and where they fall, how much they can take. A player's game learns about all cars when it
    /// joins and can't be told of a new one later. So ours are on the server's list from the beginning, but stand nowhere
    /// until they have come down.
    /// </summary>
    internal static class Garage
    {
        private const string Mode = "StandardPlus";
        // Counted from when the player's game has loaded: it can't answer while loading.
        private const float Patience = 10f;
        private const float FallSeconds = 20f, TestFallSeconds = 7f;
        private const float SinkEvery = 0.2f, SinkSpeed = 8f;

        private enum State { Waits, Falls, Down, Gone }

        private sealed class Unit
        {
            internal What What;
            internal TABGCarServer Car;
            internal State State;
            internal float Health, Most, Lands, Turn, MovedAt, HullSent;
            internal bool HullChanged;
            internal Vector3 Place, LastPosition;
            internal GameObject Visual;
            internal int Rockets, Missiles;

            internal Thing Thing(Vector3 at) => new Thing { Car = Car.CarIndex, What = What, Hull = State == State.Gone ? 0f : Mathf.Clamp01(Health / Most), X = at.x, Y = at.y, Z = at.z, Turn = Turn, Rockets = (byte)Rockets, Missiles = (byte)Missiles };
        }

        private static readonly Dictionary<byte, float> Waiting = new Dictionary<byte, float>();
        private static readonly List<Unit> Units = new List<Unit>();
        private static float _next = -1f, _nextSink;
        private static bool _tested;

        /// <summary>Whether this match is Standard+. Known once the room is made.</summary>
        internal static bool On
        {
            get
            {
                if (!Chainloader.PluginInfos.TryGetValue("hungergames.server", out BepInEx.PluginInfo arena) || arena.Instance == null)
                    return false;
                return AccessTools.Property(arena.Instance.GetType(), "ModeId")?.GetValue(null, null) as string == Mode;
            }
        }

        internal static void NewRoom()
        {
            Waiting.Clear();
            _listAgain.Clear();
            Units.Clear();
            Flying.Clear();
            _next = -1f;
            _tested = false;
            _tries = 0;
        }

        // ------------------------------------------------------------------ who has the plugin

        internal static void Accepted(ServerClient server, byte player)
        {
            if (!On)
                return;
            Waiting[player] = float.MaxValue;
            Send(server, new Message { Type = Message.Kind.AskVersion, Number = Message.Version }, player);
        }

        internal static void Loaded(ServerClient server, byte player)
        {
            if (!On)
                return;
            if (Waiting.ContainsKey(player))
                Waiting[player] = Time.unscaledTime + Patience;
            SendList(server, player);
            // The first one doesn't arrive: a player's game has just got the whole world and is busy with it.
            _listAgain.Add(new KeyValuePair<float, byte>(Time.unscaledTime + 3f, player));
            _listAgain.Add(new KeyValuePair<float, byte>(Time.unscaledTime + 10f, player));
            Plugin.Log.LogInfo("Player " + player + " is told of " + Units.Count + " vehicles.");
            foreach (Unit unit in Units.Where(u => u.State == State.Falls))
                Send(server, new Message { Type = Message.Kind.Falls, Seconds = Mathf.Max(0f, unit.Lands - Time.time), Things = new[] { unit.Thing(unit.Place) } }, player);
        }

        private static readonly List<KeyValuePair<float, byte>> _listAgain = new List<KeyValuePair<float, byte>>();

        private static void SendList(ServerClient server, byte player) =>
            Send(server, new Message { Type = Message.Kind.List, Things = Units.Select(u => u.Thing(Vector3.zero)).ToArray() }, player);

        private static void ListAgain(ServerClient server)
        {
            for (int i = _listAgain.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < _listAgain[i].Key)
                    continue;
                byte player = _listAgain[i].Value;
                _listAgain.RemoveAt(i);
                if (server.GameRoomReference?.FindPlayer(player) != null)
                    SendList(server, player);
            }
        }

        private static void LetGo(ServerClient server)
        {
            if (Waiting.Count == 0)
                return;
            foreach (byte index in Waiting.Where(w => Time.unscaledTime > w.Value).Select(w => w.Key).ToList())
            {
                Waiting.Remove(index);
                TABGPlayerServer player = server.GameRoomReference?.FindPlayer(index);
                if (player == null || player.Bot)
                    continue;
                Plugin.Log.LogWarning(player.PlayerName + " doesn't have the vehicles plugin (or has another version).");
                if (Plugin.KickWithoutVehicles.Value)
                    PlayerKickCommand.Run(player, server, default(KickReason));
            }
        }

        // ------------------------------------------------------------------ the cars behind them

        internal static void Fill(GameRoom room, CarDatabase database)
        {
            Units.Clear();
            int least = Plugin.Test.Value ? 1 : 0;
            What[] order = Rules.Order(Mathf.Clamp(Plugin.Btrs.Value, least, 6), Mathf.Clamp(Plugin.Helicopters.Value, least, 6))
                .Concat(Enumerable.Repeat(What.Motorcycle, Mathf.Clamp(Plugin.Motorcycles.Value, least, 40))).Concat(Enumerable.Repeat(What.Rocket, Mathf.Clamp(Plugin.Rockets.Value, least, 40)))
                .Concat(Enumerable.Repeat(What.Clown, Mathf.Clamp(Plugin.ClownCars.Value, least, 40))).ToArray();
            if (order.Length == 0)
                return;
            int kind = -1, most = 0;
            for (int i = 0; i < database.ItemCount; i++)
            {
                GameObject prefab = database.GetDataEntry(i).prefab;
                int seats = Usable(prefab) ? prefab.GetComponentsInChildren<Seat>().Length : 0;
                if (seats <= most || seats > 8)
                    continue;
                kind = i;
                most = seats;
            }
            if (kind < 0)
            {
                Plugin.Log.LogWarning("There is no car in this game that could become a carrier or a helicopter.");
                return;
            }
            int index = room.Cars.Count == 0 ? 0 : room.Cars.Max(c => c.CarIndex) + 1;
            foreach (What what in order)
            {
                GameObject made = UnityEngine.Object.Instantiate(database.GetDataEntry(kind).prefab);
                Car car = made.GetComponent<Car>();
                Seat[] seats = made.GetComponentsInChildren<Seat>();
                for (int s = 0; s < seats.Length; s++)
                    seats[s].SetNetworkIndex(s);
                var unit = new Unit { What = what, Car = new TABGCarServer(car, seats, kind, index++) };
                unit.Health = unit.Most = Mathf.Clamp(Health(what), 100, 20000);
                if (what == What.Helicopter)
                {
                    unit.Rockets = Mathf.Clamp(Plugin.HelicopterRockets.Value, 0, Rules.MostRockets);
                    unit.Missiles = Mathf.Clamp(Plugin.HelicopterMissiles.Value, 0, Rules.MostMissiles);
                }
                room.Cars.Add(unit.Car);
                Units.Add(unit);
                UnityEngine.Object.Destroy(made);
            }
            Plugin.Log.LogInfo(string.Join(", ", order) + " will come. Behind them is the game's " + database.GetDataEntry(kind).prefab.name + " with " + most + " seats.");
        }

        private static int Health(What what) => what == What.Btr ? Plugin.BtrHealth.Value : what == What.Helicopter ? Plugin.HelicopterHealth.Value
            : what == What.Motorcycle ? Plugin.MotorcycleHealth.Value : what == What.Clown ? Plugin.ClownCarHealth.Value : Plugin.RocketHealth.Value;

        /// <summary>The others stand on the map from the beginning.</summary>
        private static bool Falls(What what) => what == What.Btr || what == What.Helicopter;

        /// <summary>Four wheels and someone to drive: no motorcycles or boats.</summary>
        private static bool Usable(GameObject prefab)
        {
            Car car = prefab != null ? prefab.GetComponent<Car>() : null;
            return car != null && car.mainRig != null && prefab.GetComponent<GenericInputHandler>() != null && prefab.GetComponent<VehicleSoundHandler>() != null
                && prefab.GetComponentsInChildren<Wheel>().Length >= 4 && prefab.GetComponentsInChildren<Seat>().Any(s => s.inputHandler != null);
        }

        // ------------------------------------------------------------------ every frame

        internal static void Tick(ServerClient server)
        {
            LetGo(server);
            ListAgain(server);
            GameRoom room = server.GameRoomReference;
            if (Units.Count == 0 || room == null || room.CurrentGameState != GameState.Started)
                return;
            if (_next < 0f)
                _next = Time.time + Mathf.Clamp(Plugin.FirstMinutes.Value, 0f, 60f) * 60f;
            if (Time.time > _next)
            {
                Unit unit = Units.FirstOrDefault(u => u.State == State.Waits && Falls(u.What));
                if (unit == null)
                    _next = float.MaxValue;
                else if (FindPlace(room, out Vector3 ground))
                {
                    _next = Time.time + Mathf.Clamp(Plugin.EveryMinutes.Value, 0.5f, 60f) * 60f;
                    Drop(server, unit, ground, FallSeconds);
                }
                else
                    // Too little room by now, or bad luck.
                    _next = Time.time + 15f;
            }
            PutOne(server, room);
            foreach (Unit unit in Units)
            {
                if (unit.State == State.Falls && Time.time >= unit.Lands)
                    Land(server, unit);
                if (unit.HullChanged && Time.time - unit.HullSent > 0.2f && unit.State == State.Down)
                {
                    unit.HullChanged = false;
                    unit.HullSent = Time.time;
                    Send(server, new Message { Type = Message.Kind.Hull, Things = new[] { unit.Thing(unit.Car.CarPosition) } }, byte.MaxValue);
                }
            }
            if (Time.time < _nextSink)
                return;
            _nextSink = Time.time + SinkEvery;
            foreach (Unit unit in Units)
                if (unit.State == State.Down)
                    Sink(server, unit);
        }

        /// <summary>For trying them.</summary>
        internal static void Landed(ServerClient server, byte sender)
        {
            GameRoom room = server.GameRoomReference;
            TABGPlayerServer player = room?.FindPlayer(sender);
            if (!On || !Plugin.Test.Value || _tested || player == null)
                return;
            _tested = true;
            foreach (What what in new[] { What.Btr, What.Helicopter, What.Motorcycle, What.Rocket, What.Clown })
            {
                Unit unit = Units.FirstOrDefault(u => u.What == what && u.State == State.Waits);
                for (int i = 0; i < 60 && unit != null; i++)
                {
                    Vector3 at = player.PlayerPosition + Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * (14f + i * 0.6f);
                    if (!Good(at, !Falls(what), out Vector3 ground) || Units.Any(u => u.State == State.Falls && Vector3.Distance(u.Place, ground) < 10f || u.State == State.Down && Vector3.Distance(u.Car.CarPosition, ground) < 9f))
                        continue;
                    if (Falls(what))
                        Drop(server, unit, ground, TestFallSeconds);
                    else
                        Stand(server, unit, ground);
                    break;
                }
            }
        }

        /// <summary>One motorcycle or rocket a frame gets a place, near some of the loot, where people come by.</summary>
        private static void PutOne(ServerClient server, GameRoom room)
        {
            if (_tries >= Most)
                return;
            Unit unit = Units.FirstOrDefault(u => u.State == State.Waits && !Falls(u.What)
                // One of each is kept for whoever lands first.
                && (!Plugin.Test.Value || _tested || Units.Count(o => o.What == u.What && o.State == State.Waits) > 1));
            if (unit == null || room.Weapons.Count == 0)
                return;
            TheRing ring = TheRing.Instance;
            for (int i = 0; i < 4; i++)
            {
                _tries++;
                Vector3 near = room.Weapons[UnityEngine.Random.Range(0, room.Weapons.Count)].Position;
                // Where the zone will be longest, unless there is no room.
                if (_tries < Most / 2 && ring != null && Vector2.Distance(new Vector2(near.x, near.z), new Vector2(ring.currentWhiteRingPosition.x, ring.currentWhiteRingPosition.z)) > ring.currentWhiteSize * 0.5f)
                    continue;
                near += Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * UnityEngine.Random.Range(8f, 25f);
                if (!Good(near, true, out Vector3 ground) || Units.Any(u => u.State == State.Down && Vector3.Distance(u.Car.CarPosition, ground) < 60f))
                    continue;
                Stand(server, unit, ground);
                return;
            }
            if (_tries >= Most)
                Plugin.Log.LogWarning(Units.Count(u => u.State == State.Waits && !Falls(u.What)) + " motorcycles, rockets or clown cars found no place.");
        }

        private const int Most = 2000;
        private static int _tries;

        private static void Stand(ServerClient server, Unit unit, Vector3 ground)
        {
            unit.Place = ground + Vector3.up * Rules.Middle(unit.What);
            unit.Turn = UnityEngine.Random.Range(0f, 360f);
            Plugin.Log.LogInfo(unit.What + " " + unit.Car.CarIndex + " stands at " + ground + ".");
            Land(server, unit);
        }

        // ------------------------------------------------------------------ where

        private static bool FindPlace(GameRoom room, out Vector3 ground)
        {
            ground = Vector3.zero;
            TheRing ring = TheRing.Instance;
            if (ring == null || ring.currentWhiteSize < 80f)
                return false;
            Vector3[] living = room.Players.Where(p => !p.IsDead && p.HasDropped && !p.Disconnected).Select(p => p.PlayerPosition).ToArray();
            bool found = false;
            for (int i = 0; i < 80; i++)
            {
                Vector2 aside = UnityEngine.Random.insideUnitCircle * (ring.currentWhiteSize * 0.45f);
                if (!Good(ring.currentWhiteRingPosition + new Vector3(aside.x, 0f, aside.y), false, out Vector3 here))
                    continue;
                float nearest = living.Length == 0 ? 100f : living.Min(p => Vector3.Distance(p, here));
                if (nearest < 40f)
                    continue;
                if (!found)
                    ground = here;
                found = true;
                // Near enough to be fought for, but on nobody's head.
                if (nearest > 60f && nearest < 400f)
                {
                    ground = here;
                    break;
                }
            }
            return found;
        }

        /// <summary>Open, level, dry and not on a roof. The game's ground isn't told from its houses by the layer.</summary>
        private static bool Good(Vector3 at, bool small, out Vector3 ground)
        {
            int land = LayerMask.GetMask("Terrain", "Map");
            ground = Vector3.zero;
            if (!Physics.Raycast(new Vector3(at.x, 1500f, at.z), Vector3.down, out RaycastHit hit, 2500f, land, QueryTriggerInteraction.Ignore)
                || hit.normal.y < (small ? 0.95f : 0.97f) || hit.point.y < MapSettings.currentWaterHeight + 0.5f)
                return false;
            ground = hit.point;
            float size = small ? 1.8f : 4f;
            int cliffs = 0;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward;
                if (!Physics.Raycast(ground + way * size + Vector3.up * 40f, Vector3.down, out RaycastHit there, 80f, land, QueryTriggerInteraction.Ignore) || Mathf.Abs(there.point.y - ground.y) > (small ? 0.6f : 0.9f))
                    return false;
                // A roof ends somewhere near, and it goes down there.
                if (!Physics.Raycast(ground + way * 11f + Vector3.up * 40f, Vector3.down, out there, 80f, land, QueryTriggerInteraction.Ignore) || there.point.y < ground.y - 2.6f)
                    cliffs++;
            }
            float wide = small ? 1.4f : 3.2f;
            return cliffs < 3 && !Physics.CheckBox(ground + Vector3.up * 2.9f, new Vector3(wide, 1.7f, wide), Quaternion.identity, land, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ down it comes

        private static void Drop(ServerClient server, Unit unit, Vector3 ground, float seconds)
        {
            unit.State = State.Falls;
            unit.Place = ground + Vector3.up * Rules.Middle(unit.What);
            unit.Turn = UnityEngine.Random.Range(0f, 360f);
            unit.Lands = Time.time + seconds;
            Plugin.Log.LogInfo(unit.What + " " + unit.Car.CarIndex + " falls to " + ground + ".");
            Send(server, new Message { Type = Message.Kind.Falls, Seconds = seconds, Things = new[] { unit.Thing(unit.Place) } }, byte.MaxValue);
        }

        private static void Land(ServerClient server, Unit unit)
        {
            unit.State = State.Down;
            unit.Car.UpdatePosition(unit.Place);
            unit.Car.UpdateRotation(Quaternion.Euler(0f, unit.Turn, 0f));
            unit.LastPosition = unit.Place;
            unit.MovedAt = Time.time;
            unit.Visual = UnityEngine.Object.Instantiate(server.DebugVisuals.VehicleVisualPrefab);
            (unit.Visual.GetComponent<ServerNetworkVehicle>() ?? unit.Visual.AddComponent<ServerNetworkVehicle>()).Init(unit.Car);
            Send(server, new Message { Type = Message.Kind.Down, Things = new[] { unit.Thing(unit.Place) } }, byte.MaxValue);
            // The others get it with the rest of that part of the map when coming near.
            Around(server, unit, new Message { Type = Message.Kind.Stands, Things = new[] { unit.Thing(unit.Place) } });
        }

        private static void Around(ServerClient server, Unit unit, Message m)
        {
            byte[] near = (ServerChunks.Instance.GetWatchers(unit.Car.ChunkData) ?? new List<TABGPlayerServer>()).Select(p => p.PlayerIndex).Distinct().ToArray();
            if (near.Length > 0)
                server.SendMessageToClients((EventCode)Message.EventCode, m.Write(), near, true);
        }

        private static bool Empty(TABGCarServer car)
        {
            for (int i = 0; i < car.NumberOfSeats; i++)
                if (car.GetSeat(i).Occupant != null)
                    return false;
            return true;
        }

        /// <summary>If the pilot is gone and nobody's game moves it, it would hang in the air forever.</summary>
        private static void Sink(ServerClient server, Unit unit)
        {
            Vector3 at = unit.Car.CarPosition;
            if ((at - unit.LastPosition).sqrMagnitude > 0.0004f || !Empty(unit.Car))
            {
                unit.LastPosition = at;
                unit.MovedAt = Time.time;
                return;
            }
            if (Time.time - unit.MovedAt < 2f)
                return;
            float floor = MapSettings.currentWaterHeight - Rules.Draught;
            if (Physics.Raycast(at, Vector3.down, out RaycastHit hit, 1000f, LayerMask.GetMask("Terrain", "Map"), QueryTriggerInteraction.Ignore))
                floor = Mathf.Max(floor, hit.point.y);
            floor += Rules.Middle(unit.What);
            if (at.y - floor < (unit.What == What.Btr ? 3f : 0.8f))
                return;
            at.y = Mathf.Max(floor, at.y - SinkSpeed * SinkEvery);
            unit.Car.UpdatePosition(at);
            unit.LastPosition = at;
            Around(server, unit, new Message { Type = Message.Kind.Sinks, Things = new[] { unit.Thing(at) } });
        }

        // ------------------------------------------------------------------ hits

        internal static void Hear(ServerClient server, byte sender, byte[] data)
        {
            Message m = Message.Read(data);
            GameRoom room = server.GameRoomReference;
            if (m == null || room == null)
                return;
            if (m.Type == Message.Kind.AnswerVersion)
            {
                if (m.Number != Message.Version)
                    Plugin.Log.LogWarning("Player " + sender + " has version " + m.Number + " of the vehicles, but this server needs " + Message.Version + ".");
                else if (Waiting.Remove(sender))
                    Plugin.Log.LogInfo("Player " + sender + " has the vehicles plugin.");
                return;
            }
            if (m.Type == Message.Kind.Fires || m.Type == Message.Kind.Guides || m.Type == Message.Kind.Bursts)
            {
                HearShot(server, room, sender, m);
                return;
            }
            if (m.Type != Message.Kind.Hit || room.CurrentGameState != GameState.Started || !(m.Seconds > 0f))
                return;
            Unit unit = Units.FirstOrDefault(u => u.Car.CarIndex == m.Things[0].Car);
            TABGPlayerServer by = room.FindPlayer(sender);
            if (unit == null || unit.State != State.Down || by == null)
                return;
            if (m.How == Message.Blow.Crash && by.CurrentCar != unit.Car && unit.Car.TemporaryOwner != sender)
                return;
            unit.Health -= Mathf.Min(m.Seconds, 400f) * Rules.Share(unit.What, m.How);
            unit.HullChanged = true;
            if (unit.Health <= 0f)
                BlowUp(server, unit, sender);
        }

        private sealed class Shot
        {
            internal byte By;
            internal bool Guided;
            internal float Until;
            internal Unit From;
        }

        /// <summary>The helicopters' rockets in the air, by their numbers.</summary>
        private static readonly Dictionary<byte, Shot> Flying = new Dictionary<byte, Shot>();
        private static byte _lastShot;

        /// <summary>The server counts the rockets and passes on what their owner says of them.</summary>
        private static void HearShot(ServerClient server, GameRoom room, byte sender, Message m)
        {
            if (room.CurrentGameState != GameState.Started)
                return;
            Thing said = m.Things[0];
            Shot shot;
            if (m.Type == Message.Kind.Fires)
            {
                Unit unit = Units.FirstOrDefault(u => u.Car.CarIndex == said.Car);
                TABGPlayerServer by = room.FindPlayer(sender);
                if (unit == null || unit.What != What.Helicopter || unit.State != State.Down || by == null || by.IsDead || by.CurrentCar != unit.Car || !by.IsDriving
                    || (m.Guided ? unit.Missiles : unit.Rockets) <= 0 || Vector3.Distance(new Vector3(said.X, said.Y, said.Z), unit.Car.CarPosition) > 40f)
                    return;
                if (m.Guided)
                    unit.Missiles--;
                else
                    unit.Rockets--;
                foreach (byte old in Flying.Where(f => Time.time > f.Value.Until).Select(f => f.Key).ToList())
                    Flying.Remove(old);
                shot = new Shot { By = sender, Guided = m.Guided, From = unit, Until = Time.time + (m.Guided ? Rules.MissileSeconds : Rules.RocketSeconds) + 3f };
                Flying[++_lastShot] = shot;
                m.Shot = _lastShot;
                m.Type = Message.Kind.Flies;
            }
            else if (!Flying.TryGetValue(m.Shot, out shot) || shot.By != sender)
                return;
            else if (m.Type == Message.Kind.Bursts)
            {
                Flying.Remove(m.Shot);
                m.Seconds = Mathf.Clamp(shot.Guided ? Plugin.HelicopterMissileDamage.Value : Plugin.HelicopterRocketDamage.Value, 0, 200);
            }
            m.Number = sender;
            m.Guided = shot.Guided;
            Thing told = shot.From.Thing(new Vector3(said.X, said.Y, said.Z));
            told.Turn = said.Turn;
            m.Things[0] = told;
            server.SendMessageToClients((EventCode)Message.EventCode, m.Write(), byte.MaxValue, m.Type != Message.Kind.Guides);
        }

        private static void BlowUp(ServerClient server, Unit unit, byte by)
        {
            TABGCarServer car = unit.Car;
            Vector3 at = car.CarPosition;
            unit.State = State.Gone;
            Plugin.Log.LogInfo(unit.What + " " + car.CarIndex + " is destroyed by player " + by + ".");
            byte[] watchers = (ServerChunks.Instance.GetWatchers(car.ChunkData) ?? new List<TABGPlayerServer>()).Select(p => p.PlayerIndex).ToArray();
            for (int i = 0; i < car.NumberOfSeats; i++)
            {
                TABGCarServerSeat seat = car.GetSeat(i);
                TABGPlayerServer who = seat.Occupant;
                if (who == null)
                    continue;
                seat.EjectOccupant();
                who.UpdateSeat(null, null);
                // The game's own word for getting out.
                var stream = new MemoryStream();
                using (var w = new BinaryWriter(stream))
                {
                    w.Write(who.PlayerIndex);
                    w.Write(car.CarIndex);
                    w.Write(seat.NetworkIndex);
                    w.Write((byte)SeatAction.GetOut);
                }
                server.SendMessageToClients(EventCode.SeatAccepted, stream.ToArray(), watchers.Union(new[] { who.PlayerIndex }).ToArray(), true);
            }
            car.RemoveTemporaryOwner();
            Send(server, new Message { Type = Message.Kind.Gone, Number = by, Things = new[] { unit.Thing(at) } }, byte.MaxValue);
            // On no part of the map any more, so nobody is told of it again.
            ServerChunks.Instance.RemoveVehicle(car);
            if (unit.Visual != null)
                UnityEngine.Object.Destroy(unit.Visual);
        }

        /// <summary>Nobody gets into what hasn't come down or is destroyed.</summary>
        internal static bool MayRide(byte[] request)
        {
            if (Units.Count == 0 || request == null || request.Length < 10 || request[9] != (byte)SeatAction.GetIn)
                return true;
            int car = BitConverter.ToInt32(request, 1);
            Unit unit = Units.FirstOrDefault(u => u.Car.CarIndex == car);
            return unit == null || unit.State == State.Down;
        }

        private static void Send(ServerClient server, Message m, byte to) => server.SendMessageToClients((EventCode)Message.EventCode, m.Write(), to, true);
    }

    // ---------------------------------------------------------------------- where the server's game is joined

    [HarmonyPatch(typeof(GameRoom), MethodType.Constructor, typeof(ServerClient))]
    internal static class ServerOpensRoom
    {
        private static void Prefix() => Garage.NewRoom();
    }

    [HarmonyPatch(typeof(GameRoom), "SearchForCars")]
    internal static class ServerCountsCars
    {
        private static void Postfix(GameRoom __instance, CarDatabase ___m_CarDatabase)
        {
            try
            {
                if (Garage.On)
                    Garage.Fill(__instance, ___m_CarDatabase);
            }
            catch (Exception e)
            {
                // An exception here would end the match.
                Plugin.Log.LogError("No vehicles will fall: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerSkydivingLandCommand), nameof(PlayerSkydivingLandCommand.Run))]
    internal static class PlayerLands
    {
        private static void Postfix(ServerClient world, byte sender) => Garage.Landed(world, sender);
    }

    [HarmonyPatch(typeof(RequestSeatCommand), nameof(RequestSeatCommand.Run))]
    internal static class PlayerWantsSeat
    {
        private static bool Prefix(byte[] msgData) => Garage.MayRide(msgData);
    }

    [HarmonyPatch(typeof(ServerClient), nameof(ServerClient.HandleNetorkEvent))]
    internal static class ServerHears
    {
        private static bool Prefix(ServerClient __instance, ServerPackage networkEvent)
        {
            if ((byte)networkEvent.Code != Message.EventCode)
                return true;
            try
            {
                Garage.Hear(__instance, networkEvent.SenderPlayerID, networkEvent.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(RoomInitRequestCommand), nameof(RoomInitRequestCommand.Run))]
    internal static class PlayerIsAccepted
    {
        private static void Postfix(ServerClient world, byte playerID)
        {
            if (world.GameRoomReference?.FindPlayer(playerID) != null)
                Garage.Accepted(world, playerID);
        }
    }

    [HarmonyPatch(typeof(CurrentGameWorldCommand), nameof(CurrentGameWorldCommand.Run))]
    internal static class PlayerHasLoaded
    {
        private static void Postfix(ServerClient world, byte playerID) => Garage.Loaded(world, playerID);
    }

    [HarmonyPatch(typeof(ServerClient), "Update")]
    internal static class ServerTicks
    {
        private static void Postfix(ServerClient __instance)
        {
            try
            {
                Garage.Tick(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }
    }
}
