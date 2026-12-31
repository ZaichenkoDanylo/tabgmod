using System;
using System.IO;

namespace HungerGames.Admin
{
    /// <summary>The numbers travel over the network.</summary>
    public enum Punishment : byte { Warn, Slap, Toss, Jar, Disarm, Curse, Stamp, Mute, Kill, Kick, Ban, Count }

    public enum Refusal : byte { None, NotNow, Gone, Dead, Duel, InJar, EmptyHands, HasCurse, Yourself, Unknown, Failed }

    /// <summary>One line in the panel.</summary>
    public struct Person
    {
        public byte Index;
        public bool Self, Dead, Muted, Stamped, InJar;
        public string Name;
    }

    public struct CurseLine
    {
        public byte Code;
        public ushort Seconds;
        public string Title;
    }

    public struct Banned
    {
        public string Id, Name;
    }

    /// <summary>All of the plugin's traffic, under one event code that neither the game nor the other plugins use (234 to 238).</summary>
    public sealed class Message
    {
        public const byte EventCode = 233;

        public enum Kind : byte
        {
            /// <summary>The key of the panel was pressed.</summary>
            Knock = 1,
            /// <summary>Random bytes for whoever knocks, and the answer to them.</summary>
            Question, Answer,
            /// <summary>To the owner: everything the panel shows.</summary>
            List,
            /// <summary>The number is one of Punishment, Extra which warning or which curse.</summary>
            Punish,
            /// <summary>To the owner: what became of it. The number is one of Refusal.</summary>
            Result,
            Unban,
            /// <summary>To the punished player, and to everyone if that is wanted. The name is the player's, the text the curse's.</summary>
            News,
            /// <summary>To everyone: who is branded, with what.</summary>
            Stamps,
            /// <summary>To the punished player, whose game moves its own player.</summary>
            Slap,
            /// <summary>To a muted player who tries to talk.</summary>
            Silence
        }

        public Kind What;
        public byte Number, First = byte.MaxValue, Extra;
        /// <summary>For the brand and the mute: it was taken back.</summary>
        public bool Off;
        public float Amount;
        public string Name = "", Text = "";
        public byte[] Bytes = new byte[0];
        public Person[] People = new Person[0];
        public CurseLine[] Curses = new CurseLine[0];
        public Banned[] Bans = new Banned[0];

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write((byte)What);
                switch (What)
                {
                    case Kind.Question:
                    case Kind.Answer:
                    case Kind.Stamps:
                        w.Write((byte)Bytes.Length); w.Write(Bytes);
                        if (What == Kind.Stamps)
                            w.Write(Text);
                        break;
                    case Kind.List:
                        w.Write((byte)People.Length);
                        foreach (Person p in People)
                        {
                            w.Write(p.Index);
                            w.Write((byte)((p.Self ? 1 : 0) | (p.Dead ? 2 : 0) | (p.Muted ? 4 : 0) | (p.Stamped ? 8 : 0) | (p.InJar ? 16 : 0)));
                            w.Write(p.Name ?? "");
                        }
                        w.Write((byte)Curses.Length);
                        foreach (CurseLine c in Curses)
                        {
                            w.Write(c.Code); w.Write(c.Seconds); w.Write(c.Title ?? "");
                        }
                        w.Write((byte)Bans.Length);
                        foreach (Banned b in Bans)
                        {
                            w.Write(b.Id ?? ""); w.Write(b.Name ?? "");
                        }
                        break;
                    case Kind.Punish:
                        w.Write(Number); w.Write(First); w.Write(Extra);
                        break;
                    case Kind.Result:
                        w.Write(Number);
                        break;
                    case Kind.Unban:
                        w.Write(Text);
                        break;
                    case Kind.News:
                        w.Write(Number); w.Write(First); w.Write(Extra); w.Write(Off); w.Write(Name); w.Write(Text);
                        break;
                    case Kind.Slap:
                        w.Write(Amount);
                        break;
                }
            }
            return stream.ToArray();
        }

        /// <summary>Null if it is broken.</summary>
        public static Message Read(byte[] data)
        {
            if (data == null || data.Length == 0)
                return null;
            var m = new Message { What = (Kind)data[0] };
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
                {
                    switch (m.What)
                    {
                        case Kind.Knock:
                        case Kind.Silence:
                            break;
                        case Kind.Question:
                        case Kind.Answer:
                        case Kind.Stamps:
                            int length = r.ReadByte();
                            m.Bytes = r.ReadBytes(length);
                            if (m.Bytes.Length != length)
                                return null;
                            if (m.What == Kind.Stamps)
                                m.Text = r.ReadString();
                            break;
                        case Kind.List:
                            m.People = new Person[r.ReadByte()];
                            for (int i = 0; i < m.People.Length; i++)
                            {
                                byte index = r.ReadByte(), flags = r.ReadByte();
                                m.People[i] = new Person
                                {
                                    Index = index, Self = (flags & 1) != 0, Dead = (flags & 2) != 0, Muted = (flags & 4) != 0,
                                    Stamped = (flags & 8) != 0, InJar = (flags & 16) != 0, Name = r.ReadString()
                                };
                            }
                            m.Curses = new CurseLine[r.ReadByte()];
                            for (int i = 0; i < m.Curses.Length; i++)
                                m.Curses[i] = new CurseLine { Code = r.ReadByte(), Seconds = r.ReadUInt16(), Title = r.ReadString() };
                            m.Bans = new Banned[r.ReadByte()];
                            for (int i = 0; i < m.Bans.Length; i++)
                                m.Bans[i] = new Banned { Id = r.ReadString(), Name = r.ReadString() };
                            break;
                        case Kind.Punish:
                            m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Extra = r.ReadByte();
                            if (m.Number >= (byte)Punishment.Count)
                                return null;
                            break;
                        case Kind.Result:
                            m.Number = r.ReadByte();
                            break;
                        case Kind.Unban:
                            m.Text = r.ReadString();
                            break;
                        case Kind.News:
                            m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Extra = r.ReadByte(); m.Off = r.ReadBoolean(); m.Name = r.ReadString(); m.Text = r.ReadString();
                            if (m.Number >= (byte)Punishment.Count)
                                return null;
                            break;
                        case Kind.Slap:
                            m.Amount = r.ReadSingle();
                            if (!(m.Amount >= 0f && m.Amount <= 90f))
                                return null;
                            break;
                        default:
                            return null;
                    }
                    return r.BaseStream.Position == r.BaseStream.Length ? m : null;
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                return null;
            }
        }
    }
}
