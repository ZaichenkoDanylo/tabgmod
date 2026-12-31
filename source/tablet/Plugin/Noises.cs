using System;
using System.Collections.Generic;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace HungerGames.Tablet
{
    /// <summary>Made from numbers.</summary>
    public static class Waves
    {
        public const int Rate = 22050;

        public static short[] Tick() => Make(0.05f, t => Math.Sin(2 * Math.PI * 1500 * t) * Math.Exp(-t * 90));
        public static short[] Good() => Notes(523, 659, 784, 1047);
        public static short[] Jackpot() => Notes(523, 659, 784, 1047, 784, 1047, 1319, 1568);
        public static short[] Bad() => Notes(392, 330, 262, 185);

        /// <summary>A glass that is put down.</summary>
        public static short[] Glass() => Make(1.1f, t => (Math.Sin(2 * Math.PI * 2093 * t) + 0.6 * Math.Sin(2 * Math.PI * 3517 * t) + 0.4 * Math.Sin(2 * Math.PI * 5274 * t)) * Math.Exp(-t * 6));

        public static short[] Boom()
        {
            var random = new System.Random(5);
            double low = 0;
            return Make(1.2f, t =>
            {
                low += ((random.NextDouble() * 2 - 1) - low) * 0.12;
                return (low * 2.2 + 0.7 * Math.Sin(2 * Math.PI * (70 - 25 * t) * t)) * Math.Exp(-t * 4);
            });
        }

        private static short[] Notes(params double[] pitch) => Make(pitch.Length * 0.11f + 0.25f, t =>
        {
            int n = Math.Min(pitch.Length - 1, (int)(t / 0.11));
            double into = t - n * 0.11;
            double s = Math.Sin(2 * Math.PI * pitch[n] * t) + 0.35 * Math.Sin(4 * Math.PI * pitch[n] * t);
            return s * Math.Exp(-into * 7) * Math.Min(1, into * 300);
        });

        private static short[] Make(float seconds, Func<double, double> wave)
        {
            var all = new double[(int)(seconds * Rate)];
            double most = 1e-6;
            for (int i = 0; i < all.Length; i++)
                most = Math.Max(most, Math.Abs(all[i] = wave((double)i / Rate)));
            var made = new short[all.Length];
            for (int i = 0; i < all.Length; i++)
                made[i] = (short)(all[i] / most * 24000 * Math.Min(1.0, (all.Length - i) / 200.0));
            return made;
        }
    }

    /// <summary>Played through the game's own sound engine, as the new weapons do. Without them everything else works.</summary>
    internal static class Noises
    {
        private static readonly Dictionary<string, Sound> Made = new Dictionary<string, Sound>();
        private static bool _off;

        internal static void Tick(Vector3 at, float pitch) => Play("tick", Waves.Tick, at, pitch, 0.5f, 40f);
        internal static void Boom(Vector3 at) => Play("boom", Waves.Boom, at, 1f, 1f, 300f);

        internal static void Glass(Vector3 at) => Play("glass", Waves.Glass, at, 1f, 0.8f, 80f);

        internal static void Outcome(Luck luck, Vector3 at)
        {
            if (luck == Luck.Treasure || luck == Luck.Revive)
                Play("jackpot", Waves.Jackpot, at, 1f, 0.9f, 150f);
            else if (luck <= Luck.Heal || luck == Luck.AnyWeapon)
                Play("good", Waves.Good, at, 1f, 0.7f, 60f);
            else
                Play("bad", Waves.Bad, at, 1f, 0.7f, 60f);
        }

        private static void Play(string name, Func<short[]> make, Vector3 at, float pitch, float volume, float far)
        {
            if (_off || Item.Headless)
                return;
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
                    Check(system.createSound(data, MODE.OPENMEMORY | MODE.OPENRAW | MODE.CREATESAMPLE | MODE._3D | MODE._3D_LINEARSQUAREROLLOFF | MODE.LOOP_OFF, ref info, out sound));
                    Check(sound.set3DMinMaxDistance(4f, far));
                    Made[name] = sound;
                }
                Check(system.getMasterChannelGroup(out ChannelGroup master));
                Check(system.playSound(sound, master, true, out Channel channel));
                VECTOR place = at.ToFMODVector(), still = Vector3.zero.ToFMODVector();
                channel.set3DAttributes(ref place, ref still);
                channel.setPitch(pitch);
                channel.setVolume(volume * OptionsHolder.GetSFXVolume());
                channel.setPaused(false);
            }
            catch (Exception e)
            {
                _off = true;
                Plugin.Log.LogWarning("Lucky blocks and machines are silent: " + e.Message);
            }
        }

        private static void Check(RESULT result)
        {
            if (result != RESULT.OK)
                throw new InvalidOperationException(result.ToString());
        }
    }
}
