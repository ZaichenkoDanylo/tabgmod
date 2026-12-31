using System;

namespace HungerGames.Weapons
{
    /// <summary>What each new weapon sounds like, made from tones and hiss. No recording is used.</summary>
    public static class Shots
    {
        public const int Rate = 44100;

        private sealed class Tape
        {
            private readonly float[] _sum;
            private uint _seed = 2463534242;

            internal Tape(float seconds) { _sum = new float[(int)(seconds * Rate)]; }

            private float Hiss()
            {
                _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
                return _seed / 2147483648f - 1f;
            }

            /// <summary>A tone that slides from one pitch to another and dies away; buzz goes from a pure tone (0) to a saw (1).</summary>
            internal Tape Tone(float at, float lasts, float from, float to, float loud, float fade, float buzz = 0f, float shake = 0f, float shakes = 0f, float rise = 0.002f)
            {
                double phase = 0;
                int first = (int)(at * Rate), n = Math.Min((int)(lasts * Rate), _sum.Length - first);
                for (int i = 0; i < n; i++)
                {
                    float s = (float)i / Rate, t = s / lasts;
                    double pitch = from * Math.Pow(to / from, t) * (1 + shake * Math.Sin(2 * Math.PI * shakes * s));
                    phase = (phase + pitch / Rate) % 1.0;
                    double wave = (1 - buzz) * Math.Sin(2 * Math.PI * phase) + buzz * (1 - 2 * phase);
                    _sum[first + i] += (float)(wave * loud * Edge(s, lasts, rise) * Math.Exp(-s / fade));
                }
                return this;
            }

            /// <summary>Hiss between two pitches, both of which slide.</summary>
            internal Tape Noise(float at, float lasts, float low0, float low1, float high0, float high1, float loud, float fade, float rise = 0.001f)
            {
                float a = 0, b = 0, c = 0, d = 0;
                int first = (int)(at * Rate), n = Math.Min((int)(lasts * Rate), _sum.Length - first);
                for (int i = 0; i < n; i++)
                {
                    float s = (float)i / Rate, t = s / lasts, x = Hiss();
                    float top = Step(high0 * (float)Math.Pow(high1 / high0, t)), bottom = Step(low0 * (float)Math.Pow(low1 / low0, t));
                    a += top * (x - a); b += top * (a - b);
                    c += bottom * (b - c); d += bottom * (b - c - d);
                    _sum[first + i] += (b - c - d) * loud * Edge(s, lasts, rise) * (float)Math.Exp(-s / fade);
                }
                return this;
            }

            /// <summary>Struck metal: tones that don't fit each other, the high ones shorter.</summary>
            internal Tape Ring(float at, float pitch, float loud, float fade)
            {
                float[] parts = { 1f, 2.32f, 3.86f, 5.51f };
                for (int k = 0; k < parts.Length; k++)
                    if (pitch * parts[k] < 16000f)
                        Tone(at, fade * 5f, pitch * parts[k], pitch * parts[k], loud / (k + 1), fade / (1 + k * 0.6f), rise: 0.0006f);
                return this;
            }

            private static float Step(float pitch) => 1f - (float)Math.Exp(-2 * Math.PI * pitch / Rate);
            private static float Edge(float s, float lasts, float rise) => Math.Min(1f, s / rise) * Math.Min(1f, Math.Max(0f, lasts - s) / 0.01f);

            internal short[] Done(float peak = 26000f)
            {
                float most = 1e-6f;
                foreach (float f in _sum)
                    most = Math.Max(most, Math.Abs(f));
                var wave = new short[_sum.Length];
                for (int i = 0; i < wave.Length; i++)
                    wave[i] = (short)(_sum[i] / most * peak);
                return wave;
            }
        }

        // ------------------------------------------------------------------ shots

        /// <summary>A swing and a chain running out.</summary>
        public static short[] Hook()
        {
            var t = new Tape(0.75f).Noise(0f, 0.28f, 400f, 900f, 1500f, 4000f, 1.2f, 0.12f, 0.03f);
            for (int i = 0; i < 11; i++)
                t.Ring(0.05f + i * 0.045f, 1750f + 310f * (i * 7 % 5), 0.34f - i * 0.02f, 0.022f);
            return t.Done();
        }

