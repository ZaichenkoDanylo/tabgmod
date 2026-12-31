using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HungerGames.Race;

/// <summary>Without the game: checks the track, races with made-up drivers, and the messages.</summary>
internal static class Tests
{
    private static int _bad;

    private static void Check(bool good, string what)
    {
        if (!good) { _bad++; Console.WriteLine("BAD " + what); }
    }

    private static int Main(string[] args)
    {
        var track = new Track();
        TheTrack(track);
        for (int seed = 0; seed < 60; seed++)
            ARace(track, 1 + seed % 16, seed);
        Items(track);
        Messages();
        if (args.Length > 0)
            Export(track, args[0]);
        Console.WriteLine(_bad == 0 ? "All good." : _bad + " problems.");
        return _bad;
    }

    private static void TheTrack(Track track)
    {
        int n = track.Slices.Length;
        float steepest = 0, tightest = float.MaxValue, widest = 0;
        for (int i = 0; i < n; i++)
        {
            Track.Slice s = track.Slices[i];
            widest = Math.Max(widest, Math.Max(Math.Abs(s.At.X), Math.Abs(s.At.Z)) + Track.Half + 0.5f);
            steepest = Math.Max(steepest, Math.Abs(s.Along.Y));
            V3 turn = track.Slices[(i + 2) % n].Along - track.Slices[(i + n - 2) % n].Along;
            tightest = Math.Min(tightest, track.Spacing * 4 / Math.Max(1e-4f, turn.Length));
            for (int k = i + 1; k < n; k++)
            {
                if (Math.Min(k - i, n - k + i) * track.Spacing < 45)
                    continue;
                V3 off = track.Slices[k].At - s.At;
                float flat = (float)Math.Sqrt(off.X * off.X + off.Z * off.Z);
                Check(flat > Track.Half * 2 + 2 || Math.Abs(off.Y) > 7.5f, "the road meets itself at " + i + " and " + k);
            }
        }
        Console.WriteLine("Track " + track.Length.ToString("0") + " m, sharpest bend " + tightest.ToString("0.0") + " m, steepest " + steepest.ToString("0.00") + ", reaches " + widest.ToString("0.0") + " m");
        Check(widest < 127, "the track leaves its four squares");
        Check(tightest > 14, "a bend is too sharp");
        Check(steepest < 0.15f, "a slope is too steep");
        // Every place on the road is found again, also where a bridge crosses it.
        foreach (float aside in new[] { -7f, 0f, 7f })
            for (float at = 0; at < track.Length; at += 3.7f)
            {
                float total = at + 5 * track.Length - 9f;
                Check(track.Follow(track.At(at, aside, 0.7f), ref total, out float found) && Math.Abs(total - at - 5 * track.Length) < 1.5f && Math.Abs(found - aside) < 0.6f, "lost at " + at + ", " + aside);
            }
        // Someone who falls from the bridge isn't on the road below.
        for (float at = 400; at < 480; at += 5)
        {
            float total = at;
            V3 below = track.At(at, 0);
            Check(!track.Follow(new V3(below.X, 0.7f, below.Z), ref total, out _) && total == at, "fell from the bridge at " + at + " and stayed in the race");
        }
        foreach (Track.Spot pad in track.Pads)
            foreach (float ramp in track.Ramps)
                Check(Math.Abs(pad.Along - ramp) > Track.PadLong / 2 && (pad.Along < ramp || pad.Along > ramp + Track.RampLong + 4), "a pad on a ramp");
        foreach (Track.Spot box in track.Boxes)
            Check(track.Ramps.All(r => box.Along < r - 5 || box.Along > r + Track.RampLong + 20), "a box behind a ramp, where cars fly");
        for (int i = 0; i < Track.Grid; i++)
            for (int k = 0; k < i; k++)
                Check((track.At(Track.Start(i)) - track.At(Track.Start(k))).Length > 6f, "two cars on one place");

        Builder all = Scenery.Build(track);
        Console.WriteLine(string.Join(", ", all.Parts.Select(p => p.Mat + "/" + p.Kind + " " + p.Triangles.Count / 3)));
        // From above, the ground faces up.
        foreach (Part part in all.Parts.Where(p => p.Kind == Kind.Ground))
            Check(part.Normals.All(v => v.Y > 0.9f), part.Mat + " faces down");
        // Walls look at the road.
        Part unseen = all.Parts.Find(p => p.Mat == Mat.Unseen);
        for (int i = 0; i < unseen.Vertices.Count; i += 3)
        {
            V3 v = (unseen.Vertices[i] + unseen.Vertices[i + 1] + unseen.Vertices[i + 2]) * (1f / 3);
            Track.Slice near = track.Slices.OrderBy(s => { V3 o = s.At - v; return o.X * o.X + o.Z * o.Z + 4 * o.Y * o.Y; }).First();
            Check(V3.Dot(near.At - v, unseen.Normals[i]) > 0, "a wall looks away from the road");
        }
    }

