using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HungerGames.Updater;

namespace HungerGames.MapImport
{
    /// <summary>Turns what Source 2 Viewer exported of one map into a map file for the mod.</summary>
    public static class Converter
    {
        // The tested maps of the mod have about half a million quads.
        private const int SeenBudget = 700000, SolidBudget = 400000, MostLooks = 180;
        private const int Starts = 40, Loot = 150;

        /// <param name="world">The map as .glb: everything that is drawn.</param>
        /// <param name="physics">Its collision as .glb, one or more files.</param>
        /// <param name="entities">Text dumps of its entities, for the places where players spawn.</param>
        public static byte[] Convert(string title, string world, IEnumerable<string> physics, IEnumerable<string> entities, Action<string> log)
        {
            string[] dumps = entities.Select(File.ReadAllText).ToArray();
            List<Vec> spawns = dumps.SelectMany(Spawns).ToList();
            if (spawns.Count == 0)
                throw new UserException("На цій карті не знайшлося місць, де з'являються гравці. Надішли цей текст: " + dumps.Length + " файлів; " + string.Join(", ", dumps
                    .SelectMany(d => Regex.Matches(d, "^classname\\s+(.*?)\\s*$", RegexOptions.Multiline).Cast<Match>()).GroupBy(m => m.Groups[1].Value)
                    .OrderByDescending(g => g.Key.Contains("player") || g.Key.Contains("spawn")).ThenByDescending(g => g.Count()).Take(20).Select(g => g.Key + " " + g.Count())));

            var solid = new List<Triangle>();
            var ladders = new List<Piece>();
            foreach (Piece piece in physics.SelectMany(f => new Glb(f).Pieces))
                if (IsLadder(piece))
                    ladders.Add(piece);
                else if (HoldsPlayers(piece))
                    solid.AddRange(piece.Triangles);
            if (solid.Count == 0)
                throw new UserException("На цій карті не знайшлося підлоги й стін.");
            log("Стіни й підлога: " + solid.Count + " трикутників.");

            List<Ground.Place> places = new Ground(solid).Walk(spawns);
            if (places.Count < 400)
                throw new UserException("Від точок спавну майже нікуди не можна дійти (" + places.Count + "). Надішли журнал, щоб це виправити.");
            // The mod's zone and border are round and centred on zero.
            double x0 = places.Min(p => p.At.X), x1 = places.Max(p => p.At.X), z0 = places.Min(p => p.At.Z), z1 = places.Max(p => p.At.Z);
            var centre = new Vec((x0 + x1) / 2, spawns.Select(s => s.Y).OrderBy(y => y).ElementAt(spawns.Count / 2), (z0 + z1) / 2);
            double radius = Math.Ceiling(places.Max(p => { Vec d = p.At - centre; return Math.Sqrt(d.X * d.X + d.Z * d.Z); }) + 6);
            log("Гравці можуть ходити по " + (places.Count * Ground.Cell * Ground.Cell).ToString("0") + " м², радіус карти " + radius + " м.");

            var random = new Random(1);
            List<Vec> starts = Ground.Pick(places, 8, Starts, random).Select(p => p.At - centre).ToList();
            List<Vec> loot = Ground.Pick(places, 4, Loot, random).Select(p => p.At - centre).ToList();
            log("Випадкових спавнів: " + starts.Count + ", місць для зброї: " + loot.Count + ".");
            if (starts.Count < 8 || loot.Count < 20)
                throw new UserException("На карті замало рівного місця для спавнів і зброї.");

            var glb = new Glb(world);
            List<List<Triangle>> meshes = Paint(glb, out List<Surface> looks, log);
            Move(meshes, centre);
            List<Triangle> seen = Thinner.Thin(meshes.Where(m => Near(m, radius)).ToList(), SeenBudget);
            log("Видима частина: " + seen.Count + " трикутників, " + looks.Count + " матеріалів.");
            List<Picture> pictures = Pictures(looks, seen);
            log("Текстур: " + pictures.Count + ", " + (pictures.Sum(p => (long)p.Data.Length) / 1048576.0).ToString("0") + " МБ.");

            var walls = new List<List<Triangle>> { solid };
            Move(walls, centre);
            List<Triangle> near = walls[0].Where(t => Near(new List<Triangle> { t }, radius)).ToList();
            List<Triangle> kept = Thinner.Snap(near, 1.0 / MapWriter.Steps);
            if (kept.Count > SolidBudget)
                kept = Thinner.Snap(near, 1.0 / 32);
            log("Колізії: " + kept.Count + " трикутників.");
            var ground = new Ground(walls[0]);
            return MapWriter.Write(title, radius, starts, loot, looks, pictures, seen, kept, ladders.SelectMany(l => Climbs(l, centre, ground)).ToList());
        }

