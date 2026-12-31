using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HungerGames.Vehicles;

/// <summary>Without the game: applies every patch to the real Assembly-CSharp next to the other plugins, tries messages and sums, and draws the models.</summary>
internal static class Tests
{
    private static int _bad;

    internal static int Run(string pictures)
    {
        Patches();
        Messages();
        Sums();
        Pictures(pictures);
        Console.WriteLine(_bad + " problems");
        return _bad;
    }

    private static void Check(bool good, string what)
    {
        if (good) return;
        _bad++;
        Console.WriteLine("BAD " + what);
    }

    private static void Patches()
    {
        foreach (string name in new[] { "HungerGames.Vehicles", "HungerGames.Tablet", "HungerGames.Weapons", "HungerGames.Server", "HungerGames.Race" })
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
        Check(AccessTools.Field(game, "m_Cars").FieldType == typeof(List<Landfall.Network.TABGCarClient>), "m_Cars");
        Check(AccessTools.Field(typeof(Car), "m_SendingTempUpdates").FieldType == typeof(bool), "m_SendingTempUpdates");
        Check(AccessTools.Field(typeof(Car), "m_TempUpdates").FieldType == typeof(UnityEngine.Coroutine), "m_TempUpdates");
        Check(AccessTools.PropertySetter(typeof(Car), "recievedPosition") != null, "recievedPosition");
        // These run when the class is first used; a wrong name would break them then.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Message).Assembly.GetType("HungerGames.Vehicles.Vehicle").TypeHandle);
        PropertyInfo mode = AccessTools.Property(Assembly.Load("HungerGames.Server").GetType("HungerGames.Server.ServerPlugin"), "ModeId");
        Check(mode != null && mode.PropertyType == typeof(string) && mode.GetGetMethod().IsStatic, "ModeId");
    }

    private static void Messages()
    {
        foreach (Message.Kind kind in Enum.GetValues(typeof(Message.Kind)))
        {
            bool one = kind >= Message.Kind.Falls;
            var things = Enumerable.Range(0, one ? 1 : 12).Select(i => new Thing { Car = 1000 + i, What = (What)(i % (int)What.Count), Hull = 0.5f, X = i, Y = 200.5f, Z = -3, Turn = 90, Rockets = 8, Missiles = 1 }).ToArray();
            byte[] data = new Message { Type = kind, Number = 3, Seconds = 12.5f, How = Message.Blow.Crash, Shot = 200, Guided = true, Pitch = 351.5f, Things = things }.Write();
            Message back = Message.Read(data);
            Check(back != null && back.Shot == 200 && back.Guided && back.Pitch == 351.5f && back.Things[0].Rockets == 8 && back.Things[0].Missiles == 1, kind + " loses the rockets");
            Check(back != null && back.Write().SequenceEqual(data) && back.Things.Length == things.Length, kind + " changes on the way");
            for (int cut = 0; cut < data.Length; cut++)
                Check(Message.Read(data.Take(cut).ToArray()) == null, kind + " cut to " + cut + " is accepted");
            Check(Message.Read(data.Concat(new byte[1]).ToArray()) == null, kind + " with more is accepted");
            if (one)
                Check(Message.Read(new Message { Type = kind }.Write()) == null, kind + " without a vehicle is accepted");
        }
        Check(Message.Read(null) == null && Message.Read(new byte[0]) == null && Message.Read(new byte[] { 99 }) == null, "nonsense accepted");
        Check(Message.Read(new Message { Type = Message.Kind.Hit, Seconds = float.NaN, Things = new Thing[1] }.Write()) == null, "NaN accepted");
        Check(Message.Read(new Message { Type = Message.Kind.Hit, How = Message.Blow.Count, Things = new Thing[1] }.Write()) == null, "unknown blow accepted");
        Check(Message.Read(new Message { Type = Message.Kind.List, Things = new[] { new Thing { What = What.Count } } }.Write()) == null, "unknown vehicle accepted");
    }

