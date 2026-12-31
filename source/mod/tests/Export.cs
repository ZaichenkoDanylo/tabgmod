using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json; using HungerGames; using HungerGames.Client;

if (args[0] == "export")
{
    var a = new Arena(int.Parse(args[2]));
    var o = new { parts = a.World.Parts.Concat(a.Cages.Parts).Select((p, i) => new { mat = p.Mat.ToString(), kind = p.Kind.ToString(), v = p.Vertices.SelectMany(v => new[] { v.X, v.Y, v.Z }).Select(x => Math.Round(x, 3)), n = p.Normals.SelectMany(v => new[] { v.X, v.Y, v.Z }).Select(x => Math.Round(x, 3)), uv = p.Uv.Select(x => Math.Round(x, 3)), t = p.Triangles }), loot = a.Loot.Select(l => new[] { l.At.X, l.At.Y, l.At.Z, (float)(int)l.Tier }) };
    File.WriteAllText(args[1], JsonSerializer.Serialize(o));
    return 0;
}

// paint <out folder>: the island's textures, and what the viewer has to know about them.
if (args[0] == "paint")
{
    foreach (Mat mat in Enum.GetValues<Mat>()) File.WriteAllBytes(Path.Combine(args[1], mat + ".rgba"), Paint.Of(mat).Pixels);
    File.WriteAllText(Path.Combine(args[1], "mats.json"), JsonSerializer.Serialize(Enum.GetValues<Mat>().ToDictionary(m => m.ToString(), m => new { metres = Paint.Metres(m), gloss = Paint.Gloss(m), glows = Paint.Glows(m), rgb = Paint.Base(m).Select(b => (int)b) })));
    var island = Overview.Of(new Arena(2026), Paint.Base); File.WriteAllBytes(Path.Combine(args[1], "Overview.rgba"), island.Pixels);
    return 0;
}

// textures <maps folder> <pack> <out folder>: what every look of every map shows with this pack.
if (args[0] == "textures")
{
    MapFile.Folder = args[1]; var gone = new SortedSet<string>(); int all = 0;
    using var pack = new TexturePack(args[2]);
    foreach (string id in MapFile.Ids())
    {
        var looks = MapMesh.Load(id).Looks;
        using var w = new BinaryWriter(File.Create(Path.Combine(args[3], id + ".tex")));
        w.Write(looks.Length);
        foreach (var l in looks)
        {
            Picture p = l.Block.Exists ? pack.Get(l.Block) : null; all++;
            if (p == null) { gone.Add(l.Block.Exists ? l.Block.Name : "(none) " + l.R + "," + l.G + "," + l.B); w.Write(0); continue; }
            if (p.Pixels.Length != p.Width * p.Height * 4 || p.Width != p.Height) throw new Exception("bad picture " + l.Block.Name);
            w.Write(p.Width); w.Write(p.Pixels);
        }
    }
    // The player's own pack goes before the mod's, and a file that is no pack does no harm.
    string folder = Directory.CreateTempSubdirectory().FullName; int warned = 0;
    string Chosen(string wanted) { using var p = TexturePack.Find(folder, wanted, m => { warned++; }); return p?.Name; }
    void Expect(bool ok, string what) { if (!ok) throw new Exception("choosing a pack: " + what); }
    Expect(Chosen("") == null, "empty folder");
    File.Copy(args[2], Path.Combine(folder, TexturePack.OwnPack)); File.WriteAllText(Path.Combine(folder, "broken.zip"), "no zip at all");
    Expect(Chosen("") == TexturePack.OwnPack && warned == 1, "broken file");
    File.Copy(args[2], Path.Combine(folder, "Zebra.zip"));
    Expect(Chosen("") == "Zebra.zip" && Chosen("pixelperfection") == TexturePack.OwnPack && Chosen("Nothing") == "Zebra.zip" && Chosen(" None ") == null, "own pack");
    Directory.Delete(folder, true);
    foreach (var (name, p) in new[] { ("chest", TexturePack.ChestSheet(pack)), ("drawn", TexturePack.ChestSheet(null)) }) File.WriteAllBytes(Path.Combine(args[3], name + ".rgba"), p.Pixels);
    Console.WriteLine($"{pack.Name}: {all} looks, without a picture: {(gone.Count == 0 ? "none" : string.Join(", ", gone))}");
    return 0;
}

// overview <maps folder> <out folder> [pack]: every map as the M key shows it.
if (args[0] == "overview")
{
    MapFile.Folder = args[1];
    using var pack = args.Length > 3 ? new TexturePack(args[3]) : null;
    foreach (string id in MapFile.Ids())
    {
        var map = MapMesh.Load(id); var blocks = map.Looks.Select(l => pack != null && l.Block.Exists ? pack.Get(l.Block) : null).ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew(); var o = Overview.Of(map, blocks);
        Console.WriteLine($"{id}: {watch.ElapsedMilliseconds} ms, {map.Seen.Sum(g => g.Count)} quads, {o.Pixels.Where((p, i) => i % 4 == 3 && p > 0).Count() / (Math.PI / 4 * Overview.Size * Overview.Size):P0} painted");
        File.WriteAllBytes(Path.Combine(args[2], id + ".rgba"), o.Pixels);
    }
    return 0;
}

