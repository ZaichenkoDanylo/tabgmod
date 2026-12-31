namespace HungerGames.Vehicles
{
    /// <summary>The motorcycle and the rocket; as in Models, metres, the front is +z, the ground is y = 0.</summary>
    public static class SmallModels
    {
        public const float BikeAxle = 0.74f, BikeWheel = 0.36f;
        /// <summary>Where the fire leaves the booster and the rocket.</summary>
        public static readonly P3 BoosterEnd = new P3(0f, 0.86f, -1.42f), RocketEnd = new P3(0f, 0.42f, 0f);
        public const float RocketTop = 5.6f;

        /// <summary>Without its wheels. A rocket is strapped on where the luggage would be.</summary>
        public static Shape Bike()
        {
            var s = new Shape();
            // Frame, engine with ribs, tank, saddle for two.
            s.Bend(new[] { new P3(0f, 0.98f, 0.46f), new P3(0f, 0.50f, 0.32f), new P3(0f, 0.32f, 0.10f), new P3(0f, 0.32f, -0.25f), new P3(0f, 0.68f, -0.52f) }, 0.035f, 0.035f, Paint.DarkIron, Paint.DarkIron);
            s.Box(-0.13f, 0.32f, -0.22f, 0.13f, 0.62f, 0.20f, Paint.Grey);
            for (int i = 0; i < 4; i++)
                s.Box(-0.17f, 0.36f + i * 0.065f, -0.16f, 0.17f, 0.385f + i * 0.065f, 0.24f, Paint.Steel);
            s.Wedge(0.68f, 0.13f, -0.16f, 0.44f, 0.90f, 0.10f, -0.06f, 0.36f, Paint.Red);
            s.Wedge(0.74f, 0.136f, 0.02f, 0.14f, 0.905f, 0.108f, 0.04f, 0.14f, Paint.White);
            s.Wedge(0.68f, 0.12f, -0.86f, -0.12f, 0.79f, 0.14f, -0.90f, -0.10f, Paint.Leather);
            s.Wedge(0.62f, 0.10f, -0.98f, -0.55f, 0.69f, 0.11f, -1.02f, -0.50f, Paint.Red);
            foreach (float side in new[] { -1f, 1f })
            {
                // Fork, swing arm, handlebar, exhaust, foot rests.
                s.Tube(new P3(side * 0.10f, 0.36f, BikeAxle), new P3(side * 0.10f, 1.02f, 0.44f), 0.028f, 0.032f, Paint.Steel, 8);
                s.Tube(new P3(side * 0.10f, 0.36f, -BikeAxle), new P3(side * 0.09f, 0.42f, -0.18f), 0.03f, 0.035f, Paint.DarkIron, 8);
                s.Bend(new[] { new P3(side * 0.04f, 1.06f, 0.42f), new P3(side * 0.22f, 1.13f, 0.40f), new P3(side * 0.42f, 1.08f, 0.26f) }, 0.018f, 0.018f, Paint.Steel, Paint.Steel);
                s.Tube(new P3(side * 0.30f, 1.112f, 0.343f), new P3(side * 0.43f, 1.077f, 0.253f), 0.028f, 0.028f, Paint.Black, 8);
                s.Tube(new P3(side * 0.18f, 0.30f, 0.12f), new P3(side * 0.20f, 0.36f, -0.95f), 0.035f, 0.055f, Paint.Steel, 8);
                s.Tube(new P3(side * 0.13f, 0.32f, -0.08f), new P3(side * 0.32f, 0.32f, -0.08f), 0.02f, 0.02f, Paint.Black, 6);
            }
            s.Tube(new P3(0f, 0.95f, 0.46f), new P3(0f, 0.95f, 0.62f), 0.08f, 0.115f, Paint.DarkIron, 12);
            s.Tube(new P3(0f, 0.95f, 0.61f), new P3(0f, 0.95f, 0.64f), 0.10f, 0.10f, Paint.Lamp, 12);
            s.Wedge(0.735f, 0.075f, 0.50f, 0.98f, 0.76f, 0.07f, 0.56f, 0.92f, Paint.Red);
            // The booster: a small rocket with a nose, a band, fins and a nozzle, on two straps.
            var back = new P3(0f, 0f, -1f);
            s.Lathe(new P3(0f, 0.86f, -0.52f), back, Paint.White, 14, 0f, 0f, 0.06f, 0.09f, 0.18f, 0.15f, 0.70f, 0.15f, 0.72f, 0f);
            s.Lathe(new P3(0f, 0.86f, -0.52f), back, Paint.Red, 14, -0.005f, 0f, 0.055f, 0.095f, 0.16f, 0.147f);
            s.Lathe(new P3(0f, 0.86f, -1.21f), back, Paint.DarkIron, 14, 0f, 0.08f, 0.20f, 0.15f, 0.20f, 0.12f, 0.02f, 0.05f, 0.02f, 0f);
            foreach (float z in new[] { -0.78f, -1.08f })
                s.Tube(new P3(0f, 0.86f, z), new P3(0f, 0.86f, z - 0.04f), 0.157f, 0.157f, Paint.Black, 14);
            foreach (float side in new[] { -1f, 1f })
                s.Wedge(0.845f, 0.11f, -1.24f, -0.98f, 0.875f, 0.11f, -1.24f, -1.00f, Paint.Red, side * 0.24f);
            s.Plate(0f, 0.015f, 0.005f, Paint.Red, -0.98f, 1.00f, -1.24f, 1.22f, -1.28f, 1.22f, -1.22f, 1.00f);
            return s;
        }

        /// <summary>Turns around the x axis.</summary>
        public static Shape BikeWheelModel()
        {
            var s = new Shape();
            var axis = new P3(1, 0, 0);
            s.Lathe(new P3(-0.07f, 0f, 0f), axis, Paint.Rubber, 18, 0f, 0.26f, 0f, 0.32f, 0.03f, 0.355f, 0.11f, 0.355f, 0.14f, 0.32f, 0.14f, 0.26f, 0f, 0.26f);
            s.Tube(new P3(-0.08f, 0f, 0f), new P3(0.08f, 0f, 0f), 0.05f, 0.05f, Paint.Steel, 10);
            for (int i = 0; i < 5; i++)
            {
                double a = 2 * System.Math.PI * i / 5;
                s.Tube(new P3(), new P3(0f, (float)System.Math.Cos(a) * 0.27f, (float)System.Math.Sin(a) * 0.27f), 0.035f, 0.022f, Paint.Steel, 6);
            }
            return s;
        }

        public const float PodX = 1.22f, PodY = 0.60f;
        /// <summary>The middle of the guided missile when it hangs under the helicopter.</summary>
        public static readonly P3 Belly = new P3(0f, 0.28f, 0.25f);

        /// <summary>The middle of a small rocket in its pod: left and right take turns.</summary>
        public static P3 Tube(int i) => new P3((i % 2 == 0 ? -PodX : PodX) + (i / 2 % 2 == 0 ? -0.075f : 0.075f), PodY + (i / 4 == 0 ? 0.075f : -0.075f), 0.36f);

        /// <summary>Flies ahead along z, its middle at the origin.</summary>
        public static Shape SmallRocket()
        {
            var s = new Shape();
            var ahead = new P3(0f, 0f, 1f);
            s.Lathe(new P3(0f, 0f, -0.35f), ahead, Paint.White, 10, 0f, 0f, 0f, 0.035f, 0.03f, 0.045f, 0.48f, 0.045f);
            s.Lathe(new P3(0f, 0f, 0.13f), ahead, Paint.Red, 10, 0f, 0.045f, 0.02f, 0.055f, 0.10f, 0.05f, 0.18f, 0.03f, 0.23f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                s.Box(side * 0.055f - 0.02f, -0.005f, -0.35f, side * 0.055f + 0.02f, 0.005f, -0.22f, Paint.DarkIron);
                s.Box(-0.005f, side * 0.055f - 0.02f, -0.35f, 0.005f, side * 0.055f + 0.02f, -0.22f, Paint.DarkIron);
            }
            return s;
        }

        /// <summary>The guided one: bigger, with a glass eye.</summary>
        public static Shape Missile()
        {
            var s = new Shape();
            var ahead = new P3(0f, 0f, 1f);
            s.Lathe(new P3(0f, 0f, -0.70f), ahead, Paint.White, 14, 0f, 0f, 0f, 0.07f, 0.05f, 0.095f, 1.12f, 0.095f);
            s.Lathe(new P3(0f, 0f, 0.42f), ahead, Paint.Red, 14, 0f, 0.095f, 0.10f, 0.09f, 0.20f, 0.065f, 0.20f, 0f);
            s.Lathe(new P3(0f, 0f, 0.61f), ahead, Paint.Cyan, 12, 0f, 0.062f, 0.05f, 0.05f, 0.08f, 0.025f, 0.09f, 0f);
            s.Tube(new P3(0f, 0f, 0.10f), new P3(0f, 0f, 0.16f), 0.099f, 0.099f, Paint.Honey, 14);
            for (int i = 0; i < 4; i++)
            {
                double a = System.Math.PI * (0.25 + 0.5 * i);
                float x = (float)System.Math.Cos(a), y = (float)System.Math.Sin(a);
                s.Tube(new P3(x * 0.08f, y * 0.08f, -0.52f), new P3(x * 0.20f, y * 0.20f, -0.66f), 0.05f, 0.025f, Paint.Red, 5);
                s.Tube(new P3(x * 0.08f, y * 0.08f, 0.32f), new P3(x * 0.15f, y * 0.15f, 0.27f), 0.03f, 0.015f, Paint.Red, 5);
            }
            return s;
        }

        public const float ClownAxle = 0.62f, ClownWheel = 0.30f, ClownWheelX = 0.56f;

        /// <summary>A round little car for one, with a red nose, a smile, dots and a key to wind it up. Without its wheels.</summary>
        public static Shape Clown()
        {
            var s = new Shape();
            var ahead = new P3(0f, 0f, 1f);
            s.Wedge(0.30f, 0.36f, -0.80f, 0.80f, 0.55f, 0.50f, -0.95f, 0.98f, Paint.Gold);
            s.Wedge(0.55f, 0.50f, -0.95f, 0.98f, 0.80f, 0.46f, -0.88f, 0.86f, Paint.Gold);
            s.Wedge(0.80f, 0.46f, 0.12f, 0.86f, 0.94f, 0.32f, 0.20f, 0.62f, Paint.Gold);
            s.Wedge(0.80f, 0.46f, -0.88f, -0.45f, 0.98f, 0.30f, -0.76f, -0.50f, Paint.Gold);
            s.Box(-0.515f, 0.53f, -0.97f, 0.515f, 0.575f, 1.00f, Paint.Red);
            // The hole one sits in, with a ruff around it.
            s.Lathe(new P3(0f, 0.79f, -0.17f), new P3(0f, 1f, 0f), Paint.Black, 14, 0f, 0.30f, 0.025f, 0.30f, 0.025f, 0f);
            for (int i = 0; i < 16; i++)
            {
                double a = 2 * System.Math.PI * i / 16, b = 2 * System.Math.PI * (i + 1) / 16;
                s.Tube(new P3((float)System.Math.Sin(a) * 0.33f, 0.84f, -0.17f + (float)System.Math.Cos(a) * 0.33f), new P3((float)System.Math.Sin(b) * 0.33f, 0.84f, -0.17f + (float)System.Math.Cos(b) * 0.33f),
                    0.05f, 0.05f, i % 2 == 0 ? Paint.White : Paint.Pink, 7);
            }
            // The face: nose, eyes, a smile, rosy cheeks.
            s.Lathe(new P3(0f, 0.62f, 0.93f), ahead, Paint.Red, 14, 0f, 0.10f, 0.05f, 0.145f, 0.12f, 0.155f, 0.19f, 0.13f, 0.24f, 0.07f, 0.26f, 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                s.Lathe(new P3(side * 0.24f, 0.90f, 0.60f), ahead, Paint.White, 14, 0f, 0.10f, 0.05f, 0.14f, 0.14f, 0.14f, 0.18f, 0.10f, 0.19f, 0f);
                s.Lathe(new P3(side * 0.21f, 0.89f, 0.77f), ahead, Paint.Black, 10, 0f, 0.06f, 0.035f, 0.05f, 0.04f, 0f);
                s.Tube(new P3(side * 0.36f, 0.66f, 0.90f), new P3(side * 0.36f, 0.66f, 0.955f), 0.075f, 0.075f, Paint.Pink, 12);
                // Mudguards in other colours, and dots on the sides.
                foreach (float z in new[] { ClownAxle, -ClownAxle })
                    s.Wedge(0.61f, 0.10f, z - 0.32f, z + 0.32f, 0.68f, 0.08f, z - 0.20f, z + 0.20f, z * side > 0 ? Paint.Blue : Paint.Lime, side * 0.57f);
                s.Tube(new P3(side * 0.45f, 0.44f, 0f), new P3(side * 0.49f, 0.44f, 0f), 0.08f, 0.08f, Paint.Blue, 12);
                s.Tube(new P3(side * 0.45f, 0.69f, 0.14f), new P3(side * 0.498f, 0.69f, 0.14f), 0.075f, 0.075f, Paint.Red, 12);
                s.Tube(new P3(side * 0.45f, 0.70f, -0.16f), new P3(side * 0.498f, 0.70f, -0.16f), 0.065f, 0.065f, Paint.Lime, 12);
            }
            s.Bend(new[] { new P3(-0.33f, 0.52f, 0.985f), new P3(-0.20f, 0.42f, 0.95f), new P3(0f, 0.38f, 0.93f), new P3(0.20f, 0.42f, 0.95f), new P3(0.33f, 0.52f, 0.985f) }, 0.03f, 0.03f, Paint.Red, Paint.Red);
            // Steering wheel, the horn beside it, the key at the back.
            s.Tube(new P3(0f, 0.86f, 0.30f), new P3(0f, 1.02f, 0.20f), 0.02f, 0.02f, Paint.Steel, 6);
            s.Ring(new P3(0f, 1.03f, 0.19f), 0.12f, 0.018f, Paint.Blue, true, 1f, 12);
            s.Lathe(new P3(0.38f, 0.93f, 0.12f), ahead, Paint.Brass, 12, 0f, 0.025f, 0.16f, 0.03f, 0.28f, 0.09f, 0.28f, 0.075f, 0.16f, 0f);
            s.Lathe(new P3(0.38f, 0.93f, 0.13f), new P3(0f, 0f, -1f), Paint.Black, 10, 0f, 0.03f, 0.05f, 0.07f, 0.12f, 0.06f, 0.15f, 0f);
            s.Tube(new P3(0.38f, 0.78f, 0.18f), new P3(0.38f, 0.93f, 0.18f), 0.015f, 0.015f, Paint.Steel, 6);
            s.Tube(new P3(0f, 0.70f, -0.90f), new P3(0f, 0.70f, -1.18f), 0.03f, 0.03f, Paint.Steel, 8);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 10; i++)
                {
                    double a = 2 * System.Math.PI * i / 10, b = 2 * System.Math.PI * (i + 1) / 10;
                    s.Tube(new P3(side * 0.14f + (float)System.Math.Cos(a) * 0.12f, 0.70f + (float)System.Math.Sin(a) * 0.10f, -1.18f), new P3(side * 0.14f + (float)System.Math.Cos(b) * 0.12f, 0.70f + (float)System.Math.Sin(b) * 0.10f, -1.18f), 0.03f, 0.03f, Paint.Brass, 6);
                }
            return s;
        }

        /// <summary>Turns around the x axis; its outer side is on the right.</summary>
        public static Shape ClownWheelModel()
        {
            var s = new Shape();
            var axis = new P3(1f, 0f, 0f);
            s.Lathe(new P3(-0.08f, 0f, 0f), axis, Paint.Rubber, 18, 0f, 0f, 0f, 0.26f, 0.03f, ClownWheel, 0.13f, ClownWheel, 0.16f, 0.26f, 0.16f, 0.21f);
            s.Lathe(new P3(0.07f, 0f, 0f), axis, Paint.White, 18, 0f, 0.215f, 0.015f, 0.21f, 0.015f, 0f);
            for (int i = 0; i < 5; i++)
            {
                double a = 2 * System.Math.PI * i / 5;
                var at = new P3(0.08f, (float)System.Math.Cos(a) * 0.13f, (float)System.Math.Sin(a) * 0.13f);
                s.Tube(at, at + axis * 0.015f, 0.045f, 0.045f, i % 2 == 0 ? Paint.Red : Paint.Blue, 9);
            }
            s.Tube(new P3(0.08f, 0f, 0f), new P3(0.11f, 0f, 0f), 0.05f, 0.03f, Paint.Honey, 10);
            return s;
        }

        /// <summary>Stands on its fins; four hold on around it.</summary>
        public static Shape Rocket()
        {
            var s = new Shape();
            var up = new P3(0, 1, 0);
            s.Lathe(new P3(), up, Paint.White, 18, 0.75f, 0f, 0.75f, 0.42f, 1.5f, 0.52f, 3.6f, 0.52f, 4.25f, 0.44f);
            s.Lathe(new P3(), up, Paint.Red, 18, 4.25f, 0.44f, 4.8f, 0.31f, 5.25f, 0.15f, 5.45f, 0.04f, RocketTop, 0f);
            s.Lathe(new P3(), up, Paint.Red, 18, 3.35f, 0f, 3.35f, 0.54f, 3.62f, 0.535f, 3.62f, 0f);
            s.Lathe(new P3(), up, Paint.Red, 18, 0.95f, 0f, 0.95f, 0.46f, 1.15f, 0.485f, 1.15f, 0f);
            // The nozzle, open below.
            s.Lathe(new P3(0f, 0.80f, 0f), new P3(0, -1, 0), Paint.DarkIron, 16, 0f, 0.20f, 0.38f, 0.36f, 0.38f, 0.31f, 0.05f, 0.14f, 0.05f, 0f);
            // Two round windows.
            foreach (float side in new[] { -1f, 1f })
            {
                s.Tube(new P3(side * 0.42f, 3.0f, 0f), new P3(side * 0.55f, 3.0f, 0f), 0.20f, 0.20f, Paint.DarkIron, 14);
                s.Tube(new P3(side * 0.54f, 3.0f, 0f), new P3(side * 0.565f, 3.0f, 0f), 0.15f, 0.15f, Paint.Glass, 14);
            }
            // Four fins between the riders, with feet.
            for (int i = 0; i < 4; i++)
            {
                var fin = new Shape();
                fin.Plate(0f, 0.045f, 0.015f, Paint.Red, 0.40f, 1.75f, 1.02f, 0.85f, 1.08f, 0.04f, 0.92f, 0.04f, 0.80f, 0.55f, 0.36f, 0.80f);
                fin.Box(-0.11f, 0f, 0.88f, 0.11f, 0.06f, 1.12f, Paint.DarkIron);
                s.Take(fin, 45f + 90f * i);
            }
            // A step and a handle for each rider.
            for (int i = 0; i < 4; i++)
            {
                var hold = new Shape();
                hold.Box(-0.24f, 0.98f, 0.44f, 0.24f, 1.04f, 0.92f, Paint.Leather);
                hold.Tube(new P3(-0.20f, 0.96f, 0.86f), new P3(-0.12f, 0.80f, 0.42f), 0.025f, 0.025f, Paint.DarkIron, 6);
                hold.Tube(new P3(0.20f, 0.96f, 0.86f), new P3(0.12f, 0.80f, 0.42f), 0.025f, 0.025f, Paint.DarkIron, 6);
                hold.Bend(new[] { new P3(-0.22f, 2.05f, 0.46f), new P3(-0.22f, 2.05f, 0.62f), new P3(0.22f, 2.05f, 0.62f), new P3(0.22f, 2.05f, 0.46f) }, 0.022f, 0.022f, Paint.Black, Paint.Black);
                s.Take(hold, 90f * i);
            }
            return s;
        }

        /// <summary>Fire of one metre, from the origin along -y.</summary>
        public static Shape Fire()
        {
            var s = new Shape();
            var down = new P3(0, -1, 0);
            s.Lathe(new P3(), down, Paint.Honey, 10, 0f, 0.20f, 0.15f, 0.26f, 0.45f, 0.18f, 1f, 0f);
            s.Lathe(new P3(), down, Paint.Lamp, 8, -0.02f, 0f, 0f, 0.21f, 0.02f, 0.14f, 0.05f, 0f);
            for (int i = 0; i < 3; i++)
            {
                double a = 2 * System.Math.PI * i / 3;
                var aside = new P3((float)System.Math.Cos(a) * 0.12f, 0f, (float)System.Math.Sin(a) * 0.12f);
                s.Tube(aside, aside * 1.6f + new P3(0f, -0.72f, 0f), 0.13f, 0.01f, Paint.Orange, 7);
            }
            return s;
        }
    }
}
