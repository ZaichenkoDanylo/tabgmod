using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>
    /// Standard+: in the middle of a match an armoured carrier and a helicopter come down on parachutes. The same file for
    /// the server and for every player. Which mode is played, the arena mod decides; elsewhere this does nothing.
    /// </summary>
    [BepInPlugin("hungergames.vehicles", "Hunger Games Vehicles", "1.3.0")]
    [BepInDependency("hungergames.server", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<int> Btrs, Helicopters, Motorcycles, Rockets, ClownCars, ClownCarHealth, BtrHealth, HelicopterHealth, MotorcycleHealth, RocketHealth, HelicopterRockets, HelicopterMissiles, HelicopterRocketDamage, HelicopterMissileDamage;
        internal static ConfigEntry<float> FirstMinutes, EveryMinutes, Ceiling;
        internal static ConfigEntry<bool> KickWithoutVehicles, Test;

        private void Awake()
        {
            Log = Logger;
            Btrs = Config.Bind("Vehicles", "Btrs", 2, "In Standard+, how many armoured carriers fall in a match, 0 to 6.");
            Helicopters = Config.Bind("Vehicles", "Helicopters", 1, "In Standard+, how many helicopters fall in a match, 0 to 6.");
            Motorcycles = Config.Bind("Vehicles", "Motorcycles", 8, "In Standard+, how many motorcycles with a rocket booster stand on the map, 0 to 40.");
            Rockets = Config.Bind("Vehicles", "Rockets", 5, "In Standard+, how many rockets to ride on stand on the map, 0 to 40.");
            ClownCars = Config.Bind("Vehicles", "ClownCars", 6, "In Standard+, how many clown cars for one stand on the map, 0 to 40.");
            FirstMinutes = Config.Bind("Vehicles", "FirstMinutes", 4f, "The first one falls so many minutes after the match has begun, 0 to 60.");
            EveryMinutes = Config.Bind("Vehicles", "EveryMinutes", 3f, "The next ones follow after so many minutes each, 0.5 to 60.");
            BtrHealth = Config.Bind("Vehicles", "BtrHealth", 1200, "How much damage a carrier takes, 100 to 20000. Bullets do only a third of theirs.");
            HelicopterHealth = Config.Bind("Vehicles", "HelicopterHealth", 500, "How much damage a helicopter takes, 100 to 20000.");
            MotorcycleHealth = Config.Bind("Vehicles", "MotorcycleHealth", 350, "How much damage a motorcycle takes, 100 to 20000.");
            RocketHealth = Config.Bind("Vehicles", "RocketHealth", 300, "How much damage a rocket takes, 100 to 20000.");
            ClownCarHealth = Config.Bind("Vehicles", "ClownCarHealth", 300, "How much damage a clown car takes, 100 to 20000.");
            HelicopterRockets = Config.Bind("Vehicles", "HelicopterRockets", 8, "How many unguided rockets a helicopter has, 0 to 8. There are no new ones.");
            HelicopterMissiles = Config.Bind("Vehicles", "HelicopterMissiles", 1, "How many guided missiles a helicopter has, 0 to 4. The pilot steers them.");
            HelicopterRocketDamage = Config.Bind("Vehicles", "HelicopterRocketDamage", 20, "How much an unguided rocket hurts at most, 0 to 200. A player has 100. Vehicles take three times as much.");
            HelicopterMissileDamage = Config.Bind("Vehicles", "HelicopterMissileDamage", 45, "How much a guided missile hurts at most, 0 to 200. Vehicles take three times as much.");
            Ceiling = Config.Bind("Vehicles", "Ceiling", 90f, "How high above the ground a helicopter gets, in metres.");
            KickWithoutVehicles = Config.Bind("Vehicles", "KickWithoutVehicles", true, "In Standard+, players without this plugin, or with another version of it, are let go: they would see other cars.");
            Test = Config.Bind("Test", "VehiclesAtLanding", false, "In Standard+, a carrier and a helicopter fall beside the first player who lands, and a motorcycle, a rocket and a clown car stand there. For trying them, also alone.");
            var harmony = new Harmony("hungergames.vehicles");
            foreach (Type type in Types())
            {
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    // The player's game has no server in it, so some of these can only work on one side.
                    Logger.LogInfo(type.Name + " is off here: " + e.Message);
                }
            }
            Logger.LogInfo("Hunger Games vehicles are ready.");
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

        private void Update() => Client.Update();
        private void OnGUI() => Client.Draw();
    }

    // ---------------------------------------------------------------------- where the player's game is joined

    [HarmonyPatch(typeof(ServerConnector), "OnEvent")]
    internal static class PlayerHears
    {
        private static bool Prefix(ClientPackage clientPackage)
        {
            if ((byte)clientPackage.Code != Message.EventCode)
                return true;
            try
            {
                Client.Hear(clientPackage.Buffer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(PhotonServerHandler), "Awake")]
    internal static class PlayerEntersMatch
    {
        private static void Prefix() => Client.Clear();
    }

    /// <summary>The game has made a car. If its number is one of ours, it becomes a carrier or a helicopter at once.</summary>
    [HarmonyPatch(typeof(TABGCarClient), nameof(TABGCarClient.UpdateVisualCar))]
    internal static class CarIsMade
    {
        private static void Postfix(TABGCarClient __instance, Car c)
        {
            if (c != null)
                Client.Ensure(__instance.CarIndex);
        }
    }

    [HarmonyPatch(typeof(PhotonServerHandler), "RespawnVisualCar", typeof(int), typeof(Vector3), typeof(Quaternion), typeof(float))]
    internal static class CarIsPlaced
    {
        private static void Postfix(int index, Vector3 pos, Quaternion rot)
        {
            Client.Ensure(index);
            Vehicle vehicle = Vehicle.Of(index);
            if (vehicle != null && !vehicle.Gone && !vehicle.IsMine && Vector3.Distance(vehicle.Middle, pos) > 0.05f)
                vehicle.Stand(pos, rot);
        }
    }

    [HarmonyPatch(typeof(Car), "FixedUpdate")]
    internal static class CarMoves
    {
        private static int _told;

        private static void Postfix(Car __instance)
        {
            Vehicle vehicle = Vehicle.Of(__instance);
            if (vehicle == null)
                return;
            try
            {
                vehicle.Step();
            }
            catch (Exception e)
            {
                // The game's own log isn't among those that players send.
                if (_told++ < 5)
                    Plugin.Log.LogError(e);
            }
        }
    }

    [HarmonyPatch(typeof(Car), nameof(Car.NetworkUpdate))]
    internal static class CarIsHeard
    {
        private static void Postfix(Car __instance, Vector3 carPos)
        {
            Vehicle vehicle = Vehicle.Of(__instance);
            if (vehicle != null)
                vehicle.Heard(carPos);
        }
    }

    /// <summary>The clown car has a horn of its own, in every player's game.</summary>
    [HarmonyPatch(typeof(VehicleSoundHandler), nameof(VehicleSoundHandler.Honk))]
    internal static class CarHonks
    {
        private static bool Prefix(VehicleSoundHandler __instance)
        {
            Vehicle vehicle = Vehicle.Of(__instance.GetComponent<Car>());
            if (vehicle == null || vehicle.What != What.Clown)
                return true;
            if (!vehicle.Gone)
                vehicle.Honk();
            return false;
        }
    }

    /// <summary>Whoever leaves goes on moving the car for a while. A helicopter and a rocket need longer to come down.</summary>
    [HarmonyPatch(typeof(Car), nameof(Car.AssignLocalTemporaryOwner))]
    internal static class CarIsLeft
    {
        private static bool Prefix(Car __instance, ref float t)
        {
            Vehicle vehicle = Vehicle.Of(__instance);
            if (vehicle == null)
                return true;
            if (vehicle.What == What.Helicopter)
                t = 25f;
            else if (vehicle.What == What.Rocket)
                t = 45f;
            return !vehicle.Gone && !vehicle.Driven;
        }
    }

    [HarmonyPatch(typeof(Damagable), nameof(Damagable.TakeDamage))]
    internal static class VehicleIsStruck
    {
        private static bool Prefix(Damagable __instance, Vector3 damage, NetworkOwner netOwner, bool selfDamage)
        {
            Vehicle vehicle = __instance.GetComponent<Vehicle>();
            if (vehicle == null)
                return true;
            Client.Struck(vehicle, damage.magnitude, selfDamage, netOwner);
            return false;
        }
    }

    /// <summary>Armour covers those inside.</summary>
    [HarmonyPatch(typeof(PlayerDeath), nameof(PlayerDeath.TakeDamage), typeof(Vector3), typeof(Vector3), typeof(bool), typeof(Rigidbody), typeof(bool), typeof(bool), typeof(ForceWrapper), typeof(InternalNetworkOwner), typeof(bool), typeof(bool), typeof(bool))]
    internal static class PassengerIsStruck
    {
        private static void Prefix(PlayerDeath __instance, ref Vector3 damage, bool downDamage)
        {
            if (downDamage || Client.Known.Count == 0)
                return;
            Vehicle vehicle = Vehicle.Of(__instance.GetComponent<Player>());
            if (vehicle != null && !vehicle.Gone)
                damage *= Rules.Inside(vehicle.What);
        }
    }

    /// <summary>Whoever goes limp drops out of the seat, and every explosion makes limp. Not through armour.</summary>
    [HarmonyPatch(typeof(RagdollHandler), nameof(RagdollHandler.Fall))]
    internal static class PassengerIsShaken
    {
        private static bool Prefix(RagdollHandler __instance)
        {
            if (Client.Known.Count == 0)
                return true;
            Player player = __instance.GetComponent<Player>();
            Vehicle vehicle = Vehicle.Of(player);
            return vehicle == null || vehicle.Gone || vehicle.What != What.Btr || player.m_playerDeath == null || player.m_playerDeath.dead || player.m_playerDeath.isDown;
        }
    }
}
