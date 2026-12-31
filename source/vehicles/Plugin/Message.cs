using System;
using System.IO;

namespace HungerGames.Vehicles
{
    /// <summary>The numbers travel over the network.</summary>
    public enum What : byte { Btr, Helicopter, Motorcycle, Rocket, Clown, Count }

    /// <summary>One of our vehicles. To the game it is an ordinary car with this number.</summary>
    public struct Thing
    {
        public int Car;
        public What What;
        /// <summary>1 is whole, 0 is destroyed.</summary>
        public float Hull;
        /// <summary>Where the middle of the car is.</summary>
        public float X, Y, Z, Turn;
        /// <summary>What a helicopter still has to fire.</summary>
        public byte Rockets, Missiles;
    }

    /// <summary>All of the plugin's traffic, under an event code that neither the game nor the other plugins use (235 to 247).</summary>
    public sealed class Message
    {
        public const byte EventCode = 234;
        /// <summary>Raise it when the messages or the vehicles change: both sides must match.</summary>
        public const byte Version = 4;

        public enum Kind : byte
        {
            AskVersion = 1, AnswerVersion,
            /// <summary>Which cars are ours. Comes before any of them can be seen.</summary>
            List,
            /// <summary>It comes down on parachutes for so many seconds.</summary>
            Falls,
            /// <summary>To everyone: it is down.</summary>
            Down,
            /// <summary>To those around: here it stands from now on.</summary>
            Stands,
            /// <summary>From a player: I hit it this hard.</summary>
            Hit,
            Hull,
            /// <summary>It blew up; Number is who did it.</summary>
            Gone,
            /// <summary>Nobody flies it and it hangs in the air: the server lets it down.</summary>
            Sinks,
            /// <summary>From the pilot: I fire. The place and the angles are the rocket's.</summary>
            Fires,
            /// <summary>To everyone: Number has fired, and the rocket is called Shot.</summary>
            Flies,
            /// <summary>Where the guided one is, some times a second.</summary>
            Guides,
            /// <summary>From its owner, then to everyone, with how much it hurts in Seconds.</summary>
            Bursts
        }

        public enum Blow : byte { Shot, Explosion, Crash, Count }

        public Kind Type;
        public byte Number = byte.MaxValue;
        public float Seconds;
        public byte Shot;
        public bool Guided;
        public float Pitch;
        public Blow How;
        public Thing[] Things = new Thing[0];

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write((byte)Type); w.Write(Number); w.Write(Seconds); w.Write((byte)How); w.Write(Shot); w.Write(Guided); w.Write(Pitch); w.Write((byte)Things.Length);
                foreach (Thing t in Things)
                {
                    w.Write(t.Car); w.Write((byte)t.What); w.Write(t.Hull); w.Write(t.X); w.Write(t.Y); w.Write(t.Z); w.Write(t.Turn); w.Write(t.Rockets); w.Write(t.Missiles);
                }
            }
            return stream.ToArray();
        }

        /// <summary>Null if it is broken.</summary>
        public static Message Read(byte[] data)
        {
            if (data == null)
                return null;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data)))
                {
                    var m = new Message { Type = (Kind)r.ReadByte(), Number = r.ReadByte(), Seconds = Sane(r), How = (Blow)r.ReadByte(), Shot = r.ReadByte(), Guided = r.ReadByte() != 0, Pitch = Sane(r) };
                    m.Things = new Thing[r.ReadByte()];
                    for (int i = 0; i < m.Things.Length; i++)
                    {
                        m.Things[i] = new Thing { Car = r.ReadInt32(), What = (What)r.ReadByte(), Hull = Sane(r), X = Sane(r), Y = Sane(r), Z = Sane(r), Turn = Sane(r), Rockets = r.ReadByte(), Missiles = r.ReadByte() };
                        if (m.Things[i].What >= What.Count)
                            return null;
                    }
                    bool one = m.Type >= Kind.Falls && m.Type <= Kind.Bursts;
                    return m.Type < Kind.AskVersion || m.Type > Kind.Bursts || m.How >= Blow.Count || one && m.Things.Length != 1 || r.BaseStream.Position != r.BaseStream.Length ? null : m;
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException)
            {
                return null;
            }
        }

        private static float Sane(BinaryReader r)
        {
            float f = r.ReadSingle();
            if (!(Math.Abs(f) < 20000f))
                throw new FormatException("not a number that makes sense");
            return f;
        }
    }
}
