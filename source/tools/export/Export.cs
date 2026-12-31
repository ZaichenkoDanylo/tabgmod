using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

/// <summary>
/// The mod makes its models and sounds in code. This writes them as files that other programs open:
///   dotnet run --project tools/export -- (folder with the mod's DLLs) (folder for models) (folder for sounds)
/// Models become .obj with .mtl, in metres, y up. Sounds become .wav.
/// </summary>
internal static class Export
{
    // Classes with functions that return a Shape, and classes with functions that return a wave.
    private static readonly string[] ModelClasses = { "Models", "SmallModels", "LuckyModels", "JarModels" }, SoundClasses = { "Shots", "Voices", "Waves", "Noises" };
    private const BindingFlags Open = BindingFlags.Public | BindingFlags.Static;
    private static int _models, _sounds;

    private static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.WriteLine("Export <folder with the mod's DLLs> <folder for models> <folder for sounds>");
            return 1;
        }
        foreach (string part in new[] { "Weapons", "Tablet", "Vehicles", "Race" })
        {
            Assembly dll = Assembly.LoadFrom(Path.GetFullPath(Path.Combine(args[0], "HungerGames." + part + ".dll")));
            string models = Path.Combine(args[1], part.ToLowerInvariant()), sounds = Path.Combine(args[2], part.ToLowerInvariant());
            foreach (Type type in ModelClasses.Select(n => dll.GetType("HungerGames." + part + "." + n)).Where(t => t != null))
                foreach (MethodInfo make in type.GetMethods(Open).Where(m => m.ReturnType.Name == "Shape"))
                    foreach ((string name, object[] with) in Calls(make))
                        SaveShape(models, name, make.Invoke(null, with));
            foreach (Type type in SoundClasses.Select(n => dll.GetType("HungerGames." + part + "." + n)).Where(t => t != null))
            {
                FieldInfo rate = type.GetField("Rate", Open);
                if (rate == null)
                    continue; // The one that plays them.
                foreach (MethodInfo make in type.GetMethods(Open).Where(m => m.ReturnType == typeof(short[]) && m.GetParameters().Length == 0))
                    SaveWave(sounds, make.Name, (short[])make.Invoke(null, null), (int)rate.GetRawConstantValue());
            }
            if (part == "Race")
                SaveTrack(models, dll);
        }
        Console.WriteLine(_models + " models, " + _sounds + " sounds");
        return 0;
    }

    /// <summary>One call for each kind that a model comes in.</summary>
    private static IEnumerable<(string, object[])> Calls(MethodInfo make)
    {
        ParameterInfo[] wants = make.GetParameters();
        if (wants.Length == 0)
            return new[] { (make.Name, new object[0]) };
        // Only what the slot machine's reels show has a picture of its own.
        if (wants.Length == 1 && wants[0].ParameterType.Name == "Luck")
            return ((IEnumerable)make.DeclaringType.Assembly.GetType(make.DeclaringType.Namespace + ".Odds").GetField("Reel").GetValue(null)).Cast<object>().Select(v => (make.Name + "-" + v, new[] { v }));
        if (wants.Length == 1 && wants[0].ParameterType.IsEnum && wants[0].ParameterType.Name != "Paint")
            return Enum.GetValues(wants[0].ParameterType).Cast<object>().Where(v => v.ToString() != "Count").Select(v => (make.Name + "-" + v, new[] { v }));
        // The jar's size, and doors, which are blue and orange.
        if (wants.Length == 2 && wants.All(p => p.ParameterType == typeof(float)))
            return new[] { ("Jar-" + make.Name, new object[] { 1.25f, 3.4f }) };
        if (wants.Length == 1 && wants[0].ParameterType.Name == "Paint")
            return (wants[0].HasDefaultValue ? new[] { Enum.ToObject(wants[0].ParameterType, wants[0].DefaultValue) } : new[] { "Blue", "Orange" }.Select(c => Enum.Parse(wants[0].ParameterType, c)))
                .Select(v => (make.Name + "-" + v, new[] { v }));
        throw new NotSupportedException(make.DeclaringType + "." + make.Name + " wants something this tool doesn't know");
    }

    private static T Get<T>(object from, string name)
    {
        Type type = from.GetType();
        return (T)(type.GetField(name)?.GetValue(from) ?? type.GetProperty(name)?.GetValue(from));
    }

    private static (float, float, float) Point(object p) => (Get<float>(p, "X"), Get<float>(p, "Y"), Get<float>(p, "Z"));

    private static void SaveShape(string folder, string name, object shape)
    {
        var points = Get<IEnumerable>(shape, "Points").Cast<object>().Select(Point).ToList();
        var paints = Get<IEnumerable>(shape, "Paints").Cast<object>().ToList();
        var colours = (byte[,])shape.GetType().GetField("Colours").GetValue(null);
        SaveModel(folder, name, paints.Select((p, i) => (p.ToString(), points[i * 3], points[i * 3 + 1], points[i * 3 + 2])),
            paints.Distinct().ToDictionary(p => p.ToString(), p => (colours[Convert.ToInt32(p), 0], colours[Convert.ToInt32(p), 1], colours[Convert.ToInt32(p), 2])));
    }

    /// <summary>The race track has a builder of its own. Its colours are those of View.cs.</summary>
    private static void SaveTrack(string folder, Assembly dll)
    {
        object track = Activator.CreateInstance(dll.GetType("HungerGames.Race.Track"));
        object all = dll.GetType("HungerGames.Race.Scenery").GetMethod("Build", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new[] { track });
        var faces = new List<(string, (float, float, float), (float, float, float), (float, float, float))>();
        foreach (object part in Get<IEnumerable>(all, "Parts"))
        {
            string mat = Get<object>(part, "Mat").ToString();
            if (mat == "Unseen")
                continue;
            var points = Get<IEnumerable>(part, "Vertices").Cast<object>().Select(Point).ToList();
            var corners = Get<List<int>>(part, "Triangles");
            for (int i = 0; i < corners.Count; i += 3)
                faces.Add((mat, points[corners[i]], points[corners[i + 1]], points[corners[i + 2]]));
        }
        SaveModel(folder, "Track", faces, new Dictionary<string, (byte, byte, byte)>
        {
            { "Asphalt", (66, 68, 74) }, { "Line", (238, 238, 232) }, { "KerbRed", (206, 46, 40) }, { "KerbWhite", (240, 240, 240) }, { "Wall", (222, 226, 232) }, { "WallStripe", (226, 62, 50) },
            { "Concrete", (152, 152, 156) }, { "Grass", (104, 164, 68) }, { "DarkGrass", (72, 126, 52) }, { "Rock", (122, 106, 92) }, { "Trunk", (98, 74, 44) }, { "Leaves", (62, 138, 46) },
            { "Boost", (30, 190, 255) }, { "Checker", (245, 245, 245) }, { "Banner", (246, 180, 40) }, { "Steel", (120, 128, 140) }
        });
    }

    private static void SaveModel(string folder, string name, IEnumerable<(string Paint, (float, float, float) A, (float, float, float) B, (float, float, float) C)> faces, Dictionary<string, (byte, byte, byte)> colours)
    {
        var points = new StringBuilder();
        var sides = new StringBuilder();
        var known = new Dictionary<(float, float, float), int>();
        int Index((float X, float Y, float Z) p)
        {
            if (!known.TryGetValue(p, out int i))
            {
                known[p] = i = known.Count + 1;
                // Unity's x points the other way than in an .obj file.
                points.Append(FormattableString.Invariant($"v {-p.X:0.#####} {p.Y:0.#####} {p.Z:0.#####}\n"));
            }
            return i;
        }
        foreach (var paint in faces.GroupBy(f => f.Paint))
        {
            sides.Append("usemtl " + paint.Key + "\n");
            foreach (var f in paint)
                sides.Append("f " + Index(f.A) + " " + Index(f.C) + " " + Index(f.B) + "\n");
        }
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".obj"), "mtllib " + name + ".mtl\no " + name + "\n" + points + "s off\n" + sides);
        File.WriteAllText(Path.Combine(folder, name + ".mtl"), string.Concat(colours.Select(c =>
            "newmtl " + c.Key + "\nKd " + string.Join(" ", new[] { c.Value.Item1, c.Value.Item2, c.Value.Item3 }.Select(v => (v / 255f).ToString("0.###", CultureInfo.InvariantCulture))) + "\n")));
        _models++;
    }

    private static void SaveWave(string folder, string name, short[] wave, int rate)
    {
        Directory.CreateDirectory(folder);
        using var file = new BinaryWriter(File.Create(Path.Combine(folder, name + ".wav")));
        int bytes = wave.Length * 2;
        file.Write(Encoding.ASCII.GetBytes("RIFF")); file.Write(36 + bytes); file.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        file.Write(16); file.Write((short)1); file.Write((short)1); file.Write(rate); file.Write(rate * 2); file.Write((short)2); file.Write((short)16);
        file.Write(Encoding.ASCII.GetBytes("data")); file.Write(bytes);
        foreach (short s in wave)
            file.Write(s);
        _sounds++;
    }
}
