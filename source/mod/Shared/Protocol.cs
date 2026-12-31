using System;
using System.Collections.Generic;
using System.IO;

namespace HungerGames
{
    public enum Phase : byte { Lobby, Freeze, Grace, Shrinking, Holding, Final,
        /// <summary>A match without a countdown or a zone.</summary>
        Open }

    /// <summary>What the server tells every client twice a second.</summary>
    public struct MatchState
    {
        public Phase Phase;
        /// <summary>Until the phase ends.</summary>
        public float SecondsLeft;
        public float Radius;
        /// <summary>Where the zone goes next, or stays.</summary>
        public float NextRadius;
        /// <summary>How many times the zone has begun to shrink.</summary>
        public byte Step;
        /// <summary>What a second outside the zone costs.</summary>
        public float Damage;
    }

    public struct ArenaConfig
    {
        /// <summary>The map file's name without its extension, or <see cref="MapFile.Island"/>.</summary>
        public string Map;
        /// <summary>A <see cref="ModeInfo"/>'s id.</summary>
        public string Mode;
        public ulong Hash;
        public int Seed;
        public V3 Centre;
    }

    /// <summary>All of the mod's traffic goes through one event code that the game itself doesn't use.</summary>
    public static class Protocol
    {
        public const byte EventCode = 238;
        /// <summary>Raise it whenever the arena or the messages change: both sides must match.</summary>
        public const byte Version = 10;

        public const byte Config = 1;
        public const byte State = 2;
        public const byte Hello = 3;
        /// <summary>A player opens a chest.</summary>
        public const byte Open = 4;
        /// <summary>These chests are open now.</summary>
        public const byte Opened = 5;
        /// <summary>These chests are full again.</summary>
        public const byte Closed = 6;
        /// <summary>A player lacks the map and asks for a piece of it.</summary>
        public const byte Want = 7;
        public const byte MapPiece = 8;
        /// <summary>To someone who died: in how many seconds they come back, and how often they still can after that.</summary>
        public const byte ComingBack = 9;
        /// <summary>To someone who is out for good: they may watch anyone from now on. Also sent on the game's own map.</summary>
        public const byte Watching = 10;