        private static readonly string[] SpawnClasses = { "info_player_terrorist", "info_player_counterterrorist", "info_player_start", "info_deathmatch_spawn" };

        /// <summary>
        /// Where players spawn, in the mod's axes. The game counts in inches, with z up. Depending on when a map was
        /// built, its places read "1 2 3" or [ 1.0, 2.0, 3.0 ].
        /// </summary>
        public static List<Vec> Spawns(string dump)
        {
            var spawns = new List<Vec>();
            foreach (string entity in Regex.Split(dump, @"^====\d+====\r?$", RegexOptions.Multiline))
            {
                Match kind = Regex.Match(entity, "^classname\\s+\"?([^\"\\s]+)", RegexOptions.Multiline);
                Match at = Regex.Match(entity, "^origin\\s+[\"\\[]?\\s*([-+.\\deE]+),?\\s+([-+.\\deE]+),?\\s+([-+.\\deE]+)", RegexOptions.Multiline);
                if (!kind.Success || !at.Success || !SpawnClasses.Contains(kind.Groups[1].Value))
                    continue;
                double N(int i) => double.Parse(at.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture) * 0.0254;
                spawns.Add(new Vec(N(2), N(3), -N(1)));
            }
            return spawns;
        }

        private static List<string> Tags(Piece piece)
        {
            var tags = piece.Extras.TryGetValue("InteractAs", out object list) && list is IList items
                ? items.Cast<object>().Select(t => System.Convert.ToString(t).ToLowerInvariant()).ToList() : new List<string>();
            if (piece.Extras.TryGetValue("CollisionGroup", out object group))
                tags.Add(System.Convert.ToString(group).ToLowerInvariant());
            return tags;
        }

        private static readonly string[] Airy = { "trigger", "npcclip", "grenadeclip", "droneclip", "sky", "water", "blocklight", "blocksound", "fogvolume" };

        private static bool IsLadder(Piece piece) => Tags(piece).Any(t => t.Contains("ladder"));

        /// <summary>Walls that stop only players stay; volumes that only the other game knows go.</summary>
        private static bool HoldsPlayers(Piece piece)
        {
            List<string> tags = Tags(piece);
            return tags.Any(t => t.Contains("playerclip")) || !tags.Any(t => Airy.Any(t.Contains));
        }

        private static List<List<Triangle>> Paint(Glb glb, out List<Surface> looks, Action<string> log)
        {
            string[] textures = glb.Pieces.Where(p => p.Material >= 0).Select(p => glb.Materials[p.Material].Texture)
                .Where(t => t != null && File.Exists(t)).Distinct().ToArray();
            log("Читаю текстури: " + textures.Length + ".");
            var averages = textures.AsParallel().Select(t => new { t, a = Png.Average(t) }).ToDictionary(e => e.t, e => e.a);
            var all = new List<Surface>();
            var index = new Dictionary<int, int>();
            var area = new List<double>();
            var meshes = new List<List<Triangle>>();
            foreach (Piece piece in glb.Pieces)
            {
                // Doors would stand shut, though nothing holds the player there.
                string kind = piece.Extras.TryGetValue("classname", out object c) ? System.Convert.ToString(c) : "";
                if (kind.Contains("door") || kind.StartsWith("info_") || kind.Contains("sky") || piece.Triangles.Count == 0)
                    continue;
                if (!index.TryGetValue(piece.Material, out int look))
                {
                    GlbMaterial m = piece.Material < 0 ? new GlbMaterial() : glb.Materials[piece.Material];
                    double[] average = m.Texture != null && averages.TryGetValue(m.Texture, out double[] found) ? found : null;
                    Surface? surface = Surface.Of(m, average);
                    look = surface == null ? -1 : all.Count;
                    if (surface != null)
                    {
                        all.Add(surface.Value);
                        area.Add(0);
                    }
                    index[piece.Material] = look;
                }
                if (look < 0)
                    continue;
                area[look] += piece.Triangles.Sum(t => t.Cross.Length);
                List<Triangle> mesh = piece.Triangles.Select(t => { t.Look = look; return t; }).ToList();
                if (all[look].Holes && glb.Materials[piece.Material].DoubleSided)
                    mesh.AddRange(piece.Triangles.Select(t => { t.Look = look; return t.Turned; }));
                meshes.Add(mesh);
            }
            looks = Surface.Reduce(all, area.ToArray(), MostLooks, out int[] kept);
            foreach (List<Triangle> mesh in meshes)
                for (int i = 0; i < mesh.Count; i++)
                {
                    Triangle t = mesh[i];
                    t.Look = kept[t.Look];
                    mesh[i] = t;
                }
            return meshes;
        }