        /// <summary>A dry crack with a golden ring after it.</summary>
        public static short[] GoldenRifle() => new Tape(0.9f)
            .Noise(0f, 0.16f, 900f, 500f, 12000f, 2500f, 3f, 0.028f).Tone(0f, 0.12f, 420f, 130f, 0.8f, 0.035f)
            .Ring(0.012f, 1318f, 0.34f, 0.16f).Tone(0.012f, 0.8f, 1976f, 1976f, 0.16f, 0.2f).Done();

        /// <summary>An electric whip that falls from high to low.</summary>
        public static short[] Railgun() => new Tape(0.7f)
            .Tone(0f, 0.34f, 5200f, 170f, 0.9f, 0.13f, 0.8f, 0.05f, 95f).Tone(0f, 0.3f, 7300f, 260f, 0.4f, 0.09f, 0.5f)
            .Noise(0f, 0.06f, 2500f, 2500f, 14000f, 9000f, 1.2f, 0.015f).Tone(0.1f, 0.55f, 120f, 112f, 0.3f, 0.16f, 0.7f, 0.02f, 40f, 0.04f).Done();

        /// <summary>Two bubbles.</summary>
        public static short[] Blaster() => new Tape(0.3f)
            .Tone(0f, 0.13f, 260f, 1150f, 1f, 0.07f, 0.05f, rise: 0.006f).Tone(0.08f, 0.14f, 420f, 1700f, 0.6f, 0.06f, 0.05f, rise: 0.006f).Done();

        /// <summary>A hard kick and a spring.</summary>
        public static short[] Kickback() => new Tape(0.6f)
            .Noise(0f, 0.12f, 500f, 300f, 6000f, 1200f, 2f, 0.03f).Tone(0f, 0.14f, 330f, 110f, 1f, 0.05f)
            .Tone(0.05f, 0.5f, 240f, 190f, 0.55f, 0.15f, 0.25f, 0.16f, 21f, 0.01f).Done();

        /// <summary>A rush of air with an angry swarm in it.</summary>
        public static short[] HornetNest()
        {
            var t = new Tape(1.1f).Noise(0f, 0.7f, 350f, 700f, 1400f, 5200f, 1.5f, 0.3f, 0.05f);
            foreach (float pitch in new[] { 196f, 211f, 233f })
                t.Tone(0f, 1.05f, pitch, pitch * 1.35f, 0.32f, 0.45f, 0.9f, 0.035f, 9f + pitch * 0.02f, 0.03f);
            return t.Done();
        }

        /// <summary>A thin blade through the air.</summary>
        public static short[] FeatherKnives() => new Tape(0.3f)
            .Noise(0f, 0.17f, 1800f, 4200f, 5000f, 13000f, 1.6f, 0.08f, 0.025f).Ring(0.015f, 3650f, 0.12f, 0.05f).Done(21000f);

        /// <summary>The click of the ball, then the club's swish.</summary>
        public static short[] GolfClub() => new Tape(0.4f)
            .Tone(0f, 0.09f, 1850f, 1700f, 1f, 0.013f, rise: 0.0005f).Tone(0f, 0.07f, 3100f, 2950f, 0.6f, 0.008f, rise: 0.0005f)
            .Noise(0f, 0.012f, 1500f, 1500f, 12000f, 9000f, 0.8f, 0.004f).Noise(0.02f, 0.3f, 700f, 350f, 3500f, 1100f, 0.45f, 0.11f, 0.05f).Done();

        /// <summary>A hollow pipe spits something out.</summary>
        public static short[] StickyLauncher() => new Tape(0.35f)
            .Tone(0f, 0.22f, 390f, 145f, 1f, 0.06f, 0.08f, rise: 0.003f).Tone(0f, 0.16f, 800f, 330f, 0.35f, 0.035f)
            .Noise(0f, 0.08f, 500f, 500f, 3000f, 1500f, 0.7f, 0.02f).Done();

        /// <summary>A cork: the cat speaks for itself.</summary>
        public static short[] CatGun() => new Tape(0.16f)
            .Tone(0f, 0.09f, 480f, 1050f, 1f, 0.025f, rise: 0.0015f).Noise(0f, 0.03f, 900f, 900f, 7000f, 3000f, 0.6f, 0.008f).Done(17000f);

