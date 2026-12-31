using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HungerGames.Weapons
{
    /// <summary>What the server tells everyone about a duel.</summary>
    public struct DuelNote
    {
        /// <summary>Kinds on the plugin's event code; 1 to 4 belong to hooks, explosions and the version check.</summary>
        public const byte Challenge = 5, Begin = 6, Over = 7, Return = 8, Refused = 9;
        /// <summary>In place of a player: a draw, or an arena that is only being tried out.</summary>
        public const byte Nobody = byte.MaxValue;
        private const int Length = 29;

        public byte Kind, A, B, Place, Winner;
        /// <summary>Where each of the two was taken from.</summary>
        public P3 FromA, FromB;

        public byte[] Write()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                w.Write(Kind); w.Write(A); w.Write(B); w.Write(Place); w.Write(Winner);
                foreach (P3 p in new[] { FromA, FromB })
                {
                    w.Write(p.X); w.Write(p.Y); w.Write(p.Z);
                }
            }
            return stream.ToArray();
        }

        public static bool TryRead(byte[] data, out DuelNote n)
        {
            n = default(DuelNote);
            if (data == null || data.Length != Length || data[0] < Begin || data[0] > Refused)
                return false;
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                n.Kind = r.ReadByte(); n.A = r.ReadByte(); n.B = r.ReadByte(); n.Place = r.ReadByte(); n.Winner = r.ReadByte();
                n.FromA = new P3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                n.FromB = new P3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }
            return n.Place < Duels.Places && n.FromA.Length < 20000f && n.FromB.Length < 20000f;
        }

        /// <summary>From the thrower to the server: the grenade reached this player.</summary>
        public static byte[] WriteChallenge(byte victim) => new[] { Challenge, victim };
        public static bool IsChallenge(byte[] data) => data != null && data.Length == 2 && data[0] == Challenge;
    }

    /// <summary>The rules of duels, apart from the game: who fights where, when it ends, and who can hurt whom.</summary>
    public sealed class Duels
    {
        public const int Places = 3;
        /// <summary>Seconds: behind the wall, fighting, looking at the result, and safe after the return.</summary>
        public const float Countdown = 3f, Fight = 60f, Rest = 2.5f, Shield = 3f, Trial = 15f;

        public sealed class Bout
        {
            public byte A, B, Place, Winner = DuelNote.Nobody;
            public P3 FromA, FromB;
            public float Began, Ended = float.MaxValue;
            public bool IsOver => Ended < float.MaxValue;
            public bool Has(byte player) => player != DuelNote.Nobody && (player == A || player == B);
            public DuelNote Note(byte kind) => new DuelNote { Kind = kind, A = A, B = B, Place = Place, Winner = Winner, FromA = FromA, FromB = FromB };
        }

        private readonly List<Bout> _bouts = new List<Bout>();
        private readonly Dictionary<byte, float> _safe = new Dictionary<byte, float>();

        public bool IsQuiet => _bouts.Count == 0;

        public Bout Of(byte player) => _bouts.FirstOrDefault(b => b.Has(player));

        /// <summary>In a duel, or just back from one.</summary>
        public bool Has(byte player, float now) => Of(player) != null || _safe.TryGetValue(player, out float until) && now < until;

        /// <returns>Null if one of them is busy or every arena is taken.</returns>
        public Bout Start(byte a, byte b, P3 fromA, P3 fromB, float now)
        {
            if (a == b || Has(a, now) || Has(b, now))
                return null;
            for (byte place = 0; place < Places; place++)
                if (_bouts.All(o => o.Place != place))
                {
                    var bout = new Bout { A = a, B = b, Place = place, FromA = fromA, FromB = fromB, Began = now };
                    _bouts.Add(bout);
                    return bout;
                }
            return null;
        }

        public bool MayHurt(byte damager, byte victim, float now)
        {
            Bout bout = Of(victim);
            if (bout == null)
                // Whoever fights can't reach outside, and nobody is shot the moment they are back.
                return Of(damager) == null && !(_safe.TryGetValue(victim, out float until) && now < until);
            return bout.Has(damager) && !bout.IsOver && now >= bout.Began + Countdown;
        }

        /// <returns>What has to be told to everyone now. "Fit" says whether a player is there, alive and on their feet.</returns>
        public List<DuelNote> Tick(float now, Func<byte, bool> fit)
        {
            var notes = new List<DuelNote>();
            foreach (Bout bout in _bouts.ToArray())
            {
                if (!bout.IsOver)
                {
                    bool a = fit(bout.A), trial = bout.B == DuelNote.Nobody, b = trial || fit(bout.B);
                    if (a && b && now < bout.Began + Countdown + (trial ? Trial : Fight))
                        continue;
                    bout.Winner = a && !b ? bout.A : b && !a ? bout.B : DuelNote.Nobody;
                    bout.Ended = now;
                    notes.Add(bout.Note(DuelNote.Over));
                }
                else if (now >= bout.Ended + Rest)
                {
                    _bouts.Remove(bout);
                    _safe[bout.A] = now + Shield;
                    if (bout.B != DuelNote.Nobody)
                        _safe[bout.B] = now + Shield;
                    notes.Add(bout.Note(DuelNote.Return));
                }
            }
            return notes;
        }
    }
}