// floors <maps folder> <out folder>: where slot machines can stand; x y z a line.
if (args[0] == "floors")
{
    MapFile.Folder = args[1];
    foreach (string id in MapFile.Ids().Append("Island"))
    {
        var watch = System.Diagnostics.Stopwatch.StartNew(); var mesh = id == "Island" ? null : MapMesh.Load(id);
        var floors = mesh == null ? Floors.Of(new Arena(2026)) : Floors.Of(mesh); long ms = watch.ElapsedMilliseconds;
        var places = floors.Pick(190, 1000, new Random(1));
        Console.WriteLine($"{id}: {floors.Count} places in {ms} ms, heights {string.Join(" ", places.GroupBy(p => (int)Math.Floor(p.Y / 5) * 5).OrderBy(g => g.Key).Select(g => g.Key + ":" + g.Count()))}, under water {(mesh == null ? 0 : places.Count(p => mesh.WaterAt(p.X, p.Y + .5f, p.Z, out _)))}");
        File.WriteAllLines(Path.Combine(args[2], id + ".places"), places.Select(p => FormattableString.Invariant($"{p.X} {p.Y} {p.Z}")));
    }
    return 0;
}

int failures = 0;
void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }

// The messages survive a round trip.
var config = new ArenaConfig { Mode = "HungerGames", Map = "SurvivalGames4", Hash = 1234567890123456789, Seed = 77, Centre = new V3(64, 220, -1600) };
Check(Protocol.TryReadConfig(Protocol.WriteConfig(config), out var c2, out var ver) && ver == Protocol.Version && c2.Seed == 77 && c2.Mode == "HungerGames" && c2.Map == "SurvivalGames4" && c2.Hash == 1234567890123456789 && c2.Centre.Z == -1600, "config");
Check(Protocol.TryReadState(Protocol.WriteState(new MatchState { Phase = Phase.Holding, SecondsLeft = 3, Radius = 40, NextRadius = 20, Step = 1, Damage = 7 }), out var s2) && s2.Damage == 7 && Protocol.TryReadState(Protocol.WriteState(new MatchState { Step = 2, Damage = 7 }).Take(15).ToArray(), out var s1) && s1.Step == 2 && s1.Damage == 0 && s2.Phase == Phase.Holding && s2.NextRadius == 20 && s2.Step == 1, "state");
// The zone never grows or jumps.
foreach (var (map, start, end) in new[] { (112f, 0f, 7f), (216f, 0f, 12f), (216f, 130f, 12f), (147f, 5f, 8f), (172f, 999f, 10f) })
{
    var zone = new Zone(map, start, 10, 75, 35, 30);
    float last = zone.StartRadius; int step = 0;
    for (float t = 0; t < 900; t += .5f) { var s = zone.At(t); Check(s.Radius <= last && last - s.Radius < 1.5f && s.Step >= step && s.NextRadius <= s.Radius, $"zone {map} {start} at {t}"); last = s.Radius; step = s.Step; }
    Check(zone.At(900).Phase == Phase.Final && last == end, $"final zone {map} {start}: {last}");
}
{
    var zone = new Zone(216, 0, 10, 75, 35, 30, 4, 3); var by = new SortedDictionary<int, float>();
    for (float t = 0; t < 900; t += .5f) { var s = zone.At(t); Check(!by.TryGetValue(s.Step, out float was) || was == s.Damage, "one damage per stage"); by[s.Step] = s.Damage; }
    Check(by.Values.SequenceEqual(new[] { 4f, 4, 7, 10, 13 }), "damage by stage: " + string.Join(" ", by.Values));
}
Check(Protocol.TryReadOpen(Protocol.WriteOpen(517), out int chest) && chest == 517 && !Protocol.TryReadOpen(Protocol.WriteHello(true), out _), "open");
var open = new HashSet<int>(); Check(Protocol.TryReadChests(Protocol.WriteChests(Protocol.Opened, new[] { 3, 300 }), open) && open.SetEquals(new[] { 3, 300 }) && Protocol.TryReadChests(Protocol.WriteChests(Protocol.Closed, new[] { 300, 9 }), open) && open.SetEquals(new[] { 3 }) && !Protocol.TryReadChests(Protocol.WriteOpen(3), open), "opened and closed");
// A player in the glass tube has a floor everywhere, not only on the pedestal.
var tube = new Builder(); tube.Cage(new V3(0, 5, 0));
for (float a = 0; a < 6.28f; a += .1f) for (float d = .05f; d < 1.3f; d += .1f)
{
    float x = (float)Math.Sin(a) * d, z = (float)Math.Cos(a) * d; int floors = 0;
    foreach (var p in tube.Parts) for (int i = 0; i < p.Triangles.Count; i += 3)
    {
        V3 A = p.Vertices[p.Triangles[i]], B = p.Vertices[p.Triangles[i + 1]], C = p.Vertices[p.Triangles[i + 2]]; float n = V3.Cross(B - A, C - A).Y; if (n < 1e-6f || A.Y > 5) continue;
        float D = (B.X - A.X) * (C.Z - A.Z) - (C.X - A.X) * (B.Z - A.Z), v = ((x - A.X) * (C.Z - A.Z) - (C.X - A.X) * (z - A.Z)) / D, w = ((B.X - A.X) * (z - A.Z) - (x - A.X) * (B.Z - A.Z)) / D;
        if (v >= 0 && w >= 0 && v + w <= 1) floors++;
    }
    Check(floors >= 3, $"cage floor at {x} {z}: {floors}");
}
MapFile.Folder = args[1]; args = args.Skip(1).ToArray();
foreach (string id in MapFile.Ids()) TestMap(id);
foreach (string id in MapFile.Ids().Append("Island"))
{
    var mesh = id == "Island" ? null : MapMesh.Load(id); if (mesh != null && (mesh.Spots.Textured || mesh.Spots.Style != MapStyle.HungerGames)) continue;
    var island = new Arena(2026); ILayout layout = mesh == null ? island : mesh.Spots;
    var places = (mesh == null ? Floors.Of(island) : Floors.Of(mesh)).Pick(400, 100, new Random(3));
    Check(places.Count == 400 && places.Distinct().Count() == 400 && places.All(p => p.X * p.X + p.Z * p.Z <= 10000 && (mesh == null || !mesh.WaterAt(p.X, p.Y + .5f, p.Z, out _)) && layout.Chests.All(c => (c.At - p).Length > 2.9f)), id + " free places");
    var o = mesh == null ? Overview.Of(island, m => new byte[] { 90, 140, 60 }) : Overview.Of(mesh, null);
    Check(o.Pixels.Where((p, i) => i % 4 == 3 && p == 255).Count() > .9 * Math.PI / 4 * Overview.Size * Overview.Size, id + " from above");
}
Check(MapFile.Ids().Count > 0, "maps");
try { MapFile.Exists("../x"); Check(false, "a name must not leave the folder"); } catch (InvalidDataException) { }
TestRotation();
TestChoice();
TestDownload();