        public static byte[] WriteConfig(ArenaConfig c)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Config); w.Write(Version); w.Write(c.Map); w.Write(c.Mode); w.Write(c.Hash); w.Write(c.Seed);
                w.Write(c.Centre.X); w.Write(c.Centre.Y); w.Write(c.Centre.Z);
            }
            return stream.ToArray();
        }

        public static byte[] WriteState(MatchState s)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(State); w.Write((byte)s.Phase); w.Write(s.SecondsLeft);
                w.Write(s.Radius); w.Write(s.NextRadius); w.Write(s.Step); w.Write(s.Damage);
            }
            return stream.ToArray();
        }

        /// <param name="ready">False: the player lacks the map or has another version of it.</param>
        public static byte[] WriteHello(bool ready) => new[] { Hello, Version, (byte)(ready ? 1 : 0) };

        public static byte[] WriteWant(ulong hash, int piece)
        {
            var data = new byte[13];
            data[0] = Want;
            BitConverter.GetBytes(hash).CopyTo(data, 1);
            BitConverter.GetBytes(piece).CopyTo(data, 9);
            return data;
        }

        public static bool TryReadWant(byte[] data, out ulong hash, out int piece)
        {
            hash = 0;
            piece = -1;
            if (data == null || data.Length != 13 || data[0] != Want)
                return false;
            hash = BitConverter.ToUInt64(data, 1);
            piece = BitConverter.ToInt32(data, 9);
            return piece >= 0;
        }

        /// <param name="file">Null: the server doesn't give this map away.</param>
        public static byte[] WritePiece(ulong hash, byte[] file, int piece)
        {
            int size = file?.Length ?? 0, from = piece * MapDownload.Piece, length = Math.Min(MapDownload.Piece, size - from);
            var data = new byte[17 + Math.Max(0, length)];
            data[0] = MapPiece;
            BitConverter.GetBytes(hash).CopyTo(data, 1);
            BitConverter.GetBytes(size).CopyTo(data, 9);
            BitConverter.GetBytes(piece).CopyTo(data, 13);
            if (length > 0)
                Buffer.BlockCopy(file, from, data, 17, length);
            return data;
        }

        public static bool TryReadPiece(byte[] data, out ulong hash, out int size, out int piece, out int start)
        {
            hash = 0;
            size = piece = 0;
            start = 17;
            if (data == null || data.Length < start || data[0] != MapPiece)
                return false;
            hash = BitConverter.ToUInt64(data, 1);
            size = BitConverter.ToInt32(data, 9);
            piece = BitConverter.ToInt32(data, 13);
            return piece >= 0;
        }

        public static byte[] WriteOpen(int chest) => new[] { Open, (byte)chest, (byte)(chest >> 8) };

        public static bool TryReadOpen(byte[] data, out int chest)
        {
            chest = data.Length == 3 && data[0] == Open ? data[1] | data[2] << 8 : -1;
            return chest >= 0;
        }

        /// <param name="what"><see cref="Opened"/> or <see cref="Closed"/>.</param>
        public static byte[] WriteChests(byte what, ICollection<int> chests)
        {
            var data = new byte[1 + chests.Count * 2];
            data[0] = what;
            int i = 1;
            foreach (int chest in chests)
            {
                data[i++] = (byte)chest;
                data[i++] = (byte)(chest >> 8);
            }
            return data;
        }

        /// <param name="open">Those that are open so far; brought up to date.</param>
        public static bool TryReadChests(byte[] data, HashSet<int> open)
        {
            if (data == null || data.Length < 1 || data[0] != Opened && data[0] != Closed)
                return false;
            for (int i = 1; i + 1 < data.Length; i += 2)
            {
                int chest = data[i] | data[i + 1] << 8;
                if (data[0] == Opened)
                    open.Add(chest);
                else
                    open.Remove(chest);
            }
            return true;
        }

        public static bool TryReadConfig(byte[] data, out ArenaConfig c, out byte version)
        {
            c = default(ArenaConfig);
            version = 0;
            if (data == null || data.Length < 2 || data[0] != Config)
                return false;
            version = data[1];
            if (version != Version || data.Length < 27)
                return true;
            using (var r = new BinaryReader(new MemoryStream(data, 2, data.Length - 2)))
            {
                c.Map = r.ReadString();
                c.Mode = r.ReadString();
                c.Hash = r.ReadUInt64();
                c.Seed = r.ReadInt32();
                c.Centre = new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }
            return true;
        }

        public static bool TryReadState(byte[] data, out MatchState s)
        {
            s = default(MatchState);
            if (data == null || data.Length < 15 || data[0] != State)
                return false;
            using (var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
            {
                s.Phase = (Phase)r.ReadByte();
                s.SecondsLeft = r.ReadSingle();
                s.Radius = r.ReadSingle();
                s.NextRadius = r.ReadSingle();
                s.Step = r.ReadByte();
                // Servers before 3.8 don't say.
                if (data.Length >= 19)
                    s.Damage = r.ReadSingle();
            }
            return true;
        }
    }

    /// <summary>The zone: a grace period, then it shrinks and holds in turns. Pure, so it can be tested.</summary>
    public sealed class Zone
    {
        private readonly float _freeze, _grace, _shrink, _hold, _damage, _more;
        private readonly List<float> _radii = new List<float>();

        public float StartRadius { get; }

        /// <param name="full">Radius of all that players can reach.</param>
        /// <param name="start">A smaller zone for a few players; 0 is the whole map.</param>
        /// <param name="damage">Per second, until the zone has shrunk once.</param>
        /// <param name="more">What each further shrink adds to it.</param>
        public Zone(float full, float start, float freeze, float grace, float shrink, float hold, float damage = 0, float more = 0)
        {
            StartRadius = start <= 0 || start > full ? full : Math.Max(start, 30f);
            foreach (float part in new[] { 0.6f, 0.335f, 0.168f, 0.056f })
            {
                float r = (float)Math.Round(Math.Max(7f, full * part));
                if (r <= StartRadius * 0.8f)
                    _radii.Add(r);
            }
            _damage = damage; _more = more;
            _freeze = freeze; _grace = grace; _shrink = shrink < 1 ? 1 : shrink; _hold = hold;
        }

        /// <summary>The state so many seconds after everyone was put on the pedestals.</summary>
        public MatchState At(float t)
        {
            MatchState s = Moving(t);
            s.Damage = Math.Max(0f, _damage + _more * Math.Max(0, s.Step - 1));
            return s;
        }

        private MatchState Moving(float t)
        {
            var s = new MatchState { Radius = StartRadius, NextRadius = _radii[0] };
            if (t < _freeze) { s.Phase = Phase.Freeze; s.SecondsLeft = _freeze - t; return s; }
            t -= _freeze;
            if (t < _grace) { s.Phase = Phase.Grace; s.SecondsLeft = _grace - t; return s; }
            t -= _grace;
            float from = StartRadius;
            for (int i = 0; i < _radii.Count; i++)
            {
                s.Step = (byte)(i + 1);
                s.NextRadius = _radii[i];
                if (t < _shrink)
                {
                    s.Phase = Phase.Shrinking;
                    s.SecondsLeft = _shrink - t;
                    s.Radius = from + (_radii[i] - from) * (t / _shrink);
                    return s;
                }
                t -= _shrink;
                from = _radii[i];
                s.Radius = from;
                if (i + 1 == _radii.Count)
                    break;
                s.NextRadius = _radii[i + 1];
                if (t < _hold) { s.Phase = Phase.Holding; s.SecondsLeft = _hold - t; return s; }
                t -= _hold;
            }
            s.Phase = Phase.Final;
            s.NextRadius = s.Radius;
            return s;
        }
    }
}
