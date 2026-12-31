using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames
{
    /// <summary>Which map or mode comes next. Pure, so it can be tested.</summary>
    public static class Rotation
    {
        private static string Plain(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        /// <summary>A map by its id, however the host spelled it; null if there is none.</summary>
        public static string Find(IEnumerable<string> maps, string name) => maps.FirstOrDefault(m => Plain(m) == Plain(name));

        /// <summary>The maps the host wants in the shuffle: a list with commas, or nothing for all of them.</summary>
        public static List<string> Pool(List<string> maps, string wanted, Action<string> unknown)
        {
            var pool = new List<string>();
            foreach (string name in (wanted ?? "").Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
            {
                string map = Find(maps, name);
                if (map == null)
                    unknown(name);
                else if (!pool.Contains(map))
                    pool.Add(map);
            }
            return pool.Count > 0 ? pool : maps;
        }

        /// <summary>A random map that wasn't played yet. When all were, it starts over, but never with the last one.</summary>
        /// <param name="played">Oldest first; emptied when a new round begins.</param>
        public static string Next(List<string> pool, List<string> played, Random random)
        {
            List<string> left = pool.Where(m => !played.Contains(m)).ToList();
            if (left.Count == 0)
            {
                // Others, of another mode, may have come in between.
                string last = played.Last(pool.Contains);
                played.RemoveAll(m => m != last);
                left = pool.Count > 1 ? pool.Where(m => m != last).ToList() : pool;
            }
            return left[random.Next(left.Count)];
        }

        /// <summary>Notes that this one was played. When all of the pool were, only the last is remembered.</summary>
        public static void Played(List<string> played, List<string> pool, string now)
        {
            if (pool.All(played.Contains))
                played.RemoveAll(pool.Contains);
            played.Remove(now);
            played.Add(now);
        }
    }
}
