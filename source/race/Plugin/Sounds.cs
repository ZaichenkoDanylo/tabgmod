using System;
using FMOD;
using FMODUnity;
using UnityEngine;

namespace HungerGames.Race
{
    /// <summary>Plays the race's sounds through the game's own sound engine. Without them everything else works.</summary>
    internal static class Sounds
    {
        internal sealed class Noise
        {
            internal readonly Func<short[]> Make;
            internal Sound Sound;
            internal Noise(Func<short[]> make) { Make = make; }
        }

        internal static readonly Noise Beep = new Noise(Noises.Beep), Go = new Noise(Noises.Go), Pick = new Noise(Noises.Pick), Boost = new Noise(Noises.Boost),
            Launch = new Noise(Noises.Launch), Hit = new Noise(Noises.Hit), Shield = new Noise(Noises.Shield), Bad = new Noise(Noises.Bad);

        private static bool _off;

        /// <summary>Only for the player: right at the ear.</summary>
        internal static void Mine(Noise noise)
        {
            Camera camera = Camera.main;
            Car car = Driver.MyCar;
            Play(noise, camera != null ? camera.transform.position : car != null ? car.mainRig.position : Vector3.zero, 0.7f);
        }

        internal static void At(Noise noise, Vector3 at) => Play(noise, at, 0.85f);

        private static void Play(Noise noise, Vector3 at, float volume)
        {
            if (_off)
                return;
            try
            {
                FMOD.System system = RuntimeManager.CoreSystem;
                if (!noise.Sound.hasHandle())
                {
                    short[] wave = noise.Make();
                    var data = new byte[wave.Length * 2];
                    Buffer.BlockCopy(wave, 0, data, 0, data.Length);
                    var info = new CREATESOUNDEXINFO
                    {
                        cbsize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(CREATESOUNDEXINFO)), length = (uint)data.Length,
                        numchannels = 1, defaultfrequency = Noises.Rate, format = SOUND_FORMAT.PCM16
                    };
                    Check(system.createSound(data, MODE.OPENMEMORY | MODE.OPENRAW | MODE.CREATESAMPLE | MODE._3D | MODE._3D_LINEARSQUAREROLLOFF | MODE.LOOP_OFF, ref info, out noise.Sound));
                    // The camera is some metres behind the car, and the ear may stay in it.
                    Check(noise.Sound.set3DMinMaxDistance(12f, 110f));
                }
                Check(system.getMasterChannelGroup(out ChannelGroup master));
                Check(system.playSound(noise.Sound, master, true, out Channel channel));
                VECTOR place = at.ToFMODVector(), still = Vector3.zero.ToFMODVector();
                channel.set3DAttributes(ref place, ref still);
                // The player's settings, which the game applies only to its own sounds.
                channel.setVolume(volume * OptionsHolder.GetSFXVolume());
                channel.setPaused(false);
            }
            catch (Exception e)
            {
                _off = true;
                Plugin.Log.LogWarning("The race has no sounds of its own: " + e.Message);
            }
        }

        private static void Check(RESULT result)
        {
            if (result != RESULT.OK)
                throw new InvalidOperationException(result.ToString());
        }
    }
}