    private static void Sums()
    {
        const float Dt = 0.02f, Gravity = 9.81f;
        foreach (float g in new[] { 9.81f, 20f })
            foreach (float from in new[] { 0f, 0.5f, 3f })
            {
                // Dropped from this height, it must come to rest on its springs, on the ground and without going through.
                float y = from, v = 0f, low = 9f;
                for (int i = 0; i < 400; i++)
                {
                    v += (Rules.Spring(Rules.Sag - y, v, g) - g) * Dt;
                    y += v * Dt;
                    low = Math.Min(low, y);
                }
                Check(Math.Abs(y) < 0.02f && Math.Abs(v) < 0.05f, "springs: y " + y + " v " + v + " from " + from + " g " + g);
                Check(low > -0.75f, "springs let it down to " + low + " from " + from + " g " + g);
            }
        // Nose down by 6 degrees and let go: it must stop nodding. Four pairs of wheels as they stand.
        double pitch = 0.1, turn = 0, height = 0, up = 0;
        double inertia = (2.0 * 2 + 6 * 6) / 12;
        for (int i = 0; i < 400; i++)
        {
            double force = 0, moment = 0;
            foreach (float z in Models.AxleZ)
            {
                double a = Rules.Spring((float)(Rules.Sag - height + pitch * z), (float)(up - turn * z), Gravity) / 4;
                force += a;
                moment -= a * z;
            }
            up += (force - Gravity) * Dt; turn += moment / inertia * Dt; turn *= 1 - 2 * Dt;
            height += up * Dt; pitch += turn * Dt;
        }
        Check(Math.Abs(pitch) < 0.03 && Math.Abs(turn) < 0.01 && Math.Abs(height) < 0.03, "nods: " + pitch + " " + turn + " " + height);

        float speed = 0f, time = 0f;
        while (speed < 14f && time < 60f) { speed = Rules.Drive(speed, 1f, Rules.BtrSpeed, Dt); time += Dt; }
        Console.WriteLine("carrier: 50 km/h after " + time.ToString("0.0") + " s");
        Check(time > 2f && time < 8f, "speeding up takes " + time);
        for (int i = 0; i < 500; i++) speed = Rules.Drive(speed, 1f, Rules.BtrSpeed, Dt);
        Check(Math.Abs(speed - Rules.BtrSpeed) < 0.1f, "top speed " + speed);
        for (int i = 0; i < 500; i++) speed = Rules.Drive(speed, -1f, Rules.BtrSpeed, Dt);
        Check(Math.Abs(speed + Rules.BtrBack) < 0.1f, "backwards " + speed);
        for (int i = 0; i < 500; i++) speed = Rules.Drive(speed, 0f, Rules.BtrSpeed, Dt);
        Check(speed == 0f, "rolls on " + speed);
        for (float h = 0f; h < 300f; h += 1f)
        {
            Check(Rules.Lift(1f, h, 90f) <= Rules.Climb && (h < 90f || Rules.Lift(1f, h, 90f) <= 0f), "climbs at " + h);
            Check(Rules.Lift(-1f, h, 90f) < 0f && Rules.Lift(-1f, h, 90f) >= -Rules.Climb, "sinks at " + h);
        }
        Check(Rules.Lift(-1f, 0f, 90f) > -2.5f && Rules.Lift(0f, 30f, 90f) == 0f && Rules.Lift(0f, 120f, 90f) < 0f, "lift");
        Check(Rules.Order(2, 1).SequenceEqual(new[] { What.Btr, What.Helicopter, What.Btr }) && Rules.Order(0, 2).All(w => w == What.Helicopter)
            && Rules.Order(3, 1).Count(w => w == What.Btr) == 3 && Rules.Order(1, 4).Length == 5 && Rules.Order(0, 0).Length == 0, "order");
        Check(Rules.Crash(What.Btr, 10f) == 0f && Rules.Crash(What.Helicopter, 5f) == 0f && Rules.Crash(What.Helicopter, 25f) >= 500f, "crash");
        Check(Rules.Blast(What.Btr, 1f) == 55f && Rules.Blast(What.Btr, 8f) == 0f, "blast");
        // The helicopter's rockets: full at the middle, nothing outside, and none kills a healthy player alone.
        Check(Rules.Burst(20f, Rules.RocketRadius, 0f) == 20f && Rules.Burst(20f, Rules.RocketRadius, Rules.RocketRadius) == 0f && Rules.Burst(20f, Rules.RocketRadius, float.MaxValue) == 0f
            && Rules.Burst(45f, Rules.MissileRadius, 1f) == 45f && Rules.Burst(45f, Rules.MissileRadius, 4f) < 25f, "burst");
        Check(Enumerable.Range(0, Rules.MostRockets).Select(i => SmallModels.Tube(i)).Select(p => p.X + " " + p.Y).Distinct().Count() == Rules.MostRockets, "two rockets in one tube");
        Console.WriteLine(Texts.Loaded(8, 1) + " | " + Texts.Steering);
        // Uphill the slope pulls it back a little between any two steps. It must get going all the same, also when it stands and is just being pulled.
        foreach (double degrees in new[] { 0.5, 5.0, 15.0, 25.0 })
            foreach (What what in new[] { What.Btr, What.Clown, What.Motorcycle })
            {
                float back = Gravity * (float)Math.Sin(degrees * Math.PI / 180) * Dt;
                speed = -back;
                for (int i = 0; i < 500; i++)
                    speed = (what == What.Motorcycle ? Rules.Ride(speed, 1f, false, false, Dt) : Rules.Drive(speed, 1f, what == What.Btr ? Rules.BtrSpeed : Rules.ClownSpeed, Dt)) - back;
                Console.WriteLine(what + " up " + degrees + " degrees: " + (speed * 3.6f).ToString("0") + " km/h after 10 s");
                Check(speed > 6f, what + " doesn't climb " + degrees + " degrees: " + speed);
            }
        // The motorcycle: gets going, the booster adds, and what it gave goes away again.
        speed = 0f; time = 0f;
        while (speed < 25f && time < 60f) { speed = Rules.Ride(speed, 1f, false, false, Dt); time += Dt; }
        Console.WriteLine("motorcycle: 90 km/h after " + time.ToString("0.0") + " s");
        Check(time > 1.5f && time < 8f, "motorcycle speeds up in " + time);
        float fuel = 1f; time = 0f;
        while (fuel > 0f && time < 60f) { fuel = Rules.Fuel(fuel, true, Dt); speed = Rules.Ride(speed, 1f, true, false, Dt); time += Dt; }
        Check(Math.Abs(time - Rules.BoostSeconds) < 0.1f && speed > 44f && speed <= Rules.BoostSpeed, "booster: " + speed + " after " + time);
        for (int i = 0; i < 600; i++) speed = Rules.Ride(speed, 1f, false, false, Dt);
        Check(Math.Abs(speed - Rules.BikeSpeed) < 0.1f, "motorcycle's top speed " + speed);
        for (int i = 0; i < 600; i++) speed = Rules.Ride(speed, -1f, false, false, Dt);
        Check(Math.Abs(speed + Rules.BikeBack) < 0.1f, "motorcycle backwards " + speed);
        Check(Rules.BikeTurn(0f) == 0f && Rules.BikeTurn(10f) > 1.5f && Rules.BikeTurn(-3f) < 0f, "motorcycle turns");
        // The rocket on a flat map, as Launch does it.
        foreach (float fly in new[] { Rules.FlyLeast, Rules.FlyMost })
        {
            float h = 0f, vy = 0f, x = 0f, vx = 0f, top = 0f;
            for (time = 0f; time < 120f; )
            {
                time += Dt;
                bool burns = Rules.Thrust(time, fly, out float up2, out float aside);
                vx = Rules.Towards(vx, aside, (burns ? 16f : 12f) * Dt);
                vy = Rules.Towards(vy, up2, (burns ? 14f : 16f) * Dt);
                h += vy * Dt; x += vx * Dt; top = Math.Max(top, h);
                if (!burns && h < 0.25f) break;
            }
            Console.WriteLine("rocket: up to " + top.ToString("0") + " m, " + x.ToString("0") + " m away, down after " + time.ToString("0.0") + " s at " + (-vy).ToString("0.0") + " m/s");
            Check(top > 80f && top < 220f && time < 42f && -vy < 9f && Math.Abs(x - Rules.Range(fly)) < 60f, "rocket flies " + x + " instead of " + Rules.Range(fly));
        }
        Check(Rules.Crash(What.Rocket, Rules.RocketGlide + 1f) == 0f, "a landing hurts the rocket");
        foreach (What w in new[] { What.Btr, What.Helicopter, What.Motorcycle, What.Rocket, What.Clown })
            Console.WriteLine(Texts.Falls(w) + " | " + Texts.Enter(w, 2, 5, "F") + " | " + Texts.Enter(w, 0, 5, "F") + " | " + Texts.Keys(w));
        foreach (Func<short[]> wave in new Func<short[]>[] { Waves.Rotor, Waves.Boom, Waves.Clang, Waves.Fire, Waves.Beep, Waves.Honk, Waves.Whoosh })
            Check(wave().Max(x => Math.Abs((int)x)) > 15000, "wave");
        short[] rotor = Waves.Rotor();
        int step = Enumerable.Range(1, rotor.Length - 1).Max(i => Math.Abs(rotor[i] - rotor[i - 1]));
        Check(Math.Abs(rotor[0] - rotor[rotor.Length - 1]) <= step, "rotor clicks");
    }

