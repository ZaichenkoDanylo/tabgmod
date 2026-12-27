using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HungerGames.MinecraftMaps;
using HungerGames.Updater;

// Tests <a world up to 1.12 with a ring of pedestals> <empty folder for the maps made>
// Writes the same world the way Minecraft 1.13, 1.16, 1.18 and Beta do, and expects the same map from each.
int failures = 0;
void Check(bool ok, string what) { if (!ok) { failures++; Console.WriteLine("FAIL " + what); } }
string temporary = Directory.CreateTempSubdirectory().FullName;

var chunks = new List<(int X, int Z, List<Section> S)>();
List<string> keys;
using (var files = FileSet.Of(args[0], temporary))
{
    var world = new World(files, World.Find(files)[0], args[0]);
    world.Read(-20, 20, -20, 20, (x, z, s) => { lock (chunks) chunks.Add((x, z, s)); });
    keys = world.Palette.Keys;
}
var tall = new Dictionary<(int, int, int, int), int>();

(Plan plan, Converter made, byte[] map) Make(string path, Action<Plan> change = null)
{
    using var files = FileSet.Of(path, temporary);
    var world = new World(files, World.Find(files)[0], path);
    var finder = new Finder(world, s => { });
    Check(world.BadChunks == 0 && finder.Unknown.Count == 0, path + ": bad chunks " + world.BadChunks + ", unknown " + string.Join(",", finder.Unknown));
    change?.Invoke(finder.Plan);
    byte[] map = Converter.Convert(world, finder.Plan, s => { }, out var made);
    return (finder.Plan, made, map);
}

var expected = Make(args[0]);
File.WriteAllBytes(Path.Combine(args[1], "Original.hgmap"), expected.map);
Check(Make(args[0]).map.SequenceEqual(expected.map), "the same world gives the same file");
Console.WriteLine($"original: {expected.made.SeenQuads} seen, {expected.made.SolidQuads} solid");
foreach (string format in new[] { "1.13", "1.16", "1.18", "Beta" })
{
    string folder = Path.Combine(temporary, format, "New World"); Directory.CreateDirectory(Path.Combine(folder, "region"));
    foreach (var region in chunks.GroupBy(c => (X: c.X >> 5, Z: c.Z >> 5)))
        File.WriteAllBytes(Path.Combine(folder, "region", $"r.{region.Key.X}.{region.Key.Z}." + (format == "Beta" ? "mcr" : "mca")), Region(region.ToList(), format));
    var got = Make(folder);
    File.WriteAllBytes(Path.Combine(args[1], "Format" + format.Replace(".", "") + ".hgmap"), got.map);
    Console.WriteLine($"{format}: centre {got.plan.CentreX} {got.plan.Floor} {got.plan.CentreZ}, radius {got.plan.Radius}, {got.plan.Pedestals.Count} pedestals, {got.made.SeenQuads} seen, {got.made.SolidQuads} solid, {got.made.Result.Chests.Count} chests");
    Check(got.plan.CentreX == expected.plan.CentreX && got.plan.CentreZ == expected.plan.CentreZ && got.plan.Floor == expected.plan.Floor && got.plan.Radius == expected.plan.Radius && got.plan.Pedestals.Count == expected.plan.Pedestals.Count, format + " plan");
    // Two old blocks can become the same new one, and then a few faces join.
    Check(Math.Abs(got.made.SeenQuads - expected.made.SeenQuads) < 20 && got.made.SolidQuads == expected.made.SolidQuads && got.made.Result.Chests.Count == expected.made.Result.Chests.Count, format + " map");
}

// Another middle, without pedestals, in both modes; and the smallest circle.
var other = Make(args[0], p => { p.CentreX += 70; p.Pedestals.Clear(); p.Radius = 60; }); Check(other.made.Result.Starts.Count >= 8 && other.made.Result.Chests.Any(c => c.Middle), "own ring"); File.WriteAllBytes(Path.Combine(args[1], "OwnRing.hgmap"), other.map);
other = Make(args[0], p => { p.Scattered = true; p.Radius = 120; }); Check(other.made.Result.Starts.Count == 40 && other.made.Result.Loot.Count == 150, "scattered"); File.WriteAllBytes(Path.Combine(args[1], "Scattered.hgmap"), other.map);

