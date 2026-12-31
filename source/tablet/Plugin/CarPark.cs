using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>
    /// The cars that will fall. A player's game learns about all cars when it joins and can't be told of a new one later.
    /// So some are on the server's list from the beginning, but stand nowhere until a tablet calls them. After the fall
    /// they are cars like all others, and can be driven away.
    /// </summary>
    internal static class CarPark
    {
        private const int Drops = 12;
        internal const int AtOnce = 3;
        private const float Height = 32f;

        private static readonly List<int> Kinds = new List<int>();
        private static readonly Queue<int> Spare = new Queue<int>();

        internal static void Clear()
        {
            Kinds.Clear();
            Spare.Clear();
        }

        /// <summary>Which vehicles this map has; the game removes those marks when it has read them.</summary>
        internal static void Look(CarDatabase database)
        {
            foreach (VehicleSpawn spawn in UnityEngine.Object.FindObjectsOfType<VehicleSpawn>())
                foreach (VehicleSpawn.Wrapper w in spawn.spawns)
                    if (w.m_Vehicle != null)
                        Add(database.GetIndexOfEntry(w.m_Vehicle));
        }

        private static void Add(int kind)
        {
            if (kind != int.MinValue && !Kinds.Contains(kind))
                Kinds.Add(kind);
        }

        internal static void Fill(GameRoom room, CarDatabase database)
        {
            if (Kinds.Count == 0)
                for (int i = 0; i < database.ItemCount; i++)
                    if (database.GetDataEntry(i).prefab != null)
                        Add(i);
            List<int> usable = Kinds.Where(k => IsCar(database.GetDataEntry(k).prefab)).ToList();
            if (usable.Count == 0)
            {
                Plugin.Log.LogWarning("There are no cars in this game, so none can fall.");
                return;
            }
            int index = room.Cars.Count == 0 ? 0 : room.Cars.Max(c => c.CarIndex) + 1;
            for (int i = 0; i < Drops * AtOnce; i++, index++)
            {
                int kind = usable[UnityEngine.Random.Range(0, usable.Count)];
                GameObject made = UnityEngine.Object.Instantiate(database.GetDataEntry(kind).prefab);
                Car car = made.GetComponent<Car>();
                Seat[] seats = made.GetComponentsInChildren<Seat>();
                for (int s = 0; s < seats.Length; s++)
                    seats[s].SetNetworkIndex(s);
                room.Cars.Add(new TABGCarServer(car, seats, kind, index));
                Spare.Enqueue(index);
                UnityEngine.Object.Destroy(made);
            }
            Plugin.Log.LogInfo(Spare.Count + " cars wait to fall, of " + usable.Count + " kinds.");
        }

        /// <summary>Four wheels and someone to drive: no motorcycles or boats.</summary>
        private static bool IsCar(GameObject prefab) => prefab != null && prefab.GetComponent<Car>() != null
            && prefab.GetComponentsInChildren<Wheel>(true).Length >= 4 && prefab.GetComponentsInChildren<Seat>(true).Any(s => s.inputHandler != null);

        /// <summary>Null when no cars are left.</summary>
        internal static Message Drop(ServerClient server, GameRoom room, TABGPlayerServer victim)
        {
            if (Spare.Count < AtOnce)
                return null;
            Vector3 over = victim.PlayerPosition;
            // Onto the roof if there is one, instead of inside the house.
            if (Physics.Raycast(over + Vector3.up * 200f, Vector3.down, out RaycastHit roof, 197f, LayerMask.GetMask("Map", "Terrain"), QueryTriggerInteraction.Ignore))
                over.y = roof.point.y;
            var things = new List<FallingThing>();
            float turn = UnityEngine.Random.Range(0f, 360f);
            for (int i = 0; i < AtOnce; i++)
            {
                TABGCarServer car = room.FindCar(Spare.Dequeue());
                // The first straight down, the others a little aside and later.
                Vector3 aside = i == 0 ? Vector3.zero : Quaternion.Euler(0f, turn + 180f * i, 0f) * Vector3.forward * 2.5f;
                Vector3 at = over + aside + Vector3.up * (Height + 9f * i);
                float yaw = UnityEngine.Random.Range(0f, 360f);
                car.UpdatePosition(at);
                car.UpdateRotation(Quaternion.Euler(0f, yaw, 0f));
                GameObject visual = UnityEngine.Object.Instantiate(server.DebugVisuals.VehicleVisualPrefab);
                (visual.GetComponent<ServerNetworkVehicle>() ?? visual.AddComponent<ServerNetworkVehicle>()).Init(car);
                // The victim's game says where the cars are while they fall: there they have to hit.
                car.GiveTemporaryOwner(victim.PlayerIndex, FallingCar.Lasts);
                things.Add(new FallingThing { Car = car.CarIndex, X = at.x, Y = at.y, Z = at.z, Turn = yaw });
            }
            return new Message { What = Message.Kind.Cars, Things = things.ToArray() };
        }
    }

    [HarmonyPatch(typeof(GameRoom), "SearchForCars")]
    internal static class ServerCountsCars
    {
        private static void Prefix(CarDatabase ___m_CarDatabase)
        {
            if (Server.On)
                CarPark.Look(___m_CarDatabase);
        }

        private static void Postfix(GameRoom __instance, CarDatabase ___m_CarDatabase)
        {
            if (!Server.On)
                return;
            try
            {
                CarPark.Fill(__instance, ___m_CarDatabase);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("No cars will fall: " + e);
            }
        }
    }
}