        /// <summary>One stroke of the bell.</summary>
        public static short[] ChoirBell() => new Tape(1.4f).Ring(0f, 784f, 0.7f, 0.26f).Tone(0f, 1.35f, 392f, 392f, 0.4f, 0.38f).Tone(0f, 1.2f, 940f, 940f, 0.3f, 0.25f).Done(21000f);

        /// <summary>A round pulse that opens up.</summary>
        public static short[] DoorGun() => new Tape(0.5f)
            .Tone(0f, 0.4f, 150f, 520f, 1f, 0.16f, 0.25f, 0.03f, 31f, 0.008f).Tone(0.02f, 0.3f, 610f, 1240f, 0.35f, 0.1f, rise: 0.01f)
            .Noise(0f, 0.2f, 400f, 1200f, 2000f, 6000f, 0.5f, 0.06f, 0.01f).Done(23000f);

        /// <summary>A thin glass dart.</summary>
        public static short[] NeedleGun() => new Tape(0.16f)
            .Tone(0f, 0.12f, 2900f, 1500f, 0.8f, 0.03f, 0.2f, rise: 0.001f).Tone(0f, 0.1f, 4350f, 3900f, 0.4f, 0.02f, rise: 0.001f)
            .Noise(0f, 0.03f, 2500f, 2500f, 13000f, 9000f, 0.6f, 0.007f).Done(18000f);

        /// <summary>A catapult: the latch, the sled, the stop.</summary>
        public static short[] NukeSlinger() => new Tape(0.9f)
            .Ring(0f, 540f, 0.5f, 0.03f).Noise(0.03f, 0.3f, 300f, 900f, 1500f, 4500f, 1.1f, 0.12f, 0.04f)
            .Tone(0.2f, 0.3f, 170f, 75f, 1f, 0.07f).Ring(0.2f, 330f, 0.7f, 0.07f).Tone(0.24f, 0.6f, 900f, 380f, 0.3f, 0.3f, 0.05f, 0.01f, 7f, 0.05f).Done();

        /// <summary>A small flame leaps.</summary>
        public static short[] FireFlower() => new Tape(0.3f)
            .Tone(0f, 0.1f, 380f, 900f, 0.9f, 0.05f, 0.3f, rise: 0.003f).Noise(0f, 0.28f, 300f, 200f, 2600f, 900f, 1.4f, 0.09f, 0.01f).Done(21000f);

        // ------------------------------------------------------------------ what happens where it lands

        /// <summary>The only sound that is an explosion.</summary>
        public static short[] Boom() => new Tape(1.5f)
            .Noise(0f, 1.4f, 30f, 25f, 5000f, 160f, 3f, 0.32f).Tone(0f, 0.7f, 105f, 34f, 1.1f, 0.22f).Noise(0f, 0.05f, 800f, 800f, 11000f, 6000f, 1f, 0.012f).Done(28000f);

        public static short[] Pop() => new Tape(0.12f)
            .Tone(0f, 0.08f, 700f, 1900f, 1f, 0.018f, rise: 0.001f).Noise(0f, 0.03f, 1200f, 1200f, 9000f, 5000f, 0.7f, 0.006f).Done(20000f);

        /// <summary>A hard ball on stone.</summary>
        public static short[] Bounce() => new Tape(0.1f)
            .Tone(0f, 0.08f, 1250f, 1080f, 1f, 0.012f, rise: 0.0005f).Noise(0f, 0.015f, 800f, 800f, 7000f, 4000f, 0.6f, 0.004f).Done(18000f);

        /// <summary>Thorns take hold.</summary>
        public static short[] Stick() => new Tape(0.16f)
            .Noise(0f, 0.1f, 250f, 200f, 2200f, 700f, 1.6f, 0.02f).Tone(0f, 0.1f, 260f, 150f, 0.8f, 0.025f).Done(18000f);

        /// <summary>Someone is suddenly there.</summary>
        public static short[] Arrive() => new Tape(0.6f)
            .Noise(0f, 0.3f, 2500f, 500f, 9000f, 1500f, 1f, 0.09f, 0.01f).Tone(0f, 0.5f, 1500f, 480f, 0.6f, 0.13f, 0f, 0.02f, 23f, 0.01f).Done(20000f);