// Other pedestals than those of the test world, on a small island with a few huts.
foreach (var (count, ring, block, wide) in new[] { (12, 15, "#35", true), (16, 22, "#44:0", false), (8, 9, "#41:0", false), (24, 32, "#98:0", true), (20, 27, "#1:6", true) })
{
    keys = new List<string> { "air", "#2:0", "#5:0", "#54:2" }; int cx = 37, cz = -21;
    ushort K(string k) { int i = keys.IndexOf(k); if (i < 0) { i = keys.Count; keys.Add(k); } return (ushort)i; }
    var cells = new Dictionary<(int, int), ushort[]>();
    void Set(int x, int y, int z, ushort k) { if (!cells.TryGetValue((x >> 4, z >> 4), out var c)) cells[(x >> 4, z >> 4)] = c = new ushort[4096]; c[(y & 15) << 8 | (z & 15) << 4 | x & 15] = k; }
    for (int x = -90; x <= 90; x++) for (int z = -90; z <= 90; z++) if (x * x + z * z < 8100) { Set(cx + x, 64, cz + z, 1); if ((x + 200) % 40 < 7 && (z + 200) % 40 < 7 && x * x + z * z > 45 * 45 && ((x + 200) % 40 % 6 == 0 && (z + 200) % 40 != 3 || (z + 200) % 40 % 6 == 0)) for (int y = 65; y < 69; y++) Set(cx + x, y, cz + z, 2); }
    for (int i = 0; i < count; i++)
    {
        int x = cx + (int)Math.Round(Math.Sin(i * 2 * Math.PI / count) * ring), z = cz + (int)Math.Round(Math.Cos(i * 2 * Math.PI / count) * ring); string b = block == "#35" ? "#35:" + i : block;
        for (int a = -1; a <= 1; a++) for (int c = -1; c <= 1; c++) if (wide || a == 0 && c == 0) Set(x + a, 65, z + c, K(b));
    }
    string folder = Path.Combine(temporary, "island" + count); Directory.CreateDirectory(Path.Combine(folder, "region"));
    foreach (var region in cells.GroupBy(c => (X: c.Key.Item1 >> 5, Z: c.Key.Item2 >> 5)))
        File.WriteAllBytes(Path.Combine(folder, "region", $"r.{region.Key.X}.{region.Key.Z}.mca"), Region(region.Select(c => (c.Key.Item1, c.Key.Item2, new List<Section> { new Section { Y = 4, Blocks = c.Value } })).ToList(), "1.18"));
    var got = Make(folder); File.WriteAllBytes(Path.Combine(args[1], "Island" + count + ".hgmap"), got.map);
    Console.WriteLine($"island {count}: centre {got.plan.CentreX} {got.plan.Floor} {got.plan.CentreZ}, radius {got.plan.Radius}, {got.plan.Pedestals.Count} pedestals, {got.made.Result.Chests.Count} chests, {got.made.Result.Loot.Count} loot");
    Check(Math.Abs(got.plan.CentreX - cx - .5) < 1.1 && Math.Abs(got.plan.CentreZ - cz - .5) < 1.1 && got.plan.Pedestals.Count == count && Math.Abs(got.plan.Radius - 90) < 6 && !got.plan.Scattered, "island with " + count);
}

