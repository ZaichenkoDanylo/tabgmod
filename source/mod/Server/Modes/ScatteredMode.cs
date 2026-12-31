using System.Collections.Generic;
using System.Linq;
using Landfall.Network;
using UnityEngine;

namespace HungerGames.Server
{
    /// <summary>Players begin at random places, weapons lie all over the map, and there is no countdown or zone.</summary>
    internal sealed class ScatteredMode : Mode
    {
        private float Radius => ((MapSpots)Map).Radius;

        internal override MatchState At(float seconds) => new MatchState { Phase = Phase.Open, Radius = Radius, NextRadius = Radius };

        internal override MatchState Lobby => new MatchState { Phase = Phase.Lobby, Radius = Radius, NextRadius = Radius };

        internal override List<int> Places(List<TABGPlayerServer> players, System.Random random) =>
            Scatter.Starts(Map.Starts, players.Select(p => (int)p.GroupIndex).ToList(), random);

        internal override float Facing(V3 start) => Random.Range(0f, 360f);

        internal override IEnumerable<LootSpot> Loot(System.Random random) => Scatter.Loot(Map.Loot, random);
    }
}
