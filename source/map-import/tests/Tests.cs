using System;
using System.IO;
using System.Linq;
using HungerGames.MapImport;
using HungerGames.Updater;

/// <summary>mono Tests.exe [folder from make_test_map.py] [map file to write] [Source2Viewer-CLI] [a small .vpk]</summary>
internal static class Tests
{
    private static int _failures;

    private static void Check(bool ok, string what)
    {
        if (ok) return;
        _failures++;
        Console.WriteLine("FAIL " + what);
    }

    private static int Main(string[] args)
    {
        string maps = Path.Combine(args[0], "map", "maps");
        double[] brick = Png.Average(Path.Combine(maps, "wall_brick.png"));
        Check(brick.SequenceEqual(new double[] { 180, 90, 70, 255 }), "PNG colour: " + string.Join(" ", brick));

        var glb = new Glb(Path.Combine(maps, "testmap.glb"));
        foreach (string name in new[] { "box6", "mirrored" })
        {
            var t = glb.Pieces.First(p => p.Name == name).Triangles;
            var middle = t.Aggregate(new Vec(), (s, x) => s + x.A + x.B + x.C) * (1.0 / (3 * t.Count));
            Check(t.All(x => Vec.Dot(x.Cross, x.A - middle) > 0), name + " faces outwards");
        }

        // A dump by Source 2 Viewer of a map with lists of numbers.
        var place = Converter.Spawns("====0====\nclassname                      \"info_player_counterterrorist\"\norigin                         [ -80.74011, 1e2, 130.9989 ]\nangles                         [ -0.0, 0.0, 0.0 ]\n");
        Check(place.Count == 1 && (place[0] - new Vec(100, 130.9989, 80.74011) * 0.0254).Length < 1e-6, "spawns in lists");

        string[] entities = Directory.GetFiles(Path.Combine(args[0], "entities"));
        byte[] Make() => Converter.Convert("Test", Path.Combine(maps, "testmap.glb"), new[] { Path.Combine(maps, "testmap", "world_physics.glb") }, entities, Console.WriteLine);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        byte[] map = Make();
        Console.WriteLine("Converted in " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s, " + map.Length + " bytes");
        Check(Files.Sha256(map) == Files.Sha256(Make()), "the same map twice gives the same file");
        File.WriteAllBytes(args[1], map);

        if (args.Length > 3)
        {
            // Not a playable map, so the honest end of this is a message about missing parts.
            var exporter = new Exporter(Path.Combine(args[0], "tool"), Console.WriteLine) { Tool = args[2] };
            try
            {
                exporter.Convert(args[3], "x");
                Check(false, "a map without spawns must be refused");
            }
            catch (UserException e)
            {
                Console.WriteLine("Refused: " + e.Message);
            }
        }
        Console.WriteLine(_failures == 0 ? "ALL OK" : _failures + " failures");
        return _failures;
    }
}
