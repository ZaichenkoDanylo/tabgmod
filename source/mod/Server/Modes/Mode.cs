using System.Collections.Generic;
using Landfall.Network;

namespace HungerGames.Server
{
    /// <summary>
    /// What happens in a match. <see cref="Match"/> does what every mode needs: players, chests, items and messages.
    /// To add a mode: an entry in <see cref="ModeInfo.All"/>, a class like these and a line in <see cref="Of"/>.
    /// </summary>
    internal abstract class Mode
    {
        protected Match Match { get; private set; }
        protected ILayout Map => Match.Map;

        internal static Mode Of(string id, Match match)
        {
            Mode mode = id == "Scattered" ? (Mode)new ScatteredMode() : new HungerGamesMode();
            mode.Match = match;
            mode.Prepare();
            return mode;
        }

        /// <summary>Before anyone joins; the settings were just read.</summary>
        protected virtual void Prepare() { }

        /// <summary>The state so many seconds after the match began.</summary>
        internal abstract MatchState At(float seconds);

        internal abstract MatchState Lobby { get; }

        /// <summary>A place on the map for each player, in the players' order, by the number of the place.</summary>
        internal abstract List<int> Places(List<TABGPlayerServer> players, System.Random random);

        /// <summary>Which way someone looks at the beginning, in degrees.</summary>
        internal abstract float Facing(V3 start);

        /// <summary>What lies on the map when the match begins.</summary>
        internal abstract IEnumerable<LootSpot> Loot(System.Random random);

        /// <summary>How often each player may come back to life.</summary>
        internal virtual int Respawns => 0;

        /// <summary>Every frame of the match.</summary>
        internal virtual void Tick(float seconds) { }
    }
}
