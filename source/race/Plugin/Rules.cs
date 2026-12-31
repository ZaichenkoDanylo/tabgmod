using System;
using System.Collections.Generic;
using System.Linq;

namespace HungerGames.Race
{
    /// <summary>Grid: everyone is getting into a car.</summary>
    public enum Phase : byte { Lobby, Grid, Countdown, Race, Over }

    public enum Item : byte { None, Turbo, TripleTurbo, Shield, Rocket, Ball, Mine, Oil, Smoke, Storm, MixedWheel }

    /// <summary>What happens to a car. The player's own game acts on it, the others show it.</summary>
    public enum Effect : byte { None, Boost, Shield, ShieldGone, Spin, Slip, Slow, Reversed, Smoke }

    public sealed class Racer
    {
        public byte Id;
        /// <summary>Metres since the start line, all laps together; below zero before it.</summary>
        public float Total;
        public float Aside;
        public V3 At, Before;
        public Item Item;
        public byte Charges;
        public int Place = 1;
        /// <summary>Seconds from the start; 0 while driving.</summary>
        public float FinishedAt;
        internal float ShieldUntil, SafeUntil, NextUse;
        public bool Finished => FinishedAt > 0f;
    }

    /// <summary>Something lying on the road.</summary>
    public sealed class Hazard
    {
        public ushort Id;
        public Item Kind;
        public V3 At;
        internal byte Owner;
        internal float Since;
    }

    /// <summary>Something flying along the road.</summary>
    public sealed class Flyer
    {
        public ushort Id;
        public Item Kind;
        public V3 At;
        internal byte Owner;
        internal Racer Target;
        internal float Total, Aside, Until, Since;
    }

    /// <summary>
    /// The race as the server sees it: laps, places, boxes, items and hits. Pure, so that it can be tested without the game.
    /// Time is in seconds since the start.
    /// </summary>
    public sealed class Rules
    {
        public const float BoxBack = 5f, HitWide = 2.5f, RocketSpeed = 46f, BallSpeed = 42f;
        private const int MostHazards = 30;

        public readonly Track Track;
        public readonly int Laps;
        public readonly List<Racer> Racers = new List<Racer>();
        public readonly List<Hazard> Hazards = new List<Hazard>();
        public readonly List<Flyer> Flyers = new List<Flyer>();
        /// <summary>When the winner arrived; 0 until then. The race ends some time after.</summary>
        public float FirstFinish { get; private set; }

        /// <summary>To a player: this is in your hands now, so many times.</summary>
        public Action<Racer, Item, byte> Given = (r, i, n) => { };
        /// <summary>To everyone: this happens to someone, for so long, because of someone and something.</summary>
        public Action<Racer, Effect, float, byte, Item> Happened = (r, e, s, by, with) => { };
        public Action<Racer> Arrived = r => { };

        private readonly float[] _boxBack;
        private readonly Random _random;
        private float _now, _lastFinish;
        private ushort _next;

        public Rules(Track track, int laps, Random random)
        {
            Track = track;
            Laps = laps;
            _random = random;
            _boxBack = new float[track.Boxes.Count];
        }

        public Racer Add(byte id, float total, V3 at)
        {
            var racer = new Racer { Id = id, Total = total, At = at, Before = at };
            Racers.Add(racer);
            SortPlaces();
            return racer;
        }

        public Racer Find(byte id) => Racers.Find(r => r.Id == id);

        public void Remove(Racer racer)
        {
            Racers.Remove(racer);
            foreach (Flyer flyer in Flyers)
                if (flyer.Target == racer)
                    flyer.Target = null;
            SortPlaces();
        }

        public int LapOf(Racer racer) => Math.Max(1, Math.Min(Laps, (int)Math.Floor(racer.Total / Track.Length) + 1));

        public bool BoxThere(int box) => _boxBack[box] <= _now;

