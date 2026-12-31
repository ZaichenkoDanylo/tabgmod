using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>What this plugin asks the arena mod on the server. All of it is found by name, so both work without each other.</summary>
    internal static class Arena
    {
        internal const string Main = "HungerGames.Server.ServerPlugin";
        private static bool _looked;
        private static Type _type;
        private static PropertyInfo _mode;
        private static Func<Vector3, int> _revive;
        private static Func<int, List<Vector3>> _places;

        /// <summary>Which mode this match has. Known once the room is made; null without the arena mod.</summary>
        internal static string ModeId => Look() ? _mode?.GetValue(null, null) as string : null;

        private static bool Look()
        {
            if (_looked)
                return _type != null;
            if (!Chainloader.PluginInfos.TryGetValue("hungergames.server", out BepInEx.PluginInfo arena) || arena.Instance == null)
                return false;
            _looked = true;
            _type = arena.Instance.GetType();
            _mode = AccessTools.Property(_type, "ModeId");
            _revive = Find<Func<Vector3, int>>(_type, "ReviveEveryone");
            _places = Find<Func<int, List<Vector3>>>(_type, "FreePlaces");
            if (_revive == null || _places == null)
                Plugin.Log.LogWarning("This version of the arena mod can't " + (_revive == null ? "bring back the dead" : "name free places") + " for the lucky blocks.");
            return true;
        }

        /// <summary>A public static method of exactly this kind, or null.</summary>
        internal static T Find<T>(Type type, string name) where T : Delegate
        {
            MethodInfo method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            return method == null ? null : Delegate.CreateDelegate(typeof(T), method, false) as T;
        }

        /// <returns>How many come back.</returns>
        internal static int Revive(Vector3 near) => Look() && _revive != null ? _revive(near) : 0;

        /// <summary>Random places on the ground of a map of the Hunger Games.</summary>
        internal static List<Vector3> Places(int count) => (Look() && _places != null ? _places(count) : null) ?? new List<Vector3>();

        /// <summary>Which weapons the server's owner wants in the chests: Mixed, Classic (none of the new ones) or Medieval.</summary>
        internal static string Weapons =>
            Look() ? (AccessTools.Field(_type, "Weapons")?.GetValue(null) as BepInEx.Configuration.ConfigEntryBase)?.BoxedValue?.ToString() ?? "Mixed" : "Mixed";
    }

    /// <summary>Picks from random places so that nothing stands on top of something else. Pure, so it can be tested.</summary>
    public static class Spread
    {
        /// <param name="gaps">The distances to try, the best first; each only if the one before didn't bring enough.</param>
        public static List<int> Pick(IList<float[]> places, int count, params float[] gaps)
        {
            var taken = new List<int>();
            foreach (float gap in gaps)
                for (int i = 0; i < places.Count && taken.Count < count; i++)
                    if (!taken.Contains(i) && taken.TrueForAll(t => Apart(places[t], places[i]) >= gap * gap))
                        taken.Add(i);
            return taken;
        }

        private static float Apart(float[] a, float[] b)
        {
            float x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2];
            return x * x + y * y + z * z;
        }
    }
}
