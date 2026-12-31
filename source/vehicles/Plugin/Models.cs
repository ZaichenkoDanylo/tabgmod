namespace HungerGames.Vehicles
{
    /// <summary>Metres, y up, the front is +z, the ground under a standing vehicle is y = 0. Our own designs, no real vehicle's.</summary>
    public static class Models
    {
        public static readonly float[] AxleZ = { 2.08f, 0.76f, -0.62f, -1.94f };
        public const float WheelX = 1.16f, WheelRadius = 0.53f;
        /// <summary>Where the big rotor turns.</summary>
        public static readonly P3 Mast = new P3(0f, 2.62f, 0f), TailHub = new P3(0.24f, 2.12f, -5.15f);
        public const float RotorRadius = 4.4f;

        /// <summary>The armoured carrier without its wheels.</summary>
        public static Shape Btr()
        {
            var s = new Shape();
            // The hull: a keel, sloping sides and a long sloping front.
            s.Wedge(0.62f, 0.72f, -2.75f, 2.35f, 1.22f, 1.28f, -2.95f, 2.98f, Paint.ArmyDark);
            s.Wedge(1.22f, 1.28f, -2.95f, 2.98f, 1.95f, 0.98f, -2.72f, 1.45f, Paint.Army);
            // Mudguards over the wheels.
            foreach (float side in new[] { -1f, 1f })
            {
                s.Wedge(1.16f, 0.20f, -2.85f, 2.75f, 1.26f, 0.18f, -2.80f, 2.60f, Paint.ArmyPale, side * 1.24f);
                // Side door with its frame and handle, between the second and the third axle.
                s.Wedge(1.30f, 0.05f, -0.42f, 0.42f, 1.86f, 0.05f, -0.42f, 0.42f, Paint.ArmyPale, side * 1.17f);
                s.Box(side > 0 ? 1.20f : -1.26f, 1.54f, 0.18f, side > 0 ? 1.26f : -1.20f, 1.60f, 0.34f, Paint.Black);
                // Firing ports with bolts.
                foreach (float z in new[] { -2.1f, -1.35f, 0.95f })
                    s.Tube(new P3(side * 1.08f, 1.58f, z), new P3(side * 1.21f, 1.55f, z), 0.10f, 0.10f, Paint.Black, 8);
                // Lamps behind a guard, exhaust, a shovel's handle.
                s.Tube(new P3(side * 0.86f, 1.34f, 2.62f), new P3(side * 0.86f, 1.34f, 2.92f), 0.13f, 0.15f, Paint.ArmyDark, 10);
                s.Tube(new P3(side * 0.86f, 1.34f, 2.90f), new P3(side * 0.86f, 1.34f, 2.95f), 0.11f, 0.11f, Paint.Lamp, 10);
                s.Tube(new P3(side * 1.05f, 1.72f, -2.75f), new P3(side * 1.05f, 1.72f, -1.85f), 0.09f, 0.09f, Paint.DarkIron, 8);
                s.Box(side * 0.62f - 0.07f, 1.05f, -3.02f, side * 0.62f + 0.07f, 1.15f, -2.90f, Paint.Red);
                // Tow hooks.
                s.Ring(new P3(side * 0.55f, 0.98f, 2.86f), 0.09f, 0.025f, Paint.DarkIron);
            }
            // Driver's windows on the slope, under raised shutters.
            foreach (float x in new[] { -0.48f, 0.48f })
            {
                s.Wedge(1.62f, 0.30f, 1.90f, 2.22f, 1.86f, 0.28f, 1.52f, 1.84f, Paint.ArmyPale, x);
                s.Wedge(1.66f, 0.22f, 1.95f, 2.25f, 1.82f, 0.21f, 1.68f, 1.95f, Paint.Glass, x);
            }
            // A folded wave board.
            s.Wedge(1.24f, 0.74f, 2.72f, 2.98f, 1.40f, 0.72f, 2.44f, 2.70f, Paint.ArmyPale);
            // Roof: two hatches, a ring, the turret with its gun, boxes at the back, an aerial.
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                s.Lathe(new P3(x, 1.95f, -1.15f), new P3(0, 1, 0), Paint.ArmyDark, 12, 0f, 0.30f, 0.07f, 0.30f, 0.09f, 0.24f, 0.09f, 0f);
                s.Box(x - 0.10f, 2.03f, -1.18f, x + 0.10f, 2.08f, -1.12f, Paint.DarkIron);
            }
            s.Lathe(new P3(0f, 1.95f, 0.30f), new P3(0, 1, 0), Paint.ArmyPale, 14, 0f, 0.66f, 0.07f, 0.66f, 0.09f, 0.58f, 0.34f, 0.42f, 0.38f, 0.30f, 0.38f, 0f);
            s.Box(-0.13f, 2.05f, 0.70f, 0.13f, 2.27f, 1.00f, Paint.ArmyDark);
            s.Tube(new P3(0f, 2.16f, 0.95f), new P3(0f, 2.19f, 2.45f), 0.055f, 0.045f, Paint.DarkIron, 10);
            s.Tube(new P3(0f, 2.187f, 2.32f), new P3(0f, 2.193f, 2.58f), 0.075f, 0.075f, Paint.Black, 10);
            s.Tube(new P3(0.2f, 2.14f, 0.85f), new P3(0.2f, 2.15f, 1.45f), 0.03f, 0.03f, Paint.Black, 8);
            s.Box(-0.80f, 1.95f, -2.55f, -0.10f, 2.17f, -1.75f, Paint.Olive);
            s.Box(0.10f, 1.95f, -2.50f, 0.82f, 2.11f, -1.70f, Paint.Leather);
            s.Tube(new P3(-0.85f, 1.92f, -0.55f), new P3(-0.92f, 3.35f, -0.80f), 0.018f, 0.008f, Paint.Black, 6);
            // Back: ladder and a spare wheel.
            s.Lathe(new P3(0f, 1.42f, -2.86f), new P3(0, 0, -1), Paint.Rubber, 14, 0f, 0.36f, 0.14f, 0.36f, 0.18f, 0.28f, 0.10f, 0.18f);
            s.Lathe(new P3(0f, 1.42f, -2.92f), new P3(0, 0, -1), Paint.ArmyPale, 10, 0f, 0.18f, 0.06f, 0.16f, 0.06f, 0f);
            return s;
        }

        /// <summary>Turns around the x axis; its outer side is +x.</summary>
        public static Shape Wheel()
        {
            var s = new Shape();
            var axis = new P3(1, 0, 0);
            s.Lathe(new P3(-0.17f, 0f, 0f), axis, Paint.Rubber, 16, 0f, 0f, 0f, 0.40f, 0.04f, 0.50f, 0.30f, 0.50f, 0.34f, 0.40f, 0.34f, 0.27f, 0.26f, 0.25f);
            s.Lathe(new P3(0.07f, 0f, 0f), axis, Paint.ArmyPale, 12, 0f, 0.27f, 0.03f, 0.15f, 0.10f, 0.11f, 0.10f, 0f);
            // The tread, which shows that it turns.
            for (int i = 0; i < 12; i++)
            {
                double a = 2 * System.Math.PI * i / 12;
                float y = (float)System.Math.Cos(a), z = (float)System.Math.Sin(a);
                s.Tube(new P3(-0.14f, y * 0.495f, z * 0.495f), new P3(0.14f, y * 0.495f, z * 0.495f), 0.035f, 0.035f, Paint.Black, 5);
            }
            for (int i = 0; i < 6; i++)
            {
                double a = 2 * System.Math.PI * i / 6;
                float y = (float)System.Math.Cos(a) * 0.2f, z = (float)System.Math.Sin(a) * 0.2f;
                s.Tube(new P3(0.08f, y, z), new P3(0.12f, y, z), 0.025f, 0.025f, Paint.DarkIron, 6);
            }
            return s;
        }

        /// <summary>A small open helicopter: no glass in the doors, so that passengers can shoot out.</summary>
        public static Shape Helicopter()
        {
            var s = new Shape();
            const Paint Main = Paint.Navy, Line = Paint.Honey;
            // Skids.
            foreach (float side in new[] { -1f, 1f })
            {
                s.Bend(new[] { new P3(side * 0.95f, 0.05f, -1.35f), new P3(side * 0.95f, 0.05f, 1.45f), new P3(side * 0.95f, 0.12f, 1.75f), new P3(side * 0.95f, 0.30f, 1.95f) }, 0.055f, 0.045f, Paint.DarkIron, Paint.DarkIron);
                foreach (float z in new[] { -0.75f, 0.95f })
                    s.Tube(new P3(side * 0.95f, 0.05f, z), new P3(side * 0.55f, 0.55f, z), 0.04f, 0.05f, Paint.DarkIron, 8);
            }
            // The tub under the cabin and the nose.
            s.Wedge(0.46f, 0.55f, -1.10f, 1.30f, 0.72f, 0.88f, -1.30f, 1.90f, Main);
            s.Wedge(0.72f, 0.88f, -1.30f, 1.90f, 0.98f, 0.88f, -1.30f, 2.02f, Main);
            s.Wedge(0.98f, 0.88f, 1.45f, 2.02f, 1.28f, 0.80f, 1.45f, 1.88f, Main);
            s.Box(-0.89f, 0.84f, -1.31f, 0.89f, 0.91f, 1.93f, Line);
            s.Tube(new P3(0f, 0.72f, 1.80f), new P3(0f, 0.70f, 1.98f), 0.14f, 0.16f, Paint.DarkIron, 12);
            s.Tube(new P3(0f, 0.70f, 1.97f), new P3(0f, 0.70f, 2.01f), 0.13f, 0.13f, Paint.Lamp, 12);
            // Roof on posts.
            s.Wedge(2.02f, 0.86f, -1.35f, 1.10f, 2.20f, 0.66f, -1.30f, 0.80f, Main);
            foreach (float side in new[] { -1f, 1f })
            {
                s.Bend(new[] { new P3(side * 0.80f, 1.26f, 1.78f), new P3(side * 0.82f, 1.62f, 1.55f), new P3(side * 0.80f, 2.05f, 1.02f) }, 0.04f, 0.04f, Main, Main);
                s.Box(side * 0.84f - 0.045f, 0.96f, 0.14f, side * 0.84f + 0.045f, 2.04f, 0.26f, Main);
            }
            s.Tube(new P3(0f, 1.26f, 1.86f), new P3(0f, 2.08f, 1.02f), 0.03f, 0.03f, Main, 6);
            // Back wall, engine with intakes, mast.
            s.Wedge(0.98f, 0.88f, -1.45f, -1.18f, 2.04f, 0.84f, -1.55f, -1.22f, Main);
            s.Wedge(2.18f, 0.48f, -1.70f, 0.55f, 2.46f, 0.30f, -1.40f, 0.30f, Paint.Grey);
            foreach (float side in new[] { -1f, 1f })
            {
                s.Tube(new P3(side * 0.40f, 2.30f, 0.15f), new P3(side * 0.40f, 2.30f, 0.56f), 0.13f, 0.15f, Paint.DarkIron, 10);
                s.Tube(new P3(side * 0.30f, 2.32f, -1.45f), new P3(side * 0.42f, 2.38f, -1.95f), 0.10f, 0.12f, Paint.Black, 10);
            }
            s.Tube(new P3(0f, 2.40f, 0f), Mast, 0.09f, 0.07f, Paint.Steel, 10);
            // Tail.
            s.Tube(new P3(0f, 1.60f, -1.40f), new P3(0f, 1.78f, -5.05f), 0.42f, 0.13f, Main, 12);
            s.Tube(new P3(0f, 1.737f, -4.15f), new P3(0f, 1.752f, -4.45f), 0.215f, 0.195f, Line, 12);
            s.Plate(0f, 0.05f, 0.02f, Main, -4.75f, 1.75f, -5.20f, 2.62f, -5.55f, 2.62f, -5.25f, 1.72f, -5.45f, 1.25f, -5.25f, 1.25f, -4.95f, 1.65f);
            s.Box(-0.75f, 1.76f, -4.35f, 0.75f, 1.80f, -4.00f, Main);
            foreach (float side in new[] { -1f, 1f })
                s.Box(side * 0.75f - 0.025f, 1.62f, -4.42f, side * 0.75f + 0.025f, 2.00f, -3.98f, Line);
            s.Tube(new P3(0f, TailHub.Y, TailHub.Z), TailHub, 0.05f, 0.05f, Paint.Steel, 8);
            // Rocket pods on stub wings, a rail under the belly.
            foreach (float side in new[] { -1f, 1f })
            {
                s.Box(side * 1.05f - 0.25f, 0.76f, -0.12f, side * 1.05f + 0.25f, 0.81f, 0.32f, Main);
                s.Lathe(new P3(side * SmallModels.PodX, SmallModels.PodY, -0.42f), new P3(0f, 0f, 1f), Paint.Olive, 14, 0f, 0f, 0f, 0.13f, 0.08f, 0.185f, 1.02f, 0.185f, 1.02f, 0f);
                s.Tube(new P3(side * SmallModels.PodX, SmallModels.PodY, 0.50f), new P3(side * SmallModels.PodX, SmallModels.PodY, 0.56f), 0.19f, 0.19f, Line, 14);
                for (int i = 0; i < 4; i++)
                {
                    P3 tube = SmallModels.Tube(i * 2 + (side > 0f ? 1 : 0));
                    s.Tube(new P3(tube.X, tube.Y, 0.55f), new P3(tube.X, tube.Y, 0.607f), 0.07f, 0.07f, Paint.Black, 10);
                }
            }
            s.Box(-0.05f, 0.40f, -0.35f, 0.05f, 0.47f, 0.75f, Paint.DarkIron);
            // The board in front of the pilot, seats' backs.
            s.Box(-0.62f, 1.20f, 1.34f, 0.62f, 1.42f, 1.50f, Paint.Black);
            foreach (float x in new[] { -0.34f, -0.05f, 0.24f })
                s.Box(x, 1.26f, 1.325f, x + 0.12f, 1.38f, 1.345f, Paint.Cyan);
            return s;
        }

        /// <summary>Turns around the y axis.</summary>
        public static Shape Rotor()
        {
            var s = new Shape();
            s.Lathe(new P3(0f, -0.10f, 0f), new P3(0, 1, 0), Paint.Steel, 10, 0f, 0.17f, 0.12f, 0.20f, 0.20f, 0.10f, 0.20f, 0f);
            for (int i = 0; i < 2; i++)
            {
                bool along = i == 1;
                foreach (float side in new[] { -1f, 1f })
                {
                    float near = side * 0.15f, mid = side * (RotorRadius - 0.5f), far = side * RotorRadius;
                    if (along)
                    {
                        s.Box(-0.13f, 0f, System.Math.Min(near, mid), 0.13f, 0.035f, System.Math.Max(near, mid), Paint.Rubber);
                        s.Box(-0.13f, 0f, System.Math.Min(mid, far), 0.13f, 0.035f, System.Math.Max(mid, far), Paint.Honey);
                    }
                    else
                    {
                        s.Box(System.Math.Min(near, mid), 0f, -0.13f, System.Math.Max(near, mid), 0.035f, 0.13f, Paint.Rubber);
                        s.Box(System.Math.Min(mid, far), 0f, -0.13f, System.Math.Max(mid, far), 0.035f, 0.13f, Paint.Honey);
                    }
                }
            }
            return s;
        }

        /// <summary>Turns around the x axis.</summary>
        public static Shape TailRotor()
        {
            var s = new Shape();
            s.Tube(new P3(-0.03f, 0f, 0f), new P3(0.06f, 0f, 0f), 0.08f, 0.06f, Paint.Steel, 8);
            s.Box(0f, -0.72f, -0.06f, 0.025f, 0.72f, 0.06f, Paint.Rubber);
            s.Box(0f, -0.06f, -0.72f, 0.025f, 0.06f, 0.72f, Paint.Rubber);
            return s;
        }

        /// <summary>Three parachutes with their lines, which meet at the origin.</summary>
        public static Shape Parachutes()
        {
            var s = new Shape();
            for (int k = 0; k < 3; k++)
            {
                double turn = 2 * System.Math.PI * k / 3;
                P3 away = new P3((float)System.Math.Sin(turn), 0f, (float)System.Math.Cos(turn));
                P3 axis = (new P3(0, 1, 0) + away * 0.42f).Unit, rim = axis * 9f;
                Paint paint = k == 0 ? Paint.Orange : Paint.White;
                // Out over the top and back inside, so that it can be seen from below too.
                s.Lathe(rim, axis, paint, 14, 0f, 3.1f, 1.1f, 2.75f, 1.9f, 1.8f, 2.3f, 0.35f, 2.2f, 0.35f, 1.8f, 1.75f, 1.05f, 2.68f, 0f, 3.0f);
                P3 u = P3.Cross(axis, new P3(0.3f, 0.1f, 1f)).Unit, w = P3.Cross(axis, u);
                for (int i = 0; i < 7; i++)
                {
                    double a = 2 * System.Math.PI * i / 7;
                    s.Tube(new P3(), rim + u * (3.05f * (float)System.Math.Cos(a)) + w * (3.05f * (float)System.Math.Sin(a)), 0.02f, 0.02f, Paint.PaleWood, 4);
                }
            }
            return s;
        }

        /// <summary>One puff of smoke.</summary>
        public static Shape Puff(Paint paint = Paint.Red)
        {
            var s = new Shape();
            s.Lathe(new P3(0f, -1f, 0f), new P3(0, 1, 0), paint, 8, 0f, 0f, 0.3f, 0.71f, 1f, 1f, 1.7f, 0.71f, 2f, 0f);
            return s;
        }
    }
}