        /// <summary>The hook has someone.</summary>
        public static short[] Clank() => new Tape(0.5f).Ring(0f, 620f, 1f, 0.07f).Noise(0f, 0.05f, 700f, 700f, 6000f, 3000f, 1f, 0.012f).Done(23000f);

        /// <summary>A door springs open and hums.</summary>
        public static short[] DoorOpens() => new Tape(0.8f)
            .Tone(0f, 0.7f, 240f, 480f, 0.8f, 0.25f, 0.2f, 0.04f, 13f, 0.01f).Tone(0.05f, 0.7f, 360f, 720f, 0.5f, 0.25f, 0.1f, 0.03f, 17f, 0.02f)
            .Noise(0f, 0.25f, 700f, 2500f, 3000f, 9000f, 0.5f, 0.08f, 0.01f).Done(20000f);

        /// <summary>A crystal breaks.</summary>
        public static short[] Crystal() => new Tape(0.25f).Ring(0f, 2650f, 0.7f, 0.025f).Ring(0.018f, 3700f, 0.5f, 0.03f).Noise(0f, 0.04f, 3000f, 3000f, 14000f, 10000f, 0.7f, 0.008f).Done(18000f);

        /// <summary>One turn of a boomerang.</summary>
        public static short[] Whirr() => new Tape(0.24f)
            .Noise(0f, 0.11f, 500f, 1100f, 1800f, 3600f, 1.2f, 0.08f, 0.04f).Noise(0.11f, 0.11f, 500f, 900f, 1500f, 3000f, 1f, 0.08f, 0.04f).Done(16000f);

        /// <summary>The end of the world, a small one.</summary>
        public static short[] Doom() => new Tape(4f)
            .Noise(0f, 0.08f, 600f, 600f, 12000f, 5000f, 1.5f, 0.02f).Noise(0f, 3.9f, 22f, 20f, 3000f, 70f, 4f, 1f, 0.01f)
            .Tone(0f, 2.5f, 70f, 24f, 1.3f, 0.8f).Noise(0.5f, 3.4f, 60f, 40f, 500f, 120f, 2f, 1.1f, 0.4f).Done(29000f);

        // ------------------------------------------------------------------ Standard+

        /// <summary>A duel begins.</summary>
        public static short[] Gong() => new Tape(2f).Ring(0f, 196f, 1f, 0.42f).Tone(0f, 1.9f, 98f, 97f, 0.7f, 0.6f).Tone(0f, 1.7f, 204f, 204f, 0.4f, 0.5f).Done(24000f);

        /// <summary>Four rising notes for the winner.</summary>
        public static short[] Fanfare()
        {
            var t = new Tape(1.3f);
            float[] notes = { 392f, 523.25f, 659.25f, 784f };
            for (int i = 0; i < notes.Length; i++)
            {
                float lasts = i == 3 ? 0.8f : 0.16f;
                t.Tone(i * 0.14f, lasts, notes[i], notes[i], 0.5f, lasts, 0.45f, 0.006f, 6f, 0.012f).Tone(i * 0.14f, lasts, notes[i] * 1.5f, notes[i] * 1.5f, 0.2f, lasts, 0.3f, rise: 0.012f);
            }
            return t.Done(20000f);
        }

        /// <summary>Drum and bass, low.</summary>
        public static short[] BeatOne() => Beat(110f);
        /// <summary>The same, higher, with a clap.</summary>
        public static short[] BeatTwo() => Beat(146.8f, true);

        private static short[] Beat(float bass, bool clap = false)
        {
            var t = new Tape(0.5f).Tone(0f, 0.2f, 170f, 45f, 1.2f, 0.07f).Noise(0.25f, 0.06f, 6000f, 6000f, 15000f, 12000f, 0.7f, 0.015f);
            foreach (float at in new[] { 0f, 0.25f })
                t.Tone(at, 0.18f, bass * (at > 0f ? 2f : 1f), bass * (at > 0f ? 2f : 1f), 0.5f, 0.09f, 0.7f, rise: 0.004f);
            foreach (float up in new[] { 4f, 4.76f, 6f })
                t.Tone(0.125f, 0.16f, bass * up, bass * up, 0.16f, 0.06f, 0.5f, rise: 0.004f);
            if (clap)
                t.Noise(0f, 0.12f, 1200f, 1200f, 7000f, 4000f, 1.2f, 0.03f);
            return t.Done(23000f);
        }