    private static void ARace(Track track, int count, int seed)
    {
        var random = new Random(seed);
        var rules = new Rules(track, 3, random);
        var held = new Dictionary<byte, Item>();
        var slowUntil = new Dictionary<byte, float>();
        var fastUntil = new Dictionary<byte, float>();
        int effects = 0, used = 0;
        rules.Given = (r, item, charges) => held[r.Id] = item;
        float now = 0;
        rules.Happened = (r, e, s, by, with) =>
        {
            effects++;
            if (e == Effect.Spin || e == Effect.Slip || e == Effect.Slow) slowUntil[r.Id] = now + s;
            if (e == Effect.Boost) fastUntil[r.Id] = now + s;
        };
        var arrived = new List<byte>();
        rules.Arrived = r => arrived.Add(r.Id);
        var way = new float[count]; var side = new float[count]; var skill = new float[count];
        for (int i = 0; i < count; i++)
        {
            Track.Spot start = Track.Start(i);
            way[i] = start.Along; side[i] = start.Aside; skill[i] = 21 + (float)random.NextDouble() * 5;
            rules.Add((byte)i, start.Along, track.At(start, 0.8f));
        }
        for (int step = 1; !rules.AllArrived; step++)
        {
            now = step * 0.07f;
            Check(now < 400, "the race doesn't end");
            if (now >= 400) return;
            for (int i = 0; i < count; i++)
            {
                byte id = (byte)i;
                float speed = skill[i] * (slowUntil.TryGetValue(id, out float s) && s > now ? 0.4f : 1) * (fastUntil.TryGetValue(id, out float f) && f > now ? 1.4f : 1);
                way[i] += speed * 0.07f;
                side[i] = Math.Max(-6, Math.Min(6, side[i] + (float)random.NextDouble() - 0.5f));
                Racer r = rules.Find(id);
                r.At = track.At(way[i], side[i], 0.8f);
                if (random.Next(25) == 0 && r.Item != Item.None) { rules.Use(r); used++; }
            }
            rules.Tick(now);
            for (int i = 0; i < count; i++)
                Check(Math.Abs(rules.Find((byte)i).Total - way[i]) < 1.6f, "car " + i + " is counted wrong: " + rules.Find((byte)i).Total + " for " + way[i]);
            Check(rules.Racers.Select(r => r.Place).OrderBy(p => p).SequenceEqual(Enumerable.Range(1, count)), "places aren't 1 to " + count);
        }
        Check(rules.Racers.OrderBy(r => r.Place).Select(r => r.Id).SequenceEqual(arrived), "places differ from the order of arrival");
        if (seed % 12 == 4)
            Console.WriteLine(count + " cars: " + rules.FirstFinish.ToString("0") + " to " + rules.Racers.Max(r => r.FinishedAt).ToString("0") + " s, " + used + " items used, " + effects + " effects");
    }

