using System;

namespace HungerGames.Weapons
{
    /// <summary>Sung by a buzz and three resonances, like a simple speaking machine.</summary>
    public static class Voices
    {
        public const int Rate = 22050;

        public static short[] Meow()
        {
            // "mi-a-u": the mouth opens and closes while the pitch rises and falls.
            return Sing(0.62f, new[] { 1f }, t => 520f + 260f * (float)Math.Sin(Math.PI * Math.Min(1f, t * 1.5f)) - 170f * t,
                t => t < 0.35f ? Mix(330f, 950f, t / 0.35f) : Mix(950f, 420f, (t - 0.35f) / 0.65f),
                t => t < 0.35f ? Mix(2500f, 1700f, t / 0.35f) : Mix(1700f, 900f, (t - 0.35f) / 0.65f),
                t => Math.Min(1f, t * 9f) * Math.Min(1f, (1f - t) * 3.5f));
        }

        public static short[] Baa()
        {
            // "Be-e-e": an open mouth and a voice that trembles.
            return Sing(0.75f, new[] { 1f }, t => 330f - 60f * t + 22f * (float)Math.Sin(2 * Math.PI * 7f * t), t => t < 0.12f ? Mix(300f, 680f, t / 0.12f) : 680f, t => 1750f,
                t => Math.Min(1f, t * 12f) * Math.Min(1f, (1f - t) * 4f) * (0.62f + 0.38f * (float)Math.Sin(2 * Math.PI * 7f * t)));
        }

        public static short[] Hallelujah()
        {
            // "Ha-le-lu-jah": a major chord, the last note long.
            var starts = new[] { 0f, 0.30f, 0.45f, 0.60f, 1.01f };
            var notes = new[] { 1f, 1f, 1.125f, 1.333f };
            var first = new[] { 850f, 480f, 330f, 850f };
            var second = new[] { 1250f, 1900f, 850f, 1250f };
            Func<float, int> which = t => t < starts[1] ? 0 : t < starts[2] ? 1 : t < starts[3] ? 2 : 3;
            return Sing(1.6f, new[] { 1f, 1.25f, 1.5f, 2f }, t => 262f * notes[which(t)], t => first[which(t)], t => second[which(t)],
                t => { int n = which(t); float into = t - starts[n], left = starts[n + 1] - t; return Math.Min(1f, into * 40f) * Math.Min(1f, Math.Max(0f, left) * (n == 3 ? 5f : 30f)); });
        }

        /// <summary>"A-a-a", a held breath, and "choo".</summary>
        public static short[] Achoo()
        {
            short[] wave = Sing(0.95f, new[] { 1f }, t => t < 0.5f ? 210f + 190f * t : 420f - 330f * (t - 0.5f), t => t < 0.5f ? 780f : Mix(520f, 330f, (t - 0.5f) * 2f), t => t < 0.5f ? 1250f : Mix(1500f, 800f, (t - 0.5f) * 2f),
                t => t < 0.42f ? 0.5f * Math.Min(1f, t * 8f) * Math.Min(1f, (0.42f - t) * 14f) : t < 0.54f ? 0f : Math.Min(1f, (t - 0.54f) * 30f) * Math.Min(1f, (1f - t) * 3f));
            // The "ch" is only air.
            uint seed = 88172645;
            float low = 0f;
            for (int i = (int)(wave.Length * 0.49f); i < wave.Length * 0.72f; i++)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                float air = seed / 2147483648f - 1f, t = ((float)i / wave.Length - 0.49f) / 0.23f;
                low += 0.35f * (air - low);
                wave[i] = (short)Math.Max(-30000f, Math.Min(30000f, wave[i] + (air - low) * 17000f * Math.Min(1f, t * 12f) * (1f - t)));
            }
            return wave;
        }

        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        private static short[] Sing(float seconds, float[] chord, Func<float, float> pitch, Func<float, float> open, Func<float, float> front, Func<float, float> loud)
        {
            int n = (int)(seconds * Rate);
            var sum = new float[n];
            float most = 1e-6f;
            foreach (float part in chord)
            {
                double phase = 0;
                var a = new Resonance(); var b = new Resonance(); var c = new Resonance();
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    float f = pitch(t) * part * (1f + 0.008f * (float)Math.Sin(2 * Math.PI * 5.5 * i / Rate));
                    phase = (phase + f / Rate) % 1.0;
                    float buzz = (float)(1.0 - 2.0 * phase);
                    sum[i] += (a.Next(buzz, open(t), 90f) + 0.6f * b.Next(buzz, front(t), 120f) + 0.25f * c.Next(buzz, 3000f, 200f)) * loud(t);
                    most = Math.Max(most, Math.Abs(sum[i]));
                }
            }
            var wave = new short[n];
            for (int i = 0; i < n; i++)
                wave[i] = (short)(sum[i] / most * 26000f);
            return wave;
        }

        private sealed class Resonance
        {
            private float _y1, _y2;

            internal float Next(float x, float frequency, float width)
            {
                float r = (float)Math.Exp(-Math.PI * width / Rate);
                float y = (1f - r) * x + 2f * r * (float)Math.Cos(2 * Math.PI * frequency / Rate) * _y1 - r * r * _y2;
                _y2 = _y1;
                _y1 = y;
                return y;
            }
        }
    }
}
