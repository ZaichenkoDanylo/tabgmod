using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HungerGames.Weapons;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp and checks the message of the hook.</summary>
internal static class Patches
{
    private static int Main(string[] folders)
    {
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = folders.Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        return Run();
    }

    private static int Run()
    {
        int bad = 0, count = 0;
        var harmony = new Harmony("test");
        foreach (Type type in typeof(Plugin).Assembly.GetTypes())
        {
            try
            {
                var patched = harmony.CreateClassProcessor(type).Patch();
                if (patched != null && patched.Count > 0) { count += patched.Count; Console.WriteLine("ok " + type.Name); }
            }
            catch (Exception e) { bad++; Console.WriteLine("BAD " + type.Name + ": " + e); }
        }
        var c = new Catch { Thrower = 3, Victim = 9, Part = 4, X = 0.1f, Y = -0.2f, Z = 0.3f };
        Catch d;
        byte[] data = c.Write();
        if (!Catch.TryRead(data, out d) || d.Thrower != 3 || d.Victim != 9 || d.Part != 4 || d.X != 0.1f || d.Y != -0.2f || d.Z != 0.3f) { bad++; Console.WriteLine("BAD message"); }
        if (Catch.TryRead(data.Take(15).ToArray(), out d) || Catch.TryRead(null, out d) || Catch.TryRead(new byte[16], out d)) { bad++; Console.WriteLine("BAD broken message accepted"); }
        c.X = float.NaN;
        if (Catch.TryRead(c.Write(), out d)) { bad++; Console.WriteLine("BAD NaN accepted"); }
        var b = new Burst { Owner = 5, Weapon = 30009, Places = new[] { 1f, 2f, 3f, 4f, 5f, 6f } };
        Burst e2;
        data = b.Write();
        if (!Burst.TryRead(data, out e2) || e2.Owner != 5 || e2.Weapon != 30009 || !e2.Places.SequenceEqual(b.Places)) { bad++; Console.WriteLine("BAD burst"); }
        if (!Gate.IsAsk(Gate.WriteAsk()) || !Gate.IsAnswer(Gate.WriteAnswer()) || Gate.IsAsk(Gate.WriteAnswer()) || Gate.IsAnswer(Gate.WriteAsk())
            || Gate.IsAnswer(null) || Gate.IsAnswer(data) || Burst.TryRead(Gate.WriteAnswer(), out e2)) { bad++; Console.WriteLine("BAD gate"); }
        if (Catch.TryRead(data, out d) || Burst.TryRead(new Catch { Thrower = 1, Victim = 2 }.Write(), out e2)) { bad++; Console.WriteLine("BAD messages mixed up"); }
        b.Weapon = 30011;
        if (Burst.TryRead(b.Write(), out e2)) { bad++; Console.WriteLine("BAD two holy grenades"); }
        b.Weapon = 30009; b.Places[1] = float.NaN;
        if (Burst.TryRead(b.Write(), out e2) || Burst.TryRead(data.Take(20).ToArray(), out e2)) { bad++; Console.WriteLine("BAD broken burst accepted"); }
        foreach (int one in new[] { 30011, 30031, 30032, 30022, 30017, 30028 })
        {
            var single = new Burst { Owner = 1, Weapon = one, Places = new[] { 1f, 2f, 3f } };
            var pair = new Burst { Owner = 1, Weapon = one, Places = new[] { 1f, 2f, 3f, 4f, 5f, 6f } };
            if (!Burst.TryRead(single.Write(), out e2) || e2.Weapon != one || Burst.TryRead(pair.Write(), out e2)) { bad++; Console.WriteLine("BAD burst of " + one); }
        }
        if (Burst.TryRead(new Burst { Owner = 1, Weapon = 30034, Places = new[] { 1f, 2f, 3f } }.Write(), out e2)) { bad++; Console.WriteLine("BAD boomerang bursts"); }
        for (int points = 1; points <= 5; points++)
        {
            var chain = new Burst { Owner = 1, Weapon = 30038, Places = Enumerable.Repeat(5f, points * 3).ToArray() };
            if (Burst.TryRead(chain.Write(), out e2) != (points >= 2 && points <= 4)) { bad++; Console.WriteLine("BAD chain of " + points); }
        }
        var door = new DoorNote { Owner = 7, Colour = 1, X = 10f, Y = -2f, Z = 300f, NX = 0f, NY = 0.6f, NZ = 0.8f };
        DoorNote door2;
        DuelNote note;
        if (!DoorNote.TryRead(door.Write(), out door2) || !door2.Equals(door)) { bad++; Console.WriteLine("BAD door"); }
        if (DoorNote.TryRead(null, out door2) || DoorNote.TryRead(door.Write().Take(20).ToArray(), out door2) || Burst.TryRead(door.Write(), out e2) || Catch.TryRead(door.Write(), out d)
            || DuelNote.TryRead(door.Write(), out note) || DuelNote.IsChallenge(door.Write()) || Gate.IsAnswer(door.Write())) { bad++; Console.WriteLine("BAD door mixed up"); }
        door.Colour = 2; if (DoorNote.TryRead(door.Write(), out door2)) { bad++; Console.WriteLine("BAD third colour"); }
        door.Colour = 0; door.NX = float.NaN; if (DoorNote.TryRead(door.Write(), out door2)) { bad++; Console.WriteLine("BAD door nowhere"); }
        door.NX = 0f; door.NY = 0f; door.NZ = 0f; if (DoorNote.TryRead(door.Write(), out door2)) { bad++; Console.WriteLine("BAD door without a side"); }
        bad += DuelTests();
        _bad = 0;
        bad += TrickTests();
        Console.WriteLine(count + " patches, " + bad + " problems");
        return bad;
    }