foreach (int seed in args.Skip(1).Select(int.Parse)) Test(seed);
Console.WriteLine(failures == 0 ? "ALL OK" : failures + " failures");
return failures == 0 ? 0 : 1;

void Test(int seed)
{
    var arena = new Arena(seed); var again = new Arena(seed);
    Check(arena.World.Parts.SelectMany(p => p.Vertices).SequenceEqual(again.World.Parts.SelectMany(p => p.Vertices)), "same seed, same arena");
    // All solid triangles in a grid of columns, for vertical rays.
    const float cell = 0.25f; const int half = 460;
    var tris = arena.World.Parts.Where(p => p.Kind != Kind.Soft && p.Mat != Mat.Barrier).SelectMany(p => Enumerable.Range(0, p.Triangles.Count / 3).Select(i => (p.Vertices[p.Triangles[i * 3]], p.Vertices[p.Triangles[i * 3 + 1]], p.Vertices[p.Triangles[i * 3 + 2]], p.Kind))).ToArray();
    var hits = new List<(float y, bool up, bool ground)>[half * 2 * half * 2];
    foreach (var (a, b, c, kind) in tris)
    {
        float d = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z); if (Math.Abs(d) < 1e-9) continue;
        int x0 = (int)Math.Ceiling(Math.Min(a.X, Math.Min(b.X, c.X)) / cell - .013), x1 = (int)Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / cell - .013), z0 = (int)Math.Ceiling(Math.Min(a.Z, Math.Min(b.Z, c.Z)) / cell - .017), z1 = (int)Math.Floor(Math.Max(a.Z, Math.Max(b.Z, c.Z)) / cell - .017);
        for (int x = Math.Max(x0, -half); x <= Math.Min(x1, half - 1); x++) for (int z = Math.Max(z0, -half); z <= Math.Min(z1, half - 1); z++)
        {
            float px = (x + .013f) * cell, pz = (z + .017f) * cell;
            float v = ((px - a.X) * (c.Z - a.Z) - (c.X - a.X) * (pz - a.Z)) / d, w = ((b.X - a.X) * (pz - a.Z) - (px - a.X) * (b.Z - a.Z)) / d;
            if (v < 0 || w < 0 || v + w > 1) continue;
            // Cross(b-a, c-a).Y = -(d): facing up when d < 0.
            (hits[(x + half) * half * 2 + z + half] ??= new()).Add((a.Y + v * (b.Y - a.Y) + w * (c.Y - a.Y), d < 0, kind == Kind.Ground));
        }
    }
    List<(float y, bool up, bool ground)> At(int x, int z) => x < -half || z < -half || x >= half || z >= half ? null : hits[(x + half) * half * 2 + z + half];
    foreach (var h in hits) h?.Sort((p, q) => p.y.CompareTo(q.y));
    Check(tris.Where(t => t.Kind == Kind.Ground).All(t => V3.Cross(t.Item2 - t.Item1, t.Item3 - t.Item1).Normalized.Y > 0.5f), "ground faces up and is walkable (< 60 degrees)");
    // Seen from below, the first surface is a top: we're inside something. (Thin roofs have both sides at one height.)
    bool Solid(List<(float y, bool up, bool ground)> l, float y) => l.Where(t => Math.Abs(t.y - y) < .02f).All(t => t.up);
    // Room to stand at height h: nothing between knee and head, and not inside a solid.
    bool Column(int x, int z, float h) { var l = At(x, z); if (l == null) return false; foreach (var t in l) { if (t.y <= h + .55f) continue; if (Solid(l, t.y)) return false; return t.y > h + 1.8f; } return true; }
    bool Stand(int x, int z, float h) { for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (!Column(x + i, z + j, h)) return false; return true; }
    int I(float v) => (int)Math.Round(v / cell);
    foreach (V3 p in arena.Starts) Check(Stand(I(p.X), I(p.Z), p.Y) && At(I(p.X), I(p.Z)).Any(t => t.up && Math.Abs(t.y - p.Y) < .05f), $"pedestal {p.X},{p.Z}");
    // Walk (steps up to 0.5 m, jumps up to 1 m) from the first pedestal.
    var seen = new HashSet<(int, int, int)>(); var queue = new Queue<(int, int, float)>(); var reach = new Dictionary<(int, int), List<float>>();
    void Go(int x, int z, float h) { if (seen.Add((x, z, (int)Math.Round(h * 5)))) { queue.Enqueue((x, z, h)); if (!reach.TryGetValue((x, z), out var l)) reach[(x, z)] = l = new(); l.Add(h); } }
    Go(I(arena.Starts[0].X), I(arena.Starts[0].Z), arena.Starts[0].Y);
    while (queue.Count > 0)
    {
        var (x, z, h) = queue.Dequeue();
        // One cell at a time, or a hop of a metre down from an edge.
        foreach (var (dx, dz, hop) in new[] { (1, 0, false), (-1, 0, false), (0, 1, false), (0, -1, false), (4, 0, true), (-4, 0, true), (0, 4, true), (0, -4, true) })
        { if (hop && !Enumerable.Range(1, 4).All(k => Column(x + dx / 4 * k, z + dz / 4 * k, h))) continue; var l = At(x + dx, z + dz); if (l == null) continue; foreach (var t in l) if (t.up && t.y <= h + 0.5f && t.y >= h - 4 && (!hop || t.y < h - .3f) && Math.Sqrt((x + dx) * (x + dx) + (z + dz) * (z + dz)) * cell < Arena.Radius - 1 && Stand(x + dx, z + dz, t.y)) Go(x + dx, z + dz, t.y); }
    }
    foreach (V3 p in arena.Starts) Check(reach.ContainsKey((I(p.X) + 8, I(p.Z))) || reach.ContainsKey((I(p.X) - 8, I(p.Z))), "ground by a pedestal can be reached");
    foreach (var l in arena.Loot)
    {
        int x = I(l.At.X), z = I(l.At.Z);
        var column = At(x, z); float below = column.Where(t => t.y <= l.At.Y).Select(t => t.y).DefaultIfEmpty(-999).Max();
        bool inside = column.Any(t => t.y > l.At.Y) && Solid(column, column.First(t => t.y > l.At.Y).y);
        Check(!inside && l.At.Y - below < .6f, $"seed {seed} {l.Tier} {l.At.X:0.0},{l.At.Y:0.0},{l.At.Z:0.0} floats {l.At.Y - below:0.00} or is inside: {inside}");
        // Someone can stand within 2 m of it, at about its height.
        bool near = false; for (int i = -8; i <= 8 && !near; i++) for (int j = -8; j <= 8; j++) if (i * i + j * j <= 64 && reach.TryGetValue((x + i, z + j), out var hs) && hs.Any(h => Math.Abs(h - l.At.Y) < 1.6f)) { near = true; break; }
        Check(near, $"seed {seed} {l.Tier} {l.At.X:0.0},{l.At.Y:0.0},{l.At.Z:0.0} can't be reached");
    }
    foreach (var c in arena.Chests) { Check(Math.Abs(c.At.Y - At(I(c.At.X), I(c.At.Z)).Where(t => t.up).Max(t => t.y)) < .1f, $"island chest floor {c.At.X},{c.At.Z}"); int x = I(c.Out.X), z = I(c.Out.Z); Check(reach.TryGetValue((x, z), out var hs) && hs.Any(h => Math.Abs(h - c.At.Y) < .3f), $"island chest front {c.Out.X},{c.Out.Z}"); }
    Check(arena.Chests.Count == 6 && arena.Chests.All(c => c.Centre), "island chests");
    Console.WriteLine($"seed {seed}: {arena.World.Parts.Sum(p => p.Triangles.Count / 3)} triangles, loot {string.Join(" ", arena.Loot.GroupBy(l => l.Tier).Select(g => g.Key + "=" + g.Count()))}, reachable cells {reach.Count} = {reach.Count * cell * cell:0} m2");
}

