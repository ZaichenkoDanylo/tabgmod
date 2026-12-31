using System;
using System.Collections.Generic;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace HungerGames.Vehicles
{
    /// <summary>Made from numbers.</summary>
    public static class Waves
    {
        public const int Rate = 22050;

        /// <summary>Half a second of rotor that can be repeated without a seam: six beats and a turbine.</summary>
        public static short[] Rotor()
        {
            const float Long = 0.5f;
            int count = (int)(Long * Rate);
            var random = new System.Random(3);
            var noise = new double[count];
            for (int i = 0; i < count; i++)
                noise[i] = random.NextDouble() * 2 - 1;
            var wave = new double[count];
            double low = 0;
            // Twice around, so that the filter's end fits its beginning.
            for (int i = 0; i < count * 2; i++)
            {
                low += (noise[i % count] - low) * 0.10;
                double t = (double)(i % count) / Rate, beat = t * 12 % 1;
                double push = Math.Exp(-beat * 5) * Math.Min(1, beat * 30);
                wave[i % count] = push * (low * 2.4 + 0.8 * Math.Sin(2 * Math.PI * 60 * t)) + 0.05 * Math.Sin(2 * Math.PI * 1240 * t) + 0.12 * low;
            }
            return Fit(wave, false);
        }

        /// <summary>A second of rocket fire that can be repeated.</summary>
        public static short[] Fire()
        {
            var random = new System.Random(7);
            var noise = new double[Rate];
            for (int i = 0; i < noise.Length; i++)
                noise[i] = random.NextDouble() * 2 - 1;
            var wave = new double[Rate];
            double low = 0, lower = 0;
            for (int i = 0; i < Rate * 2; i++)
            {
                double n = noise[i % Rate];
                low += (n - low) * 0.22;
                lower += (n - lower) * 0.03;
                double t = (double)(i % Rate) / Rate;
                wave[i % Rate] = (low + lower * 3) * (1 + 0.25 * Math.Sin(2 * Math.PI * 17 * t));
            }
            return Fit(wave, false);
        }

        public static short[] Beep()
        {
            var wave = new double[(int)(0.18f * Rate)];
            for (int i = 0; i < wave.Length; i++)
                wave[i] = Math.Sin(2 * Math.PI * 880 * i / Rate) * Math.Min(1, i / 100.0);
            return Fit(wave, true);
        }

        public static short[] Boom()
        {
            var random = new System.Random(5);
            var wave = new double[(int)(1.6f * Rate)];
            double low = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                double t = (double)i / Rate;
                low += (random.NextDouble() * 2 - 1 - low) * 0.10;
                wave[i] = (low * 2.4 + 0.7 * Math.Sin(2 * Math.PI * (60 - 18 * t) * t)) * Math.Exp(-t * 3);
            }
            return Fit(wave, true);
        }

        /// <summary>A small rocket leaves its tube.</summary>
        public static short[] Whoosh()
        {
            var random = new System.Random(11);
            var wave = new double[(int)(0.8f * Rate)];
            double low = 0, lower = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                double t = (double)i / Rate;
                // Bright at first, duller as it flies away.
                low += (random.NextDouble() * 2 - 1 - low) * (0.10 + 0.45 * Math.Exp(-t * 5));
                lower += (low - lower) * 0.05;
                wave[i] = (low - lower) * Math.Min(1, t * 60) * Math.Exp(-t * 4.5);
            }
            return Fit(wave, true);
        }

        /// <summary>A rubber bulb horn: a high quack and a lower one.</summary>
        public static short[] Honk()
        {
            var wave = new double[(int)(0.5f * Rate)];
            double phase = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                double t = (double)i / Rate, since = t < 0.2 ? t : t - 0.22, lasts = t < 0.2 ? 0.17 : 0.25;
                if (since < 0 || since > lasts)
                    continue;
                phase += (t < 0.2 ? 410 : 290) * (1 - 0.12 * since / lasts) / Rate;
                double loud = Math.Min(1, since * 90) * Math.Min(1, (lasts - since) * 40), sum = 0;
                // The bell of the horn makes the middle overtones loudest.
                for (int n = 1; n <= 12; n++)
                    sum += Math.Sin(2 * Math.PI * phase * n) / (1 + Math.Abs(n - 3.5) * 0.7);
                wave[i] = loud * sum;
            }
            return Fit(wave, true);
        }

        /// <summary>A shot rings on armour.</summary>
        public static short[] Clang()
        {
            var wave = new double[(int)(0.25f * Rate)];
            for (int i = 0; i < wave.Length; i++)
            {
                double t = (double)i / Rate;
                wave[i] = Math.Exp(-t * 22) * (Math.Sin(2 * Math.PI * 830 * t) + 0.6 * Math.Sin(2 * Math.PI * 1370 * t) + 0.4 * Math.Sin(2 * Math.PI * 2210 * t));
            }
            return Fit(wave, true);
        }

        private static short[] Fit(double[] wave, bool fade)
        {
            double most = 1e-6;
            foreach (double w in wave)
                most = Math.Max(most, Math.Abs(w));
            var made = new short[wave.Length];
            for (int i = 0; i < made.Length; i++)
                made[i] = (short)(wave[i] / most * 24000 * (fade ? Math.Min(1.0, (made.Length - i) / 200.0) : 1.0));
            return made;
        }
    }

    /// <summary>Played through the game's own sound engine, as the new weapons do. Without them everything else works.</summary>
    internal static class Noises
    {
        private static readonly Dictionary<string, Sound> Made = new Dictionary<string, Sound>();
        private static bool _off;

        internal static void Boom(Vector3 at) => Play("boom", Waves.Boom, at, 1f, 1f, 400f, false);
        /// <summary>A smaller bang, for the helicopter's rockets.</summary>
        internal static void Pop(Vector3 at, float pitch) => Play("boom", Waves.Boom, at, pitch, 0.75f, 400f, false);
        internal static void Whoosh(Vector3 at, float pitch) => Play("whoosh", Waves.Whoosh, at, pitch, 0.6f, 200f, false);
        internal static void Clang(Vector3 at) => Play("clang", Waves.Clang, at, UnityEngine.Random.Range(0.85f, 1.15f), 0.45f, 60f, false);
        internal static void Honk(Vector3 at, float pitch) => Play("honk", Waves.Honk, at, pitch, 0.8f, 150f, false);
        internal static void Beep(Vector3 at, float pitch) => Play("beep", Waves.Beep, at, pitch, 0.35f, 60f, false);
        internal static Channel? Fire(Vector3 at) => Play("fire", Waves.Fire, at, 1f, 0f, 400f, true);
        /// <summary>Goes on until it is stopped.</summary>
        internal static Channel? Rotor(Vector3 at) => Play("rotor", Waves.Rotor, at, 0.3f, 0f, 350f, true);

        internal static void Tune(ref Channel? channel, Vector3 at, float pitch, float volume)
        {
            if (channel == null)
                return;
            Channel c = channel.Value;
            VECTOR place = at.ToFMODVector(), still = Vector3.zero.ToFMODVector();
            if (c.set3DAttributes(ref place, ref still) != RESULT.OK)
            {
                // Taken away by the engine for something more important.
                channel = null;
                return;
            }
            c.setPitch(pitch);
            c.setVolume(volume * OptionsHolder.GetSFXVolume());
        }

        internal static void Stop(ref Channel? channel)
        {
            if (channel != null)
                channel.Value.stop();
            channel = null;
        }

        private static Channel? Play(string name, Func<short[]> make, Vector3 at, float pitch, float volume, float far, bool again)
        {
            if (_off || Client.Headless)
                return null;
            try
            {
                FMOD.System system = RuntimeManager.CoreSystem;
                if (!Made.TryGetValue(name, out Sound sound))
                {
                    short[] wave = make();
                    var data = new byte[wave.Length * 2];
                    Buffer.BlockCopy(wave, 0, data, 0, data.Length);
                    var info = new CREATESOUNDEXINFO
                    {
                        cbsize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(CREATESOUNDEXINFO)), length = (uint)data.Length,
                        numchannels = 1, defaultfrequency = Waves.Rate, format = SOUND_FORMAT.PCM16
                    };
                    Check(system.createSound(data, MODE.OPENMEMORY | MODE.OPENRAW | MODE.CREATESAMPLE | MODE._3D | MODE._3D_LINEARSQUAREROLLOFF | (again ? MODE.LOOP_NORMAL : MODE.LOOP_OFF), ref info, out sound));
                    Check(sound.set3DMinMaxDistance(6f, far));
                    Made[name] = sound;
                }
                Check(system.getMasterChannelGroup(out ChannelGroup master));
                Check(system.playSound(sound, master, true, out Channel channel));
                VECTOR place = at.ToFMODVector(), still = Vector3.zero.ToFMODVector();
                channel.set3DAttributes(ref place, ref still);
                channel.setPitch(pitch);
                channel.setVolume(volume * OptionsHolder.GetSFXVolume());
                channel.setPaused(false);
                return channel;
            }
            catch (Exception e)
            {
                _off = true;
                Plugin.Log.LogWarning("The vehicles' own sounds are off: " + e.Message);
                return null;
            }
        }

        private static void Check(RESULT result)
        {
            if (result != RESULT.OK)
                throw new InvalidOperationException(result.ToString());
        }
    }
}
