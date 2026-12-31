using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    /// <summary>Pedestals, a countdown, chests to fight for in the middle and a zone that closes in on them.</summary>
    internal sealed class HungerGamesMode : Mode
    {
        private Zone _zone;
        private float _freeze, _refill, _nextDamage;
        private int _refills, _respawns;
        private List<int> _centre;

        protected override void Prepare()
        {
            float full = Map is MapSpots map ? map.Radius : Arena.Radius + 2f;
            _freeze = ServerPlugin.Freeze.Value;
            _respawns = Mathf.Clamp(ServerPlugin.Respawns.Value, 0, 10);
            _refill = ServerPlugin.CentreRefill.Value;
            _zone = new Zone(full, ServerPlugin.ZoneStart.Value, _freeze, ServerPlugin.Grace.Value, ServerPlugin.Shrink.Value, ServerPlugin.Hold.Value,
                ServerPlugin.ZoneDamage.Value, ServerPlugin.ZoneDamageMore.Value);
            _centre = Enumerable.Range(0, Map.Chests.Count).Where(i => Map.Chests[i].Centre).ToList();
        }

        internal override MatchState At(float seconds) => _zone.At(seconds);

        internal override MatchState Lobby => new MatchState { Phase = Phase.Lobby, Radius = _zone.StartRadius, NextRadius = _zone.StartRadius };

        /// <summary>Spreads the players evenly around the ring; teammates stand next to each other.</summary>
        internal override List<int> Places(List<TABGPlayerServer> players, System.Random random)
        {
            int all = Map.Starts.Count, first = random.Next(all);
            return Enumerable.Range(0, Mathf.Min(players.Count, all)).Select(k => (first + k * all / players.Count) % all).ToList();
        }

        internal override float Facing(V3 start) => Mathf.Atan2(-start.X, -start.Z) * Mathf.Rad2Deg;

        /// <summary>Nothing lies in the middle, it has its chests. Only maps from before those get some things there.</summary>
        internal override IEnumerable<LootSpot> Loot(System.Random random) => Map.Loot.Where(s => s.Tier != Tier.Cornucopia)
            .Concat(Map.Loot.Where(s => s.Tier == Tier.Cornucopia).OrderBy(s => random.Next()).Take(_centre.Count > 0 ? 0 : 12));

        /// <summary>None in the end, when the zone is a few steps wide and has no safe place left.</summary>
        internal override int Respawns => Match.State.Phase == Phase.Final ? 0 : _respawns;

        internal override void Tick(float seconds)
        {
            int refills = _refill > 0f ? Mathf.FloorToInt((seconds - _freeze) / _refill) : 0;
            if (refills > _refills)
            {
                _refills = refills;
                Match.Refill(_centre);
            }
            if (Time.unscaledTime >= _nextDamage)
            {
                _nextDamage = Time.unscaledTime + 1f;
                if (Match.State.Phase >= Phase.Grace)
                    Match.HurtThoseOutside(Match.State.Damage);
            }
        }
    }
}