// The converted map: every pedestal and every item has a floor under it and room above, in the real collision mesh.
// Every map once before any comes again, and never the same twice in a row.
void TestRotation()
{
    var maps = new List<string> { "A1", "B2", "C3", "Island" }; var random = new Random(5);
    var played = new List<string>(); var order = new List<string>();
    for (int i = 0; i < 400; i++) { string m = Rotation.Next(maps, played, random); Rotation.Played(played, maps, m); order.Add(m); }
    for (int i = 1; i < order.Count; i++) Check(order[i] != order[i - 1], "twice in a row at " + i);
    foreach (string m in maps) Check(order.Count(o => o == m) > 80, m + " comes up " + order.Count(o => o == m));
    Check(Rotation.Next(new List<string> { "A1" }, new List<string> { "A1" }, random) == "A1", "one map only");
    Check(Rotation.Next(new List<string> { "A1", "B2" }, new List<string> { "Gone", "A1" }, random) == "B2", "a map that is gone");
    Check(Rotation.Find(new[] { "SurvivalGames4" }, "survival games 4") == "SurvivalGames4" && Rotation.Find(maps, "x") == null, "find");
    int bad = 0; Check(Rotation.Pool(maps, "b2, nope ,A1", n => bad++).SequenceEqual(new[] { "B2", "A1" }) && bad == 1 && Rotation.Pool(maps, " ", n => bad++) == maps, "pool");
}