        /// <summary>A slide whistle, and down.</summary>
        public static short[] Slip() => new Tape(0.75f)
            .Tone(0f, 0.16f, 700f, 1900f, 0.8f, 1f, 0.05f, rise: 0.01f).Tone(0.16f, 0.4f, 1900f, 260f, 0.8f, 1f, 0.05f, 0.01f, 12f, 0.004f)
            .Noise(0.56f, 0.12f, 200f, 150f, 1500f, 500f, 2.5f, 0.03f).Tone(0.56f, 0.14f, 140f, 70f, 1f, 0.04f).Done(21000f);

        /// <summary>A buzzing reed through a narrow throat.</summary>
        public static short[] Quack()
        {
            var t = new Tape(0.24f);
            // Only the parts of the tone that the throat lets through.
            for (int k = 1; k <= 14; k++)
            {
                float throat = (float)(Math.Exp(-Math.Pow((k * 290f - 1250f) / 420f, 2)) + 0.7 * Math.Exp(-Math.Pow((k * 290f - 2600f) / 500f, 2)) + 0.06);
                t.Tone(0f, 0.2f, 310f * k, 235f * k, throat, 0.14f, 0f, 0.02f, 38f, 0.012f);
            }
            return t.Done(20000f);
        }

        /// <summary>A breath of the jetpack.</summary>
        public static short[] Hiss() => new Tape(0.22f).Noise(0f, 0.21f, 250f, 200f, 4500f, 2500f, 1.6f, 0.2f, 0.02f).Tone(0f, 0.2f, 95f, 88f, 0.4f, 0.2f, 0.8f, rise: 0.02f).Done(17000f);

        public static short[] Tick() => new Tape(0.12f).Tone(0f, 0.05f, 2300f, 2100f, 1f, 0.008f, rise: 0.0005f).Ring(0f, 1450f, 0.5f, 0.012f).Done(19000f);

        /// <summary>Three swallows, each a little higher.</summary>
        public static short[] Gulp() => new Tape(0.62f).Tone(0f, 0.12f, 170f, 420f, 1f, 0.07f, rise: 0.012f).Tone(0.19f, 0.12f, 190f, 470f, 0.95f, 0.07f, rise: 0.012f).Tone(0.38f, 0.14f, 210f, 560f, 0.9f, 0.08f, rise: 0.012f).Done(19000f);

        /// <summary>Stiff paper that is folded.</summary>
        public static short[] Paper() => new Tape(0.42f).Noise(0f, 0.10f, 300f, 200f, 5200f, 2400f, 1.4f, 0.03f, 0.002f).Noise(0.09f, 0.14f, 500f, 260f, 4200f, 1800f, 1.1f, 0.05f, 0.004f).Noise(0.22f, 0.18f, 160f, 110f, 1700f, 700f, 1.7f, 0.06f, 0.002f).Tone(0.22f, 0.14f, 130f, 85f, 0.8f, 0.05f).Done(19000f);

        /// <summary>A glass bell, struck hard.</summary>
        public static short[] PrismRifle() => new Tape(0.26f).Tone(0f, 0.16f, 1900f, 620f, 1f, 0.045f, 0.35f, rise: 0.001f).Tone(0f, 0.2f, 3800f, 3300f, 0.3f, 0.04f, rise: 0.001f)
            .Noise(0f, 0.04f, 1500f, 1200f, 11000f, 5000f, 1f, 0.01f).Tone(0f, 0.09f, 190f, 90f, 0.7f, 0.03f).Done(21000f);

        /// <summary>A short, angry crackle.</summary>
        public static short[] ArcWeaver() => new Tape(0.17f).Tone(0f, 0.12f, 760f, 180f, 1f, 0.035f, 1f, 0.12f, 130f, 0.001f).Noise(0f, 0.09f, 1800f, 900f, 12000f, 5000f, 1.2f, 0.022f).Tone(0f, 0.07f, 150f, 80f, 0.6f, 0.03f).Done(20000f);

