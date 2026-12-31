using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp, and tries how old settings are brought up to date.
/// mono Patches.exe HungerGames.X.dll (folders with the DLLs)</summary>
internal static class Patches
{
    private static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = args.Skip(1).Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        return Run(Assembly.LoadFrom(args[0]));
    }

    private static int Run(Assembly mod)
    {
        int bad = 0, count = 0;
        var harmony = new Harmony("test");
        foreach (Type type in mod.GetTypes().Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0))
        {
            try { harmony.CreateClassProcessor(type).Patch(); count++; Console.WriteLine("ok " + type.Name); }
            catch (Exception e) { bad++; Console.WriteLine("BAD " + type.Name + ": " + e); }
        }
        Type plugin = mod.GetType("HungerGames.Server.ServerPlugin");
        // The client's game has none of these.
        if (plugin != null)
            bad += RoomSettings() + Settings(AccessTools.Method(plugin, "BringUpToDate"));
        Console.WriteLine(count + " patches, " + bad + " problems");
        return bad;
    }

    private static int RoomSettings()
    {
        int bad = 0;
        foreach (string p in new[] { "AllowRespawnMinigame", "AllowSpectating", "UseSouls", "Use_Ring", "CarSpawnRate", "Respawns", "MaxPlayers", "PlayersBeforeStarting", "UseTimedForceStart" })
            if (AccessTools.PropertySetter(typeof(Landfall.Network.GameSettings), p) == null) { bad++; Console.WriteLine("BAD setting " + p); }
        return bad;
    }

    /// <summary>A file from before 3.13: the old default changes, the host's own value stays, and later choices are left alone.</summary>
    private static int Settings(MethodInfo update)
    {
        string path = Path.GetTempFileName();
        // BepInEx itself isn't running here.
        AccessTools.PropertySetter(typeof(BepInEx.Paths), "BepInExConfigPath").Invoke(null, new object[] { path + ".core" });
        File.WriteAllText(path, "[Timing]\nFreezeSeconds = 20\nGraceSeconds = 200\n");
        Func<string> open = () =>
        {
            var file = new ConfigFile(path, true);
            var freeze = file.Bind("Timing", "FreezeSeconds", 10f, "");
            var grace = file.Bind("Timing", "GraceSeconds", 75f, "");
            update.Invoke(null, new object[] { file, new[] { ValueTuple.Create(freeze, 20f), ValueTuple.Create(grace, 120f) } });
            file.Save();
            return freeze.Value + " " + grace.Value;
        };
        string first = open();
        File.WriteAllText(path, File.ReadAllText(path).Replace("FreezeSeconds = 10", "FreezeSeconds = 20"));
        string second = open();
        File.Delete(path);
        Console.WriteLine("settings: " + first + ", then " + second);
        return first == "10 200" && second == "20 200" ? 0 : 1;
    }
}