// A map gets to a player over a line that loses, doubles and reorders messages, and never too much is under way.
void TestDownload()
{
    string folder = Directory.CreateTempSubdirectory().FullName, own = MapFile.Folder; var random = new Random(8);
    foreach (var (size, loss) in new[] { (1, 0.0), (8000, 0.0), (8001, .2), (3000000, 0.0), (3000000, .05) })
    {
        var file = new byte[size]; random.NextBytes(file); ulong hash = MapFile.Hash(file); int most = 0; float now = 100;
        var line = new List<(float at, bool toServer, byte[] data)>();
        void Post(bool toServer, byte[] data) { if (random.NextDouble() < loss) return; line.Add((now + .04f + (float)random.NextDouble() * .03f, toServer, data)); if (random.NextDouble() < loss) line.Add((now + .1f, toServer, data)); }
        var d = new MapDownload(new ArenaConfig { Map = "New", Mode = "HungerGames", Hash = hash }, now, m => Post(true, m)); byte[] got = null;
        for (; got == null && !d.Failed && now < 900; now += 1 / 60f)
        {
            foreach (var m in line.Where(l => l.at <= now).ToList())
            {
                line.Remove(m);
                if (!m.toServer) { got ??= d.Take(m.data, now); continue; }
                Check(Protocol.TryReadWant(m.data, out ulong h, out int piece) && h == hash, "want"); var p = Protocol.WritePiece(h, file, piece); Check(p.Length < 19000, "a message fits"); Post(false, p);
            }
            most = Math.Max(most, line.Count(l => !l.toServer)); d.Tick(now);
        }
        Check(got != null && got.SequenceEqual(file) && most <= 9, $"download {size} {loss}: {got?.Length} at most {most}");
        Console.WriteLine($"download of {size} bytes, {loss:P0} lost: {now - 100:0.0} s, at most {most} pieces under way");
    }
    var c = new ArenaConfig { Map = "New", Hash = 5 };
    var refused = new MapDownload(c, 0, m => { }); refused.Take(Protocol.WritePiece(5, null, 0), 1); Check(refused.Failed && refused.Refused, "refused");
    var silent = new MapDownload(c, 0, m => { }); silent.Tick(39); Check(!silent.Failed, "patient"); silent.Tick(41); Check(silent.Failed && !silent.Refused, "gives up");
    var wrong = new MapDownload(c, 0, m => { }); Check(wrong.Take(Protocol.WritePiece(5, new byte[9], 0), 1) == null && wrong.Failed, "a wrong file is not taken");
    // It is kept beside the player's own maps, and theirs stay as they are.
    MapFile.Folder = Path.Combine(folder, "own"); Directory.CreateDirectory(MapFile.Folder); File.WriteAllBytes(Path.Combine(MapFile.Folder, "New.hgmap"), new byte[] { 1 });
    var sent = new byte[] { 2, 3 }; ulong sh = MapFile.Hash(sent); string cache = Path.Combine(folder, "cache");
    Check(!MapFile.Use("New", sh, cache), "not here yet"); MapFile.Keep("New", sh, cache, sent); Check(MapFile.Use("New", sh, cache) && MapFile.Bytes("New").Length == 2, "fetched");
    Check(MapFile.Use("New", MapFile.Hash(new byte[] { 1 }), cache) && MapFile.Bytes("New").Length == 1 && !MapFile.Use("Gone", 1, cache), "own again");
    try { MapFile.Keep("../x", 1, cache, sent); Check(false, "a server must not write outside the folder"); } catch (InvalidDataException) { }
    MapFile.Folder = own; Directory.Delete(folder, true);
}

