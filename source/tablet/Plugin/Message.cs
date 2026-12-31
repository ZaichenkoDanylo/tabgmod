using System;
using System.Collections.Generic;
using System.IO;

namespace HungerGames.Tablet
{
    /// <summary>What a tablet can do. The numbers travel over the network.</summary>
    public enum Effect : byte { Reveal, Cars, Toss, Swap, Bounty, Butter, Trade, Jar, Count }

    public enum Refusal : byte { None, NoTablet, NotNow, NoTarget, NoCars, HasCurse, NoWeapon, EmptyHands, HasBounty, InJar }

    /// <summary>The one with the bounty lived, was killed by someone, or is gone without a killer.</summary>
    public enum BountyEnd : byte { Lived, Killed, Nobody }

    /// <summary>One of the players in the menu.</summary>
    public struct Choice
    {
        public byte Index;
        public bool Self, Friend;
        public string Name;
    }

    public struct FallingThing
    {
        public int Car;
        public float X, Y, Z, Turn;
    }

    /// <summary>A lucky block or a machine.</summary>
    public struct Spot
    {
        public ushort Id;
        public bool Machine, Broken;
        public float X, Y, Z, Turn;
    }

    /// <summary>All of the plugin's traffic, under one event code that neither the game nor the other plugins use (237, 238).</summary>
    public sealed class Message
    {
        public const byte EventCode = 236;
        /// <summary>Raise it when the item or the messages change: both sides must match.</summary>
        public const byte Version = 6;

        public enum Kind : byte
        {
            AskVersion = 1, AnswerVersion,
            /// <summary>The trigger was pulled: who is there to choose from?</summary>
            Ask, Choices,
            Use,
            /// <summary>To the holder: it is used up, or why it isn't.</summary>
            Used,
            /// <summary>Several times a second: where the revealed player is.</summary>
            Seen,
            Cars, Toss, Move,
            /// <summary>To everyone: what was done to whom.</summary>
            News,
            /// <summary>Lucky blocks and machines that stand on the map.</summary>
            Spots,
            /// <summary>A player uses one.</summary>
            Open,
            /// <summary>To everyone: what came out for whom. A block is gone with it.</summary>
            Luck,
            /// <summary>A machine's reels turn and will stop at this.</summary>
            Spin,
            Broken,
            /// <summary>One of the game's curses, for some seconds.</summary>
            Cursed,
            Boom, Heal,
            /// <summary>The trigger of a cursed tablet was pulled: which curses are there, and whom can they hit?</summary>
            AskCurses, CurseChoices, UseCurse,
            /// <summary>To everyone: who was cursed with what.</summary>
            CurseNews,
            /// <summary>The trigger of a weapon tablet was pulled: which weapons are there?</summary>
            AskWeapons, WeaponChoices, UseWeapon,
            /// <summary>To the victim: this weapon is no longer theirs. If there is a second one, it takes its place.</summary>
            Hands,
            /// <summary>To everyone: how a bounty ended. The number is one of BountyEnd.</summary>
            BountyOver,
            /// <summary>To everyone: a glass jar stands here for some seconds, around this player.</summary>
            Jar
        }

