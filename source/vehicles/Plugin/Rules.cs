using System;

namespace HungerGames.Vehicles
{
    /// <summary>Numbers and small sums that can be tried without the game.</summary>
    public static class Rules
    {
        // ------------------------------------------------------------------ the carrier

        public const float BtrSpeed = 16f, BtrBack = 6f, BtrWater = 6f, ClownSpeed = 18f;
        /// <summary>The middle of the car over the ground under its wheels.</summary>
        public const float BtrMiddle = 1.2f, HelicopterMiddle = 1.2f, BikeMiddle = 0.8f, ClownMiddle = 0.8f, RocketMiddle = 1.6f;
        /// <summary>How far a spring is pressed in when the carrier stands, and how high in the body the springs begin.</summary>
        public const float Sag = 0.25f, SpringTop = 1.3f;
        /// <summary>How deep it floats: water stands so high above the bottom of its wheels.</summary>
        public const float Draught = 0.75f;

        public static float Middle(What what) => what == What.Btr ? BtrMiddle : what == What.Helicopter ? HelicopterMiddle : what == What.Motorcycle ? BikeMiddle : what == What.Clown ? ClownMiddle : RocketMiddle;

        /// <summary>What all springs together do, as acceleration. All of them at rest hold the weight.</summary>
        public static float Spring(float pressed, float upSpeed, float gravity)
        {
            if (pressed <= 0f)
                return 0f;
            float stiff = gravity / Sag, damp = 1.2f * (float)Math.Sqrt(stiff);
            return Math.Max(0f, Math.Min(stiff * pressed - damp * upSpeed, gravity * 6f));
        }

        /// <summary>
        /// The speed along the road after one step. Rolling back must not end at exactly 0: any slope pulls it below 0 again
        /// before the next step, and it would never get going.
        /// </summary>
        public static float Drive(float speed, float gas, float top, float dt)
        {
            if (gas > 0f)
                return speed < 0f ? speed + 14f * dt : speed < top ? Math.Min(top, speed + 7f * (1.2f - 0.8f * speed / top) * dt) : Towards(speed, top, 6f * dt);
            if (gas < 0f)
                return speed > 0.4f ? Math.Max(0f, speed - 14f * dt) : speed > -BtrBack ? Math.Max(-BtrBack, speed - 5f * dt) : Towards(speed, -BtrBack, 6f * dt);
            return Towards(speed, 0f, 4f * dt);
        }

        // ------------------------------------------------------------------ the helicopter

        public const float FlySpeed = 26f, FlyBack = 10f, Climb = 7f, Glide = 7f, SpoolSeconds = 3f;

        /// <summary>How fast it should climb: softly down to the ground, and not above the ceiling.</summary>
        public static float Lift(float wish, float height, float ceiling)
        {
            float speed = wish * Climb;
            if (speed > 0f)
                speed *= Clamp((ceiling - height) / 10f, 0f, 1f);
            else if (height > ceiling + 2f)
                speed = Math.Min(speed, -2f);
            // 2 m/s at the ground, full speed from 12 m on.
            float most = Climb * Clamp(0.28f + height / 16f, 0f, 1f);
            return Math.Max(speed, -most);
        }

        /// <summary>Its rockets: the small ones fly straight on, the guided one goes where the pilot looks.</summary>
        public const float RocketSpeed = 75f, RocketSeconds = 4f, RocketRadius = 5f, MissileSpeed = 28f, MissileSeconds = 10f, MissileTurn = 110f, MissileRadius = 7f;
        /// <summary>How far from straight ahead it can fire, and how many times more vehicles feel than people.</summary>
        public const float AimDegrees = 50f, OnHulls = 3f;
        public const int MostRockets = 8, MostMissiles = 4;

        /// <summary>What a burst costs at this distance: all of it within 1.5 m, nothing from the edge on.</summary>
        public static float Burst(float most, float radius, float distance) => most * Clamp((radius - distance) / (radius - 1.5f), 0f, 1f);

        // ------------------------------------------------------------------ the motorcycle

        public const float BikeSpeed = 26f, BikeBack = 4f, BoostSpeed = 46f, BikeWater = 5f;
        /// <summary>How long the booster burns when full, and how long it fills up again.</summary>
        public const float BoostSeconds = 3.5f, BoostRefill = 9f;

