using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace HungerGames.Race
{
    public struct Settings
    {
        public byte Laps;
        public float TopSpeed;
        public V3 Centre;
    }

    /// <summary>What the server tells everyone ten times a second.</summary>
    public sealed class Picture
    {
        public struct Car { public byte Id, Place, Lap; public V3 At; public ushort Tenths; }
        public struct Thing { public ushort Id; public Item Kind; public V3 At; }

        public Phase Phase;
        /// <summary>Until the start, or until the race is stopped; 0 if neither.</summary>
        public float SecondsLeft;
        /// <summary>One bit for each box that is there.</summary>
        public ulong Boxes;
        public List<Car> Cars = new List<Car>();
        /// <summary>First what lies on the road, then what flies.</summary>
        public List<Thing> Lying = new List<Thing>(), Flying = new List<Thing>();
    }

    /// <summary>All of the race's traffic goes through one event code that neither the game nor the other plugins use.</summary>
    public static class Protocol
    {
        public const byte EventCode = 235;
        /// <summary>Raise it when the track, the rules or the messages change: both sides must match.</summary>
        public const byte Version = 1;

        // From the server.
        public const byte Welcome = 1, Shot = 2, Names = 3, Holding = 4, Happening = 5;
        // From a player.
        public const byte Hello = 10, Use = 11, NoCar = 12;

        private static byte[] Write(Action<BinaryWriter> write)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
                write(w);
            return stream.ToArray();
        }

        // Centimetres: enough for 327 m either way.
        private static void Put(BinaryWriter w, V3 at) { w.Write(Short(at.X)); w.Write(Short(at.Y)); w.Write(Short(at.Z)); }
        private static short Short(float metres) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, metres * 100f));
        private static V3 Take(BinaryReader r) => new V3(r.ReadInt16() / 100f, r.ReadInt16() / 100f, r.ReadInt16() / 100f);

        public static byte[] WriteWelcome(Settings s) => Write(w =>
        {
            w.Write(Welcome); w.Write(Version); w.Write(s.Laps); w.Write(s.TopSpeed); w.Write(s.Centre.X); w.Write(s.Centre.Y); w.Write(s.Centre.Z);
        });

        public static Settings ReadWelcome(BinaryReader r) =>
            new Settings { Laps = r.ReadByte(), TopSpeed = r.ReadSingle(), Centre = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };

        public static byte[] WritePicture(Picture p) => Write(w =>
        {
            w.Write(Shot); w.Write((byte)p.Phase); w.Write(p.SecondsLeft); w.Write(p.Boxes);
            w.Write((byte)p.Cars.Count);
            foreach (Picture.Car car in p.Cars)
            {
                w.Write(car.Id); w.Write(car.Place); w.Write(car.Lap); Put(w, car.At); w.Write(car.Tenths);
            }
            foreach (List<Picture.Thing> things in new[] { p.Lying, p.Flying })
            {
                w.Write((byte)things.Count);
                foreach (Picture.Thing thing in things)
                {
                    w.Write(thing.Id); w.Write((byte)thing.Kind); Put(w, thing.At);
                }
            }
        });

        public static Picture ReadPicture(BinaryReader r)
        {
            var p = new Picture { Phase = (Phase)r.ReadByte(), SecondsLeft = r.ReadSingle(), Boxes = r.ReadUInt64() };
            for (int n = r.ReadByte(); n > 0; n--)
                p.Cars.Add(new Picture.Car { Id = r.ReadByte(), Place = r.ReadByte(), Lap = r.ReadByte(), At = Take(r), Tenths = r.ReadUInt16() });
            foreach (List<Picture.Thing> things in new[] { p.Lying, p.Flying })
                for (int n = r.ReadByte(); n > 0; n--)
                    things.Add(new Picture.Thing { Id = r.ReadUInt16(), Kind = (Item)r.ReadByte(), At = Take(r) });
            return p;
        }

        public static byte[] WriteNames(Dictionary<byte, string> names) => Write(w =>
        {
            w.Write(Names); w.Write((byte)names.Count);
            foreach (KeyValuePair<byte, string> name in names)
            {
                w.Write(name.Key);
                w.Write(new string((name.Value ?? "").Take(24).ToArray()));
            }
        });

        public static Dictionary<byte, string> ReadNames(BinaryReader r)
        {
            var names = new Dictionary<byte, string>();
            for (int n = r.ReadByte(); n > 0; n--)
                names[r.ReadByte()] = r.ReadString();
            return names;
        }

        public static byte[] WriteHolding(Item item, byte charges) => new[] { Holding, (byte)item, charges };

        /// <summary>Something happens to a player, because of another and of what that one used.</summary>
        public static byte[] WriteHappening(byte player, Effect effect, float seconds, byte by, Item with) => Write(w =>
        {
            w.Write(Happening); w.Write(player); w.Write((byte)effect); w.Write(seconds); w.Write(by); w.Write((byte)with);
        });
    }
}
