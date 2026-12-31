using System;

namespace HungerGames.Race
{
    /// <summary>The race's sounds, made from numbers: 16 bit, one channel.</summary>
    public static class Noises
    {
        public const int Rate = 22050;

        private static short[] Make(float seconds, Func<float, double> wave)
        {
            var data = new short[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate, end = Math.Min(1f, (seconds - t) / 0.02f), begin = Math.Min(1f, t / 0.004f);
                data[i] = (short)(Math.Max(-1.0, Math.Min(1.0, wave(t) * end * begin)) * 30000);
            }
            return data;
        }

        private static double Sine(double cycles) => Math.Sin(cycles * 2 * Math.PI);
        private static double Buzz(double cycles) => Sine(cycles) * 0.6 + Sine(cycles * 2) * 0.25 + Sine(cycles * 3) * 0.15;

        public static short[] Beep() => Make(0.22f, t => Buzz(440 * t) * 0.6 * Math.Exp(-6 * t));
        public static short[] Go() => Make(0.7f, t => Buzz(880 * t) * 0.6 * Math.Exp(-3.5 * t));
        public static short[] Pick() => Make(0.4f, t => Buzz((t < 0.08f ? 660 : t < 0.16f ? 880 : 1320) * t) * 0.45 * Math.Exp(-5 * t));

        public static short[] Boost()
        {
            var random = new Random(3);
            double soft = 0;
            return Make(0.9f, t =>
            {
                soft += (random.NextDouble() * 2 - 1 - soft) * (0.08 + 0.4 * Math.Exp(-4 * t));
                return (soft * 0.9 + Sine(90 * t + 130 * t * t) * 0.35) * Math.Exp(-2.6 * t);
            });
        }

        public static short[] Launch()
        {
            var random = new Random(5);
            double soft = 0;
            return Make(0.6f, t =>
            {
                soft += (random.NextDouble() * 2 - 1 - soft) * 0.3;
                return (soft * 0.7 + Sine(520 * t - 300 * t * t) * 0.35) * Math.Exp(-5 * t);
            });
        }

        public static short[] Hit()
        {
            var random = new Random(9);
            double soft = 0;
            return Make(0.8f, t =>
            {
                soft += (random.NextDouble() * 2 - 1 - soft) * (0.05 + 0.5 * Math.Exp(-9 * t));
                return (soft * 1.3 + Sine(70 * t - 25 * t * t) * 0.6) * Math.Exp(-5 * t);
            });
        }

        public static short[] Shield() => Make(0.6f, t => (Sine(523 * t) + Sine(784 * t) + Sine(1047 * t)) * 0.25 * Math.Exp(-4 * t));
        public static short[] Bad() => Make(0.6f, t => Buzz((330 - 160 * t) * t) * 0.5 * Math.Exp(-3 * t));
    }
}