    // ---------------------------------------------------------------------- pictures

    private static void Pictures(string folder)
    {
        foreach (Shape s in new[] { Models.Btr(), Models.Wheel(), Models.Helicopter(), Models.Rotor(), Models.TailRotor(), Models.Parachutes(), Models.Puff(), SmallModels.Bike(), SmallModels.BikeWheelModel(), SmallModels.Rocket(), SmallModels.Fire(), SmallModels.Clown(), SmallModels.ClownWheelModel(), SmallModels.SmallRocket(), SmallModels.Missile() })
            Check(s.Points.Count == s.Paints.Count * 3 && s.Points.Count > 0 && s.Points.Count < 65000 && s.Paints.All(p => p < Paint.Count), "model");
        var btr = new List<Shape> { Models.Btr() };
        for (int i = 0; i < 8; i++)
        {
            bool left = i % 2 == 0;
            btr.Add(Moved(Models.Wheel(), new P3((left ? -1 : 1) * Models.WheelX, Models.WheelRadius, Models.AxleZ[i / 2]), left));
        }
        var heli = new List<Shape> { Models.Helicopter(), Moved(Models.Rotor(), Models.Mast, false), Moved(Models.TailRotor(), Models.TailHub, false) };
        for (int i = 0; i < Rules.MostRockets; i++)
            heli.Add(Moved(SmallModels.SmallRocket(), SmallModels.Tube(i), false));
        heli.Add(Moved(SmallModels.Missile(), SmallModels.Belly, false));
        Draw(heli, 0.6, 0.12, 5, new P3(0, 1.0f, 0.3f), Path.Combine(folder, "heli-rockets.ppm"));
        Draw(new List<Shape> { SmallModels.Missile(), Moved(SmallModels.SmallRocket(), new P3(0.5f, 0f, 0f), false) }, 0.9, 0.3, 2, new P3(0.2f, 0, 0), Path.Combine(folder, "missile.ppm"));
        var bike = new List<Shape> { SmallModels.Bike() };
        foreach (float side in new[] { 1f, -1f })
            bike.Add(Moved(SmallModels.BikeWheelModel(), new P3(0, SmallModels.BikeWheel, side * SmallModels.BikeAxle), false));
        Draw(bike, 0.95, 0.22, 3.0, new P3(0, 0.65f, -0.1f), Path.Combine(folder, "bike-front.ppm"));
        Draw(bike, 2.3, 0.35, 3.0, new P3(0, 0.65f, -0.1f), Path.Combine(folder, "bike-back.ppm"));
        var clown = new List<Shape> { SmallModels.Clown() };
        for (int i = 0; i < 4; i++)
            clown.Add(Moved(SmallModels.ClownWheelModel(), new P3((i % 2 == 0 ? -1 : 1) * SmallModels.ClownWheelX, SmallModels.ClownWheel, (i < 2 ? 1 : -1) * SmallModels.ClownAxle), i % 2 == 0));
        Draw(clown, 0.6, 0.25, 2.7, new P3(0, 0.6f, 0), Path.Combine(folder, "clown-front.ppm"));
        Draw(clown, 2.4, 0.4, 2.7, new P3(0, 0.6f, 0), Path.Combine(folder, "clown-back.ppm"));
        var rocket = new List<Shape> { SmallModels.Rocket() };
        Draw(rocket, 0.45, 0.2, 7.8, new P3(0, 2.8f, 0), Path.Combine(folder, "rocket.ppm"));
        var fire = new Shape();
        foreach (P3 p in SmallModels.Fire().Points) fire.Points.Add(new P3(p.X * 1.5f, p.Y * 3.6f, p.Z * 1.5f) + SmallModels.RocketEnd);
        fire.Paints.AddRange(SmallModels.Fire().Paints);
        rocket.Add(fire);
        Draw(rocket, 0.8, -0.35, 11.5, new P3(0, 1.4f, 0), Path.Combine(folder, "rocket-flies.ppm"));
        Draw(btr, 0.75, 0.30, 7.5, new P3(0, 1.2f, 0), Path.Combine(folder, "btr-front.ppm"));
        Draw(btr, 2.5, 0.35, 7.5, new P3(0, 1.2f, 0), Path.Combine(folder, "btr-back.ppm"));
        Draw(heli, 0.75, 0.25, 11, new P3(0, 1.4f, -1.2f), Path.Combine(folder, "heli-front.ppm"));
        Draw(heli, 2.3, 0.30, 11, new P3(0, 1.4f, -1.2f), Path.Combine(folder, "heli-back.ppm"));
        btr.Add(Moved(Models.Parachutes(), new P3(0, 2.3f, 0), false));
        Draw(btr, 0.6, -0.15, 19, new P3(0, 6.5f, 0), Path.Combine(folder, "falls.ppm"));
    }