    private static void Items(Track track)
    {
        foreach (Item item in Enum.GetValues(typeof(Item)).Cast<Item>().Where(i => i != Item.None))
        {
            var rules = new Rules(track, 3, new Random(1));
            var seen = new List<string>();
            rules.Happened = (r, e, s, by, with) => seen.Add(r.Id + ":" + e);
            Racer front = rules.Add(0, 130, track.At(130, 2, 0.8f)), back = rules.Add(1, 100, track.At(100, 0, 0.8f));
            rules.Tick(0.1f);
            Racer user = item == Item.Mine || item == Item.Oil ? front : back;
            user.Item = item; user.Charges = 1;
            rules.Tick(1f);
            rules.Use(user);
            if (user == front) // The one behind drives over it.
                for (int i = 0; i < 20; i++) { back.At = track.At(100 + i * 2, 2, 0.8f); rules.Tick(1.1f + i * 0.1f); }
            else
                for (int i = 0; i < 40; i++) rules.Tick(1.1f + i * 0.1f);
            string expected = item == Item.Turbo || item == Item.TripleTurbo ? "1:Boost" : item == Item.Shield ? "1:Shield" : item == Item.Mine ? "1:Spin" : item == Item.Oil ? "1:Slip"
                : item == Item.Smoke ? "0:Smoke" : item == Item.Storm ? "0:Slow" : item == Item.MixedWheel ? "0:Reversed" : "0:Spin";
            Check(seen.SequenceEqual(new[] { expected }), item + " did " + string.Join(", ", seen) + ", not " + expected);
        }
        // A shield takes one hit.
        var with = new Rules(track, 3, new Random(1));
        var log = new List<Effect>();
        with.Happened = (r, e, s, by, what) => { if (r.Id == 0) log.Add(e); };
        Racer first = with.Add(0, 130, track.At(130, 0, 0.8f)), second = with.Add(1, 100, track.At(100, 0, 0.8f));
        with.Tick(1);
        first.Item = Item.Shield; first.Charges = 1; with.Use(first);
        foreach (float at in new[] { 2f, 4f })
        {
            second.Item = Item.Storm; second.Charges = 1; with.Tick(at); with.Use(second);
        }
        Check(log.SequenceEqual(new[] { Effect.Shield, Effect.ShieldGone, Effect.Slow }), "the shield: " + string.Join(", ", log));
    }

    private static void Messages()
    {
        var p = new Picture { Phase = Phase.Race, SecondsLeft = 3.5f, Boxes = 0xF0F0UL };
        for (int i = 0; i < 16; i++) p.Cars.Add(new Picture.Car { Id = (byte)i, Place = 2, Lap = 3, At = new V3(-108.25f, 9.5f, 107f), Tenths = 1234 });
        for (int i = 0; i < 30; i++) p.Lying.Add(new Picture.Thing { Id = (ushort)(i + 300), Kind = Item.Oil, At = new V3(1, 2, 3) });
        p.Flying.Add(new Picture.Thing { Id = 7, Kind = Item.Rocket, At = new V3(-1, 2, 3) });
        byte[] data = Protocol.WritePicture(p);
        Picture q = Protocol.ReadPicture(new BinaryReader(new MemoryStream(data, 1, data.Length - 1)));
        Check(q.Phase == p.Phase && q.Boxes == p.Boxes && q.Cars.Count == 16 && Math.Abs(q.Cars[5].At.X + 108.25f) < 0.02f && q.Lying[29].Id == 329 && q.Flying[0].Kind == Item.Rocket && q.Cars[0].Tenths == 1234, "the picture message");
        Check(data.Length < 1000, "the picture message is too long: " + data.Length);
        data = Protocol.WriteNames(new Dictionary<byte, string> { { 3, "Данило" }, { 9, null } });
        var names = Protocol.ReadNames(new BinaryReader(new MemoryStream(data, 1, data.Length - 1)));
        Check(names[3] == "Данило" && names[9] == "", "the names message");
        data = Protocol.WriteWelcome(new Settings { Laps = 3, TopSpeed = 26, Centre = new V3(128, 220, -1536) });
        Settings s = Protocol.ReadWelcome(new BinaryReader(new MemoryStream(data, 2, data.Length - 2)));
        Check(data[1] == Protocol.Version && s.Laps == 3 && s.TopSpeed == 26 && s.Centre.Z == -1536, "the welcome message");
        foreach (var make in new Func<short[]>[] { Noises.Beep, Noises.Go, Noises.Pick, Noises.Boost, Noises.Launch, Noises.Hit, Noises.Shield, Noises.Bad })
            Check(make().Max(v => Math.Abs((int)v)) > 4000, make.Method.Name + " can't be heard");
    }

    private static void Export(Track track, string file)
    {
        using (var w = new BinaryWriter(File.Create(file)))
            foreach (Part part in Scenery.Build(track).Parts.Where(p => p.Mat != Mat.Unseen))
            {
                w.Write((int)part.Mat); w.Write(part.Vertices.Count);
                foreach (V3 v in part.Vertices) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
                foreach (V3 v in part.Normals) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
            }
    }
}
