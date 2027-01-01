using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Client
{
    /// <summary>
    /// Builds the arena and shows the countdown, but only on a server that announces it has the mod.
    /// Everywhere else it does nothing.
    /// </summary>
    [BepInPlugin("hungergames.client", "Hunger Games", "3.28.1")]
    public sealed class ClientPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ArenaConfig? Arena_;
        internal static MatchState State;
        internal static float StateAt;
        internal static string Problem, MapTitle;
        /// <summary>The server's map on its way here, if it was missing.</summary>
        private static MapDownload _download;
        private static string FetchedFolder => System.IO.Path.Combine(Paths.CachePath, MapFile.FolderName);
        internal static ModeInfo Mode;
        private static float _problemUntil;
        /// <summary>Which texture pack the player wants.</summary>
        internal static BepInEx.Configuration.ConfigEntry<string> Pack;
        internal static BepInEx.Configuration.ConfigEntry<float> Snow;
        internal static BepInEx.Configuration.ConfigEntry<bool> SnowCoverOn;

        /// <summary>The map from Minecraft and where it is, while it stands.</summary>
        internal static MapMesh Map;
        internal static Vector3 Centre;

        private readonly Climbing _climbing = new Climbing();
        private ArenaView _view;
        private readonly Hud _hud = new Hud();
        private readonly MapScreen _screen = new MapScreen();
        /// <summary>The chests of the arena that stands, or null.</summary>
        internal static System.Collections.Generic.List<ChestSpot> ChestSpots;

        private void Awake()
        {
            Log = Logger;
            Pack = Config.Bind("Textures", "Pack", "", "Файл текстурпака Minecraft (Java) у папці BepInEx/plugins/" + TexturePack.FolderName + ". Порожньо: твій власний .zip із цієї папки, а якщо його немає, то той, що йде з модом. none: без пака, мод малює сам.");
            Snow = Config.Bind("Winter", "Snowfall", 1f, "Скільки снігу падає: 1 звичайно, 0.5 менше, 0 вимкнено (для слабких комп'ютерів), найбільше 2.");
            SnowCoverOn = Config.Bind("Winter", "SnowCover", true, "Сніг на землі, дахах і деревах великої карти гри. false: вимкнути, якщо гра гальмує.");
            MapFile.Folder = System.IO.Path.Combine(Paths.PluginPath, MapFile.FolderName);
            var harmony = new Harmony("hungergames.client");
            foreach (System.Type type in Assembly.GetExecutingAssembly().GetTypes())
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (System.Exception e) when (type.GetCustomAttribute<CanDoWithoutAttribute>() != null)
                {
                    Logger.LogWarning(type.GetCustomAttribute<CanDoWithoutAttribute>().What + " is off: " + e.Message);
                }
            Cameras.Start();
            Logger.LogInfo("Hunger Games client mod is ready.");
        }

        internal static bool InMatch => Arena_ != null && PhotonServerHandler.instance != null;

        internal static void Forget()
        {
            Arena_ = null;
            Problem = null;
            _download = null;
            State = default(MatchState);
            Watch.Anyone = false;
        }

        private static void Say(string problem)
        {
            _problemUntil = Time.unscaledTime + 60f;
            Problem = problem;
        }

        private static void Send(byte[] data) => ServerConnector.Instance.SendMessageToServer((EventCode)Protocol.EventCode, data, true);

        private static bool HaveMap(ArenaConfig config)
        {
            try
            {
                return config.Map == MapFile.Island || MapFile.Use(config.Map, config.Hash, FetchedFolder);
            }
            catch (System.Exception e)
            {
                Log.LogError(e);
                return false;
            }
        }

        internal static void Receive(byte[] data)
        {
            if (Protocol.TryReadConfig(data, out ArenaConfig config, out byte version))
            {
                _download = null;
                if (version != Protocol.Version)
                {
                    // The answer carries our version, so the server knows too.
                    Send(Protocol.WriteHello(false));
                    Say("Мод Hunger Games має іншу версію, ніж на сервері. Онови мод.");
                    Log.LogError("The server has version " + version + " of the mod, this is " + Protocol.Version + ".");
                    return;
                }
                if (HaveMap(config))
                {
                    Play(config);
                    return;
                }
                Arena_ = null;
                Log.LogInfo("The map " + config.Map + " is missing here or differs from the server's. Asking the server for it.");
                Send(Protocol.WriteHello(false));
                _download = new MapDownload(config, Time.unscaledTime, Send);
            }
            else if (_download != null && data.Length > 0 && data[0] == Protocol.MapPiece)
            {
                byte[] file = _download.Take(data, Time.unscaledTime);
                if (file == null)
                    return;
                config = _download.Config;
                _download = null;
                MapFile.Keep(config.Map, config.Hash, FetchedFolder, file);
                Log.LogInfo("The map " + config.Map + " has arrived, " + file.Length / 1024 + " KB.");
                if (HaveMap(config))
                    Play(config);
                else
                    Say("Не вдалося зберегти карту " + config.Map + " із сервера.");
            }
            else if (data.Length > 0 && data.Length < 3 && data[0] == Protocol.Watching)
                // A second byte of 0: the player is in the match again.
                Watch.Anyone = data.Length == 1 || data[1] != 0;
            else if (data.Length == 3 && data[0] == Protocol.ComingBack)
            {
                Hud.Tell("Відродження за " + data[1] + " с." + (data[2] == 0 ? " Воно останнє" : " Потім лишиться ще " + data[2]));
            }
            else if (Protocol.TryReadChests(data, Chests.Opened))
            {
                // The chests themselves look at the list. Only those in the middle ever close again.
                if (data[0] == Protocol.Closed)
                    Hud.Tell("Скрині в центрі оновилися");
            }
            else if (Protocol.TryReadState(data, out MatchState state))
            {
                State = state;
                StateAt = Time.unscaledTime;
            }
        }

        /// <summary>The map is here: get ready and tell the server.</summary>
        private static void Play(ArenaConfig config)
        {
            MapSpots spots;
            try
            {
                spots = config.Map == MapFile.Island ? null : MapSpots.Load(config.Map);
            }
            catch (System.Exception e)
            {
                Log.LogError(e);
                Send(Protocol.WriteHello(false));
                Say("Не вдалося прочитати карту " + config.Map + ". Онови мод.");
                return;
            }
            Arena_ = config;
            Chests.Opened.Clear();
            MapTitle = spots == null ? "Кругла арена" : spots.Title;
            Mode = ModeInfo.Find(config.Mode) ?? ModeInfo.All[0];
            Log.LogInfo("This server plays " + config.Mode + " on the map " + config.Map + ", seed " + config.Seed + ".");
            Send(Protocol.WriteHello(true));
        }

        private static void ContinueDownload()
        {
            if (_download == null)
                return;
            _download.Tick(Time.unscaledTime);
            if (!_download.Failed)
                return;
            string map = _download.Config.Map;
            Log.LogError("The map " + map + " didn't come" + (_download.Refused ? ": the server doesn't send this one." : "."));
            Say(_download.Refused ? "У тебе немає карти " + map + " або вона іншої версії. Карту з CS2 кожен робить зі своєї гри."
                : "Не вдалося отримати карту " + map + " із сервера. Зайди ще раз.");
            _download = null;
        }

        private void FixedUpdate()
        {
            Cameras.Restore();
            if (Map != null && InMatch && State.Phase != Phase.Lobby)
                _climbing.FixedUpdate(Map, Centre);
        }

        private void Update()
        {
            ContinueDownload();
            Cameras.Update();
            WinterMap.Tick();
            _screen.Update(_view?.Overview);
            if (!InMatch)
            {
                Chests.LookedAt = -1;
                Map = null;
                ChestSpots = null;
                _screen.Forget();
                if (_view != null)
                {
                    _view.Destroy();
                    _view = null;
                }
                return;
            }
            // A new match is a new scene, which takes the old arena with it.
            if (_view != null && (!_view.Alive || _view.Config.Map != Arena_.Value.Map || _view.Config.Mode != Arena_.Value.Mode || _view.Config.Hash != Arena_.Value.Hash || _view.Config.Seed != Arena_.Value.Seed))
            {
                _view.Destroy();
                _view = null;
            }
            if (_view == null)
                _view = new ArenaView(Arena_.Value);
            _view.Update(State);
            Map = _view.Map;
            Centre = new Vector3(Arena_.Value.Centre.X, Arena_.Value.Centre.Y, Arena_.Value.Centre.Z);
            ChestSpots = _view.Chests;
            if (MapScreen.Open)
                Chests.LookedAt = -1;
            else
                Chests.Look(ChestSpots, Centre);
            if (_view.Failed)
            {
                Problem = "Карту не вдалося побудувати (" + _view.Error + "). Надішліть файл " + System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log");
                _problemUntil = Time.unscaledTime + 5f;
            }
        }

        private void OnGUI()
        {
            if (Problem != null && Time.unscaledTime > _problemUntil)
                Problem = null;
            if (InMatch)
                _screen.Draw(_view?.Overview);
            if (InMatch && Problem == null)
                _hud.Chest();
            _hud.Watching();
            if (_download != null)
                _hud.Download(_download.Config.Map, _download.Progress);
            else if (Problem != null || InMatch)
                _hud.Draw(Problem, State, Mathf.Max(0f, State.SecondsLeft - (Time.unscaledTime - StateAt)));
        }
    }

    /// <summary>A patch that the client's game may have no place for. The rest of the mod works without it.</summary>
    [System.AttributeUsage(System.AttributeTargets.Class)]
    internal sealed class CanDoWithoutAttribute : System.Attribute
    {
        internal readonly string What;
        internal CanDoWithoutAttribute(string what) => What = what;
    }

    [HarmonyPatch(typeof(ServerConnector), "OnEvent")]
    internal static class MessagesFromServer
    {
        private static bool Prefix(ClientPackage clientPackage)
        {
            if ((byte)clientPackage.Code != Protocol.EventCode)
                return true;
            try
            {
                ClientPlugin.Receive(clientPackage.Buffer);
            }
            catch (System.Exception e)
            {
                ClientPlugin.Log.LogError(e);
            }
            return false;
        }
    }

    /// <summary>Joining a server: whatever the last one said is over.</summary>
    [HarmonyPatch(typeof(ServerConnector), "SendInitRequest")]
    internal static class JoiningServer
    {
        private static void Prefix() => ClientPlugin.Forget();
    }

    /// <summary>The game's own ring isn't used, so its countdown would only confuse.</summary>
    [HarmonyPatch(typeof(GameUIHandler), "Start")]
    internal static class HideRingText
    {
        private static void Postfix(GameUIHandler __instance)
        {
            if (ClientPlugin.Arena_ == null)
                return;
            var text = AccessTools.Field(typeof(GameUIHandler), "m_RingProgressTextObject")?.GetValue(__instance) as GameObject;
            if (text != null)
                text.SetActive(false);
        }
    }

    /// <summary>
    /// Lifts players who fell through the island's ground. On the arena, whose ground is thin and whose
    /// centre is far from the island, it could only do harm.
    /// </summary>
    [HarmonyPatch(typeof(UnderMapFix), "Update")]
    internal static class NoLifting
    {
        private static bool Prefix() => !(ClientPlugin.InMatch && ClientPlugin.State.Phase != Phase.Lobby);
    }
}
