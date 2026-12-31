using System;
using System.Collections.Generic;
using FMOD;
using FMODUnity;
using HarmonyLib;
using UnityEngine;

namespace HungerGames.Weapons
{
    /// <summary>The sounds of the new weapons, made from numbers and played through the game's own sound engine. Without them everything else works.</summary>
    internal static class Sounds
    {
        private sealed class Noise
        {
            internal readonly Func<short[]> Make;
            internal readonly int Rate;
            /// <summary>How far away it is still heard, in metres.</summary>
            internal readonly float Far;
            internal Sound Sound;
            internal int Frame = -1;
            internal Noise(Func<short[]> make, float far, int rate = Shots.Rate) { Make = make; Far = far; Rate = rate; }
        }

        private static bool _off;

        private static readonly Dictionary<int, Noise> OfWeapon = new Dictionary<int, Noise>
        {
            { Arsenal.Hook, new Noise(Shots.Hook, 70f) }, { Arsenal.GoldenRifle, new Noise(Shots.GoldenRifle, 350f) },
            { Arsenal.Railgun, new Noise(Shots.Railgun, 250f) }, { Arsenal.Blaster, new Noise(Shots.Blaster, 140f) },
            { Arsenal.Kickback, new Noise(Shots.Kickback, 220f) }, { Arsenal.HornetNest, new Noise(Shots.HornetNest, 220f) },
            { Arsenal.FeatherKnives, new Noise(Shots.FeatherKnives, 50f) }, { Arsenal.GolfClub, new Noise(Shots.GolfClub, 90f) },
            { Arsenal.StickyLauncher, new Noise(Shots.StickyLauncher, 140f) }, { Arsenal.CatGun, new Noise(Shots.CatGun, 90f) },
            { Arsenal.ChoirBell, new Noise(Shots.ChoirBell, 90f) }, { Arsenal.DoorGun, new Noise(Shots.DoorGun, 90f) },
            { Arsenal.NeedleGun, new Noise(Shots.NeedleGun, 130f) }, { Arsenal.SheepGun, new Noise(Shots.CatGun, 60f) },
            { Arsenal.NukeSlinger, new Noise(Shots.NukeSlinger, 160f) }, { Arsenal.Boomerang, new Noise(Shots.Whirr, 60f) }, { Arsenal.FireFlower, new Noise(Shots.FireFlower, 110f) },
            { Arsenal.PrismRifle, new Noise(Shots.PrismRifle, 180f) }, { Arsenal.ArcWeaver, new Noise(Shots.ArcWeaver, 160f) }, { Arsenal.BlightLauncher, new Noise(Shots.BlightLauncher, 130f) }
        };
        private static readonly Noise MeowOf = new Noise(Voices.Meow, 90f, Voices.Rate), Choir = new Noise(Voices.Hallelujah, 90f, Voices.Rate),
            BoomOf = new Noise(Shots.Boom, 300f), PopOf = new Noise(Shots.Pop, 60f), Knock = new Noise(Shots.Bounce, 50f),
            Thorns = new Noise(Shots.Stick, 45f), Arrival = new Noise(Shots.Arrive, 70f), Metal = new Noise(Shots.Clank, 80f),
            GongOf = new Noise(Shots.Gong, 120f), Won = new Noise(Shots.Fanfare, 120f), BeatOne = new Noise(Shots.BeatOne, 110f), BeatTwo = new Noise(Shots.BeatTwo, 110f),
            SlipOf = new Noise(Shots.Slip, 70f), QuackOf = new Noise(Shots.Quack, 45f),
            BaaOf = new Noise(Voices.Baa, 90f, Voices.Rate), DoorOf = new Noise(Shots.DoorOpens, 80f), CrystalOf = new Noise(Shots.Crystal, 60f), WhirrOf = new Noise(Shots.Whirr, 55f),
            DoomOf = new Noise(Shots.Doom, 700f), HissOf = new Noise(Shots.Hiss, 60f), TickOf = new Noise(Shots.Tick, 80f),
            GulpOf = new Noise(Shots.Gulp, 40f), PaperOf = new Noise(Shots.Paper, 60f), ZapOf = new Noise(Shots.Zap, 110f), BubblesOf = new Noise(Shots.Bubbles, 50f),
            HonkOf = new Noise(Shots.Honk, 150f), SqueakOf = new Noise(Shots.Squeak, 60f), SneezeOf = new Noise(Voices.Achoo, 90f, Voices.Rate), CooOf = new Noise(Shots.Coo, 50f), ChimeOf = new Noise(Shots.Chime, 50f);