        public Kind What;
        public byte Number, First = byte.MaxValue, Second = byte.MaxValue;
        public float X, Y, Z, Seconds;
        public string Name = "", OtherName = "";
        public Choice[] Players = new Choice[0];
        public FallingThing[] Things = new FallingThing[0];
        public CurseOffer[] Curses = new CurseOffer[0];
        /// <summary>By their numbers in the game's list of items.</summary>
        public int[] Weapons = new int[0];
        public ushort Id;
        public Spot[] Spots = new Spot[0];

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write((byte)What);
                switch (What)
                {
                    case Kind.AskVersion:
                    case Kind.AnswerVersion:
                        w.Write(Number);
                        break;
                    case Kind.Used:
                        w.Write(Number); w.Write(First);
                        break;
                    case Kind.CurseChoices:
                        w.Write((byte)Curses.Length);
                        foreach (CurseOffer c in Curses)
                        {
                            w.Write(c.Code); w.Write(c.Seconds); w.Write(c.Title ?? "");
                        }
                        goto case Kind.Choices;
                    case Kind.WeaponChoices:
                    case Kind.UseWeapon:
                    case Kind.Hands:
                        w.Write((ushort)Weapons.Length);
                        foreach (int weapon in Weapons)
                            w.Write(weapon);
                        break;
                    case Kind.UseCurse:
                        w.Write(Number); w.Write(First);
                        break;
                    case Kind.CurseNews:
                        w.Write(Number); w.Write(First); w.Write(Seconds); w.Write(Name); w.Write(OtherName);
                        break;
                    case Kind.Choices:
                        w.Write((byte)Players.Length);
                        foreach (Choice p in Players)
                        {
                            w.Write(p.Index); w.Write((byte)((p.Self ? 1 : 0) | (p.Friend ? 2 : 0))); w.Write(p.Name ?? "");
                        }
                        break;
                    case Kind.Use:
                        w.Write(Number); w.Write(First); w.Write(Second);
                        break;
                    case Kind.Jar:
                        w.Write(First); w.Write(Seconds); Place(w);
                        break;
                    case Kind.Seen:
                        w.Write(First); w.Write(Seconds); Place(w); w.Write(Name);
                        break;
                    case Kind.Cars:
                        w.Write(First); w.Write(Second); w.Write((byte)Things.Length);
                        foreach (FallingThing t in Things)
                        {
                            w.Write(t.Car); w.Write(t.X); w.Write(t.Y); w.Write(t.Z); w.Write(t.Turn);
                        }
                        break;
                    case Kind.Move:
                    case Kind.Boom:
                        Place(w);
                        break;
                    case Kind.Spots:
                        w.Write((byte)Spots.Length);
                        foreach (Spot s in Spots)
                        {
                            w.Write(s.Id); w.Write((byte)((s.Machine ? 1 : 0) | (s.Broken ? 2 : 0))); w.Write(s.X); w.Write(s.Y); w.Write(s.Z); w.Write(s.Turn);
                        }
                        break;
                    case Kind.Open:
                    case Kind.Broken:
                        w.Write(Id);
                        break;
                    case Kind.Luck:
                    case Kind.Spin:
                        w.Write(Id); w.Write(Number); w.Write(First); w.Write(Name);
                        break;
                    case Kind.Cursed:
                        w.Write(First); w.Write(Number); w.Write(Seconds); w.Write(Name);
                        break;
                    case Kind.News:
                    case Kind.BountyOver:
                        w.Write(Number); w.Write(First); w.Write(Second); w.Write(Name); w.Write(OtherName);
                        break;
                }
            }
            return stream.ToArray();
        }

        private void Place(BinaryWriter w)
        {
            w.Write(X); w.Write(Y); w.Write(Z);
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
                        case Kind.AskVersion:
                        case Kind.AnswerVersion:
                            m.Number = r.ReadByte();
                            break;
                        case Kind.Used:
                            m.Number = r.ReadByte(); m.First = r.ReadByte();
                            break;
                        case Kind.Ask:
                        case Kind.Toss:
                        case Kind.AskCurses:
                        case Kind.AskWeapons:
                        case Kind.Heal:
                            break;
                        case Kind.WeaponChoices:
                        case Kind.UseWeapon:
                        case Kind.Hands:
                            int count = r.ReadUInt16();
                            if (count > 2000)
                                return null;
                            m.Weapons = new int[count];
                            for (int i = 0; i < count; i++)
                                m.Weapons[i] = r.ReadInt32();
                            break;
                        case Kind.UseCurse:
                            m.Number = r.ReadByte(); m.First = r.ReadByte();
                            break;
                        case Kind.CurseNews:
                            m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Seconds = r.ReadSingle(); m.Name = r.ReadString(); m.OtherName = r.ReadString();
                            break;
                        case Kind.CurseChoices:
                            m.Curses = new CurseOffer[r.ReadByte()];
                            for (int i = 0; i < m.Curses.Length; i++)
                                m.Curses[i] = new CurseOffer { Code = r.ReadByte(), Seconds = r.ReadUInt16(), Title = r.ReadString() };
                            goto case Kind.Choices;
                        case Kind.Choices:
                            var players = new List<Choice>();
                            for (int n = r.ReadByte(); n > 0; n--)
                            {
                                var p = new Choice { Index = r.ReadByte() };
                                byte flags = r.ReadByte();
                                p.Self = (flags & 1) != 0;
                                p.Friend = (flags & 2) != 0;
                                p.Name = r.ReadString();
                                players.Add(p);
                            }
                            m.Players = players.ToArray();
                            break;
                        case Kind.Use:
                            m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Second = r.ReadByte();
                            if (m.Number >= (byte)Effect.Count)
                                return null;
                            break;
                        case Kind.Jar:
                            m.First = r.ReadByte(); m.Seconds = r.ReadSingle(); m.Place(r);
                            break;
                        case Kind.Seen:
                            m.First = r.ReadByte(); m.Seconds = r.ReadSingle(); m.Place(r); m.Name = r.ReadString();
                            break;
                        case Kind.Cars:
                            m.First = r.ReadByte(); m.Second = r.ReadByte();
                            m.Things = new FallingThing[r.ReadByte()];
                            for (int i = 0; i < m.Things.Length; i++)
                                m.Things[i] = new FallingThing { Car = r.ReadInt32(), X = Coordinate(r), Y = Coordinate(r), Z = Coordinate(r), Turn = Coordinate(r) };
                            break;
                        case Kind.Move:
                        case Kind.Boom:
                            m.Place(r);
                            break;
                        case Kind.Spots:
                            m.Spots = new Spot[r.ReadByte()];
                            for (int i = 0; i < m.Spots.Length; i++)
                            {
                                var s = new Spot { Id = r.ReadUInt16() };
                                byte flags = r.ReadByte();
                                s.Machine = (flags & 1) != 0;
                                s.Broken = (flags & 2) != 0;
                                s.X = Coordinate(r); s.Y = Coordinate(r); s.Z = Coordinate(r); s.Turn = Coordinate(r);
                                m.Spots[i] = s;
                            }
                            break;
                        case Kind.Open:
                        case Kind.Broken:
                            m.Id = r.ReadUInt16();
                            break;
                        case Kind.Luck:
                        case Kind.Spin:
                            m.Id = r.ReadUInt16(); m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Name = r.ReadString();
                            if (m.Number >= (byte)Luck.Count)
                                return null;
                            break;
                        case Kind.Cursed:
                            m.First = r.ReadByte(); m.Number = r.ReadByte(); m.Seconds = r.ReadSingle(); m.Name = r.ReadString();
                            break;
                        case Kind.News:
                        case Kind.BountyOver:
                            m.Number = r.ReadByte(); m.First = r.ReadByte(); m.Second = r.ReadByte(); m.Name = r.ReadString(); m.OtherName = r.ReadString();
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

        private void Place(BinaryReader r)
        {
            X = Coordinate(r); Y = Coordinate(r); Z = Coordinate(r);
        }

        private static float Coordinate(BinaryReader r)
        {
            float f = r.ReadSingle();
            if (!(Math.Abs(f) < 20000f))
                throw new FormatException("not a place");
            return f;
        }
    }
}
