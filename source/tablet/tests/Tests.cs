using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HungerGames.Tablet;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp, checks the messages and draws the inventory picture.</summary>
internal static class Tests
{
    private static int _bad;

    private static int Main(string[] args)
    {
        string[] folders = args.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = folders.Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        Run(args[0], folders);
        Console.WriteLine(_bad + " problems");
        return _bad;
    }

    private static void Check(bool good, string what)
    {
        if (good) return;
        _bad++;
        Console.WriteLine("BAD " + what);
    }

    /// <summary>The odds, the reels and the pictures of lucky blocks and machines.</summary>
    private static void Luck()
    {
        Check(Odds.Block.Length == (int)HungerGames.Tablet.Luck.Count && Odds.Machine.Length == Odds.Block.Length, "odds");
        Check(Message.Read(new Message { What = Message.Kind.Luck, Number = (byte)HungerGames.Tablet.Luck.Count }.Write()) == null, "unknown luck accepted");
        Check(Odds.ArenaBlock.Length == Odds.Block.Length && Odds.ArenaBlock[(int)HungerGames.Tablet.Luck.Cars] == 0 && Odds.ArenaBlock[(int)HungerGames.Tablet.Luck.Tablet] == 0, "odds on the arena");
        foreach (int[] odds in new[] { Odds.Block, Odds.ArenaBlock, Odds.Machine })
        {
            var seen = new int[odds.Length];
            for (int i = 0; i < 10000; i++)
                seen[(int)Odds.Pick(odds, i / 10000.0)]++;
            for (int i = 0; i < odds.Length; i++)
                Check(Math.Abs(seen[i] / 10000.0 - odds[i] / (double)odds.Sum()) < 0.002, "odds of " + (HungerGames.Tablet.Luck)i);
        }
        for (int i = 0; i < Odds.Machine.Length; i++)
            for (int chance = 0; chance < 100 && Odds.Machine[i] > 0; chance++)
            {
                int[] stops = Odds.Stops((HungerGames.Tablet.Luck)i, chance);
                bool same = stops[0] == stops[1] && stops[1] == stops[2];
                Check(stops.All(x => x >= 0 && x < Odds.Reel.Length) && same == ((HungerGames.Tablet.Luck)i != HungerGames.Tablet.Luck.Nothing), "reels for " + (HungerGames.Tablet.Luck)i);
            }
        foreach (Shape s in new[] { LuckyModels.Block(), LuckyModels.Machine(), LuckyModels.Lever(), JarModels.Lid(1.25f, 3.4f), JarModels.Glass(1.25f, 3.4f) }.Concat(Odds.Reel.Select(LuckyModels.Symbol)))
            Check(s.Points.Count == s.Paints.Count * 3 && s.Points.Count > 0 && s.Points.Count < 65000, "lucky model");
        foreach (Func<short[]> wave in new Func<short[]>[] { Waves.Tick, Waves.Good, Waves.Jackpot, Waves.Bad, Waves.Boom, Waves.Glass })
            Check(wave().Max(x => Math.Abs((int)x)) > 15000, "wave");
        // Seen from the front: Icon looks along x, so the front is turned there.
        var parts = new List<Shape>();
        parts.Add(Turned(LuckyModels.Machine(), new P3(0, 0, 0)));
        parts.Add(Turned(LuckyModels.Lever(), new P3(-0.6f, 1.15f, 0f)));
        for (int i = 0; i < 3; i++)
            parts.Add(Turned(LuckyModels.Symbol(Odds.Reel[i]), new P3((i - 1) * 0.28f, 1.42f, 0.42f)));
        parts.Add(Turned(LuckyModels.Block(), new P3(1.6f, 0.95f, 0f)));
        for (int i = 3; i < 7; i++)
            parts.Add(Turned(LuckyModels.Symbol(Odds.Reel[i]), new P3(1.0f + (i - 3) * 0.28f, 1.8f, 0.42f)));
        File.WriteAllBytes("/tmp/jar.rgba", Icon.Draw(new[] { JarModels.Lid(1.25f, 3.4f) }, new[] { new P3() }, 400, 500));
        File.WriteAllBytes("/tmp/lucky.rgba", Icon.Draw(parts, parts.Select(p => new P3()).ToArray(), 900, 700));
    }