        /// <returns>False if the weapon has no sound of its own here, so that the game's may be heard.</returns>
        internal static bool Shot(int weapon, Vector3 at)
        {
            if (!OfWeapon.TryGetValue(weapon, out Noise noise))
                return false;
            Play(noise, at, UnityEngine.Random.Range(0.96f, 1.04f), 0.9f);
            return !_off;
        }

        internal static void Meow(Vector3 at) => Play(MeowOf, at, UnityEngine.Random.Range(0.85f, 1.25f), 0.8f);
        internal static void Hallelujah(Vector3 at) => Play(Choir, at, 1f, 1f);
        internal static void Bounce(Vector3 at) => Play(Knock, at, UnityEngine.Random.Range(0.92f, 1.08f), 0.7f);
        internal static void Stick(Vector3 at) => Play(Thorns, at, UnityEngine.Random.Range(0.9f, 1.1f), 0.7f);
        internal static void Arrive(Vector3 at) => Play(Arrival, at, 1f, 0.8f);
        internal static void Clank(Vector3 at) => Play(Metal, at, 1f, 0.9f);

        internal static void Gong(Vector3 at) => Play(GongOf, at, 1f, 0.9f);
        internal static void Fanfare(Vector3 at) => Play(Won, at, 1f, 0.9f);
        internal static void Beat(Vector3 at, int number) => Play(number % 2 == 0 ? BeatOne : BeatTwo, at, 1f, 0.9f);
        internal static void Baa(Vector3 at) => Play(BaaOf, at, UnityEngine.Random.Range(0.85f, 1.15f), 0.8f);
        internal static void DoorOpens(Vector3 at) => Play(DoorOf, at, 1f, 0.8f);
        internal static void Crystal(Vector3 at) => Play(CrystalOf, at, UnityEngine.Random.Range(0.85f, 1.2f), 0.5f);
        internal static void Whirr(Vector3 at) => Play(WhirrOf, at, UnityEngine.Random.Range(0.95f, 1.05f), 0.5f);
        internal static void Doom(Vector3 at) => Play(DoomOf, at, 1f, 1f);
        internal static void Hiss(Vector3 at) => Play(HissOf, at, UnityEngine.Random.Range(0.9f, 1.1f), 0.5f);
        internal static void Tick(Vector3 at, int number) => Play(TickOf, at, number % 2 == 0 ? 1f : 0.82f, 0.8f);
        internal static void Gulp(Vector3 at) => Play(GulpOf, at, UnityEngine.Random.Range(0.92f, 1.08f), 0.8f);
        internal static void Paper(Vector3 at) => Play(PaperOf, at, UnityEngine.Random.Range(0.92f, 1.08f), 0.8f);
        internal static void Zap(Vector3 at) => Play(ZapOf, at, UnityEngine.Random.Range(0.85f, 1.15f), 0.7f);
        internal static void Bubbles(Vector3 at) => Play(BubblesOf, at, UnityEngine.Random.Range(0.85f, 1.1f), 0.6f);
        /// <summary>Higher with each wall.</summary>
        internal static void Prism(Vector3 at, int turn) => Play(CrystalOf, at, 0.9f + 0.25f * turn, 0.35f);
        internal static void Honk(Vector3 at) => Play(HonkOf, at, UnityEngine.Random.Range(0.88f, 1.12f), 0.9f);
        internal static void Squeak(Vector3 at, bool left) => Play(SqueakOf, at, (left ? 1f : 1.18f) * UnityEngine.Random.Range(0.97f, 1.03f), 0.6f);
        internal static void Sneeze(Vector3 at) => Play(SneezeOf, at, UnityEngine.Random.Range(0.9f, 1.15f), 0.9f);
        internal static void Coo(Vector3 at) => Play(CooOf, at, UnityEngine.Random.Range(0.92f, 1.08f), 0.7f);
        internal static void Chime(Vector3 at) => Play(ChimeOf, at, 1f, 0.8f);
        internal static void Pop(Vector3 at) => Play(PopOf, at, 1.1f, 0.9f);
        internal static void Slip(Vector3 at) => Play(SlipOf, at, UnityEngine.Random.Range(0.9f, 1.1f), 0.8f);
        internal static void Quack(Vector3 at) => Play(QuackOf, at, UnityEngine.Random.Range(0.9f, 1.15f), 0.6f);