    private static int _bad;
    private static void Check(bool right, string what) { if (!right) { _bad++; Console.WriteLine("BAD " + what); } }

    /// <summary>The potato and the box, second by second.</summary>
    private static int TrickTests()
    {
        Func<byte, bool> all = i => true;
        var t = new Tricks();
        Check(t.Give(1, 0f).Single().Seconds == Tricks.Ticks && t.HasPotato(1) && !t.Give(1, 5f).Any(), "one potato each");
        Check(t.Hit(1, 2, true, 0.5f).Count == 0 && t.Hit(2, 1, true, 5f).Count == 0 && t.Hit(1, 1, true, 5f).Count == 0 && t.Hit(1, 2, false, 5f).Count == 0, "it stays");
        var n = t.Hit(1, 2, true, 10f);
        Check(n.Count == 2 && n[0].What == TrickNote.PotatoGone && n[0].Player == 1 && n[1].What == TrickNote.Potato && n[1].Player == 2 && Math.Abs(n[1].Seconds - 35f) < 0.01f, "it goes over");
        Check(t.Hit(1, 2, true, 10f).Count == 0 && t.Hit(2, 1, true, 10.5f).Count == 0 && t.HasPotato(2), "the other bullets of the same shot");
        n = t.Hit(2, 3, true, 44f);
        Check(n[1].Seconds == Tricks.Least && t.Tick(46f, all, all).Count == 0, "a last chance");
        n = t.Tick(50.1f, all, all);
        Check(n.Count == 1 && n[0].What == TrickNote.PotatoBoom && n[0].Player == 3 && t.Tick(51f, all, all).Count == 0, "boom, once");
        t.Give(4, 60f).ToList();
        n = t.Tick(61f, i => i != 4, all);
        Check(n.Count == 1 && n[0].What == TrickNote.PotatoGone && !t.HasPotato(4), "gone with the holder");
        t.Give(1, 70f).ToList(); t.Give(2, 70f).ToList();
        Check(t.Hit(1, 2, true, 75f).Count == 0 && t.HasPotato(1) && t.HasPotato(2), "nobody has two");
        t = new Tricks();
        Check(t.Hide(1, 0f).Single().What == TrickNote.Box && t.HasBox(1) && t.Hit(1, 1, true, 1f).Count == 0 && t.HasBox(1), "a fall leaves the box");
        Check(t.Hit(2, 1, false, 1f).Single().What == TrickNote.BoxOff && !t.HasBox(1) && !t.Unhide(1).Any(), "a hit takes it off");
        t.Hide(1, 0f).ToList(); Check(t.Hit(1, 2, true, 1f).Single().Player == 1, "whoever hits is out");
        t.Hide(1, 0f).ToList(); Check(t.Tick(89f, all, all).Count == 0 && t.Tick(90f, all, all).Single().What == TrickNote.BoxOff, "it wears out");
        t.Hide(1, 0f).ToList(); Check(t.Tick(1f, all, i => false).Single().Player == 1, "not in a car");
        TrickNote a = new TrickNote { What = TrickNote.Blessing, Player = 9, Which = 77, Seconds = 30f }, b;
        Check(TrickNote.TryRead(a.Write(), out b) && b.Equals(a), "note of a trick");
        byte[] raw = a.Write();
        DuelNote duel; DoorNote door; Burst burst; Catch hook;
        Check(!DuelNote.TryRead(raw, out duel) && !DoorNote.TryRead(raw, out door) && !Burst.TryRead(raw, out burst) && !Catch.TryRead(raw, out hook) && !TrickNote.IsWish(raw) && !Gate.IsAsk(raw), "tricks mixed up");
        t = new Tricks();
        TrickNote hex = t.Begin(1, TrickNote.Hex, 3, 75f, 0f);
        Check(hex.What == TrickNote.Hex && hex.Which == 3 && hex.Seconds == 75f && t.HasSpell(1, TrickNote.Hex, 3) && !t.HasSpell(1, TrickNote.Hex, 4) && !t.HasSpell(2, TrickNote.Hex, 3), "a curse");
        t.Begin(1, TrickNote.Hex, 5, 20f, 0f);
        n = t.Tick(21f, all, all);
        Check(n.Count == 1 && n[0].What == TrickNote.HexOff && n[0].Which == 5 && n[0].Player == 1 && t.HasSpell(1, TrickNote.Hex, 3), "one ends, the other goes on");
        t.Give(1, 21f).ToList();
        Check(t.Cure(1).Single().What == TrickNote.PotatoGone && t.Cure(1).Single().What == TrickNote.HexOff && t.Cure(1).Count == 0 && t.Tick(200f, all, all).Count == 0, "the cupcake takes one at a time, the potato first");
        t.Begin(1, TrickNote.Balloon, 0, 10f, 0f);
        Check(t.Hit(1, 1, true, 1f).Count == 0 && t.HasSpell(1, TrickNote.Balloon), "a fall leaves the balloon");
        n = t.Hit(2, 1, true, 1f);
        Check(n.Count == 1 && n[0].What == TrickNote.BalloonOff && n[0].Which == 1 && !t.HasSpell(1, TrickNote.Balloon), "a hit pops it");
        t.Begin(1, TrickNote.Balloon, 0, 10f, 0f);
        n = t.Tick(10f, all, all); Check(n.Single().What == TrickNote.BalloonOff && n[0].Which == 0, "the air goes out");
        t.Begin(1, TrickNote.Balloon, 0, 10f, 0f); t.Begin(1, TrickNote.Shoes, 0, 8f, 0f); t.Begin(1, TrickNote.Shell, 0, 600f, 0f);
        Check(t.Tick(1f, all, i => false).Single().What == TrickNote.BalloonOff && t.HasSpell(1, TrickNote.Shoes) && t.HasSpell(1, TrickNote.Shell), "no balloon in a car or a duel");
        n = t.Tick(2f, i => false, all); Check(n.Count == 2 && t.Tick(3f, i => false, all).Count == 0, "whoever is down has nothing");
        for (byte what = TrickNote.Hex; what <= TrickNote.Holy; what++)
        {
            var one = new TrickNote { What = what, Player = 4, Which = 7, Seconds = 5f };
            TrickNote same;
            Check(TrickNote.TryRead(one.Write(), out same) && same.Equals(one), "note " + what);
            bool may = what == TrickNote.Hex || what == TrickNote.Shell || what == TrickNote.ShellOff || what == TrickNote.Sneeze;
            Check(TrickNote.IsWish(TrickNote.WriteWish(what, 4)) == may, "wish " + what);
        }
        Check(!TrickNote.TryRead(new TrickNote { What = TrickNote.Holy + 1 }.Write(), out b), "no such note");
        for (int i = 1; i <= Hexes.Count; i++)
            Check(Hexes.Lasts(i) > 0f && Hexes.Lasts(i) <= 600f && Hexes.Name(i) != Hexes.Name(0), "curse " + i);
        float height = 0f, speed = 0f;
        for (float s = 0.02f; s < JetFlight.Burns; s += 0.02f) { float to = JetFlight.Speed(s); speed = to > speed ? Math.Min(to, speed + 6f) : to; height += speed * 0.02f; }
        Console.WriteLine("jetpack problems? height " + height + ", speed at the end " + speed);
        Check(height > 30f && height < 42f && speed < 8f, "jetpack");
        a.Seconds = float.NaN; Check(!TrickNote.TryRead(a.Write(), out b) && !TrickNote.TryRead(null, out b) && !TrickNote.TryRead(new byte[11], out b), "broken trick");
        a.Seconds = 1f; a.Which = -1; Check(!TrickNote.TryRead(a.Write(), out b), "no such curse");
        byte[] wish = TrickNote.WriteWish(TrickNote.Potato, 4);
        Check(TrickNote.IsWish(wish) && !TrickNote.IsWish(TrickNote.WriteWish(TrickNote.Curse, 4)) && !DuelNote.IsChallenge(wish) && !Gate.IsAnswer(wish) && !TrickNote.TryRead(wish, out b), "wish");
        return _bad;
    }

