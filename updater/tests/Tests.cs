// Runs the installer against made-up Steam, game and server folders and a local web folder:
//   mono Tests.exe <empty work folder> <publish.py>
// It needs python3, and the internet for BepInEx. TABG-Server-Installer is not run: a stand-in copies the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using HungerGames.Updater;

internal static class Tests
{
    private static string _work, _publish, _web;
    private static readonly List<string> Requests = new List<string>();

    /// <summary>Copies the game like the tool does: a file that is there with the same size is kept.</summary>
    private sealed class TestCopy : ModdedCopy
    {
        private readonly string _game;
        public int Runs;
        public TestCopy(Downloader d, string tools, string folder, string game) : base(d, tools, folder) { _game = game; }

        public override void Make(string game, Action<string> log)
        {
            if (Directory.Exists(Folder))
                DropOutdated(new DirectoryInfo(game), Folder);
            Runs++;
            Copy(_game, Folder);
            Directory.CreateDirectory(Path.Combine(Folder, "BepInEx", "core"));
            File.WriteAllText(Path.Combine(Folder, "BepInEx", "core", "BepInEx.Preloader.dll"), "x");
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from))
            {
                string mine = Path.Combine(to, Path.GetFileName(f));
                if (!File.Exists(mine) || new FileInfo(mine).Length != new FileInfo(f).Length)
                    File.Copy(f, mine, true);
            }
            foreach (string d in Directory.GetDirectories(from))
                Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }
    }

    private static void Run(string program, string arguments)
    {
        using (Process p = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false }))
        {
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new Exception(program + " " + arguments + " failed");
        }
    }

    private static string P(string path) => Path.Combine(_work, path);

    private static void Put(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(P(path)));
        File.WriteAllText(P(path), text);
    }

    private static void Is(string what, bool ok)
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
        if (!ok)
            Environment.ExitCode = 1;
    }

    private static string Text(string path) => File.Exists(P(path)) ? File.ReadAllText(P(path)) : null;

    private static string Fails(Action action)
    {
        try { action(); return null; }
        catch (UserException e) { return e.Message; }
    }

    private static void Main(string[] args)
    {
        _work = Path.GetFullPath(args[0]);
        _publish = Path.GetFullPath(args[1]);
        _web = P("web");
        const string game = "library/steamapps/common/TotallyAccurateBattlegrounds/";
        const string server = "library/steamapps/common/TotallyAccurateBattlegroundsDedicatedServer/";
        const string copy = "appdata/tabg/client/", plugins = "BepInEx/plugins/", maps = "BepInEx/plugins/HungerGames.Maps/";

        Put("steam/steamapps/libraryfolders.vdf", "\"libraryfolders\" { \"0\" {\n \"path\"\t\t\"" + P("steam") + "\"\n } \"1\" {\n \"path\"\t\t\"" + P("library") + "\"\n } }");
        Put("library/steamapps/appmanifest_823130.acf", "\"AppState\" { \"buildid\"\t\t\"100\" }");
        Put(game + "TotallyAccurateBattlegrounds.exe", "game");
        Put(game + "TotallyAccurateBattlegrounds_Data/Managed/Assembly-CSharp.dll", "code v1");
        Put(server + "TABG.exe", "server");
        Put(server + "TABG_Data/x", "x");
        Put(server + "game_settings.txt", "ServerName=Mine\nAntiCheat=false\n");

        var listener = new HttpListener();
        listener.Prefixes.Add("http://127.0.0.1:18080/");
        listener.Start();
        Task.Run(() =>
        {
            while (true)
            {
                HttpListenerContext c = listener.GetContext();
                string name = c.Request.Url.AbsolutePath.TrimStart('/');
                lock (Requests) Requests.Add(name);
                string file = Path.Combine(_web, name);
                if (File.Exists(file))
                {
                    byte[] data = File.ReadAllBytes(file);
                    c.Response.ContentLength64 = data.Length;
                    c.Response.OutputStream.Write(data, 0, data.Length);
                }
                else
                    c.Response.StatusCode = 404;
                c.Response.Close();
            }
        });

        var steam = new Steam(P("steam"));
        TestCopy last = null;
        Installer New(bool host)
        {
            Settings s = Settings.Load(P("settings"));
            s.Source = "http://127.0.0.1:18080";
            s.Host = host;
            s.ServerFolder = steam.Server;
            s.Save();
            var d = new Downloader();
            last = new TestCopy(d, P("settings"), P(copy.TrimEnd('/')), P(game));
            return new Installer(s, steam, d, last, new Version(1, 0, 0));
        }
        void Release(string version, string more = "") =>
            Run("python3", "\"" + _publish + "\" --package \"" + P("package") + "\" --version " + version + " --notes \"Нотатки\" --out \"" + _web + "\"" + more);

        Is("finds the game and the server in a second Steam library", steam.Game == P(game.TrimEnd('/')) && steam.Server == P(server.TrimEnd('/')) && steam.GameBuild == "100");
        Is("says so when nothing is published", Fails(() => New(false).Check())?.Contains("ще немає") == true);

        // 1. First install, for a friend.
        Put("package/client/" + plugins + "HungerGames.Client.dll", "client 1");
        Put("package/server/" + plugins + "HungerGames.Server.dll", "server 1");
        Put("package/client/" + maps + "A.hgmap", "map A");
        Put("package/server/" + maps + "A.hgmap", "map A");
        Put("package/server/game_settings.txt", "ServerName=Theirs");
        Put("package/server/BepInEx/config/x.cfg", "theirs");
        Release("1.0.0");
        Installer i = New(false);
        Status st = i.Check();
        Is("new: not installed, notes arrive", !st.Installed && !st.UpToDate && st.Package.notes == "Нотатки");
        i.Update(st.Package);
        Is("friend: mod and map are in the copy", Text(copy + plugins + "HungerGames.Client.dll") == "client 1" && Text(copy + maps + "A.hgmap") == "map A");
        Is("friend: server and Steam's game untouched", !Directory.Exists(P(server + "BepInEx")) && !Directory.Exists(P(game + "BepInEx")));
        Is("friend: up to date afterwards", i.Check().UpToDate && i.CanPlay);

        // 2. The host.
        i = New(true);
        st = i.Check();
        Is("host: the server still needs the mod", !st.UpToDate && st.Installed);
        i.Update(st.Package);
        Is("host: BepInEx and the mod are on the server", File.Exists(P(server + "winhttp.dll")) && File.Exists(P(server + "BepInEx/core/BepInEx.Preloader.dll")) && Text(server + plugins + "HungerGames.Server.dll") == "server 1" && Text(server + maps + "A.hgmap") == "map A");
        Is("host: settings are kept", Text(server + "game_settings.txt").Contains("Mine") && !File.Exists(P(server + "BepInEx/config/x.cfg")));
        Is("the copy isn't made again without need", last.Runs == 0);
        Is("host: up to date afterwards", i.Check().UpToDate);

        // 3. A new map and one map gone; the player's own files stay.
        Put(server + "BepInEx/config/hungergames.server.cfg", "SoloTest = true");
        Put(copy + maps + "Own.hgmap", "own map");
        File.Delete(P("package/client/" + maps + "A.hgmap"));
        File.Delete(P("package/server/" + maps + "A.hgmap"));
        Put("package/client/" + maps + "B.hgmap", "map B");
        Put("package/server/" + maps + "B.hgmap", "map B");
        Release("1.1.0");
        i = New(true);
        st = i.Check();
        Is("update is seen", st.Installed && !st.UpToDate && st.Package.version == "1.1.0");
        lock (Requests) Requests.Clear();
        long bytes = 0;
        long total = 0;
        i.Progress = (a, b) => { bytes = a; total = b; };
        i.Update(st.Package);
        lock (Requests) Is("only the new map is downloaded, once for both", Requests.Count == 1 && bytes == 5 && total == 5);
        Is("new map is in both places, the old one is gone", Text(copy + maps + "B.hgmap") == "map B" && Text(server + maps + "B.hgmap") == "map B" && Text(copy + maps + "A.hgmap") == null && Text(server + maps + "A.hgmap") == null);
        Is("own map and settings stay", Text(copy + maps + "Own.hgmap") == "own map" && Text(server + "BepInEx/config/hungergames.server.cfg") == "SoloTest = true");

        // 4. Steam updates the game with a file of the same size.
        Put(game + "TotallyAccurateBattlegrounds_Data/Managed/Assembly-CSharp.dll", "code v2");
        File.SetLastWriteTimeUtc(P(game + "TotallyAccurateBattlegrounds_Data/Managed/Assembly-CSharp.dll"), DateTime.UtcNow.AddMinutes(5));
        Put("library/steamapps/appmanifest_823130.acf", "\"AppState\" { \"buildid\"\t\t\"101\" }");
        i = New(true);
        st = i.Check();
        Is("a game update is noticed", !st.UpToDate);
        i.Update(st.Package);
        Is("the copy has the new game and still the mod", Text(copy + "TotallyAccurateBattlegrounds_Data/Managed/Assembly-CSharp.dll") == "code v2" && Text(copy + plugins + "HungerGames.Client.dll") == "client 1" && i.Check().UpToDate);

        // 5. A damaged download changes nothing.
        Put("package/client/" + plugins + "HungerGames.Client.dll", "client 2");
        Put("package/client/" + maps + "C.hgmap", "map C");
        Release("1.2.0");
        st = i.Check();
        File.WriteAllText(Path.Combine(_web, "files", st.Package.client.Single(f => f.path.EndsWith("C.hgmap")).sha256), "broken");
        Is("damaged file is refused", Fails(() => i.Update(st.Package))?.Contains("пошкоджений") == true);
        Is("and nothing changed", Text(copy + plugins + "HungerGames.Client.dll") == "client 1" && Text(copy + maps + "C.hgmap") == null);

        // 6. Paths outside BepInEx.
        foreach (string bad in new[] { "../x", "BepInEx/../../x", "/etc/x", "C:/x", "BepInEx\\..\\x/y", "TABG.exe", "BepInEx/a:b", "BepInEx/.. /x" })
            Is("refuses path " + bad, Fails(() => Files.Inside(P("x"), bad)) != null);

        // 7. A newer program, and nobody home.
        File.WriteAllText(P("new.exe"), "program 2");
        Release("1.2.0", " --updater \"" + P("new.exe") + "\" --updater-version 1.0.1");
        st = i.Check();
        Is("a newer program is seen and fetched", st.NewUpdater && System.Text.Encoding.ASCII.GetString(i.NewUpdater(st.Package)) == "program 2");
        i.Update(st.Package);
        Is("the fixed release installs after the damaged one", Text(copy + plugins + "HungerGames.Client.dll") == "client 2" && Text(copy + maps + "C.hgmap") == "map C");

        // The programs that make maps are published without touching the mod.
        Is("a tool that isn't published gives a readable message", Fails(() => i.Tool("Maps.exe", st.Package))?.Contains("Maps.exe") == true);
        Put("Maps.exe", "maps 1");
        void ReleaseTool() => Run("python3", "\"" + _publish + "\" --tool \"" + P("Maps.exe") + "\" --out \"" + _web + "\"");
        ReleaseTool();
        st = i.Check();
        string tool = i.Tool("Maps.exe", st.Package);
        Is("a tool is fetched, the mod and the program stay as published", File.ReadAllText(tool) == "maps 1" && st.UpToDate && st.Package.version == "1.2.0" && st.Package.notes == "Нотатки" && st.Package.updater.version == "1.0.1");
        int asked = Requests.Count;
        Is("a tool that is up to date isn't fetched again", i.Tool("Maps.exe", st.Package) == tool && Requests.Count == asked);
        Put("Maps.exe", "maps 2");
        ReleaseTool();
        Release("1.2.0");
        Is("a new version of the tool replaces it, and a mod release keeps it", File.ReadAllText(i.Tool("Maps.exe", i.Check().Package)) == "maps 2");
        Is("without a connection the tool that is here is used", i.Tool("Maps.exe", null) == tool);

        // Another place for the copy.
        Directory.CreateDirectory(P("disk/there/client"));
        Is("a chosen folder gets a folder for the copy", ModdedCopy.RootIn(P("disk"), steam.Game) == P("disk/TABG-mod") && Directory.Exists(P("disk/TABG-mod")) && ModdedCopy.RootIn(P("disk/TABG-mod"), steam.Game) == P("disk/TABG-mod"));
        Put("disk/there/client/TotallyAccurateBattlegrounds.exe", "x");
        Is("a copy that is there already is kept", ModdedCopy.RootIn(P("disk/there")) == P("disk/there") && ModdedCopy.RootIn(P("disk/there/client")) == P("disk/there"));
        Is("the copy can't go into the game or the server", Fails(() => ModdedCopy.RootIn(Path.Combine(steam.Game, "x"), steam.Game)) != null && Fails(() => ModdedCopy.RootIn(steam.Server + "/", steam.Game, steam.Server)) != null && Fails(() => ModdedCopy.RootIn(steam.Game + "2", steam.Game)) == null);
        var place = Settings.Load(P("place"));
        Is("without a choice it is the usual place", place.ModdedCopyFolder == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "tabg", "client"));
        place.ModdedCopyRoot = P("disk/there");
        place.Save();
        Is("the choice is remembered", Settings.Load(P("place")).ModdedCopyFolder == P("disk/there/client"));

        // 8. The server's settings.
        string cfg = P(server + "BepInEx/config/hungergames.server.cfg"), txt = P(server + "game_settings.txt");
        File.WriteAllText(cfg, "## Settings file\r\n\r\n[General]\r\n\r\n## Mixed or Medieval.\r\n# Default value: Mixed\r\nWeapons = Mixed\r\n\r\n## Old choice\r\nMap = SurvivalGames4\r\n\r\nKickWithoutMod = true\r\n\r\n[Maps]\r\n\r\n## Map = Random is the default\r\nMap = Random\r\n\r\nRandomFrom = \r\n");
        var mod = new ModConfigFile(P(server));
        Is("mod settings: read by section", mod.Get("Maps", "Map") == "Random" && mod.Get("General", "Map") == "SurvivalGames4" && mod.Get("Maps", "RandomFrom") == "" && mod.Get("Maps", "Weapons") == null);
        mod.Set("Maps", "Map", "CatchingFire");
        mod.Set("Maps", "RandomFrom", "A, B");
        Is("mod settings: the old Map is found", mod.RemoveLeftovers());
        mod.Save();
        Is("mod settings: only that changed", File.ReadAllText(cfg) == "## Settings file\r\n\r\n[General]\r\n\r\n## Mixed or Medieval.\r\n# Default value: Mixed\r\nWeapons = Mixed\r\n\r\nKickWithoutMod = true\r\n\r\n[Maps]\r\n\r\n## Map = Random is the default\r\nMap = CatchingFire\r\n\r\nRandomFrom = A, B\r\n");
        Is("mod settings: the file from before is kept", File.ReadAllText(cfg + ".bak").Contains("Old choice") && !new ModConfigFile(P(server)).RemoveLeftovers());
        File.WriteAllText(cfg, "[General]\nMap = Island\n");
        Is("mod settings: version 2.0 keeps its Map", !new ModConfigFile(P(server)).RemoveLeftovers());

        File.WriteAllText(cfg, "[Loot]\n\n# old\nCentreItems = 12\n\n# new\nCentreRefillSeconds = 120\n");
        mod = new ModConfigFile(P(server));
        Is("mod settings: other leftovers go too", mod.RemoveLeftovers() && mod.Get("Loot", "CentreItems") == null && mod.Get("Loot", "CentreRefillSeconds") == "120");
        File.WriteAllText(P(server + "BepInEx/config/hungergames.modes.txt"), "HungerGames = Hunger Games\r\nScattered = Вільний бій\r\n\r\n");
        Is("modes are read from the mod's list", string.Join(",", ServerModes.In(P(server)).Select(m => m.Key + "/" + m.Value)) == "HungerGames/Hunger Games,Scattered/Вільний бій");
        File.WriteAllText(txt, "// Name=x\n//Password\nPassword=\nServerName=Default Server Name\nMaxPlayers=70\nAutoTeam=false \nAntiCheat=false");
        var set = new GameSettingsFile(P(server));
        set.Set(null, "Password", "a=b c");
        set.Set(null, "MaxPlayers", "8");
        set.Set(null, "ServerDescription", "fun");
        set.Save();
        Is("server settings: changed in place, a new key at the end", File.ReadAllText(txt) == "// Name=x\n//Password\nPassword=a=b c\nServerName=Default Server Name\nMaxPlayers=8\nAutoTeam=false \nAntiCheat=false\nServerDescription=fun" && new GameSettingsFile(P(server)).Get(null, "Password") == "a=b c");
        Is("maps are listed from the folder", string.Join(",", ServerMaps.In(P(server))) == "B,Island");
        Is("words that TABG doesn't allow", string.Join(",", AllowedWords.NotIn("fun\r\nserver\n", "Fun server/nDanylo")) == "Danylo");
        File.WriteAllText(P(server + "BepInEx/LogOutput.log"), "[Info   :Hunger Games Server] Map EauDeSource is ready: 200 loot spots.\n[Info   :Hunger Games Server] Map WinterWonderland is ready: 200 loot spots.\n");
        Is("the map that is ready now", ServerMaps.Ready(P(server)) == "WinterWonderland" && ServerMaps.Ready(P(game)) == null);
        File.AppendAllText(P(server + "BepInEx/LogOutput.log"), "[Info   :Hunger Games Server] Mode HungerGames, map Libertas is ready: 200 loot spots, 40 chests.\n");
        Is("the map that is ready, as newer mods say it", ServerMaps.Ready(P(server)) == "Libertas");
        File.AppendAllText(P(server + "BepInEx/LogOutput.log"), "[Info   :Hunger Games Server] Mode Standard on the game's own map.\n");
        Is("the game's own map is ready", ServerMaps.Ready(P(server)) == "TABG");
        File.AppendAllText(P(server + "BepInEx/config/hungergames.modes.txt"), "Standard = Стандартний TABG\r\n");
        Is("the game's own map is listed when there is a mode for it", string.Join(",", ServerMaps.In(P(server))) == "B,Island,TABG");
        File.WriteAllText(txt, "ServerName=x\r\nPassword=secret\r\nMaxPlayers=8\r\n");
        const string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N";
        Put(copy + "TotallyAccurateBattlegrounds_Data/app.info", "Landfall Games\nOur Game");
        Put("low/Landfall Games/Totally Accurate Battle Simulator/Player.log", "another game");
        Is("the game's log: none", GameLog.Find(P("low"), P(copy)) == null && GameLog.Find(P("nowhere"), P(copy)) == null);
        Put("low/Landfall Games/TotallyAccurateBattlegrounds/Player.log", "by its folder");
        Is("the game's log: found by its folder", GameLog.Find(P("low"), P(copy)) == P("low/Landfall Games/TotallyAccurateBattlegrounds"));
        Put("low/Landfall Games/Our Game/Player.log", "NullReferenceException: Object reference\n  at Car.Awake () [0x00012] in <f051fa40131b46ebbcac5a54078c075b>:0\n"
            + "Mono path[0] = 'C:/Users/Ivan Petrenko/AppData/Roaming/tabg/client/Managed'\nD:\\Users\\ivanp\\x.dll\nHello ivanp!\n"
            + "\"SessionTicket\":\"8F3A-77\",\"x\":1\nAuthorization: Bearer abc.def\nlogin " + jwt + " ok\nSteam 76561198012345678 joined\nPlayFabId: 9A8B7C6D5E\n"
            + "from 93.184.216.34:7777, mail ivan@example.com\nTotallyAccurateBattlegroundsVehicleControllerExtensions.Update\n");
        Is("the game's log: found by the game's own name", GameLog.Find(P("low"), P(copy)) == P("low/Landfall Games/Our Game"));
        string clean = GameLog.WithoutPerson(GameLog.Read(P("low/Landfall Games/Our Game/Player.log")), "ivanp");
        Is("the game's log: nothing about the person", new[] { "Ivan", "Petrenko", "ivanp", "8F3A", "Bearer", "eyJ", "76561198012345678", "9A8B7C", "93.184", "example.com" }.All(s => !clean.Contains(s)));
        Is("the game's log: the errors stay", clean.Contains("NullReferenceException: Object reference\n  at Car.Awake () [0x00012]") && clean.Contains("/AppData/Roaming/tabg/client/Managed") && clean.Contains("TotallyAccurateBattlegroundsVehicleControllerExtensions.Update"));
        File.WriteAllText(P("long.log"), "first\n" + string.Concat(Enumerable.Repeat("the same error again\n", 400000)) + "last\n");
        string shorter = GameLog.Read(P("long.log"));
        Is("the game's log: a long one is shortened", shorter.StartsWith("first\n") && shorter.EndsWith("last\n") && shorter.Contains("bytes left out") && shorter.Length < 5300000);
        File.WriteAllText(P(server + "BepInEx/config/hungergames.banned.txt"), "0002aabbccddeeff\tRude One\r\n0002112233445566\tRude Two\r\n");
        File.AppendAllText(P(server + "BepInEx/LogOutput.log"), "[Info   :Admin] Admin panel: 0002aabbccddeeff may come back.\n");
        Report.Write(P("report.zip"), P(server), P(copy), "about", P("low"));
        using (var report = new System.IO.Compression.ZipArchive(File.OpenRead(P("report.zip"))))
        {
            string all = string.Join("\n", report.Entries.Select(e => { using (var r = new StreamReader(e.Open())) return e.FullName + "\n" + r.ReadToEnd(); }));
            Is("the report has the logs and settings, but not the password", all.Contains("WinterWonderland is ready") && all.Contains("client/files.txt") && all.Contains("server/hungergames.modes.txt") && all.Contains("server/hungergames.server.cfg") && all.Contains("MaxPlayers=8") && all.Contains("NullReferenceException") && !all.Contains("Petrenko") && all.Contains("(id)\tRude One") && all.Contains("(id)\tRude Two") && all.Contains("Admin panel: (id) may come back") && !all.Contains("0002") && !all.Contains("secret"));
        }
        Is("no server runs from here", !GameServer.IsRunning(P(server)));
        listener.Stop();
        Is("no connection gives a readable message", Fails(() => i.Check())?.Contains("Перевір інтернет") == true);
        Environment.Exit(Environment.ExitCode);
    }
}
