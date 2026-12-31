using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>
    /// The same file for the server and for every player. It does nothing until the arena mod on the server says that the
    /// match is a race (HungerGames.Server.ServerPlugin.ModeId), and nothing in a player's game until the server says so.
    /// </summary>
    [BepInPlugin("hungergames.race", "Hunger Games Race", "0.1.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Mode = "Race";

        internal static ManualLogSource Log;
        internal static Plugin Instance;

        // The host's.
        internal static ConfigEntry<int> Laps;
        internal static ConfigEntry<float> TopSpeed, FinishSeconds;
        internal static ConfigEntry<string> CarName;
        // The player's.
        internal static ConfigEntry<KeyCode> UseKey, UseKey2, ResetKey, CameraKey;
        internal static ConfigEntry<bool> ChaseCamera;

        private void Awake()
        {
            Log = Logger;
            Instance = this;
            Laps = Config.Bind("Server", "Laps", 3, "How many laps a race has, 1 to 9. A lap is 1270 m, about 50 seconds.");
            TopSpeed = Config.Bind("Server", "TopSpeed", 26f, "How fast cars go without a turbo, in metres per second, 12 to 45. 26 is 94 km/h.");
            FinishSeconds = Config.Bind("Server", "FinishSeconds", 45f, "How long the others may still drive after the winner has arrived.");
            CarName = Config.Bind("Server", "Car", "", "The car everyone drives; the server's log lists the names. Empty: the smallest one with four wheels.");
            UseKey = Config.Bind("Player", "UseKey", KeyCode.Mouse0, "Uses the item from a box.");
            UseKey2 = Config.Bind("Player", "UseKey2", KeyCode.Q, "The same.");
            ResetKey = Config.Bind("Player", "ResetKey", KeyCode.R, "Puts the car back on the road.");
            CameraKey = Config.Bind("Player", "CameraKey", KeyCode.C, "Changes between the camera behind the car and the game's own.");
            ChaseCamera = Config.Bind("Player", "ChaseCamera", true, "Begin with the camera behind the car.");

            var harmony = new Harmony("hungergames.race");
            foreach (Type type in Types())
            {
                bool player = false;
                try
                {
                    // Even asking for the marks can fail where the server's classes are missing.
                    player = type.IsDefined(typeof(ForPlayer), false);
                    if (player || type.IsDefined(typeof(ForServer), false))
                        harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    if (player)
                        Logger.LogError(type.Name + " is off: " + e.Message);
                    else
                        Logger.LogInfo(type.Name + " is off, which is normal in a player's game: " + e.Message);
                }
            }
            Camera.onPreCull += Driver.BeforeDrawing;
            Logger.LogInfo("Hunger Games race is ready.");
        }

        private static Type[] Types()
        {
            try
            {
                return Assembly.GetExecutingAssembly().GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null).ToArray();
            }
        }

        private void Update() => Driver.Update();
        private void LateUpdate() => Driver.LateUpdate();
        private void OnGUI() => Driver.Draw();

        internal static BinaryReader Read(byte[] data, int from) => new BinaryReader(new MemoryStream(data, from, data.Length - from));
    }

    /// <summary>Patches of the server's own classes.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class ForServer : Attribute { }

    /// <summary>Patches of what a player's game does.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class ForPlayer : Attribute { }
}
