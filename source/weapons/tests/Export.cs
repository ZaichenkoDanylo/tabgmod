using System;
using System.IO;
using HungerGames.Weapons;

/// <summary>Draws every model the way the inventory does, as raw RGBA files, and checks the shapes.</summary>
internal static class Export
{
    private static int Main(string[] args)
    {
        var none = new P3();
        Save(args[0], "hook", new[] { Models.HookHandle(), Models.HookHead() }, new[] { none, Models.HookHandle().Muzzle });
        Save(args[0], "railgun", new[] { Models.Railgun() }, new[] { none });
        Save(args[0], "raygun", new[] { Models.Blaster() }, new[] { none });
        Save(args[0], "force", new[] { Models.Kickback() }, new[] { none });
        Save(args[0], "link", new[] { Models.Link() }, new[] { none });
        foreach (var m in new System.Collections.Generic.Dictionary<string, Shape>
        {
            { "hornet", Models.HornetNest() }, { "rocket", Models.Rocket() }, { "knife", Models.Knife() }, { "golf", Models.GolfClub() },
            { "golfball", Models.GolfBall() }, { "sticky", Models.StickyLauncher() }, { "bomb", Models.StickyBomb() }, { "catgun", Models.CatGun() },
            { "cat", Models.Cat() }, { "bell", Models.ChoirBell() }, 
            { "knives", Models.Knives() }, { "door", Models.DoorGun() }, { "spark", Models.DoorSpark() }, { "needler", Models.NeedleGun() }, { "needle", Models.Needle() },
            { "sheep", Models.SheepHeld() }, { "slinger", Models.NukeSlinger() }, { "nuke", Models.Nuke() }, { "boomerang", Models.Boomerang() }, { "flower", Models.FireFlower() }, { "fireball", Models.Fireball() },
            { "frame", new Shape().Add(Models.DoorFrame(Paint.Blue), new P3()).Add(Models.DoorInside(Paint.Blue), new P3()) },
            { "rewind", Models.Rewind() }, { "chameleon", Models.Chameleon() }, { "stomp", Models.StompBoot() }, { "plane", Models.PaperPlane() }, { "jetpack", Models.Jetpack() }, { "gecko", Models.GeckoHand() },
            { "duel", Models.DuelGrenade() }, { "disco", Models.DiscoBall() }, { "bananas", Models.Bananas() }, { "peel", Models.Peel() },
            { "catface", Models.CatFace() }, { "doll", Models.Doll() }, { "goose", Models.Goose() }, { "clown", Models.ClownShoe() }, { "gift", Models.Gift() }, { "pigeon", Models.Pigeon() }, { "turtle", Models.Turtle() }, { "star", Models.Star() }, { "magnet", Models.Magnet() }, { "note", Models.Note() }, { "energy", Models.EnergyCan() }, { "balloon", Models.Balloon() }, { "cupcake", Models.Cupcake() }, { "supershoe", Models.SuperShoe() },
            { "duck", Models.Duck() }, { "potato", Models.HotPotato() }, { "potion", Models.Potion() }, { "chili", Models.Chili() }, { "box", Models.PaperBox() }, { "prism", Models.PrismRifle() }, { "prismbolt", Models.PrismBolt() }, { "arc", Models.ArcWeaver() }, { "arcbolt", Models.ArcBolt() }, { "blight", Models.BlightLauncher() }, { "blightbomb", Models.BlightBomb() },
        })
            Save(args[0], m.Key, new[] { m.Value }, new[] { none });
        Shape floor = Models.ArenaFloor(), cover = Models.ArenaCover();
        foreach (Shape a in new[] { floor, cover })
            for (int i = 0; i < a.Points.Count; i++)
            {
                // Seen from high at the side.
                P3 q = a.Points[i] * 0.05f;
                double t = 0.75, y = 0.5;
                q = new P3((float)(q.X * Math.Cos(y) + q.Z * Math.Sin(y)), q.Y, (float)(q.Z * Math.Cos(y) - q.X * Math.Sin(y)));
                a.Points[i] = new P3((float)(q.X * Math.Cos(t) + q.Y * Math.Sin(t)), (float)(q.Y * Math.Cos(t) - q.X * Math.Sin(t)), q.Z);
            }
        Save(args[0], "arena", new[] { floor, cover }, new[] { none, none });
        foreach (var v in new[] { ("meow", Voices.Meow()), ("baa", Voices.Baa()), ("achoo", Voices.Achoo()), ("hallelujah", Voices.Hallelujah()) })
        {
            var data = new byte[v.Item2.Length * 2];
            Buffer.BlockCopy(v.Item2, 0, data, 0, data.Length);
            File.WriteAllBytes(Path.Combine(args[0], v.Item1 + ".pcm"), data);
        }
        foreach (var m in typeof(Shots).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            var wave = (short[])m.Invoke(null, null);
            var data = new byte[wave.Length * 2];
            Buffer.BlockCopy(wave, 0, data, 0, data.Length);
            File.WriteAllBytes(Path.Combine(args[0], "shot-" + m.Name + ".pcm"), data);
        }
        return 0;
    }

    private static void Save(string folder, string name, Shape[] shapes, P3[] offsets)
    {
        int triangles = 0;
        foreach (Shape s in shapes)
        {
            if (s.Points.Count != s.Paints.Count * 3)
                throw new Exception(name + ": points and paints don't match");
            foreach (P3 p in s.Points)
                if (float.IsNaN(p.X + p.Y + p.Z) || p.Length > 2f)
                    throw new Exception(name + ": bad point");
            triangles += s.Paints.Count;
        }
        Console.WriteLine(name + ": " + triangles + " triangles");
        File.WriteAllBytes(Path.Combine(folder, name + ".rgba"), Icon.Draw(shapes, offsets, 640, 320));
        // The same from the front and a little above, to see that no side is missing.
        double yaw = 0.75, pitch = 0.3;
        foreach (Shape s in shapes)
            for (int i = 0; i < s.Points.Count; i++)
            {
                P3 p = s.Points[i] + offsets[Array.IndexOf(shapes, s)];
                var q = new P3((float)(p.X * Math.Cos(yaw) + p.Z * Math.Sin(yaw)), p.Y, (float)(p.Z * Math.Cos(yaw) - p.X * Math.Sin(yaw)));
                s.Points[i] = new P3((float)(q.X * Math.Cos(pitch) + q.Y * Math.Sin(pitch)), (float)(q.Y * Math.Cos(pitch) - q.X * Math.Sin(pitch)), q.Z);
            }
        File.WriteAllBytes(Path.Combine(folder, name + "-front.rgba"), Icon.Draw(shapes, new P3[shapes.Length], 640, 320));
    }
}