// Broken worlds: a message or a map with a gap, but no crash.
var random = new Random(1);
string broken = Path.Combine(temporary, "broken", "region"); Directory.CreateDirectory(broken);
string good = Directory.GetFiles(Path.Combine(temporary, "1.18", "New World", "region"))[0];
for (int i = 0; i < 12; i++)
{
    byte[] data = File.ReadAllBytes(good);
    if (i % 3 == 0) data = data.Take(random.Next(data.Length)).ToArray();
    else for (int k = 0; k < (i % 3 == 1 ? 60 : 4000); k++) data[random.Next(i % 3 == 1 ? 4096 : data.Length)] = (byte)random.Next(256);
    File.WriteAllBytes(Path.Combine(broken, Path.GetFileName(good)), data);
    try { using var files = FileSet.Of(Path.GetDirectoryName(broken), temporary); var w = new World(files, World.Find(files)[0], "x"); var f = new Finder(w, s => { }); Converter.Convert(w, f.Plan, s => { }, out _); }
    catch (UserException) { }
    catch (Exception e) { Check(false, "broken world " + i + ": " + e); }
}
foreach (var (name, content) in new[] { ("page.zip", "<html>"), ("cut.zip", "PK\u0003\u0004rubbish"), ("empty.zip", "") })
{
    string path = Path.Combine(temporary, name); File.WriteAllText(path, content);
    try { FileSet.Of(path, temporary).Dispose(); Check(false, name + " opens"); } catch (UserException) { }
}
string bedrock = Path.Combine(temporary, "b.mcworld");
using (var zip = ZipFile.Open(bedrock, ZipArchiveMode.Create)) { zip.CreateEntry("levelname.txt"); zip.CreateEntry("db/CURRENT"); }
using (var files = FileSet.Of(bedrock, temporary)) try { World.Find(files); Check(false, "bedrock"); } catch (UserException e) { Check(e.Message.Contains("Bedrock"), "bedrock message"); }
Check(Finder.IdOf("Голодні ігри: Sg4's map!") == "HolodniIhrySg4SMap" || Finder.IdOf("Голодні ігри: Sg4's map!").All(char.IsLetterOrDigit), "id");
Console.WriteLine(Finder.IdOf("Голодні ігри: Sg4's map!") + " " + Finder.IdOf("地図"));
Directory.Delete(temporary, true);
Console.WriteLine(failures == 0 ? "ALL OK" : failures + " failures");
return failures;

byte[] Region(List<(int X, int Z, List<Section> S)> all, string format)
{
    var head = new byte[8192]; var body = new MemoryStream(); int sector = 2;
    foreach (var c in all)
    {
        var raw = new MemoryStream(); var n = new Nbtw(raw); Chunk(n, c, format);
        var packed = new MemoryStream(); using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) raw.WriteTo(z);
        int length = (int)packed.Length + 1, sectors = (length + 4 + 4095) / 4096, i = ((c.Z & 31) * 32 + (c.X & 31)) * 4;
        head[i] = (byte)(sector >> 16); head[i + 1] = (byte)(sector >> 8); head[i + 2] = (byte)sector; head[i + 3] = (byte)sectors;
        body.Write(new[] { (byte)(length >> 24), (byte)(length >> 16), (byte)(length >> 8), (byte)length, (byte)2 }); packed.WriteTo(body); body.Write(new byte[sectors * 4096 - length - 4]); sector += sectors;
    }
    return head.Concat(body.ToArray()).ToArray();
}

// Names as newer versions write them. What old files leave out, they say.
string Newer(Section s, int i, List<Section> column)
{
    ushort At(int up) { int y = s.Y * 16 + (i >> 8) + up; var t = column.FirstOrDefault(q => q.Y == y >> 4); return t.Blocks == null || y < 0 ? (ushort)0 : t.Blocks[(y & 15) << 8 | i & 255]; }
    string key = keys[s.Blocks[i]]; if (key == "air") return key;
    (int id, int d) Split(string k) { if (k[0] != '#') return (0, 0); var p = k.Substring(1).Split(':'); return (int.Parse(p[0]), int.Parse(p[1])); }
    var (id, data) = Split(key);
    if (id == 175 && data >= 8 && Split(keys[At(-1)]) is (175, < 8) b) data = b.Item2 | 8;
    string name = OldBlocks.Name(id, data);
    if ((id == 2 || id == 110 || id == 3 && data == 2) && Split(keys[At(1)]).id is 78 or 80) name += "[snowy=true]";
    return name;
}

