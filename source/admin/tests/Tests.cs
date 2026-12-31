using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HungerGames.Admin;
using Mono.Cecil;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp beside the mod's other plugins, checks the messages, the key and the list of bans.</summary>
internal static class Tests
{
    private static int _bad;

    internal static int Run(string scratch, string[] folders)
    {
        References(folders);
        Patches(folders[1]);
        Messages();
        Keys(scratch);
        BanList(scratch);
        Words();
        Console.WriteLine(_bad + " problems");
        return _bad;
    }

    private static void Check(bool good, string what)
    {
        if (good) return;
        _bad++;
        Console.WriteLine("BAD " + what);
    }

    /// <summary>The player's game has no server in it, so there these can't work, and the plugin leaves them out.</summary>
    private static readonly string[] ServerOnly = { "Server", "ServerOpensRoom", "ServerHears", "PlayerHasLoaded", "ServerTicks", "Tablets" };
    private static bool _client;

    /// <summary>All that the plugin uses is in this Assembly-CSharp.</summary>
    private static void References(string[] folders)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (string folder in folders)
            resolver.AddSearchDirectory(folder);
        ModuleDefinition plugin = ModuleDefinition.ReadModule(Path.Combine(folders[0], "HungerGames.Admin.dll"), new ReaderParameters { AssemblyResolver = resolver });
        _client = resolver.Resolve(plugin.AssemblyReferences.First(r => r.Name == "Assembly-CSharp")).MainModule.GetType("Landfall.Network.GameRoom") == null;
        Console.WriteLine(_client ? "Against the player's game" : "Against the server");
        int count = 0;
        foreach (TypeDefinition type in plugin.GetTypes())
        {
            TypeDefinition outer = type;
            while (outer.DeclaringType != null)
                outer = outer.DeclaringType;
            if (_client && ServerOnly.Contains(outer.Name))
                continue;
            foreach (MemberReference member in type.Methods.Where(m => m.HasBody).SelectMany(m => m.Body.Instructions).Select(i => i.Operand).OfType<MemberReference>())
            {
                object found = null;
                try { found = member is MethodReference m ? m.Resolve() : member is FieldReference f ? f.Resolve() : member is TypeReference t && !t.IsGenericParameter ? t.Resolve() : (object)member; }
                catch (AssemblyResolutionException) { }
                Check(found != null, type.Name + " misses " + member.FullName);
                count++;
            }
        }
        Console.WriteLine(count + " uses");
    }

    private static void Patches(string others)
    {
        IEnumerable<string> files = new[] { "HungerGames.Admin" };
        // The others have their own tests, and on the client half of their patches are left out on purpose.
        if (!_client)
            files = files.Concat(Directory.GetFiles(others, "HungerGames.*.dll").Select(Path.GetFileNameWithoutExtension));
        foreach (string file in files)
        {
            Assembly plugin = Assembly.Load(file);
            var harmony = new Harmony(file);
            int count = 0;
            foreach (Type type in plugin.GetTypes().Where(t => !_client || !ServerOnly.Contains(t.Name)))
            {
                try
                {
                    var patched = harmony.CreateClassProcessor(type).Patch();
                    if (patched != null) count += patched.Count;
                }
                catch (Exception e) { Check(false, file + " " + type.Name + ": " + e); }
            }
            Console.WriteLine(file + ": " + count + " patches");
            Check(count > 0, file + " patches nothing");
        }
        if (_client)
            return;
        // Found by name while the server runs.
        Type borrowed = typeof(Message).Assembly.GetType("HungerGames.Admin.Tablets");
        MethodInfo find = AccessTools.Method(borrowed, "Find");
        Type curses = typeof(HungerGames.Tablet.Message).Assembly.GetType("HungerGames.Tablet.Curses");
        Check(find.MakeGenericMethod(typeof(Func<List<HungerGames.Tablet.CurseOffer>>)).Invoke(null, new object[] { curses, "All" }) != null, "Curses.All");
        Check(find.MakeGenericMethod(typeof(Func<byte, HungerGames.Tablet.CurseOffer, Action<HungerGames.Tablet.Message>, bool>)).Invoke(null, new object[] { curses, "Give" }) != null, "Curses.Give");
        Check(find.MakeGenericMethod(typeof(Func<byte, bool>)).Invoke(null, new object[] { Assembly.Load("HungerGames.Weapons").GetType("HungerGames.Weapons.Duel"), "Has" }) != null, "Duel.Has");
    }

    private static void Messages()
    {
        foreach (Message.Kind kind in Enum.GetValues(typeof(Message.Kind)))
        {
            var m = new Message
            {
                What = kind, Number = 3, First = 7, Extra = 2, Off = true, Amount = 15f, Name = "Оля", Text = "БИДЛО", Bytes = Key.Random(),
                People = Enumerable.Range(0, 250).Select(i => new Person { Index = (byte)i, Name = "Гравець " + i, Self = i == 1, Dead = i == 2, Muted = i == 3, Stamped = i == 4, InJar = i == 5 }).ToArray(),
                Curses = Enumerable.Range(0, 100).Select(i => new CurseLine { Code = (byte)i, Seconds = (ushort)(i * 9), Title = "Прокляття " + i }).ToArray(),
                Bans = Enumerable.Range(0, 200).Select(i => new Banned { Id = "id" + i, Name = "Х" + i }).ToArray()
            };
            byte[] data = m.Write();
            Message back = Message.Read(data);
            Check(back != null && back.Write().SequenceEqual(data), kind + " changes on the way");
            for (int cut = 0; cut < data.Length; cut++)
                Check(Message.Read(data.Take(cut).ToArray()) == null, kind + " cut to " + cut + " is accepted");
            Check(Message.Read(data.Concat(new byte[1]).ToArray()) == null, kind + " with more is accepted");
            if (kind == Message.Kind.List)
                Check(back.People[1].Self && back.People[2].Dead && back.People[3].Muted && back.People[4].Stamped && back.People[5].InJar && !back.People[6].InJar && back.Bans[199].Name == "Х199", "list");
        }
        Check(Message.Read(null) == null && Message.Read(new byte[0]) == null && Message.Read(new byte[] { 99 }) == null, "nonsense accepted");
        Check(Message.Read(new Message { What = Message.Kind.Punish, Number = (byte)Punishment.Count }.Write()) == null, "unknown punishment accepted");
        foreach (float amount in new[] { float.NaN, -1f, 1000f })
            Check(Message.Read(new Message { What = Message.Kind.Slap, Amount = amount }.Write()) == null, "slap of " + amount);
        // What is borrowed from the tablet must come through its own reader.
        foreach (var t in new[]
        {
            new HungerGames.Tablet.Message { What = HungerGames.Tablet.Message.Kind.Toss },
            new HungerGames.Tablet.Message { What = HungerGames.Tablet.Message.Kind.Jar, First = 3, Seconds = 30f, X = 1f, Y = 2f, Z = 3f },
            new HungerGames.Tablet.Message { What = HungerGames.Tablet.Message.Kind.Hands, Weapons = new[] { 12 } }
        })
            Check(HungerGames.Tablet.Message.Read(t.Write()) != null, "tablet's " + t.What);
    }

    private static void Keys(string folder)
    {
        string path = Path.Combine(folder, "deep", "admin.key");
        Check(Key.Read(path) == null, "a key out of nothing");
        byte[] key = Key.ReadOrMake(path), question = Key.Random(), answer = Key.Answer(key, question);
        Check(key.Length == Key.Length && Key.ReadOrMake(path).SequenceEqual(key) && Key.Read(path).SequenceEqual(key), "the key changes");
        Check(Key.Fits(key, question, answer), "the owner is refused");
        Check(!Key.Fits(key, Key.Random(), answer), "an old answer is accepted");
        Check(!Key.Fits(key, question, Key.Answer(Key.Random(), question)), "another key is accepted");
        Check(!Key.Fits(key, question, new byte[0]) && !Key.Fits(key, question, null) && !Key.Fits(key, question, answer.Take(31).ToArray()) && !Key.Fits(null, question, answer) && !Key.Fits(key, new byte[0], Key.Answer(key, new byte[0])), "half an answer is accepted");
        File.WriteAllText(path, "broken");
        Check(Key.Read(path) == null && Key.ReadOrMake(path).Length == Key.Length && Key.Read(path) != null, "a broken key stays");
    }

    private static void BanList(string folder)
    {
        string path = Path.Combine(folder, "banned.txt");
        var bans = new Bans(path);
        Check(!bans.Has("") && !bans.Has(null) && !bans.Add("", "Ніхто") && bans.All.Length == 0, "nobody is banned");
        Check(bans.Add("abc", "Оля\tі\nБоб") && bans.Add("abc", "Оля") && bans.Add("def", "") && bans.All.Length == 2, "adding");
        var again = new Bans(path);
        Check(again.Has("abc") && again.Has("def") && !again.Has("ab") && again.All[0].Name == "Оля і Боб", "bans after a restart");
        Check(again.Remove("abc") && !again.Remove("abc") && !new Bans(path).Has("abc") && new Bans(path).Has("def"), "taking back");
    }

    private static void Words()
    {
        int count = (int)Punishment.Count;
        Check(Texts.Titles.Length == count && Texts.Hints.Length == count, "texts");
        for (int i = 0; i < count; i++)
            foreach (bool mine in new[] { true, false })
                foreach (bool off in new[] { true, false })
                {
                    string news = Texts.News((Punishment)i, "Оля", "Жаба", 1, off, mine);
                    Check(news.Length > 5 && (mine || news.Contains("Оля")), "news of " + (Punishment)i);
                }
        foreach (Refusal no in Enum.GetValues(typeof(Refusal)))
            Check(Texts.Why(no).Length > 3, "why " + no);
    }
}

/// <summary>On its own, because the other class needs DLLs that are only found once this has begun.</summary>
internal static class Start
{
    /// <summary>The scratch folder, the plugin's folder, the folder with the other plugins, then where else to look for DLLs.</summary>
    private static int Main(string[] args)
    {
        string[] folders = args.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = folders.Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        return Tests.Run(args[0], folders);
    }
}
