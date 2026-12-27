using System;
using System.Collections.Generic;

namespace HungerGames.MinecraftMaps
{
    /// <summary>A block's place in the world.</summary>
    public struct Place
    {
        public int X, Y, Z;
        public Place(int x, int y, int z) { X = x; Y = y; Z = z; }
        public override string ToString() => X + " " + Y + " " + Z;
    }

    /// <summary>What to make out of the world: found by <see cref="Finder"/>, changed by the player.</summary>
    public sealed class Plan
    {
        public string Id, Title, Author = "";
        /// <summary>Random starts and weapons everywhere instead of pedestals and a zone.</summary>
        public bool Scattered;
        /// <summary>The middle of a block: whole numbers and a half. Y is where the ground of the middle is.</summary>
        public double CentreX, CentreZ;
        public int Floor;
        public int Radius;
        /// <summary>Where players stand at the start; empty: find places round the middle.</summary>
        public List<Place> Pedestals = new List<Place>();
        /// <summary>How far players see beyond the border.</summary>
        public int Scenery => Radius + 55;

        /// <summary>From the middle to the pedestals.</summary>
        public double Ring
        {
            get
            {
                if (Pedestals.Count == 0)
                    return 18;
                double sum = 0;
                foreach (Place p in Pedestals)
                    sum += Math.Sqrt((p.X + .5 - CentreX) * (p.X + .5 - CentreX) + (p.Z + .5 - CentreZ) * (p.Z + .5 - CentreZ));
                return sum / Pedestals.Count;
            }
        }
    }
}