        /// <summary>Something thick leaves a wide pipe.</summary>
        public static short[] BlightLauncher() => new Tape(0.55f).Tone(0f, 0.3f, 260f, 62f, 1f, 0.09f, 0.15f, rise: 0.004f).Noise(0f, 0.25f, 120f, 90f, 1500f, 400f, 1.4f, 0.08f, 0.004f)
            .Tone(0.12f, 0.35f, 90f, 210f, 0.45f, 0.12f, 0.1f, 0.25f, 17f, 0.03f).Done(22000f);

        /// <summary>Lightning jumps over.</summary>
        public static short[] Zap()
        {
            var t = new Tape(0.36f).Noise(0f, 0.05f, 2000f, 1500f, 14000f, 8000f, 1.5f, 0.015f);
            for (int i = 0; i < 6; i++)
                t.Tone(0.015f + i * 0.045f + (i % 2) * 0.012f, 0.05f, 2600f - i * 260f, 300f, 0.9f - i * 0.12f, 0.016f, 1f, 0.2f, 170f, 0.001f);
            return t.Done(21000f);
        }

        /// <summary>A bog that boils.</summary>
        public static short[] Bubbles()
        {
            var t = new Tape(0.95f);
            float[] at = { 0f, 0.13f, 0.21f, 0.38f, 0.47f, 0.62f, 0.76f }, pitch = { 150f, 230f, 180f, 280f, 140f, 210f, 170f };
            for (int i = 0; i < at.Length; i++)
                t.Tone(at[i], 0.12f, pitch[i], pitch[i] * 2.4f, 0.8f, 0.045f, 0.05f, rise: 0.012f);
            return t.Noise(0f, 0.9f, 2500f, 2500f, 7000f, 6000f, 0.18f, 0.8f, 0.1f).Done(17000f);
        }

        /// <summary>Two reeds that don't agree: a goose that wants something.</summary>
        public static short[] Honk()
        {
            var t = new Tape(0.62f);
            for (int n = 0; n < 2; n++)
                for (int k = 1; k <= 12; k++)
                {
                    float pitch = n == 0 ? 330f : 420f;
                    float throat = (float)(Math.Exp(-Math.Pow((k * pitch - 1050f) / 380f, 2)) + 0.6 * Math.Exp(-Math.Pow((k * pitch - 2400f) / 520f, 2)) + 0.08);
                    t.Tone(n * 0.24f, n == 0 ? 0.2f : 0.34f, pitch * 1.12f * k, pitch * 0.86f * k, throat, 0.25f, 0f, 0.025f, 31f, 0.015f);
                }
            return t.Done(22000f);
        }

        /// <summary>The nose of a clown.</summary>
        public static short[] Squeak() => new Tape(0.2f).Tone(0f, 0.08f, 780f, 1500f, 1f, 0.2f, 0.25f, 0.03f, 60f, 0.006f).Tone(0.085f, 0.1f, 1350f, 700f, 0.7f, 0.06f, 0.25f, 0.03f, 60f, 0.006f).Done(17000f);

        /// <summary>"Croo-croo", with a rolling throat.</summary>
        public static short[] Coo() => new Tape(0.95f).Tone(0f, 0.34f, 390f, 470f, 1f, 0.3f, 0.06f, 0.06f, 24f, 0.05f).Tone(0.42f, 0.5f, 480f, 360f, 1f, 0.35f, 0.06f, 0.06f, 24f, 0.05f).Done(18000f);

        /// <summary>Four little bells upwards.</summary>
        public static short[] Chime()
        {
            var t = new Tape(1.3f);
            float[] notes = { 784f, 988f, 1175f, 1568f };
            for (int i = 0; i < notes.Length; i++)
                t.Tone(i * 0.11f, 0.8f, notes[i], notes[i], 0.8f, 0.22f).Tone(i * 0.11f, 0.4f, notes[i] * 2.76f, notes[i] * 2.76f, 0.25f, 0.07f);
            return t.Done(19000f);
        }
    }
}