        /// <summary>The bigger the explosion, the deeper and louder.</summary>
        internal static void Boom(Vector3 at, float radius)
        {
            if (radius < 2.5f)
                Play(PopOf, at, UnityEngine.Random.Range(0.85f, 1.15f), 0.7f);
            else
                Play(BoomOf, at, Mathf.Clamp(1.5f - radius * 0.09f, 0.75f, 1.3f) * UnityEngine.Random.Range(0.95f, 1.05f), Mathf.Clamp(0.6f + radius * 0.05f, 0.6f, 1f));
        }

        private static void Play(Noise noise, Vector3 at, float pitch, float volume)
        {
            if (_off || Arsenal.Headless)
                return;
            // Eight bombs in one moment would be eight times too loud.
            if (noise.Frame == Time.frameCount)
                volume *= 0.25f;
            noise.Frame = Time.frameCount;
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
                        numchannels = 1, defaultfrequency = noise.Rate, format = SOUND_FORMAT.PCM16
                    };
                    Check(system.createSound(data, MODE.OPENMEMORY | MODE.OPENRAW | MODE.CREATESAMPLE | MODE._3D | MODE._3D_LINEARSQUAREROLLOFF | MODE.LOOP_OFF, ref info, out noise.Sound));
                    Check(noise.Sound.set3DMinMaxDistance(4f, noise.Far));
                }
                Check(system.getMasterChannelGroup(out ChannelGroup master));
                Check(system.playSound(noise.Sound, master, true, out Channel channel));
                VECTOR place = at.ToFMODVector(), still = Vector3.zero.ToFMODVector();
                channel.set3DAttributes(ref place, ref still);
                channel.setPitch(pitch);
                // The player's settings, which the game applies only to its own sounds.
                channel.setVolume(volume * OptionsHolder.GetSFXVolume());
                channel.setPaused(false);
            }
            catch (Exception e)
            {
                _off = true;
                Plugin.Log.LogWarning("The new weapons sound like the ones they are made from: " + e.Message);
            }
        }

        private static void Check(RESULT result)
        {
            if (result != RESULT.OK)
                throw new InvalidOperationException(result.ToString());
        }
    }

    /// <summary>Every shot, one's own and everyone else's: our sound in place of the weapon's that ours is made from, and of its echo.</summary>
    [HarmonyPatch(typeof(GunSFX), nameof(GunSFX.PlayShootSound))]
    internal static class OwnSound
    {
        internal static bool Prefix(GunSFX __instance, GameObject gameObjectShootPosition)
        {
            var pickup = __instance.GetComponent<Pickup>();
            return pickup == null || !Arsenal.Has(pickup.m_itemIndex) || !Sounds.Shot(pickup.m_itemIndex, gameObjectShootPosition.transform.position);
        }
    }

    [HarmonyPatch(typeof(GunSFX), nameof(GunSFX.PlaySupressedSound))]
    internal static class OwnSoundWithSilencer
    {
        private static bool Prefix(GunSFX __instance, GameObject gameObjectShootPosition) => OwnSound.Prefix(__instance, gameObjectShootPosition);
    }
}