        /// <summary>The textures of the looks that are drawn; those on much wall keep more detail.</summary>
        private static List<Picture> Pictures(List<Surface> looks, List<Triangle> seen)
        {
            var area = new double[looks.Count];
            foreach (Triangle t in seen)
                area[t.Look] += t.Cross.Length / 2;
            return Enumerable.Range(0, looks.Count).Where(i => looks[i].Texture != null)
                .GroupBy(i => (file: looks[i].Texture, holes: looks[i].Holes))
                .Select(g => new { g.Key, area = g.Sum(i => area[i]) }).ToList()
                .AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, Math.Min(4, Environment.ProcessorCount)))
                .Select(g => Picture.Of(g.Key.file, g.Key.holes, g.area > 25 ? 512 : 256)).ToList();
        }

        private static void Move(List<List<Triangle>> meshes, Vec centre)
        {
            foreach (List<Triangle> mesh in meshes)
                for (int i = 0; i < mesh.Count; i++)
                {
                    Triangle t = mesh[i];
                    mesh[i] = new Triangle { A = t.A - centre, B = t.B - centre, C = t.C - centre, UvA = t.UvA, UvB = t.UvB, UvC = t.UvC, Look = t.Look, Back = t.Back };
                }
        }

        /// <summary>Scenery far outside is dropped: it only costs frames.</summary>
        private static bool Near(List<Triangle> mesh, double radius) =>
            mesh.Any(t => Math.Abs(t.A.X) < radius * 1.6 && Math.Abs(t.A.Z) < radius * 1.6);

        private static IEnumerable<MapWriter.Climb> Climbs(Piece piece, Vec centre, Ground ground)
        {
            // One collision mesh holds all ladders of a kind: part them by which triangles touch.
            foreach (List<Vec> corners in Islands(piece.Triangles))
            {
                var low = new Vec(corners.Min(v => v.X), corners.Min(v => v.Y), corners.Min(v => v.Z)) - centre;
                var high = new Vec(corners.Max(v => v.X), corners.Max(v => v.Y), corners.Max(v => v.Z)) - centre;
                if (high.Y - low.Y < 1)
                    continue;
                bool alongX = high.X - low.X < high.Z - low.Z;
                Vec middle = (low + high) * 0.5, side = alongX ? new Vec(1, 0, 0) : new Vec(0, 0, 1);
                int wall = ground.Blocked(middle, middle + side) || !ground.Blocked(middle, middle - side) ? 1 : -1;
                yield return new MapWriter.Climb { Low = low, High = high, WallX = alongX ? wall : 0, WallZ = alongX ? 0 : wall };
            }
        }

        private static IEnumerable<List<Vec>> Islands(List<Triangle> triangles)
        {
            var parts = new List<List<Vec>>();
            foreach (Triangle t in triangles)
            {
                var mine = new List<Vec> { t.A, t.B, t.C };
                foreach (List<Vec> part in parts.Where(p => p.Any(v => mine.Take(3).Any(m => (m - v).Length < 0.01))).ToList())
                {
                    mine.AddRange(part);
                    parts.Remove(part);
                }
                parts.Add(mine);
            }
            return parts;
        }
    }
}