        /// <summary>Everything that happens until now. The racers' <see cref="Racer.At"/> were just set.</summary>
        public void Tick(float now)
        {
            float passed = Math.Max(0f, now - _now);
            _now = now;
            foreach (Racer racer in Racers)
                Track.Follow(racer.At, ref racer.Total, out racer.Aside);
            foreach (Racer racer in Racers.Where(r => !r.Finished && r.Total >= Laps * Track.Length).OrderByDescending(r => r.Total).ToList())
            {
                // No two at the same moment, or their places could change afterwards.
                racer.FinishedAt = _lastFinish = Math.Max(now, _lastFinish + 0.001f);
                if (FirstFinish <= 0f)
                    FirstFinish = now;
                racer.Item = Item.None;
                SortPlaces();
                Arrived(racer);
            }
            SortPlaces();
            Move(passed);
            foreach (Racer racer in Racers.Where(r => !r.Finished).ToList())
            {
                // A reset puts a car somewhere else; what lies between wasn't driven over.
                if ((racer.At - racer.Before).Length > 15f)
                    racer.Before = racer.At;
                Pick(racer);
                Hazard hazard = Hazards.Find(h => (h.Owner != racer.Id || now - h.Since > 1.5f) && Near(h.At, racer, HitWide));
                if (hazard != null)
                {
                    Hazards.Remove(hazard);
                    Hit(racer, hazard.Kind == Item.Oil ? Effect.Slip : Effect.Spin, hazard.Owner, hazard.Kind);
                }
            }
            foreach (Racer racer in Racers)
                racer.Before = racer.At;
        }

        public bool AllArrived => Racers.Count > 0 && Racers.All(r => r.Finished);

        private void SortPlaces()
        {
            int place = 1;
            foreach (Racer racer in Racers.OrderBy(r => r.Finished ? r.FinishedAt : float.MaxValue).ThenByDescending(r => r.Total))
                racer.Place = place++;
        }

        private static bool Near(V3 thing, Racer racer, float within)
        {
            // Between two reports a car drives about two metres.
            V3 way = racer.At - racer.Before, to = thing - racer.Before;
            float t = V3.Dot(way, way) < 1e-4f ? 0f : Math.Max(0f, Math.Min(1f, V3.Dot(to, way) / V3.Dot(way, way)));
            V3 off = to - way * t;
            return Math.Abs(off.Y) < 3f && off.X * off.X + off.Z * off.Z < within * within;
        }

        // ------------------------------------------------------------------ items

        private void Pick(Racer racer)
        {
            for (int i = 0; i < _boxBack.Length; i++)
            {
                if (!BoxThere(i) || !Near(Track.At(Track.Boxes[i]), racer, 2.2f))
                    continue;
                _boxBack[i] = _now + BoxBack;
                if (racer.Item != Item.None)
                    continue;
                racer.Item = Draw(racer);
                racer.Charges = (byte)(racer.Item == Item.TripleTurbo ? 3 : 1);
                racer.NextUse = _now + 0.3f;
                Given(racer, racer.Item, racer.Charges);
            }
        }

        // How likely each thing is for the first and for the last; those between get something between.
        private static readonly Dictionary<Item, float[]> Chances = new Dictionary<Item, float[]>
        {
            { Item.Turbo, new[] { 1f, 3f } }, { Item.TripleTurbo, new[] { 0f, 2.5f } }, { Item.Shield, new[] { 3f, 1f } },
            { Item.Rocket, new[] { 0f, 3f } }, { Item.Ball, new[] { 1f, 2f } }, { Item.Mine, new[] { 3f, 0.5f } }, { Item.Oil, new[] { 3f, 0.5f } },
            { Item.Smoke, new[] { 0f, 1.5f } }, { Item.Storm, new[] { 0f, 1f } }, { Item.MixedWheel, new[] { 0f, 1.5f } }
        };

        private Item Draw(Racer racer)
        {
            // Alone, only things that do something without others.
            bool alone = Racers.Count < 2;
            float back = alone ? 0.5f : (racer.Place - 1f) / (Racers.Count - 1f);
            var chances = Chances.Where(c => !alone || c.Key < Item.Smoke).Select(c => new KeyValuePair<Item, float>(c.Key, c.Value[0] + (c.Value[1] - c.Value[0]) * back)).ToList();
            double roll = _random.NextDouble() * chances.Sum(c => c.Value);
            foreach (KeyValuePair<Item, float> chance in chances)
                if ((roll -= chance.Value) < 0)
                    return chance.Key;
            return Item.Turbo;
        }

