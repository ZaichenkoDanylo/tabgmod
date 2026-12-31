using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp. mono Patches.exe (folders with the DLLs)</summary>
internal static class Patches
{
    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = folders.Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        return Run();
    }

    private static int Run()
    {
        int bad = 0, count = 0;
        var harmony = new Harmony("test");
        foreach (Type type in typeof(HungerGames.Race.Plugin).Assembly.GetTypes().Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0))
        {
            if (!type.GetCustomAttributes(false).Any(a => a.GetType().Name == "ForServer" || a.GetType().Name == "ForPlayer")) { bad++; Console.WriteLine("BAD " + type.Name + " isn't marked"); }
            try { harmony.CreateClassProcessor(type).Patch(); count++; Console.WriteLine("ok " + type.Name); }
            catch (Exception e) { bad++; Console.WriteLine("BAD " + type.Name + ": " + e); }
        }
        foreach (var m in new[] { new[] { "Landfall.Network.GameRoom", "PopulateSeatNetworkIndexes" }, new[] { "Landfall.Network.GameRoom", "ValidatePlayerObjects" }, new[] { "Landfall.Network.PhotonServerHandler", "FindAlivePlayer" } })
        {
            MethodInfo found = AccessTools.Method(AccessTools.TypeByName(m[0]), m[1]);
            Console.WriteLine(m[1] + ": " + (found == null ? "BAD, missing" : string.Join(", ", found.GetParameters().Select(p => p.ParameterType.Name)) + (found.IsStatic ? " static" : "")));
            if (found == null) bad++;
        }
        foreach (string p in new[] { "AllowRespawnMinigame", "UseSouls", "Use_Ring", "CarSpawnRate", "Respawns", "AllowRejoins", "SpawnBots", "MaxPlayers" })
            if (AccessTools.PropertySetter(typeof(Landfall.Network.GameSettings), p) == null) { bad++; Console.WriteLine("BAD setting " + p); }
        if (AccessTools.PropertySetter(typeof(Car), "recievedPosition") == null || AccessTools.PropertySetter(typeof(Landfall.Network.GameModes.TABGBaseGameMode), "MatchStartTime") == null) { bad++; Console.WriteLine("BAD setter"); }
        Console.WriteLine(count + " patches, " + bad + " problems");
        return bad;
    }
}