    private static Shape Moved(Shape s, P3 at, bool turned)
    {
        var t = new Shape();
        foreach (P3 p in s.Points)
            t.Points.Add(new P3(turned ? -p.X : p.X, p.Y, turned ? -p.Z : p.Z) + at);
        t.Paints.AddRange(s.Paints);
        return t;
    }

    private static void Draw(List<Shape> shapes, double turn, double tilt, double wide, P3 middle, string file)
    {
        const int W = 900, H = 700;
        var depth = Enumerable.Repeat(double.MaxValue, W * H).ToArray();
        var colour = Enumerable.Repeat((byte)205, W * H * 3).ToArray();
        // From where one looks, and the picture's right and up (left-handed, as in the game).
        double[] eye = { Math.Sin(turn) * Math.Cos(tilt), Math.Sin(tilt), Math.Cos(turn) * Math.Cos(tilt) };
        double[] right = { -Math.Cos(turn), 0, Math.Sin(turn) };
        double[] up = { -Math.Sin(turn) * Math.Sin(tilt), Math.Cos(tilt), -Math.Cos(turn) * Math.Sin(tilt) };
        foreach (Shape s in shapes)
            for (int i = 0; i < s.Points.Count; i += 3)
            {
                var q = new double[3][];
                for (int k = 0; k < 3; k++)
                {
                    P3 p = s.Points[i + k];
                    double x = p.X - middle.X, y = p.Y - middle.Y, z = p.Z - middle.Z;
                    q[k] = new[] { W / 2 + (x * right[0] + z * right[2]) * W / wide, H / 2 - (x * up[0] + y * up[1] + z * up[2]) * W / wide, -(x * eye[0] + y * eye[1] + z * eye[2]) };
                }
                P3 n = P3.Cross(s.Points[i + 1] + s.Points[i] * -1f, s.Points[i + 2] + s.Points[i] * -1f).Unit;
                // The game doesn't draw backs either.
                if (n.X * eye[0] + n.Y * eye[1] + n.Z * eye[2] <= 0) continue;
                double light = 0.5 + 0.5 * Math.Max(0, n.X * 0.35 + n.Y * 0.8 + n.Z * 0.49);
                double area = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (q[1][1] - q[0][1]);
                if (Math.Abs(area) < 1e-9) continue;
                for (int y = Math.Max(0, (int)q.Min(a => a[1])); y <= Math.Min(H - 1, (int)q.Max(a => a[1])); y++)
                    for (int x = Math.Max(0, (int)q.Min(a => a[0])); x <= Math.Min(W - 1, (int)q.Max(a => a[0])); x++)
                    {
                        double b = ((x - q[0][0]) * (q[2][1] - q[0][1]) - (q[2][0] - q[0][0]) * (y - q[0][1])) / area;
                        double c = ((q[1][0] - q[0][0]) * (y - q[0][1]) - (x - q[0][0]) * (q[1][1] - q[0][1])) / area;
                        if (b < 0 || c < 0 || b + c > 1) continue;
                        double d = q[0][2] * (1 - b - c) + q[1][2] * b + q[2][2] * c;
                        if (d >= depth[y * W + x]) continue;
                        depth[y * W + x] = d;
                        for (int k = 0; k < 3; k++)
                            colour[(y * W + x) * 3 + k] = (byte)(Shape.Colours[(int)s.Paints[i / 3], k] * light);
                    }
            }
        using (var f = File.Create(file))
        {
            byte[] head = System.Text.Encoding.ASCII.GetBytes("P6 " + W + " " + H + " 255\n");
            f.Write(head, 0, head.Length);
            f.Write(colour, 0, colour.Length);
        }
    }
}

/// <summary>Apart from the tests, because those need the assemblies that this one finds.</summary>
internal static class Start
{
    private static int Main(string[] args)
    {
        string[] folders = args.Skip(1).ToArray();
        AppDomain.CurrentDomain.AssemblyResolve += (s, a) =>
        {
            string file = folders.Select(f => Path.Combine(f, new AssemblyName(a.Name).Name + ".dll")).FirstOrDefault(File.Exists);
            return file == null ? null : Assembly.LoadFrom(file);
        };
        return Go(args[0]);
    }

    private static int Go(string pictures) => Tests.Run(pictures);
}