        /// <summary>A player uses what is in their hands.</summary>
        public void Use(Racer racer)
        {
            if (racer.Item == Item.None || racer.Finished || _now < racer.NextUse)
                return;
            Item item = racer.Item;
            racer.NextUse = _now + 0.5f;
            if (--racer.Charges == 0)
                racer.Item = Item.None;
            Given(racer, racer.Item, racer.Charges);
            switch (item)
            {
                case Item.Turbo:
                case Item.TripleTurbo:
                    Happened(racer, Effect.Boost, 1.8f, racer.Id, item);
                    break;
                case Item.Shield:
                    racer.ShieldUntil = _now + 10f;
                    Happened(racer, Effect.Shield, 10f, racer.Id, item);
                    break;
                case Item.Mine:
                case Item.Oil:
                    if (Hazards.Count >= MostHazards)
                        Hazards.RemoveAt(0);
                    Hazards.Add(new Hazard { Id = ++_next, Kind = item, At = Track.At(racer.Total - 5f, racer.Aside), Owner = racer.Id, Since = _now });
                    break;
                case Item.Rocket:
                case Item.Ball:
                    Flyers.Add(new Flyer
                    {
                        Id = ++_next, Kind = item, Owner = racer.Id, Total = racer.Total + 4f, Aside = racer.Aside, At = Track.At(racer.Total + 4f, racer.Aside, 1f),
                        Since = _now, Until = _now + (item == Item.Rocket ? 9f : 4.5f), Target = item == Item.Rocket ? Ahead(racer).LastOrDefault() : null
                    });
                    break;
                case Item.Smoke:
                    foreach (Racer other in Ahead(racer))
                        Hit(other, Effect.Smoke, racer.Id, item);
                    break;
                case Item.Storm:
                    foreach (Racer other in Ahead(racer))
                        Hit(other, Effect.Slow, racer.Id, item);
                    break;
                case Item.MixedWheel:
                    // The leader, or whoever comes next if that is the one who uses it.
                    Racer first = Racers.Where(r => r != racer && !r.Finished).OrderBy(r => r.Place).FirstOrDefault();
                    if (first != null)
                        Hit(first, Effect.Reversed, racer.Id, item);
                    break;
            }
        }

        /// <summary>Those still driving in front of someone, the leader first.</summary>
        private List<Racer> Ahead(Racer racer) => Racers.Where(r => !r.Finished && r.Place < racer.Place).OrderBy(r => r.Place).ToList();

        private static float Lasts(Effect effect)
        {
            switch (effect)
            {
                case Effect.Spin: return 1.4f;
                case Effect.Slip: return 1.6f;
                case Effect.Slow: return 3.5f;
                default: return 4f;
            }
        }

        private void Hit(Racer racer, Effect effect, byte by, Item with)
        {
            if (racer.ShieldUntil > _now)
            {
                racer.ShieldUntil = 0f;
                racer.SafeUntil = _now + 1f;
                Happened(racer, Effect.ShieldGone, 0f, by, with);
                return;
            }
            bool spins = effect == Effect.Spin || effect == Effect.Slip;
            if (spins && racer.SafeUntil > _now)
                return;
            if (spins)
                racer.SafeUntil = _now + Lasts(effect) + 1.5f;
            Happened(racer, effect, Lasts(effect), by, with);
        }

        private void Move(float passed)
        {
            foreach (Flyer flyer in Flyers.ToList())
            {
                V3 before = flyer.At;
                if (flyer.Target != null && flyer.Target.Finished)
                    flyer.Target = null;
                float way = (flyer.Kind == Item.Rocket ? RocketSpeed : BallSpeed) * passed;
                if (flyer.Target != null)
                {
                    float left = flyer.Target.Total - flyer.Total, turn = 12f * passed;
                    way = Math.Min(way, Math.Max(0f, left));
                    flyer.Aside += Math.Max(-turn, Math.Min(turn, flyer.Target.Aside - flyer.Aside));
                }
                flyer.Total += way;
                flyer.At = Track.At(flyer.Total, flyer.Aside, 1f);
                Racer hit = Racers.FirstOrDefault(r => !r.Finished && (r.Id != flyer.Owner || _now - flyer.Since > 2f) && Between(r.At, before, flyer.At, HitWide));
                if (hit != null)
                    Hit(hit, Effect.Spin, flyer.Owner, flyer.Kind);
                if (hit != null || _now > flyer.Until)
                    Flyers.Remove(flyer);
            }
        }

        private static bool Between(V3 at, V3 from, V3 to, float within) => Near(at, new Racer { Before = from, At = to }, within);
    }
}