// The host's mode and map, in every combination, always end in a mode and a map that fit each other.
void TestChoice()
{
    var both = new Dictionary<string, MapStyle> { ["A"] = MapStyle.HungerGames, ["B"] = MapStyle.HungerGames, ["D2"] = MapStyle.Scattered, ["Island"] = MapStyle.HungerGames };
    var one = both.Where(m => m.Value == MapStyle.HungerGames).ToDictionary(m => m.Key, m => m.Value);
    int warned = 0; bool plus = false; var random = new Random(3);
    Choice Of(Dictionary<string, MapStyle> maps, string mode, string modes, string map, string from) { warned = 0; return Choice.Of(maps, p => plus, mode, modes, map, from, new(), new(), random, w => warned++); }
    foreach (var maps in new[] { both, one }) foreach (string mode in new[] { "Random", "", "hungergames", "Scattered", "Nope" }) foreach (string modes in new[] { "", "Scattered", "HungerGames, Nope" }) foreach (string map in new[] { "Random", "a", "D2", "Gone" }) foreach (string from in new[] { "", "B", "D2,Gone" })
    { var c = Of(maps, mode, modes, map, from); Check(maps[c.Map] == c.Mode.Maps && c.ModePool.Contains(c.Mode.Id) && c.MapPool.All(m => maps[m] == c.Mode.Maps), $"choice {mode}/{modes}/{map}/{from}"); }
    var x = Of(both, "Random", "", "D2", ""); Check(x.Mode.Id == "Scattered" && x.Map == "D2" && warned == 0, "a named map decides the mode");
    x = Of(both, "Random", "HungerGames", "D2", ""); Check(x.Map == "D2", "a named map counts for more than the list of modes");
    x = Of(both, "Scattered", "", "A", ""); Check(x.Map == "D2" && warned == 1, "a map that doesn't fit the mode");
    x = Of(both, "Random", "", "Random", "A,B"); Check(x.Mode.Id == "HungerGames" && x.Map != "Island" && warned == 0, "listed maps decide the mode");
    x = Of(one, "Scattered", "", "Random", ""); Check(x.Mode.Id == "HungerGames" && warned == 1, "a mode without a map");
    var pm = new List<string>(); var pp = new List<string>(); string last = null; var seen = new HashSet<string>();
    for (int i = 0; i < 60; i++) { var c = Choice.Of(both, p => false, "Random", "", "Random", "", pm, pp, random, w => Check(false, w)); Check(c.Mode.Id != last, "the same mode twice"); last = c.Mode.Id; seen.Add(c.Map); Rotation.Played(pm, c.ModePool, c.Mode.Id); Rotation.Played(pp, c.MapPool, c.Map); }
    Check(seen.Count == 4, "every map comes up with the modes in turns");
    // The game's own map and mode.
    var full = new Dictionary<string, MapStyle>(both) { ["TABG"] = MapStyle.Original };
    x = Of(full, "standard", "", "Random", ""); Check(x.Map == "TABG" && x.Mode.Id == "Standard" && warned == 0, "standard mode");
    x = Of(full, "Random", "", "TABG", ""); Check(x.Mode.Id == "Standard" && x.ModePool.Count == 1 && warned == 0, "standard map");
    x = Of(full, "StandardPlus", "", "TABG", ""); Check(x.Mode.Id == "Standard" && warned == 1, "a mode without its plugin");
    x = Of(full, "HungerGames", "", "TABG", ""); Check(x.Mode.Id == "HungerGames" && x.Map != "TABG" && warned == 1, "hunger games not on the game's map");
    x = Of(full, "Random", "HungerGames", "Random", ""); Check(x.Mode.Id == "HungerGames" && warned == 0, "standard left out of the shuffle");
    plus = true; x = Of(full, "StandardPlus", "", "Random", ""); Check(x.Mode.Id == "StandardPlus" && x.Map == "TABG" && warned == 0, "standard+");
    x = Of(full, "Random", "", "TABG", ""); Check(x.ModePool.Count == 2, "both on the game's map, not the race");
    x = Of(full, "Random", "", "Random", ""); Check(!x.ModePool.Contains("Race"), "no race by chance"); x = Of(full, "Race", "", "Random", ""); Check(x.Mode.Id == "Race" && warned == 0, "race named"); x = Of(full, "Random", "Race", "Random", ""); Check(x.Mode.Id == "Race" && x.Map == "TABG" && warned == 0, "race listed");
}