    private static Shape Turned(Shape s, P3 at)
    {
        var t = new Shape();
        // A quarter turn, and a little more to see the side.
        double a = 0.35;
        for (int i = 0; i < s.Points.Count; i++)
        {
            P3 p = s.Points[i] + at;
            double z = p.Z * Math.Cos(a) + p.X * Math.Sin(a), x = -p.Z * Math.Sin(a) + p.X * Math.Cos(a);
            t.Points.Add(new P3((float)z, p.Y, (float)-x));
        }
        t.Paints.AddRange(s.Paints);
        return t;
    }

    private static void Run(string picture, string[] folders)
    {
        // Together with the other plugins, which patch some of the same methods.
        foreach (string name in new[] { "HungerGames.Tablet", "HungerGames.Weapons", "HungerGames.Server" })
        {
            Assembly plugin = Assembly.Load(name);
            var harmony = new Harmony(name);
            int count = 0;
            foreach (Type type in plugin.GetTypes())
            {
                try
                {
                    var patched = harmony.CreateClassProcessor(type).Patch();
                    if (patched != null) count += patched.Count;
                }
                catch (Exception e) { Check(false, name + " " + type.Name + ": " + e); }
            }
            Console.WriteLine(name + ": " + count + " patches");
            Check(count > 0, name + " patches nothing");
        }
        // Found by name while the game runs.
        Type game = typeof(Landfall.Network.PhotonServerHandler);
        Check(AccessTools.Method(game, "RespawnVisualCar", new[] { typeof(int), typeof(UnityEngine.Vector3), typeof(UnityEngine.Quaternion), typeof(float) }) != null, "RespawnVisualCar");
        Check(AccessTools.Field(typeof(LootDatabase), "items") != null, "items");
        Type hexes = Assembly.Load("HungerGames.Weapons").GetType("HungerGames.Weapons.Hexes");
        MethodInfo give = hexes == null ? null : AccessTools.Method(hexes, "GiveFor", new[] { typeof(byte), typeof(int), typeof(float) });
        Check(give != null && give.IsStatic && give.ReturnType == typeof(bool), "Hexes.GiveFor");
        Check(hexes != null && AccessTools.Method(hexes, "Name", new[] { typeof(int) }) != null && AccessTools.Field(hexes, "Count")?.GetRawConstantValue() is int, "Hexes.Name, Count");
        PropertyInfo mode = AccessTools.Property(Assembly.Load("HungerGames.Server").GetType("HungerGames.Server.ServerPlugin"), "ModeId");
        Type arena = Assembly.Load("HungerGames.Server").GetType("HungerGames.Server.ServerPlugin");
        MethodInfo revive = arena.GetMethod("ReviveEveryone"), free = arena.GetMethod("FreePlaces");
        Check(revive != null && revive.IsStatic && Delegate.CreateDelegate(typeof(Func<UnityEngine.Vector3, int>), revive, false) != null, "ReviveEveryone");
        Check(free != null && free.IsStatic && Delegate.CreateDelegate(typeof(Func<int, List<UnityEngine.Vector3>>), free, false) != null, "FreePlaces");
        Check(typeof(BepInEx.Configuration.ConfigEntryBase).IsAssignableFrom(AccessTools.Field(arena, "Weapons")?.FieldType), "Weapons");
        var random = new Random(3);
        List<float[]> places = Enumerable.Range(0, 190).Select(i => new[] { (float)random.NextDouble() * 160, 0f, (float)random.NextDouble() * 160 }).ToList();
        List<int> taken = Spread.Pick(places, 19, 18f, 12f, 7f);
        Check(taken.Count == 19 && taken.All(a => taken.All(b => a == b || Math.Pow(places[a][0] - places[b][0], 2) + Math.Pow(places[a][2] - places[b][2], 2) >= 49)), "spread");
        Check(Spread.Pick(places.Take(3).ToList(), 19, 18f, 7f).Count <= 3 && Spread.Pick(new List<float[]>(), 5, 1f).Count == 0, "spread of few");
        Check(mode != null && mode.PropertyType == typeof(string) && mode.GetGetMethod().IsStatic, "ModeId");

        var players = Enumerable.Range(0, 70).Select(i => new Choice { Index = (byte)i, Name = "Гравець " + i, Self = i == 3, Friend = i == 4 }).ToArray();
        var things = Enumerable.Range(0, 3).Select(i => new FallingThing { Car = 1000 + i, X = i, Y = 200.5f, Z = -3, Turn = 90 * i }).ToArray();
        var curses = Enumerable.Range(0, 30).Select(i => new CurseOffer { Code = (byte)(i * 8), Seconds = (ushort)(i * 9), Title = "Прокляття " + i }).ToArray();
        var spots = Enumerable.Range(0, 40).Select(i => new Spot { Id = (ushort)(i * 300), Machine = i % 2 == 0, Broken = i % 3 == 0, X = i, Y = 100, Z = -i, Turn = 359 }).ToArray();
        foreach (Message.Kind kind in Enum.GetValues(typeof(Message.Kind)))
        {
            var m = new Message { What = kind, Number = 3, First = 7, Second = 9, X = 1.5f, Y = -2, Z = 3, Seconds = 12.5f, Name = "Оля", OtherName = "Bob", Players = players, Things = things, Id = 515, Spots = spots, Curses = curses, Weapons = Enumerable.Range(0, 150).Select(i => i * 300).ToArray() };
            byte[] data = m.Write();
            Message back = Message.Read(data);
            Check(back != null && back.Write().SequenceEqual(data), kind + " changes on the way");
            for (int cut = 0; cut < data.Length; cut++)
                Check(Message.Read(data.Take(cut).ToArray()) == null, kind + " cut to " + cut + " is accepted");
            Check(Message.Read(data.Concat(new byte[1]).ToArray()) == null, kind + " with more is accepted");
        }
        Message list = Message.Read(new Message { What = Message.Kind.Choices, Players = players }.Write());
        Check(list.Players.Length == 70 && list.Players[3].Self && !list.Players[3].Friend && list.Players[4].Friend && list.Players[69].Name == "Гравець 69", "list of players");
        Check(Message.Read(null) == null && Message.Read(new byte[0]) == null && Message.Read(new byte[] { 99 }) == null, "nonsense accepted");
        Check(Message.Read(new Message { What = Message.Kind.Use, Number = (byte)Effect.Count }.Write()) == null, "unknown effect accepted");
        Check(Message.Read(new Message { What = Message.Kind.Move, X = float.NaN }.Write()) == null, "NaN accepted");
        Check(Message.Read(new Message { What = Message.Kind.Seen, Y = 1e9f }.Write()) == null, "far place accepted");
        Check(Texts.Titles.Length == (int)Effect.Count && Texts.Hints.Length == (int)Effect.Count, "texts");
        foreach (Effect e in Enum.GetValues(typeof(Effect)))
            if (e != Effect.Count)
                Console.WriteLine(Texts.News(e, "Оля", "Bob", false, false) + " | " + Texts.News(e, "Оля", "Bob", true, false) + " | " + Texts.News(e, "Оля", "Bob", false, true));

        Luck();
        Shape held = Models.Held(), shown = Models.Picture(), cursed = Models.Picture(Models.Kind.Cursed);
        File.WriteAllBytes("/tmp/cursed.rgba", Icon.Draw(new[] { cursed }, new[] { new P3() }, 512, 512));
        File.WriteAllBytes("/tmp/weapons.rgba", Icon.Draw(new[] { Models.Picture(Models.Kind.Weapons) }, new[] { new P3() }, 512, 512));
        foreach (string n in new[] { "Gravity", "Big", "Small mag", "Slow gun", "Slow bullets", "Slow reload", "Slow medicine", "Small jump", "Recoil", "Spread" })
            Check(CurseTexts.Of(n).Title != n, "no Ukrainian name for " + n);
        Check(CurseTexts.Of("New one").Title == "New one" && CurseTexts.Of(null).Title.Length > 0, "unknown curse");
        foreach (Shape s in new[] { held, shown, cursed, Models.Held(Models.Kind.Cursed), Models.Held(Models.Kind.Weapons), Models.Picture(Models.Kind.Weapons) })
            Check(s.Points.Count == s.Paints.Count * 3 && s.Points.All(p => p.Length < 0.5f), "model");
        File.WriteAllBytes(picture, Icon.Draw(new[] { shown }, new[] { new P3() }, 512, 512));
    }
}