    /// <summary>The rules of duels, second by second.</summary>
    private static int DuelTests()
    {
        const byte none = DuelNote.Nobody;
        Func<byte, bool> all = i => true;
        P3 p = new P3(1, 2, 3), q = new P3(4, 5, 6);
        var d = new Duels();
        Duels.Bout b = d.Start(1, 2, p, q, 0f);
        Check(b != null && b.Place == 0, "start");
        Check(d.Start(2, 3, p, q, 0f) == null && d.Start(4, 1, p, q, 0f) == null && d.Start(5, 5, p, q, 0f) == null, "busy or alone");
        Check(!d.MayHurt(1, 2, 1f) && !d.MayHurt(1, 1, 1f), "nobody is hurt behind the wall");
        Check(d.MayHurt(1, 2, 3.1f) && d.MayHurt(2, 1, 3.1f) && d.MayHurt(2, 2, 3.1f), "the two fight");
        Check(!d.MayHurt(3, 1, 3.1f) && !d.MayHurt(1, 3, 3.1f) && d.MayHurt(3, 4, 3.1f), "others stay out");
        Check(d.Tick(20f, all).Count == 0, "nothing yet");
        var notes = d.Tick(21f, i => i != 2);
        Check(notes.Count == 1 && notes[0].Kind == DuelNote.Over && notes[0].Winner == 1, "the one left wins");
        Check(!d.MayHurt(3, 1, 21.1f) && d.Has(1, 21.1f) && d.Tick(22f, i => i != 2).Count == 0, "rest");
        notes = d.Tick(23.6f, i => i != 2);
        Check(notes.Count == 1 && notes[0].Kind == DuelNote.Return && notes[0].FromA.X == 1 && notes[0].FromB.Z == 6 && d.IsQuiet, "return");
        Check(d.Has(1, 25f) && !d.MayHurt(3, 1, 25f) && d.MayHurt(1, 3, 25f) && d.Start(1, 3, p, q, 25f) == null, "safe after the return");
        Check(!d.Has(1, 27f) && d.MayHurt(3, 1, 27f), "and no longer");
        b = d.Start(1, 2, p, q, 100f);
        Check(d.Tick(162.9f, all).Count == 0, "a minute");
        notes = d.Tick(163.1f, all);
        Check(notes.Count == 1 && notes[0].Winner == none, "draw by time");
        d = new Duels();
        d.Start(1, 2, p, q, 0f);
        notes = d.Tick(5f, i => false);
        Check(notes.Count == 1 && notes[0].Winner == none, "both dead");
        d = new Duels();
        Check(d.Start(1, 2, p, q, 0f).Place == 0 && d.Start(3, 4, p, q, 0f).Place == 1 && d.Start(5, 6, p, q, 0f).Place == 2 && d.Start(7, 8, p, q, 0f) == null, "three arenas");
        d = new Duels();
        d.Start(1, none, p, p, 0f);
        Check(d.Tick(17.9f, i => i == 1).Count == 0 && d.Tick(18.1f, i => i == 1)[0].Winner == none && !d.Has(none, 18.2f), "trial alone");
        DuelNote n = new DuelNote { Kind = DuelNote.Begin, A = 7, B = 9, Place = 2, Winner = none, FromA = p, FromB = q }, m;
        Check(DuelNote.TryRead(n.Write(), out m) && m.Kind == DuelNote.Begin && m.A == 7 && m.B == 9 && m.Place == 2 && m.FromA.Y == 2 && m.FromB.X == 4, "note");
        n.Place = 3; Check(!DuelNote.TryRead(n.Write(), out m), "no such arena");
        n.Place = 0; n.FromA.X = float.NaN; Check(!DuelNote.TryRead(n.Write(), out m), "NaN in a note");
        Check(!DuelNote.TryRead(null, out m) && !DuelNote.TryRead(new byte[29], out m) && !DuelNote.TryRead(Gate.WriteAsk(), out m), "other messages");
        Check(DuelNote.IsChallenge(DuelNote.WriteChallenge(4)) && !DuelNote.IsChallenge(Gate.WriteAnswer()) && !Gate.IsAnswer(DuelNote.WriteChallenge(4)) && !Gate.IsAsk(DuelNote.WriteChallenge(4)), "challenge");
        return _bad;
    }
}