void Chunk(Nbtw n, (int X, int Z, List<Section> S) c, string format)
{
    n.Begin(""); if (format != "1.18") n.Begin("Level");
    n.Int("xPos", c.X); n.Int("zPos", c.Z);
    if (format == "Beta")
    {
        var blocks = new byte[32768]; var data = new byte[16384];
        foreach (var s in c.S.Where(s => s.Y < 8)) for (int i = 0; i < 4096; i++)
        {
            string k = keys[s.Blocks[i]]; if (k == "air") continue; var p = k.Substring(1).Split(':'); int at = (i & 15) << 11 | (i >> 4 & 15) << 7 | s.Y << 4 | i >> 8;
            blocks[at] = (byte)int.Parse(p[0]); data[at >> 1] |= (byte)(int.Parse(p[1]) << (at & 1) * 4);
        }
        n.Bytes("Blocks", blocks); n.Bytes("Data", data);
    }
    else
    {
        n.List(format == "1.18" ? "sections" : "Sections", 10, c.S.Count);
        foreach (var s in c.S)
        {
            var states = Enumerable.Range(0, 4096).Select(i => Newer(s, i, c.S)).ToArray(); var palette = states.Distinct().ToList();
            int bits = 4; while (1 << bits < palette.Count) bits++;
            var longs = new ulong[format == "1.13" ? 64 * bits : (4095 / (64 / bits)) + 1];
            for (int i = 0; i < 4096; i++)
            {
                ulong v = (ulong)palette.IndexOf(states[i]);
                if (format == "1.13") { int bit = i * bits; longs[bit >> 6] |= v << (bit & 63); if ((bit & 63) + bits > 64) longs[(bit >> 6) + 1] |= v >> 64 - (bit & 63); }
                else longs[i / (64 / bits)] |= v << i % (64 / bits) * bits;
            }
            n.Byte("Y", (byte)s.Y); if (format == "1.18") n.Begin("block_states");
            n.List(format == "1.18" ? "palette" : "Palette", 10, palette.Count);
            foreach (string p in palette)
            {
                int b = p.IndexOf('['); n.Text("Name", "minecraft:" + (b < 0 ? p : p.Substring(0, b)));
                if (b >= 0) { n.Begin("Properties"); foreach (string q in p.Substring(b + 1).TrimEnd(']').Split(',')) n.Text(q.Split('=')[0], q.Split('=')[1]); n.End(); }
                n.End();
            }
            if (palette.Count > 1) n.Longs(format == "1.18" ? "data" : "BlockStates", longs);
            if (format == "1.18") n.End();
            n.End();
        }
    }
    if (format != "1.18") n.End();
    n.End();
}

sealed class Nbtw
{
    private readonly Stream _s;
    public Nbtw(Stream s) => _s = s;
    private void Head(int type, string name) { _s.WriteByte((byte)type); Str(name); }
    private void Str(string t) { byte[] b = Encoding.UTF8.GetBytes(t); _s.WriteByte((byte)(b.Length >> 8)); _s.WriteByte((byte)b.Length); _s.Write(b); }
    private void Num(long v, int bytes) { for (int i = bytes - 1; i >= 0; i--) _s.WriteByte((byte)(v >> i * 8)); }
    public void Begin(string name) => Head(10, name);
    public void End() => _s.WriteByte(0);
    public void Byte(string name, byte v) { Head(1, name); _s.WriteByte(v); }
    public void Int(string name, int v) { Head(3, name); Num(v, 4); }
    public void Text(string name, string v) { Head(8, name); Str(v); }
    public void Bytes(string name, byte[] v) { Head(7, name); Num(v.Length, 4); _s.Write(v); }
    public void Longs(string name, ulong[] v) { Head(12, name); Num(v.Length, 4); foreach (ulong l in v) Num((long)l, 8); }
    public void List(string name, int type, int count) { Head(9, name); _s.WriteByte((byte)type); Num(count, 4); }
}
