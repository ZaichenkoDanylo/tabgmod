using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames
{
    /// <summary>Random places for a match in the Scattered style. Pure, so it can be tested.</summary>
    public static class Scatter
    {
        /// <summary>How much of the map's loot spots one match uses, so that nobody knows where a weapon lies.</summary>
        public const float LootShare = 0.7f;

        /// <summary>
        /// A start for each player, in the players' order: strangers far from each other, a group's members
        /// close together. Players beyond the number of starts get none.
        /// </summary>
        public static List<int> Starts(List<V3> starts, List<int> groups, Random random)
        {
            var taken = new List<int>();
            var free = new List<int>(Enumerable.Range(0, starts.Count).OrderBy(i => random.Next()));
            for (int k = 0; k < groups.Count && free.Count > 0; k++)
            {
                int mate = groups.IndexOf(groups[k]);
                int next;
                if (mate < k)
                    next = free.OrderBy(i => Distance(starts[i], starts[taken[mate]])).First();
                else if (taken.Count == 0)
                    next = free[0];
                else
                    // The best of a few random ones: far apart, and still another place every match.
                    next = free.Take(12).OrderByDescending(i => taken.Min(t => Distance(starts[i], starts[t]))).First();
                free.Remove(next);
                taken.Add(next);
            }
            return taken;
        }

        public static List<LootSpot> Loot(List<LootSpot> spots, Random random) =>
            spots.OrderBy(s => random.Next()).Take((int)Math.Ceiling(spots.Count * LootShare)).ToList();

        /// <summary>
        /// Where the feet of someone who comes back to life go: a random free place inside the zone, 40 m or more from
        /// everyone if there is such a place, otherwise the one farthest from them.
        /// </summary>
        public static V3 Respawn(ILayout map, MatchState zone, List<V3> others, Random random)
        {
            // Things lie 0.3 to 0.4 m over floors that are known to have room to stand.
            List<V3> places = map.Loot.Where(l => l.Tier != Tier.Chest).Select(l => new V3(l.At.X, l.At.Y - 0.3f, l.At.Z)).Concat(map.Starts).ToList();
            List<V3> Within(float radius) => places.Where(p => p.X * p.X + p.Z * p.Z <= radius * radius).ToList();
            // Best where the zone will still be after its next shrink.
            List<V3> free = Within(zone.NextRadius - 2f);
            if (free.Count == 0)
                free = Within(zone.Radius - 2f);
            if (free.Count == 0)
                free = new List<V3> { places.OrderBy(p => p.X * p.X + p.Z * p.Z).First() };
            free = free.OrderBy(p => random.Next()).ToList();
            float Nearest(V3 p) => others.Count == 0 ? float.MaxValue : others.Min(o => Distance(p, o));
            foreach (V3 p in free)
                if (Nearest(p) >= 40f)
                    return p;
            return free.OrderByDescending(Nearest).First();
        }

        // Another floor counts as farther: it takes a walk to the stairs.
        private static float Distance(V3 a, V3 b)
        {
            float x = a.X - b.X, y = (a.Y - b.Y) * 3f, z = a.Z - b.Z;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }
    }
}