// Random starts: never shared, another set each match, strangers apart and partners together.
void TestScatter(string id, MapSpots spots)
{
    var seen = new HashSet<int>(); var loot = new HashSet<V3>(); float closest = 999, mates = 0;
    float Apart(int a, int b) { V3 d = spots.Starts[a] - spots.Starts[b]; return (float)Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z); }
    for (int match = 0; match < 300; match++)
    {
        var random = new Random(match);
        var alone = Scatter.Starts(spots.Starts, Enumerable.Range(0, 8).ToList(), random);
        Check(alone.Count == 8 && alone.Distinct().Count() == 8, id + " starts are shared");
        for (int a = 0; a < 8; a++) for (int b = 0; b < a; b++) closest = Math.Min(closest, Apart(alone[a], alone[b]));
        seen.UnionWith(alone);
        var pairs = Scatter.Starts(spots.Starts, new List<int> { 1, 1, 2, 2 }, random); mates = Math.Max(mates, Math.Max(Apart(pairs[0], pairs[1]), Apart(pairs[2], pairs[3])));
        var some = Scatter.Loot(spots.Loot, random); Check(some.Count == Math.Ceiling(spots.Loot.Count * .7), "loot share"); foreach (var l in some) loot.Add(l.At);
    }
    Check(seen.Count == spots.Starts.Count && loot.Count == spots.Loot.Count, id + ": every place comes up");
    Check(Scatter.Starts(spots.Starts, Enumerable.Range(0, 60).ToList(), new Random(1)).Count == spots.Starts.Count, "more players than starts");
    Console.WriteLine($"{id}: 8 strangers begin at least {closest:0} m apart, partners at most {mates:0} m");
}

