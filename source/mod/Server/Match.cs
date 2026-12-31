using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Epic.OnlineServices.AntiCheatCommon;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    /// <summary>One match on the arena, whatever its mode. Lives on the server's object, so a new match starts clean.</summary>
    internal sealed class Match : MonoBehaviour
    {
        // The player's position is the hips, about 0.94 m over the feet.
        private const float HipsOverGround = 1.05f;
        // Counted from when the player's game has loaded: it can't answer while loading.
        private const float HelloTimeout = 10f;

        internal static Match Current;

        internal GameRoom Room => _server.GameRoomReference;
        internal bool Running { get; private set; }
        internal MatchState State;

        private ServerClient _server;
        internal ILayout Map { get; private set; }
        private ArenaConfig _config;
        private Choice _choice;
        private Mode _mode;
        private LootTable _loot;
        private float _startedAt, _nextState, _nextCount;
        private readonly HashSet<int> _opened = new HashSet<int>();
        private readonly Dictionary<TABGPlayerServer, int> _pedestals = new Dictionary<TABGPlayerServer, int>();
        private readonly Queue<int> _freePedestals = new Queue<int>();
        private readonly HashSet<TABGPlayerServer> _placed = new HashSet<TABGPlayerServer>();
        // Players who are getting the map from here, and when they last asked for a piece.
        private readonly Dictionary<byte, float> _fetching = new Dictionary<byte, float>();
        private const float FetchTimeout = 30f, LongestHold = 90f;
        private byte[] _mapFile;
        private float _held;
        private readonly Dictionary<byte, float> _waitingForHello = new Dictionary<byte, float>();

        internal void Init(ServerClient server, ArenaConfig config, ILayout layout, Choice choice)
        {
            if (Current != null)
                Destroy(Current);
            _server = server;
            _config = config;
            _choice = choice;
            Map = layout;
            _mode = Mode.Of(config.Mode, this);
            State = _mode.Lobby;
            Current = this;
            FindTheFloors();
            ServerPlugin.Log.LogInfo("Mode " + _config.Mode + ", map " + _config.Map + " is ready: " + Map.Loot.Count + " loot spots, " + Map.Chests.Count + " chests.");
        }

        private void OnDestroy()
        {
            if (Current == this)
                Current = null;
        }

        private Vector3 World(V3 p) => new Vector3(_config.Centre.X + p.X, _config.Centre.Y + p.Y, _config.Centre.Z + p.Z);

        // ------------------------------------------------------------------ players

        internal void PlayerAccepted(byte player)
        {
            _waitingForHello[player] = float.MaxValue;
            _fetching.Remove(player);
            Send(Protocol.WriteConfig(_config), player);
            Send(Protocol.WriteState(State), player);
            if (_opened.Count > 0)
                Send(Protocol.WriteChests(Protocol.Opened, _opened), player);
        }

        internal void Message(byte sender, byte[] data)
        {
            if (Protocol.TryReadOpen(data, out int chest))
            {
                OpenChest(sender, chest);
                return;
            }
            if (Protocol.TryReadWant(data, out ulong hash, out int piece))
            {
                GivePiece(sender, hash, piece);
                return;
            }
            if (data.Length < 2 || data[0] != Protocol.Hello)
                return;
            if (data[1] == Protocol.Version && data.Length > 2 && data[2] == 0)
            {
                ServerPlugin.Log.LogWarning("Player " + sender + " has no map " + _config.Map + ", or another version of it.");
                return;
            }
            if (data[1] != Protocol.Version)
            {
                ServerPlugin.Log.LogWarning("Player " + sender + " has version " + data[1] + " of the client mod, but this server needs " + Protocol.Version + ".");
                return;
            }
            if (_waitingForHello.Remove(sender))
                ServerPlugin.Log.LogInfo("Player " + sender + " has the client mod.");
            if (_fetching.Remove(sender))
            {
                ServerPlugin.Log.LogInfo("Player " + sender + " has got the map.");
                // Whoever is still loading the game is placed when that is done.
                TABGPlayerServer player = Room.FindPlayer(sender);
                if (player != null && player.Inited && player.PlayerObject != null)
                    PlaceLate(sender, 5f);
            }
        }

        private bool Fetching(byte player) => _fetching.TryGetValue(player, out float at) && Time.unscaledTime - at < FetchTimeout;

        private void GivePiece(byte player, ulong hash, int piece)
        {
            if (_mapFile == null && Map is MapSpots spots)
            {
                // Maps with textures of their own come from the host's CS2; everyone makes those from their own copy of it.
                _mapFile = spots.Textured ? new byte[0] : MapFile.Bytes(_config.Map);
                if (_mapFile.Length > 0 && MapFile.Hash(_mapFile) != _config.Hash)
                {
                    ServerPlugin.Log.LogWarning("The file of the map " + _config.Map + " was changed during the match, so it can't be sent.");
                    _mapFile = new byte[0];
                }
            }
            byte[] file = hash == _config.Hash && _mapFile != null && _mapFile.Length > 0 ? _mapFile : null;
            if (file == null)
                _fetching.Remove(player);
            else if ((long)piece * MapDownload.Piece >= file.Length)
                return;
            else
            {
                if (!_fetching.ContainsKey(player))
                    ServerPlugin.Log.LogInfo("Sending the map to player " + player + ", " + file.Length / 1024 + " KB.");
                _fetching[player] = Time.unscaledTime;
            }
            Send(Protocol.WritePiece(hash, file, piece), player);
        }

        /// <summary>The last seconds before the start wait for those who are still getting the map, but not forever.</summary>
        internal bool HoldCountdown()
        {
            if (Room.GetCountdownTick() > 3f || _held > LongestHold || !Room.Players.Any(p => Fetching(p.PlayerIndex)))
                return false;
            if (_held == 0f)
                ServerPlugin.Log.LogInfo("The start waits for a player who is still getting the map.");
            _held += Time.unscaledDeltaTime;
            return true;
        }

        private void KickThoseWithoutTheMod()
        {
            foreach (byte index in _waitingForHello.Where(w => Time.unscaledTime > w.Value && !Fetching(w.Key)).Select(w => w.Key).ToList())
            {
                _waitingForHello.Remove(index);
                TABGPlayerServer player = Room.FindPlayer(index);
                if (player == null || player.Bot)
                    continue;
                ServerPlugin.Log.LogWarning(player.PlayerName + " doesn't have the client mod (or has another version).");
                if (ServerPlugin.KickWithoutMod.Value)
                    PlayerKickCommand.Run(player, _server, default(KickReason));
            }
        }

        /// <summary>Someone's game finished loading after the match had begun.</summary>
        internal void PlayerLoaded(byte index)
        {
            if (_waitingForHello.ContainsKey(index))
                _waitingForHello[index] = Time.unscaledTime + HelloTimeout;
            if (!Fetching(index))
                PlaceLate(index, 2f);
        }

        private void PlaceLate(byte index, float wait)
        {
            TABGPlayerServer player = Room.FindPlayer(index);
            if (!Running || player == null || _placed.Contains(player))
                return;
            _server.WaitThenDoAction(wait, () =>
            {
                if (this == null || !Room.Players.Contains(player) || player.IsDead || !_placed.Add(player))
                    return;
                player.Dropped();
                RespawnEntityCommand.Run(_server, player);
                _server.ForceChunkEntry(player);
            });
        }

        internal SpawnPointWrapper SpawnPoint(TABGPlayerServer player)
        {
            if (!_pedestals.TryGetValue(player, out int i))
            {
                i = _freePedestals.Count > 0 ? _freePedestals.Dequeue() : UnityEngine.Random.Range(0, Map.Starts.Count);
                _pedestals[player] = i;
            }
            V3 start = Map.Starts[i];
            return new SpawnPointWrapper(World(start) + Vector3.up * HipsOverGround, Mathf.Repeat(_mode.Facing(start), 360f));
        }

        private void AssignPlaces(List<TABGPlayerServer> players)
        {
            var random = new System.Random();
            var order = players.GroupBy(p => p.GroupIndex).OrderBy(g => random.Next()).SelectMany(g => g).ToList();
            List<int> places = _mode.Places(order, random);
            for (int k = 0; k < places.Count; k++)
                _pedestals[order[k]] = places[k];
            foreach (int i in Enumerable.Range(0, Map.Starts.Count).Except(places).OrderBy(x => random.Next()))
                _freePedestals.Enqueue(i);
        }

        // ------------------------------------------------------------------ the match

        internal void Begin()
        {
            if (Running)
                return;
            _server.ClosePhotonRoom();
            AccessTools.Method(typeof(GameRoom), "ValidatePlayerObjects").Invoke(Room, null);

            // Players whose game is still loading are placed when it has loaded.
            List<TABGPlayerServer> players = Room.Players.Where(p => p.Inited && p.PlayerObject != null && !Fetching(p.PlayerIndex)).ToList();
            AssignPlaces(players);
            Running = true;
            MapChooser.Remember(_choice);
            _startedAt = Time.unscaledTime;
            State = _mode.At(0f);
            Broadcast();

            try
            {
                _loot = new LootTable(ServerPlugin.Weapons.Value);
                int items = 0;
                foreach (LootSpot spot in _mode.Loot(new System.Random()))
                    items += PlaceLoot(spot);
                ServerPlugin.Log.LogInfo("Placed " + items + " items.");
            }
            catch (Exception e)
            {
                ServerPlugin.Log.LogError("The loot could not be placed: " + e);
            }

            Room.ChangeGameState(GameState.Started);
            _server.SendGameStateChanged(GameState.Started);
            foreach (TABGPlayerServer player in players)
            {
                player.Dropped();
                _placed.Add(player);
            }
            // The server notices within half a second that they changed place, and sends them the loot there.
            RespawnEntityCommand.Run(_server, players);
            ServerPlugin.Log.LogInfo("The match begins with " + players.Count + " players.");
            _server.WaitThenDoAction(1f, () => Room.CheckGameState());
        }

        private void Update()
        {
            if (_server == null || Room == null)
                return;
            KickThoseWithoutTheMod();
            if (!Running || Room.CurrentGameState != GameState.Started)
                return;

            float seconds = Time.unscaledTime - _startedAt;
            State = _mode.At(seconds);
            if (Time.unscaledTime >= _nextState)
            {
                _nextState = Time.unscaledTime + 0.5f;
                Broadcast();
            }
            if (Time.unscaledTime >= _nextCount)
            {
                _nextCount = Time.unscaledTime + 1f;
                CountTheTeams(seconds);
            }
            _mode.Tick(seconds);
        }

        /// <summary>Those outside the zone lose this much health.</summary>
        internal void HurtThoseOutside(float damage)
        {
            foreach (TABGPlayerServer player in Room.Players.ToList())
            {
                if (player.IsDead || player.Bot || !_placed.Contains(player))
                    continue;
                float dx = player.PlayerPosition.x - _config.Centre.X, dz = player.PlayerPosition.z - _config.Centre.Z;
                if (dx * dx + dz * dz <= State.Radius * State.Radius)
                    continue;
                // Someone who last hurt themselves, by a fall for example, would do so again as far as their game knows: it
                // expects to have noticed that damage already and ignores it, and heals them the next time it can.
                if (player.LastAttacker == player.PlayerIndex)
                    player.UpdateLastAttacker(byte.MaxValue);
                try
                {
                    player.UpdateHealth(Mathf.Max(0f, player.Health - damage));
                    _server.DamagePlayer(player);
                    if (player.Health <= 0f)
                        _server.KillPlayer(player);
                }
                catch (Exception e)
                {
                    // The others outside still have to be hurt.
                    ServerPlugin.Log.LogError("The zone couldn't hurt player " + player.PlayerIndex + ": " + e);
                }
            }
        }

        // ------------------------------------------------------------------ coming back

        private const float RespawnAfter = 6f;
        private readonly Dictionary<TABGPlayerServer, int> _respawned = new Dictionary<TABGPlayerServer, int>();
        private readonly HashSet<TABGPlayerServer> _comingBack = new HashSet<TABGPlayerServer>();

        /// <summary>Someone in the match who can still fight.</summary>
        internal bool Lives(TABGPlayerServer player) => !player.IsDead && !player.Disconnected && (player.Bot || _placed.Contains(player)) && Room.Players.Contains(player);

        internal bool WaitsToComeBack(TABGPlayerServer player) => _comingBack.Contains(player);

        /// <summary>Whether this player, who is dying now, has a life left.</summary>
        internal bool WillComeBack(TABGPlayerServer player)
        {
            _respawned.TryGetValue(player, out int before);
            return Running && Room.CurrentGameState == GameState.Started && !_comingBack.Contains(player) && before < _mode.Respawns && !player.Bot && !player.Disconnected;
        }

        /// <summary>How many other teams are still in the match.</summary>
        internal int TeamsLeftWithout(byte group) => Running
            ? Room.Players.Where(Lives).Concat(_comingBack).Select(p => p.GroupIndex).Where(g => g != group).Distinct().Count() : 0;

        // Teams with nobody left to fight, and since when.
        private readonly Dictionary<TeamStanding, float> _empty = new Dictionary<TeamStanding, float>();
        private const float LongestLoading = 90f;

        /// <summary>
        /// The game ends a match when one team is left on its list. A team stays there for ever if its players never got
        /// into the match or vanished in an unusual way, and then nobody wins. Such teams are taken off here.
        /// </summary>
        private void CountTheTeams(float seconds)
        {
            foreach (TeamStanding team in Room.CurrentGameStats.GetAllTeams().ToList())
            {
                if (team.PlayersInTeam.Any(p => Lives(p) || _comingBack.Contains(p)
                    || !p.IsDead && !p.Disconnected && !_placed.Contains(p) && Room.Players.Contains(p) && (seconds < LongestLoading || Fetching(p.PlayerIndex))))
                {
                    _empty.Remove(team);
                    continue;
                }
                if (!_empty.TryGetValue(team, out float since))
                    _empty[team] = since = Time.unscaledTime;
                // Whoever lost the connection may be back soon.
                bool away = team.PlayersInTeam.Any(p => p.Disconnected && !p.IsDead);
                if (Time.unscaledTime - since < (away ? 30f : 3f))
                    continue;
                _empty.Remove(team);
                ServerPlugin.Log.LogWarning("Team " + team.TeamIndex + " has nobody left in the match, so it doesn't count any more: "
                    + string.Join(", ", team.PlayersInTeam.Select(p => "player " + p.PlayerIndex + (p.IsDead ? " dead" : p.Disconnected ? " disconnected" : " never came in"))) + ".");
                List<TeamStanding> teams = Room.CurrentGameStats.GetAllTeams();
                byte placement = (byte)teams.Count;
                List<TABGPlayerServer> stuck = team.PlayersInTeam.Where(p => !p.IsDead && !p.Disconnected).ToList();
                teams.Remove(team);
                _server.SendTeamPlacement(team.TeamIndex, placement);
                foreach (TABGPlayerServer player in stuck.Where(Room.Players.Contains))
                    PlayerKickCommand.Run(player, _server, default(KickReason));
                Room.CheckGameState();
                // That may have ended the match.
                if (Room.CurrentGameState != GameState.Started)
                    return;
            }
        }

        /// <summary>Someone died. True: their team is still in the match, because they or a teammate come back.</summary>
        internal bool Died(TABGPlayerServer player)
        {
            if (!Running || Room.CurrentGameState != GameState.Started)
                return false;
            if (WillComeBack(player))
            {
                _respawned.TryGetValue(player, out int before);
                int left = _mode.Respawns - before - 1;
                _respawned[player] = before + 1;
                _comingBack.Add(player);
                Send(new[] { Protocol.ComingBack, (byte)RespawnAfter, (byte)left }, player.PlayerIndex);
                _server.WaitThenDoAction(RespawnAfter, () => ComeBack(player));
            }
            // A teammate who lies on the ground counts as beaten for the game, but may still have a life left.
            return _comingBack.Any(p => p.GroupIndex == player.GroupIndex) || Room.Players.Any(p => p != player && p.GroupIndex == player.GroupIndex && !p.IsDead && WillComeBack(p));
        }

        internal void Left(TABGPlayerServer player) => _comingBack.Remove(player);

        private void ComeBack(TABGPlayerServer player)
        {
            if (this == null || !_comingBack.Remove(player) || Room.CurrentGameState != GameState.Started)
                return;
            if (player.PlayerObject == null)
            {
                ServerPlugin.Log.LogWarning("Player " + player.PlayerIndex + " can't come back: the server has no body for them.");
                return;
            }
            PutOnTheMap(player);
        }

        /// <summary>Gives someone who is dead a new body at a random free place.</summary>
        internal void PutOnTheMap(TABGPlayerServer player)
        {
            Revival.PutOnTheLists(Room, player);
            List<V3> others = Room.Players.Where(p => p != player && !p.IsDead)
                .Select(p => new V3(p.PlayerPosition.x - _config.Centre.X, p.PlayerPosition.y - _config.Centre.Y, p.PlayerPosition.z - _config.Centre.Z)).ToList();
            V3 place = Scatter.Respawn(Map, State, others, new System.Random());
            RespawnEntityCommand.Run(_server, player, World(place) + Vector3.up * HipsOverGround);
            ServerPlugin.Log.LogInfo("Player " + player.PlayerIndex + " comes back at " + place.X.ToString("0") + ", " + place.Y.ToString("0") + ", " + place.Z.ToString("0") + ".");
        }

        internal bool WasPlaced(TABGPlayerServer player) => _placed.Contains(player);

        // Looked for while players gather: it takes a second or two.
        private Task<Floors> _floors;

        private void FindTheFloors()
        {
            // Not on converted CS2 maps, whose floors aren't made of blocks.
            string id = _config.Map;
            if (Map is MapSpots spots ? !spots.Textured && spots.Style == MapStyle.HungerGames : Map is Arena)
                _floors = Task.Run(() => Map is Arena arena ? Floors.Of(arena) : Floors.Of(MapMesh.Load(id)));
        }

        /// <summary>Random open places inside the zone, on the ground.</summary>
        internal List<Vector3> FreePlaces(int count)
        {
            if (_floors == null)
                return new List<Vector3>();
            return _floors.Result.Pick(count, State.Radius - 4f, new System.Random()).Select(World).ToList();
        }

        private void Broadcast() => Send(Protocol.WriteState(State), byte.MaxValue);

        private void Send(byte[] data, byte to) => _server.SendMessageToClients((EventCode)Protocol.EventCode, data, to, true);

        // ------------------------------------------------------------------ loot

        /// <summary>Closes these chests again, with new things in them.</summary>
        internal void Refill(List<int> chests)
        {
            List<int> open = chests.Where(_opened.Remove).ToList();
            ServerPlugin.Log.LogInfo("New things in the middle: " + open.Count + " of " + chests.Count + " chests were open.");
            if (open.Count > 0)
                Send(Protocol.WriteChests(Protocol.Closed, open), byte.MaxValue);
        }

        /// <summary>What is in a chest is decided and put on the map only now, so nobody can know or take it earlier.</summary>
        private void OpenChest(byte sender, int index)
        {
            TABGPlayerServer player = Room.FindPlayer(sender);
            if (index >= Map.Chests.Count || _opened.Contains(index))
                return;
            ChestSpot chest = Map.Chests[index];
            // The position the server knows is a little behind; players reach about 3.6 m.
            float distance = player == null ? 0f : Vector3.Distance(player.PlayerPosition, World(chest.At));
            string refused = !Running || State.Phase == Phase.Lobby || State.Phase == Phase.Freeze ? "the match hasn't begun"
                : _loot == null ? "there is no loot list" : player == null || player.IsDead ? "the player isn't alive"
                : distance > 8f ? "the player is " + distance.ToString("0.0") + " m away" : null;
            ServerPlugin.Log.LogInfo("Player " + sender + (refused == null ? " opens chest " + index + "." : " can't open chest " + index + ": " + refused + "."));
            if (refused != null)
                return;
            _opened.Add(index);
            Send(Protocol.WriteChests(Protocol.Opened, new[] { index }), byte.MaxValue);
            // Things fall out side by side in front of the chest.
            bool eastOrWest = Math.Abs(chest.Out.X - chest.At.X) > Math.Abs(chest.Out.Z - chest.At.Z);
            V3 along = eastOrWest ? new V3(0, 0, 1) : new V3(1, 0, 0), away = eastOrWest ? new V3(1, 0, 0) : new V3(0, 0, 1);
            int items = Mathf.Clamp(ServerPlugin.ChestItems.Value, 1, 8), n = 0;
            for (int i = 0; i < items; i++)
                foreach (Drop drop in _loot.Roll(chest.Centre ? Tier.Cornucopia : Tier.Chest, i == 0))
                {
                    V3 at = chest.Out + along * ((n % 3 - 1) * 0.35f) + away * ((n / 3 % 2 - 0.5f) * 0.3f);
                    DropNow(drop, World(at) + Vector3.up * (0.05f * n), player);
                    n++;
                }
        }

        private void DropNow(Drop drop, Vector3 at, TABGPlayerServer near)
        {
            int index = Room.GetNewWeaponIndex();
            ItemManipulation.SpawnItemDrop(_server, Room, index, drop.Item.m_itemIndex, drop.Quantity, at);
            if (drop.Item.NetworkSyncThis)
                Room.AddNewProjectileSyncIndex(index);
            // Whoever is far away gets it later, together with the rest of that part of the map.
            List<TABGPlayerServer> watchers = ServerChunks.Instance.GetWatchers(near.ChunkData);
            byte[] message = ItemDropMessage(index, drop, at);
            if (watchers == null)
                _server.SendMessageToClients(EventCode.ItemDrop, message, byte.MaxValue, true);
            else
                _server.SendMessageToClients(EventCode.ItemDrop, message, watchers.Select(w => w.PlayerIndex).ToArray(), true);
        }

        private int PlaceLoot(LootSpot spot)
        {
            int count = 0;
            float turn = UnityEngine.Random.Range(0f, 360f);
            List<Drop> drops = _loot.Roll(spot.Tier);
            // Chests that can't be opened, on the round island, show what they have on their lid.
            if (spot.Tier == Tier.Chest)
                drops.AddRange(_loot.Roll(spot.Tier));
            foreach (Drop drop in drops)
            {
                V3 at = spot.At;
                if (count > 0)
                {
                    // The rest of a set (ammunition, mostly) lies next to it.
                    Vector3 side = Quaternion.Euler(0f, turn + count * 120f, 0f) * Vector3.forward * 0.4f;
                    at = new V3(at.X + side.x, at.Y, at.Z + side.z);
                }
                int index = Room.GetNewWeaponIndex();
                ItemManipulation.SpawnItemDrop(_server, Room, index, drop.Item.m_itemIndex, drop.Quantity, World(at));
                if (drop.Item.NetworkSyncThis)
                    Room.AddNewProjectileSyncIndex(index);
                count++;
            }
            return count;
        }

        private static byte[] ItemDropMessage(int index, Drop drop, Vector3 at)
        {
            var stream = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(stream))
            {
                w.Write(index); w.Write(drop.Item.m_itemIndex); w.Write(drop.Quantity);
                w.Write(at.x); w.Write(at.y); w.Write(at.z);
            }
            return stream.ToArray();
        }
    }
}