        /// <summary>The booster's fuel after a step, 0 to 1.</summary>
        public static float Fuel(float fuel, bool burns, float dt) => Clamp(burns ? fuel - dt / BoostSeconds : fuel + dt / BoostRefill, 0f, 1f);

        public static float Ride(float speed, float gas, bool boost, bool swims, float dt)
        {
            if (boost)
                return speed < BoostSpeed ? Math.Min(BoostSpeed, speed + 24f * dt) : speed;
            float top = swims ? BikeWater : BikeSpeed;
            if (gas > 0f)
                // What the booster gave is lost slowly.
                return speed < 0f ? speed + 20f * dt : speed < top ? Math.Min(top, speed + 12f * (1.2f - speed / top) * dt + 0.5f * dt) : Towards(speed, top, (swims ? 25f : 5f) * dt);
            if (gas < 0f)
                return speed > 0.4f ? Math.Max(0f, speed - 18f * dt) : Towards(speed, -BikeBack, 6f * dt);
            return Towards(speed, 0f, (swims ? 10f : 4f) * dt);
        }

        /// <summary>How fast it turns: hardly when standing, best at town speed, less when very fast.</summary>
        public static float BikeTurn(float speed) => Clamp(speed / 6f, -1f, 1f) * 2.3f / (1f + Math.Abs(speed) / 40f);

        // ------------------------------------------------------------------ the rocket

        /// <summary>It counts down, burns straight up, flies on to the side, and comes down on a parachute.</summary>
        public const float CountSeconds = 3f, RiseSeconds = 5f, RocketUp = 32f, RocketAside = 38f, RocketGlide = 8f, FlyLeast = 5f, FlyMost = 11f;

        /// <summary>The speeds it aims at so many seconds after the start. False once the fire is out.</summary>
        public static bool Thrust(float time, float fly, out float up, out float aside)
        {
            up = time < RiseSeconds ? RocketUp : 3f;
            aside = RocketAside * Clamp((time - 1.2f) / 3f, 0f, 1f);
            if (time < RiseSeconds + fly)
                return true;
            up = -RocketGlide;
            aside = 0f;
            return false;
        }

        /// <summary>About how far it comes.</summary>
        public static float Range(float fly) => RocketAside * (RiseSeconds - 2.7f + fly + 1.6f);

        // ------------------------------------------------------------------ damage

        /// <summary>How much of a blow the hull feels. Explosions reach this plugin already made three times stronger by the game, as with all cars.</summary>
        public static float Share(What what, Message.Blow how)
        {
            if (how == Message.Blow.Crash)
                return 1f;
            if (what == What.Btr)
                return how == Message.Blow.Shot ? 0.3f : 1f;
            return how == Message.Blow.Shot ? 1f : 1.2f;
        }

        /// <summary>What a crash at this speed costs.</summary>
        public static float Crash(What what, float speed) => what == What.Btr ? Math.Max(0f, speed - 14f) * 12f : what == What.Helicopter ? Math.Max(0f, speed - 8f) * 30f
            : what == What.Motorcycle || what == What.Clown ? Math.Max(0f, speed - 18f) * 9f : Math.Max(0f, speed - 13f) * 20f;

        /// <summary>How much of a blow gets through to those inside.</summary>
        public static float Inside(What what) => what == What.Btr ? 0.12f : what == What.Helicopter ? 0.6f : 1f;

        /// <summary>What its end costs those inside and around.</summary>
        public static float Blast(What what, float distance) => distance >= 8f ? 0f : (what == What.Btr || what == What.Rocket ? 55f : what == What.Helicopter ? 45f : 30f) * Clamp((8f - distance) / 5f, 0f, 1f);

        // ------------------------------------------------------------------ when they come

        /// <summary>Carriers and helicopters take turns, a carrier first.</summary>
        public static What[] Order(int btrs, int helicopters)
        {
            var order = new What[btrs + helicopters];
            for (int i = 0; i < order.Length; i++)
            {
                bool btr = btrs > 0 && (helicopters == 0 || i % 2 == 0);
                order[i] = btr ? What.Btr : What.Helicopter;
                if (btr) btrs--; else helicopters--;
            }
            return order;
        }

        public static float Clamp(float f, float low, float high) => f < low ? low : f > high ? high : f;
        public static float Towards(float from, float to, float most) => Math.Abs(to - from) <= most ? to : from + Math.Sign(to - from) * most;
    }
}