void TestMap(string id)
{
    var map = MapMesh.Load(id); var spots = MapSpots.Load(id);
    bool scattered = spots.Style == MapStyle.Scattered;
    Check(spots.Starts.Count >= 8 && spots.Starts.Count <= (scattered ? 60 : 48), "starts"); Check(spots.Loot.All(l => l.Tier == Tier.Scattered) == scattered, "kinds of loot"); Check(spots.Radius >= 40 && map.Spots.Radius == spots.Radius && map.Spots.Loot.Count == spots.Loot.Count && spots.Low <= 0 && spots.High > 3, "radius");
    if (scattered) TestScatter(id, spots);
    var grid = new Dictionary<(int, int), List<(V3, V3, V3, bool)>>();
    foreach (var g in map.Solid) for (int q = 0; q < g.Count; q++)
    {
        V3 a = g.Corner(q * 4), b = g.Corner(q * 4 + 1), c = g.Corner(q * 4 + 2), d = g.Corner(q * 4 + 3);
        foreach (var t in new[] { (a, b, c, V3.Cross(b - a, c - a).Y > 0), (a, c, d, V3.Cross(c - a, d - a).Y > 0) })
        {
            if (Math.Abs(V3.Cross(t.Item2 - t.Item1, t.Item3 - t.Item1).Y) < 1e-6f) continue;
            int F(float v) => (int)Math.Floor(v / 4);
            for (int x = F(Math.Min(t.Item1.X, Math.Min(t.Item2.X, t.Item3.X))); x <= F(Math.Max(t.Item1.X, Math.Max(t.Item2.X, t.Item3.X))); x++)
                for (int z = F(Math.Min(t.Item1.Z, Math.Min(t.Item2.Z, t.Item3.Z))); z <= F(Math.Max(t.Item1.Z, Math.Max(t.Item2.Z, t.Item3.Z))); z++)
                { if (!grid.TryGetValue((x, z), out var l)) grid[(x, z)] = l = new(); l.Add(t); }
        }
    }
    (float floor, float roof) Probe(float x, float y, float z)
    {
        float floor = -999, roof = 999;
        if (grid.TryGetValue(((int)Math.Floor(x / 4), (int)Math.Floor(z / 4)), out var l)) foreach (var (a, b, c, up) in l)
        {
            float d = (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
            float v = ((x - a.X) * (c.Z - a.Z) - (c.X - a.X) * (z - a.Z)) / d, w = ((b.X - a.X) * (z - a.Z) - (x - a.X) * (b.Z - a.Z)) / d;
            if (v < 0 || w < 0 || v + w > 1) continue;
            float h = a.Y + v * (b.Y - a.Y) + w * (c.Y - a.Y);
            if (up && h <= y + .02f) floor = Math.Max(floor, h);
            if (!up && h >= y - .02f) roof = Math.Min(roof, h);
        }
        return (floor, roof);
    }
    foreach (var p in spots.Starts) foreach (var (dx, dz) in new[] { (0f, 0f), (.4f, .1f), (-.4f, .1f), (.1f, .4f), (.1f, -.4f) })
    { var (f, r) = Probe(p.X + dx + .003f, p.Y + .1f, p.Z + dz + .005f); Check(Math.Abs(f - p.Y) < .1f && r - f > 1.8f, $"{id} start {p.X} {p.Y} {p.Z}: floor {f} roof {r}"); }
    foreach (var l in spots.Loot)
    { var (f, r) = Probe(l.At.X + .013f, l.At.Y, l.At.Z + .017f); Check(l.At.Y - f < .5f && r - l.At.Y > .5f, $"{id} loot {l.Tier} {l.At.X} {l.At.Y} {l.At.Z}: floor {f} roof {r}"); }
    foreach (var c in spots.Chests)
    {
        var (f, r) = Probe(c.Out.X + .003f, c.Out.Y, c.Out.Z + .005f); Check(c.Out.Y - f < 1.6f && r - c.Out.Y > .5f, $"{id} chest {c.At.X} {c.At.Y} {c.At.Z} opens to {c.Out.X} {c.Out.Y} {c.Out.Z}: floor {f} roof {r}");
        var (lid, _) = Probe(c.At.X + .003f, c.At.Y + .9f, c.At.Z + .005f); Check(Math.Abs(lid - c.At.Y - 14 / 16f) < .01f, $"{id} chest {c.At.X} {c.At.Y} {c.At.Z} is solid: {lid}");
    }
    var middle = spots.Chests.Where(c => c.Centre).ToList(); if (!scattered && map.Spots.Named) Check((middle.Count >= 6 || spots.Loot.Any(l => l.Tier == Tier.Cornucopia)) && middle.All(c => c.At.X * c.At.X + c.At.Z * c.At.Z < 400), $"{id} chests in the middle: {middle.Count}");
    // Whoever comes back stands on a floor with room above, inside the zone, away from the others while there is space.
    if (!scattered) for (int n = 0; n < 400; n++)
    {
        var random = new Random(n); var zone = new Zone(spots.Radius, 0, 10, 75, 35, 30).At(10 + n * 1.4f); if (zone.Phase == Phase.Final) break;
        var others = Enumerable.Range(0, n % 9).Select(_ => spots.Loot[random.Next(spots.Loot.Count)].At).ToList();
        V3 p = Scatter.Respawn(spots, zone, others, random); var (f, r) = Probe(p.X + .003f, p.Y + .3f, p.Z + .005f);
        Check(Math.Abs(p.Y - f) < .2f && r - f > 1.75f, $"{id} respawn {p.X} {p.Y} {p.Z}: floor {f} roof {r}"); Check(p.X * p.X + p.Z * p.Z < zone.Radius * zone.Radius, $"{id} respawn outside the zone {zone.Radius}");
        if (zone.NextRadius > 90) Check(others.All(o => (o.X - p.X) * (o.X - p.X) + (o.Z - p.Z) * (o.Z - p.Z) + 9 * (o.Y - p.Y) * (o.Y - p.Y) >= 1599), $"{id} respawn beside someone");
    }
    if (map.Spots.Named) Check(spots.Loot.All(l => l.Tier != Tier.Chest), "chests");
    if (id == "SurvivalGames4") { Check(map.WaterAt(-190, -4, -5, out float surface) && surface < -3 && surface > -3.3f, "the lake is water: " + surface); Check(!map.WaterAt(0, -5, 10, out _), "the pit is dry"); }
    foreach (var l in map.Ladders) { Check(l.Top > l.Bottom && Math.Abs(l.WallX) + Math.Abs(l.WallZ) == 1, "ladder"); Check(map.LadderAt(l.X - l.WallX * .3f, l.Bottom + 1, l.Z - l.WallZ * .3f, out _), "climbable"); }
    Console.WriteLine($"{spots.Title}: {map.Seen.Sum(g => g.Count)} quads seen in {map.Seen.Length} meshes, {map.Solid.Sum(g => g.Count)} solid, {map.Looks.Length} looks, {map.Ladders.Length} ladders, {spots.Loot.Count} loot spots, {spots.Chests.Count} chests, {middle.Count} in the middle");
}
